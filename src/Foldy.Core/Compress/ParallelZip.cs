using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using ICSharpCode.SharpZipLib.Checksum;
using Microsoft.Win32.SafeHandles;

namespace Foldy.Core.Compress;

public readonly record struct CompressProgress(int Files, long Bytes, string Current);

/// <summary>
/// 보통 ZIP(Deflate)을 여러 코어로 만든다. 어디서나 열리는 표준 형식이다.
/// 작은 파일은 파일마다, 큰 파일은 <see cref="BlockSize"/> 조각마다 나눠 압축하고 순서대로 이어 쓴다.
/// 조각마다 바이트 경계에서 끝나게 해(동기화 비우기) 이어 붙이면 하나의 Deflate 흐름이 된다 (pigz와 같은 방식).
/// 조각이 줄지 않으면(동영상·사진·압축 파일) 그대로 담는다.
/// </summary>
internal static class ParallelZip
{
    public const int BlockSize = 1 << 20;

    private const int StoredMax = 65535;

    // 압축해도 4GB를 넘을 수 있으면 64비트 크기 칸을 미리 둔다
    private const long Zip64From = 0xF000_0000;

    private sealed record Piece(byte[] Data, int Length, uint Crc, long RawLength, bool Deflated);

    /// <summary>나눠서 읽는 큰 파일 하나.</summary>
    private sealed class BigFile(CompressEntry entry, SafeFileHandle handle, long length) : IDisposable
    {
        public CompressEntry Entry => entry;
        public SafeFileHandle Handle => handle;
        public long Length => length;
        public int Blocks { get; } = (int)((length + BlockSize - 1) / BlockSize);

        /// <summary>앞 조각이 줄지 않았다: 다음 조각은 압축해 보지 않고 담는다 (16조각마다 다시 해 본다).</summary>
        public volatile bool Incompressible;

        public void Dispose() => handle.Dispose();
    }

    private sealed record Work(CompressEntry Entry, Task<Piece>? Piece, BigFile? Big, int Block);

    private sealed record Written(CompressEntry Entry, long Offset, uint Crc, long Packed, long Raw, bool Deflated, bool Zip64);

    /// <summary>압축해서 쓴다. 읽지 못한 파일은 빼고 돌려준다. 쓰는 쪽 문제(공간 부족 등)는 예외로 나간다.</summary>
    public static IReadOnlyList<string> Write(Stream output, IReadOnlyList<CompressEntry> entries, int threads, Action<CompressProgress>? progress, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        var skipped = new List<string>();
        var done = new List<Written>(entries.Count);
        var ahead = new Queue<Work>();
        using var pool = new Pool(threads);
        using var work = Produce(entries, pool, skipped).GetEnumerator();
        var more = true;
        long bytes = 0;
        var files = 0;
        BigFile? big = null;
        try
        {
            long start = 0, packed = 0;
            uint crc = 0;
            var failed = false;
            while (true)
            {
                while (more && ahead.Count < threads * 4)
                {
                    if (!(more = work.MoveNext()))
                    {
                        break;
                    }

                    ahead.Enqueue(work.Current);
                }

                if (!ahead.TryDequeue(out var w))
                {
                    break;
                }

                ct.ThrowIfCancellationRequested();
                progress?.Invoke(new CompressProgress(files, bytes, w.Entry.Name));
                Piece? piece = null;
                try
                {
                    piece = w.Piece?.GetAwaiter().GetResult();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (!failed || w.Big is null || w.Block == 0)
                    {
                        skipped.Add(w.Entry.FullPath);
                    }

                    if (w.Big is null)
                    {
                        continue;
                    }

                    if (w.Block > 0 && !failed)
                    {
                        output.Position = start; // 이미 쓴 앞부분은 다음 파일이 덮어쓴다
                    }

                    failed = true;
                }

                if (w.Big is null)
                {
                    var at = output.Position;
                    var e = new Written(w.Entry, at, piece?.Crc ?? 0, piece?.Length ?? 0, piece?.RawLength ?? 0, piece?.Deflated ?? false, false);
                    WriteLocalHeader(output, e);
                    if (piece is not null)
                    {
                        output.Write(piece.Data, 0, piece.Length);
                        bytes += piece.RawLength;
                        files++;
                    }

                    done.Add(e);
                    continue;
                }

                big = w.Big;
                var zip64 = big.Length >= Zip64From;
                if (w.Block == 0)
                {
                    failed = piece is null;
                    (start, packed, crc) = (output.Position, 0, 0);
                    if (!failed)
                    {
                        WriteLocalHeader(output, new Written(big.Entry, start, 0, 0, 0, true, zip64));
                    }
                }

                if (!failed && piece is not null)
                {
                    output.Write(piece.Data, 0, piece.Length);
                    packed += piece.Length;
                    crc = w.Block == 0 ? piece.Crc : CombineCrc(crc, piece.Crc, piece.RawLength);
                    bytes += piece.RawLength;
                }

                if (w.Block == big.Blocks - 1)
                {
                    if (!failed)
                    {
                        output.Write([0x03, 0x00]); // 마지막 표시만 있는 빈 조각
                        var e = new Written(big.Entry, start, crc, packed + 2, big.Length, true, zip64);
                        var end = output.Position;
                        output.Position = start;
                        WriteLocalHeader(output, e);
                        output.Position = end;
                        done.Add(e);
                        files++;
                    }

                    big.Dispose();
                    big = null;
                }
            }

            WriteDirectory(output, done);
            output.SetLength(output.Position);
            progress?.Invoke(new CompressProgress(files, bytes, ""));
            return skipped;
        }
        finally
        {
            pool.Stop(); // 읽는 중인 조각이 끝난 뒤에 파일을 닫는다
            big?.Dispose();
            foreach (var w in ahead)
            {
                w.Big?.Dispose();
            }
        }
    }

