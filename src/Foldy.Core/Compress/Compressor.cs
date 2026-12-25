using Foldy.Core.Space;

namespace Foldy.Core.Compress;

public enum CompressEnd : byte
{
    /// <summary>끝까지 했다 (읽지 못해 뺀 파일은 있을 수 있다).</summary>
    Done,

    /// <summary>사용자가 그만뒀다. 만들던 파일은 지웠다.</summary>
    Stopped,

    /// <summary>저장할 드라이브가 가득 찼다.</summary>
    Full,

    Failed,
}

/// <param name="Files">만든 파일. 나눴으면 여러 개.</param>
public sealed record CompressResult(CompressEnd End, IReadOnlyList<string> Files, long Packed, IReadOnlyList<string> Skipped, string? Error = null);

/// <summary>
/// 압축하기 (사용자 2026-12-25). 암호가 없으면 어디서나 열리는 ZIP(<see cref="ParallelZip"/>), 암호가 있으면 이름까지 가리는 7z(<see cref="SevenZip"/>).
/// 옆에 임시 이름으로 다 쓴 뒤 이름을 바꾼다: 그만두거나 실패해도 반쯤 쓰인 압축 파일이 남지 않는다. 원래 파일은 읽기만 한다.
/// </summary>
public static class Compressor
{
    public const string ZipExtension = ".zip";
    public const string SevenZipExtension = ".7z";

    public static string ExtensionFor(bool password) => password ? SevenZipExtension : ZipExtension;

    /// <summary>같은 이름의 압축 파일(나눈 것 포함)이 없는 이름. 있으면 " (2)"를 붙인다.</summary>
    public static string FreeName(string folder, string name, string extension)
    {
        for (var i = 1; ; i++)
        {
            var p = Path.Combine(folder, (i == 1 ? name : $"{name} ({i})") + extension);
            if (!File.Exists(p) && !Directory.Exists(p) && !File.Exists(SplitStream.PartName(p, 0)))
            {
                return p;
            }
        }
    }

    /// <summary>필요한 공간 어림. 사진·동영상처럼 줄지 않는 것이 최악이므로 원래 크기로 본다.</summary>
    public static SpaceCheck CheckSpace(CompressSelection s, string folder, long partSize)
    {
        ArgumentNullException.ThrowIfNull(s);
        var need = DiskSpace.VaultEstimate(s.Bytes, s.Entries.Count);
        return DiskSpace.Check(folder, need, partSize > 0 ? Math.Min(partSize, need) : need);
    }

    /// <param name="output">만들 파일. 이미 있으면 바꾼다 (저장 창에서 바꾸겠다고 고른 경우).</param>
    /// <param name="partSize">나눌 크기. 0이면 나누지 않는다.</param>
    /// <param name="sevenZip">7za.exe 위치 (시험용).</param>
    public static CompressResult Run(CompressSelection s, string output, string? password, long partSize, int threads, Action<CompressProgress>? progress, CancellationToken ct, string? sevenZip = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentException.ThrowIfNullOrEmpty(output);
        var folder = Path.GetDirectoryName(output)!;
        var temp = Path.Combine(folder, $"~foldy-{Guid.NewGuid():N}.part");
        try
        {
            IReadOnlyList<string> skipped;
            if (password is null)
            {
                using Stream f = partSize > 0 ? new SplitStream(temp, partSize) : new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16);
                skipped = ParallelZip.Write(f, s.Entries, threads, progress, ct);
            }
            else
            {
                skipped = SevenZip.Write(sevenZip ?? SevenZip.DefaultPath, temp, s, password, partSize, threads,
                    p => progress?.Invoke(new CompressProgress(s.Files * p / 100, s.Bytes / 100 * p, "")), ct);
            }

            ct.ThrowIfCancellationRequested();
            var made = Rename(temp, output, partSize > 0);
            return new CompressResult(CompressEnd.Done, made, made.Sum(p => new FileInfo(p).Length), skipped);
        }
        catch (OperationCanceledException)
        {
            return new CompressResult(CompressEnd.Stopped, [], 0, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            // ERROR_HANDLE_DISK_FULL(39), ERROR_DISK_FULL(112). 7-Zip은 글로만 알리므로 남은 공간도 본다
            var full = (ex.HResult & 0xFFFF) is 39 or 112 || (password is not null && DiskSpace.Probe(folder) is { Free: < DiskSpace.Slack });
            return new CompressResult(full ? CompressEnd.Full : CompressEnd.Failed, [], 0, [], ex.Message);
        }
        finally
        {
            CleanUp(folder, Path.GetFileName(temp));
        }
    }

    private static List<string> Rename(string temp, string output, bool split)
    {
        if (!split)
        {
            File.Move(temp, output, overwrite: true);
            return [output];
        }

        var parts = 0;
        while (File.Exists(SplitStream.PartName(temp, parts)))
        {
            parts++;
        }

        if (parts == 1)
        {
            File.Move(SplitStream.PartName(temp, 0), output, overwrite: true); // 한 조각에 다 들어가면 보통 압축 파일로
            return [output];
        }

        if (File.Exists(SplitStream.PartName(output, 0)))
        {
            // 전에 나눠 둔 조각과 섞이지 않게
            output = FreeName(Path.GetDirectoryName(output)!, Path.GetFileNameWithoutExtension(output), Path.GetExtension(output));
        }

        var made = new List<string>(parts);
        for (var i = 0; i < parts; i++)
        {
            made.Add(SplitStream.PartName(output, i));
            File.Move(SplitStream.PartName(temp, i), made[i]);
        }

        return made;
    }

    private static void CleanUp(string folder, string temp)
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(folder, temp + "*"))
            {
                File.Delete(f);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 드라이브가 빠졌거나 더 쓸 수 없다
        }
    }
}
