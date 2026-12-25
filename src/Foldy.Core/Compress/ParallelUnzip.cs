using System.Collections.ObjectModel;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using ICSharpCode.SharpZipLib.Checksum;

namespace Foldy.Core.Compress;

/// <summary>
/// 암호 없는 ZIP을 여러 코어로 푼다. 스레드마다 압축 파일을 따로 열어 파일을 하나씩 나눠 맡는다.
/// 풀 수 없는 종류(암호, 드문 압축 방식)면 false를 돌려주어 7-Zip에 맡긴다.
/// </summary>
internal static class ParallelUnzip
{
    private const int Buffer = 1 << 17;

    /// <summary>ZIP이 아니거나 암호가 있으면 null.</summary>
    public static ArchiveInfo? TryLook(string path)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            using var z = Open(path);
            var files = z.Entries.Where(e => !IsFolder(e) && !IsMacExtra(e)).ToList();
            return z.Entries.Any(e => e.IsEncrypted) ? null
                : new ArchiveInfo(path, false, files.Count, files.Sum(e => e.Length), [.. files.Where(e => CompressScan.IsMailBlocked(e.FullName)).Select(e => Path.GetFileName(e.FullName.Replace('\\', '/')))]);
        }
        catch (InvalidDataException)
        {
            return null; // 7-Zip이 한 번 더 본다
        }
    }

    public static bool TryExtract(string path, string to, byte[]? zone, int threads, Action<CompressProgress>? progress, CancellationToken ct)
    {
        if (TryLook(path) is null)
        {
            return false;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        string?[] targets;
        using (var z = Open(path))
        {
            targets = Plan(z.Entries, to);
        }

        foreach (var folder in targets.Where(t => t is not null).Select(t => Path.GetDirectoryName(t)!).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(folder);
        }

        var next = -1;
        var files = 0;
        long bytes = 0;
        Exception? failure = null;
        var workers = Enumerable.Range(0, Math.Min(threads, Math.Max(1, targets.Length))).Select(i => new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = $"foldy-unzip-{i}" }).ToList();
        workers.ForEach(t => t.Start());
        workers.ForEach(t => t.Join());
        ct.ThrowIfCancellationRequested();
        return failure switch
        {
            null => true,
            NotSupportedMethodException => false,
            _ => throw new AggregateException(failure),
        };

        void Work()
        {
            try
            {
                using var z = Open(path);
                var buffer = new byte[Buffer];
                for (int i; failure is null && !ct.IsCancellationRequested && (i = Interlocked.Increment(ref next)) < targets.Length;)
                {
                    var e = z.Entries[i];
                    if (targets[i] is not { } target || IsFolder(e))
                    {
                        continue;
                    }

                    One(e, target, buffer);
                    progress?.Invoke(new CompressProgress(Interlocked.Increment(ref files), Interlocked.Read(ref bytes), e.FullName));
                }
            }
            catch (Exception ex)
            {
                Interlocked.CompareExchange(ref failure, ex, null);
            }
        }

        void One(ZipArchiveEntry e, string target, byte[] buffer)
        {
            var crc = new Crc32();
            var left = e.Length;
            var time = e.LastWriteTime.UtcDateTime;
            using (var from = OpenEntry(e))
            using (var f = new FileStream(target, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, BufferSize = 0, PreallocationSize = e.Length > Buffer ? e.Length : 0 }))
            {
                for (int n; (n = from.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)) > 0;) // 꽉 채워 쓴다: 쓰는 횟수가 줄어 빠르다
                {
                    ct.ThrowIfCancellationRequested();
                    if ((left -= n) < 0)
                    {
                        throw new InvalidDataException(e.FullName); // 적힌 크기보다 크다: 드라이브를 채우려는 파일일 수 있다
                    }

                    f.Write(buffer, 0, n);
                    crc.Update(new ArraySegment<byte>(buffer, 0, n));
                    var total = Interlocked.Add(ref bytes, n);
                    if (e.Length > Buffer * 8L)
                    {
                        progress?.Invoke(new CompressProgress(Volatile.Read(ref files), total, e.FullName));
                    }
                }

                File.SetLastWriteTimeUtc(f.SafeFileHandle, time); // 닫은 뒤에 하면 파일을 한 번 더 열어야 해서 느리다
            }

            if (left != 0 || (uint)crc.Value != e.Crc32)
            {
                throw new InvalidDataException(e.FullName);
            }

            if (zone is not null)
            {
                DownloadMark.Write(target, zone, time);
            }
        }
    }

    /// <summary>항목마다 풀 자리. 폴더 밖을 가리키는 것은 null, 대소문자만 다른 이름은 " (2)"를 붙인다.</summary>
    private static string?[] Plan(ReadOnlyCollection<ZipArchiveEntry> entries, string to)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targets = new string?[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            if (IsMacExtra(entries[i]) || Extractor.SafePath(entries[i].FullName) is not { } name)
            {
                continue;
            }

            if (IsFolder(entries[i]))
            {
                Directory.CreateDirectory(Path.Combine(to, name));
                continue;
            }

            var free = name;
            for (var n = 2; !used.Add(free); n++)
            {
                free = Path.Combine(Path.GetDirectoryName(name)!, $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}");
            }

            targets[i] = Path.Combine(to, free);
        }

        return targets;
    }

    private static bool IsFolder(ZipArchiveEntry e) => e.FullName.EndsWith('/') || e.FullName.EndsWith('\\');

    /// <summary>macOS가 덧붙인 곁가지(아이콘 자리 등). Windows에서는 쓸모가 없고 폴더만 하나 더 생긴다.</summary>
    private static bool IsMacExtra(ZipArchiveEntry e) => e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal);

    private static Stream OpenEntry(ZipArchiveEntry e)
    {
        try
        {
            return e.Open();
        }
        catch (InvalidDataException ex)
        {
            throw new NotSupportedMethodException(ex); // Deflate가 아닌 드문 방식이거나 망가졌다. 어느 쪽인지는 7-Zip이 가린다
        }
    }

    private static ZipArchive Open(string path)
    {
        var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 16);
        try
        {
            return new ZipArchive(f, ZipArchiveMode.Read, leaveOpen: false, new NameEncoding());
        }
        catch
        {
            f.Dispose();
            throw;
        }
    }

    private sealed class NotSupportedMethodException(Exception inner) : Exception(inner.Message, inner);

    /// <summary>
    /// UTF-8 표시가 없는 이름: UTF-8로 읽히면 UTF-8(macOS), 아니면 이 PC의 옛 글자표(한국어는 CP949)로 읽는다.
    /// 예전 알집·Windows가 만든 ZIP의 한글 이름이 깨지지 않게.
    /// </summary>
    internal sealed class NameEncoding : Encoding
    {
        private static readonly UTF8Encoding Strict = new(false, throwOnInvalidBytes: true);
        private readonly Encoding _old;

        public NameEncoding(int? codePage = null)
        {
            RegisterProvider(CodePagesEncodingProvider.Instance);
            var page = codePage ?? CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            _old = GetEncoding(page > 1 ? page : 437);
        }

        public override string GetString(byte[] bytes, int index, int count)
        {
            try
            {
                return Strict.GetString(bytes, index, count);
            }
            catch (DecoderFallbackException)
            {
                return _old.GetString(bytes, index, count);
            }
        }

        public override int GetCharCount(byte[] bytes, int index, int count) => GetString(bytes, index, count).Length;

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
        {
            var s = GetString(bytes, byteIndex, byteCount);
            s.CopyTo(0, chars, charIndex, s.Length);
            return s.Length;
        }

        public override int GetByteCount(char[] chars, int index, int count) => UTF8.GetByteCount(chars, index, count);
        public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex) => UTF8.GetBytes(chars, charIndex, charCount, bytes, byteIndex);
        public override int GetMaxByteCount(int charCount) => UTF8.GetMaxByteCount(charCount);
        public override int GetMaxCharCount(int byteCount) => UTF8.GetMaxCharCount(byteCount);
    }
}