    private static IEnumerable<Work> Produce(IReadOnlyList<CompressEntry> entries, Pool pool, List<string> skipped)
    {
        foreach (var e in entries)
        {
            if (e.IsFolder)
            {
                yield return new Work(e, null, null, 0);
                continue;
            }

            if (e.Length <= BlockSize)
            {
                yield return new Work(e, pool.Run(() => PackSmall(e)), null, 0);
                continue;
            }

            BigFile file;
            try
            {
                var h = OpenRead(e.FullPath);
                file = new BigFile(e, h, RandomAccess.GetLength(h));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped.Add(e.FullPath);
                continue;
            }

            if (file.Blocks == 0)
            {
                file.Dispose(); // 그새 비워진 파일
                yield return new Work(e, pool.Run(() => PackSmall(e)), null, 0);
                continue;
            }

            for (var i = 0; i < file.Blocks; i++)
            {
                var n = i;
                yield return new Work(e, pool.Run(() => PackBlock(file, n)), file, n);
            }
        }
    }

    private static SafeFileHandle OpenRead(string path) => File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static Piece PackSmall(CompressEntry e)
    {
        using var h = OpenRead(e.FullPath);
        var length = RandomAccess.GetLength(h);
        if (length > BlockSize * 8L)
        {
            throw new IOException("changed"); // 살펴본 뒤에 크게 자란 파일
        }

        var raw = new byte[length];
        Fill(h, raw, 0);
        var crc = CrcOf(raw);
        var (data, n) = Deflate(raw, finish: true);
        return n < raw.Length ? new Piece(data, n, crc, raw.Length, true) : new Piece(raw, raw.Length, crc, raw.Length, false);
    }

    private static Piece PackBlock(BigFile f, int block)
    {
        var at = (long)block * BlockSize;
        var raw = new byte[Math.Min(BlockSize, f.Length - at)];
        Fill(f.Handle, raw, at);
        var crc = CrcOf(raw);
        if (!f.Incompressible || block % 16 == 0)
        {
            var (data, n) = Deflate(raw, finish: false);
            f.Incompressible = n > raw.Length / 100 * 98;
            if (n < raw.Length)
            {
                return new Piece(data, n, crc, raw.Length, true);
            }
        }

        var stored = Store(raw);
        return new Piece(stored, stored.Length, crc, raw.Length, true);
    }

    private static void Fill(SafeFileHandle h, Span<byte> into, long at)
    {
        while (into.Length > 0)
        {
            var n = RandomAccess.Read(h, into, at);
            if (n == 0)
            {
                throw new IOException("changed"); // 읽는 사이에 짧아졌다
            }

            into = into[n..];
            at += n;
        }
    }

    private static uint CrcOf(byte[] raw)
    {
        var c = new Crc32();
        c.Update(new ArraySegment<byte>(raw));
        return (uint)c.Value;
    }

    private static (byte[] Data, int Length) Deflate(byte[] raw, bool finish)
    {
        var ms = new MemoryStream((raw.Length / 2) + 64);
        int end;
        using (var d = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            d.Write(raw);
            d.Flush(); // 바이트 경계에서 끝난다
            end = (int)ms.Position;
        }

        return (ms.GetBuffer(), finish ? (int)ms.Length : end);
    }

    /// <summary>압축하지 않은 Deflate 조각들 (65,535바이트마다 머리글 5바이트).</summary>
    private static byte[] Store(byte[] raw)
    {
        var chunks = (raw.Length + StoredMax - 1) / StoredMax;
        var data = new byte[raw.Length + (chunks * 5)];
        var o = 0;
        for (var i = 0; i < raw.Length; i += StoredMax)
        {
            var n = Math.Min(StoredMax, raw.Length - i);
            data[o] = 0;
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 1), (ushort)n);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 3), (ushort)~n);
            raw.AsSpan(i, n).CopyTo(data.AsSpan(o + 5));
            o += n + 5;
        }

        return data;
    }

    // ───────────── ZIP 형식 (PKWARE APPNOTE 6.3) ─────────────

    private static string ZipName(CompressEntry e) => e.IsFolder ? e.Name + "/" : e.Name;

    private static uint DosTime(DateTime t)
    {
        if (t.Year < 1980)
        {
            return 0x0021_0000; // 1980-01-01
        }

        return t.Year > 2107 ? 0xFF9F_BF7D : (uint)(((t.Year - 1980) << 25) | (t.Month << 21) | (t.Day << 16) | (t.Hour << 11) | (t.Minute << 5) | (t.Second / 2));
    }

    private static uint Cap(long v) => v >= uint.MaxValue ? uint.MaxValue : (uint)v;

    private static void WriteLocalHeader(Stream s, Written e)
    {
        var name = Encoding.UTF8.GetBytes(ZipName(e.Entry));
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(0x04034B50u);
        w.Write((ushort)(e.Zip64 ? 45 : 20));
        w.Write((ushort)0x0800); // 이름은 UTF-8
        w.Write((ushort)(e.Deflated ? 8 : 0));
        w.Write(DosTime(e.Entry.Modified));
        w.Write(e.Crc);
        w.Write(e.Zip64 ? uint.MaxValue : (uint)e.Packed);
        w.Write(e.Zip64 ? uint.MaxValue : (uint)e.Raw);
        w.Write(checked((ushort)name.Length));
        w.Write((ushort)(e.Zip64 ? 20 : 0));
        w.Write(name);
        if (e.Zip64)
        {
            w.Write((ushort)1);
            w.Write((ushort)16);
            w.Write(e.Raw);
            w.Write(e.Packed);
        }

        ms.WriteTo(s);
    }

    private static void WriteDirectory(Stream s, List<Written> entries)
    {
        var start = s.Position;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        foreach (var e in entries)
        {
            var name = Encoding.UTF8.GetBytes(ZipName(e.Entry));
            var over = new List<long>(3);
            foreach (var v in (ReadOnlySpan<long>)[e.Raw, e.Packed, e.Offset])
            {
                if (v >= uint.MaxValue)
                {
                    over.Add(v);
                }
            }

            w.Write(0x02014B50u);
            w.Write((ushort)45);
            w.Write((ushort)(e.Zip64 || over.Count > 0 ? 45 : 20));
            w.Write((ushort)0x0800);
            w.Write((ushort)(e.Deflated ? 8 : 0));
            w.Write(DosTime(e.Entry.Modified));
            w.Write(e.Crc);
            w.Write(Cap(e.Packed));
            w.Write(Cap(e.Raw));
            w.Write((ushort)name.Length);
            w.Write((ushort)(over.Count > 0 ? 4 + (over.Count * 8) : 0));
            w.Write((ushort)0);
            w.Write((ushort)0);
            w.Write((ushort)0);
            w.Write((uint)(e.Entry.Attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive | FileAttributes.Directory)));
            w.Write(Cap(e.Offset));
            w.Write(name);
            if (over.Count > 0)
            {
                w.Write((ushort)1);
                w.Write((ushort)(over.Count * 8));
                over.ForEach(w.Write);
            }

            if (ms.Length > 1 << 20)
            {
                ms.WriteTo(s);
                ms.SetLength(0);
            }
        }

        ms.WriteTo(s);
        ms.SetLength(0);
        var size = s.Position - start;
        if (entries.Count >= ushort.MaxValue || start >= uint.MaxValue || size >= uint.MaxValue)
        {
            var at = s.Position;
            w.Write(0x06064B50u);
            w.Write(44L);
            w.Write((ushort)45);
            w.Write((ushort)45);
            w.Write(0u);
            w.Write(0u);
            w.Write((long)entries.Count);
            w.Write((long)entries.Count);
            w.Write(size);
            w.Write(start);
            w.Write(0x07064B50u);
            w.Write(0u);
            w.Write(at);
            w.Write(1u);
        }

        w.Write(0x06054B50u);
        w.Write((ushort)0);
        w.Write((ushort)0);
        w.Write((ushort)Math.Min(entries.Count, ushort.MaxValue));
        w.Write((ushort)Math.Min(entries.Count, ushort.MaxValue));
        w.Write(Cap(size));
        w.Write(Cap(start));
        w.Write((ushort)0);
        ms.WriteTo(s);
    }

    /// <summary>앞부분과 뒷부분의 CRC-32로 전체 CRC-32를 만든다 (zlib crc32_combine과 같은 계산: 0 비트 <paramref name="length2"/>×8개를 더 넣은 효과).</summary>
    internal static uint CombineCrc(uint crc1, uint crc2, long length2)
    {
        Span<uint> odd = stackalloc uint[32];
        Span<uint> even = stackalloc uint[32];
        odd[0] = 0xEDB8_8320;
        for (var i = 1; i < 32; i++)
        {
            odd[i] = 1u << (i - 1);
        }

        Square(even, odd);
        Square(odd, even);
        while (length2 > 0)
        {
            Square(even, odd);
            if ((length2 & 1) != 0)
            {
                crc1 = Times(even, crc1);
            }

            length2 >>= 1;
            if (length2 == 0)
            {
                break;
            }

            Square(odd, even);
            if ((length2 & 1) != 0)
            {
                crc1 = Times(odd, crc1);
            }

            length2 >>= 1;
        }

        return crc1 ^ crc2;

        static uint Times(ReadOnlySpan<uint> m, uint v)
        {
            uint r = 0;
            for (var i = 0; v != 0; i++, v >>= 1)
            {
                if ((v & 1) != 0)
                {
                    r ^= m[i];
                }
            }

            return r;
        }

        static void Square(Span<uint> to, ReadOnlySpan<uint> m)
        {
            for (var i = 0; i < 32; i++)
            {
                to[i] = Times(m, m[i]);
            }
        }
    }

    /// <summary>정한 수의 작업 스레드. 다른 프로그램을 느리게 하지 않게 우선순위를 낮춘다.</summary>
    private sealed class Pool : IDisposable
    {
        private readonly BlockingCollection<Action> _jobs = [];
        private readonly List<Thread> _threads;
        private volatile bool _stopped;

        public Pool(int count)
        {
            _threads = [.. Enumerable.Range(0, count).Select(i => new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = $"foldy-zip-{i}" })];
            _threads.ForEach(t => t.Start());
        }

        public Task<Piece> Run(Func<Piece> job)
        {
            var tcs = new TaskCompletionSource<Piece>();
            _jobs.Add(() =>
            {
                try
                {
                    tcs.SetResult(job());
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                    _ = tcs.Task.Exception; // 그만둔 뒤에는 아무도 기다리지 않는다
                }
            });
            return tcs.Task;
        }

        private void Loop()
        {
            foreach (var j in _jobs.GetConsumingEnumerable())
            {
                if (!_stopped)
                {
                    j();
                }
            }
        }

        public void Stop()
        {
            _stopped = true;
            _jobs.CompleteAdding();
            _threads.ForEach(t => t.Join());
        }

        public void Dispose() => _jobs.Dispose();
    }
}
