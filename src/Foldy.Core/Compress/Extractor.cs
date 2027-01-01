using System.Formats.Tar;
using System.Text;
using System.Text.RegularExpressions;
using Foldy.Core.FileSystem;
using Foldy.Core.Space;

namespace Foldy.Core.Compress;

public enum ExtractEnd : byte
{
    /// <summary>다 풀었다.</summary>
    Done,

    /// <summary>사용자가 그만뒀다. 풀던 것은 지웠다.</summary>
    Stopped,

    /// <summary>풀 드라이브가 가득 찼다.</summary>
    Full,

    /// <summary>암호가 없거나 틀렸다.</summary>
    Password,

    /// <summary>망가졌거나(덜 받은 파일), 나눈 조각이 빠졌거나, 압축 파일이 아니다.</summary>
    Broken,

    /// <summary>형식은 알지만 아직 풀 줄 모르는 방식이다.</summary>
    Unsupported,

    Failed,
}

/// <param name="Encrypted">암호가 있어야 풀 수 있다. 이름까지 가린 것은 암호를 알기 전에는 <paramref name="Files"/>가 0이다.</param>
/// <param name="Files">파일 수. 풀어 봐야 알 수 있으면 0.</param>
/// <param name="Runnable">실행되는 파일 이름 (조심하라고 알린다).</param>
public sealed record ArchiveInfo(string Path, bool Encrypted, int Files, long Bytes, IReadOnlyList<string> Runnable);

/// <param name="Output">푼 폴더나 파일. 다 풀었을 때만 있다.</param>
public sealed record ExtractResult(ExtractEnd End, string? Output, string? Error = null);

/// <summary>
/// 압축 풀기 (사용자 2026-12-25 "압축풀기도 있어야지"). 암호가 없는 ZIP은 여러 코어로 직접 풀고(<see cref="ParallelUnzip"/>), rar·alz·egg는 <see cref="Unpacker"/>, 나머지는 함께 넣은 7-Zip으로 푼다.
/// 늘 새 임시 폴더에 다 푼 뒤 이름을 바꾼다: 있던 파일을 덮어쓰지 않고, 그만두거나 망가진 파일이어도 반쯤 풀린 것이 남지 않는다.
/// </summary>
public static partial class Extractor
{
    private static readonly string[] Extensions = [".tar.gz", ".tar.bz2", ".tar.xz", ".zip", ".7z", ".tar", ".tgz", ".tbz2", ".txz", ".gz", ".bz2", ".xz", ".rar", ".alz", ".egg"];

    /// <summary>이름.part2.rar, 이름.vol2.egg.</summary>
    [GeneratedRegex(@"\.(?:part(?<n>\d{1,5})\.rar|vol(?<n>\d{1,5})\.egg)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedPart();

    /// <summary>옛 방식: 이름.rar, .r00, .r01 … / 이름.alz, .a00, .a01 …</summary>
    [GeneratedRegex(@"\.(?<k>[ra])\d\d$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OldPart();

    public static bool IsArchive(string path) => Suffix(path) is not null;

    /// <summary>나눈 압축의 둘째 조각부터 (첫 조각을 열어야 한다고 알린다).</summary>
    public static bool IsLaterPart(string path) => !string.Equals(FirstPart(path), path, StringComparison.OrdinalIgnoreCase) && IsArchive(path);

    /// <summary>나눈 압축이면 첫 조각의 위치, 아니면 그대로.</summary>
    public static string FirstPart(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (NamedPart().Match(path) is { Success: true } m)
        {
            var n = m.Groups["n"];
            return path[..n.Index] + "1".PadLeft(n.Length, '0') + path[(n.Index + n.Length)..];
        }

        if (OldPart().Match(path) is { Success: true } o)
        {
            return path[..o.Index] + (o.Groups["k"].Value is "r" or "R" ? ".rar" : ".alz");
        }

        return PartNumber(path) is null ? path : path[..^3] + "001";
    }

    /// <summary>압축을 푼 폴더 이름: 형식과 조각 번호를 뗀 이름.</summary>
    public static string NameOf(string path)
    {
        var name = Path.GetFileName(path);
        var cut = Suffix(path) is { } s ? name[..^s.Length] : name;
        return SafeName(cut);
    }

    private static int? PartNumber(string path)
    {
        var e = Path.GetExtension(path);
        return e.Length == 4 && int.TryParse(e.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;
    }

    private static string? Suffix(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if ((NamedPart().Match(path) is { Success: true } m ? m : OldPart().Match(path)) is { Success: true } p)
        {
            return Path.GetFileName(path).Length > p.Length ? p.Value : null;
        }

        var part = PartNumber(path) is not null ? path[^4..] : "";
        var body = path[..^part.Length];
        return Extensions.FirstOrDefault(e => body.EndsWith(e, StringComparison.OrdinalIgnoreCase)) is { } x && Path.GetFileName(body).Length > x.Length ? x + part : null;
    }

    /// <summary>무엇이 들었는지 본다. 열 수 없으면 null과 그 까닭.</summary>
    public static (ArchiveInfo? Info, ExtractResult? Problem) Look(string archive, string? password, CancellationToken ct, string? sevenZip = null, string? unpacker = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(archive);
        try
        {
            if (NeedsUnpacker(archive))
            {
                return (Unpacker.List(unpacker ?? Unpacker.DefaultPath, archive, password, ct), null);
            }

            if (password is null && ParallelUnzip.TryLook(archive) is { } zip)
            {
                return (zip, null);
            }

            var info = SevenZip.List(sevenZip ?? SevenZip.DefaultPath, archive, password, ct);
            // .tar.gz는 안의 .tar까지만 보인다: 파일 수는 모르고, 푸는 동안 .tar 자리도 있어야 한다
            return (IsTarball(archive) ? info with { Files = 0, Bytes = info.Bytes * 2 } : info, null);
        }
        catch (Exception ex) when (Explain(ex, null) is not null)
        {
            return (null, Explain(ex, null));
        }
    }

    /// <summary>풀 자리에 공간이 있는지.</summary>
    public static SpaceCheck CheckSpace(ArchiveInfo info, string folder)
    {
        ArgumentNullException.ThrowIfNull(info);
        return DiskSpace.Check(folder, DiskSpace.VaultEstimate(info.Bytes, info.Files));
    }

    /// <summary>
    /// <paramref name="folder"/> 안에 푼다. 맨 위에 폴더나 파일이 하나뿐이면 그것만, 여럿이면 압축 파일 이름의 새 폴더에 담는다.
    /// 같은 이름이 있으면 " (2)"를 붙인다.
    /// </summary>
    public static ExtractResult Run(ArchiveInfo info, string folder, string? password, int threads, Action<CompressProgress>? progress, CancellationToken ct, string? sevenZip = null, string? unpacker = null)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        var temp = Path.Combine(folder, $"~foldy-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(temp);
            var zone = DownloadMark.Read(info.Path);
            var exe = sevenZip ?? SevenZip.DefaultPath;
            if (Suffix(info.Path) == ".tar")
            {
                Untar(info.Path, temp, zone, progress, ct);
            }
            else if (NeedsUnpacker(info.Path))
            {
                Unpacker.Extract(unpacker ?? Unpacker.DefaultPath, info.Path, temp, info.Encrypted ? password : null, threads, progress, ct);
                Finish(temp, zone, threads, ct);
            }
            else if (info.Encrypted || !ParallelUnzip.TryExtract(info.Path, temp, zone, threads, progress, ct))
            {
                Clear(temp);
                SevenZip.Extract(exe, info.Path, temp, password, threads, p => progress?.Invoke(new CompressProgress(info.Files * p / 100, info.Bytes / 100 * p, "")), ct);
                // .tar.gz는 두 겹이다: 바깥을 풀면 .tar 하나가 나온다
                if (IsTarball(info.Path) && Only(temp) is { } tar && File.Exists(tar))
                {
                    var inner = Path.Combine(temp, $"~{Guid.NewGuid():N}.tar"); // 안에 같은 이름이 있어도 부딪히지 않게
                    File.Move(tar, inner);
                    Untar(inner, temp, zone, null, ct);
                    File.Delete(inner);
                }
                else
                {
                    Finish(temp, zone, threads, ct);
                }
            }

            ct.ThrowIfCancellationRequested();
            return new ExtractResult(ExtractEnd.Done, Place(temp, folder, NameOf(info.Path)));
        }
        catch (Exception ex) when (Explain(ex, folder) is not null)
        {
            return Explain(ex, folder)!;
        }
        finally
        {
            CleanUp(temp);
        }
    }

    /// <summary>7-Zip(7za)이 풀지 못하는 형식.</summary>
    private static bool NeedsUnpacker(string path) => Path.GetExtension(FirstPart(path)).ToUpperInvariant() is ".RAR" or ".ALZ" or ".EGG";

    private static bool IsTarball(string path) => Suffix(path) is { } s && (s.StartsWith(".tar.", StringComparison.Ordinal) || s.StartsWith(".t", StringComparison.Ordinal));

    /// <summary>TAR는 직접 푼다: 7-Zip은 Windows에서 링크를 만들지 못하면 전체를 실패로 본다. 링크는 빼고 푼다.</summary>
    private static void Untar(string tar, string to, byte[]? zone, Action<CompressProgress>? progress, CancellationToken ct)
    {
        using var f = new FileStream(tar, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        using var r = new TarReader(f);
        var files = 0;
        while (r.GetNextEntry() is { } e)
        {
            ct.ThrowIfCancellationRequested();
            if (SafePath(e.Name) is not { } name)
            {
                continue;
            }

            var target = Path.Combine(to, name);
            if (e.EntryType == TarEntryType.Directory)
            {
                Directory.CreateDirectory(target);
            }
            else if (e.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using (var o = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None)) // 같은 이름이 또 나오면 뒤의 것이 새 것이다 (tar의 약속)
                {
                    e.DataStream?.CopyTo(o);
                }

                var time = e.ModificationTime.UtcDateTime;
                if (zone is not null)
                {
                    DownloadMark.Write(target, zone, time);
                }
                else
                {
                    File.SetLastWriteTimeUtc(target, time);
                }

                progress?.Invoke(new CompressProgress(++files, f.Position, name));
            }
        }
    }

    private static string? Only(string folder)
    {
        var all = Directory.EnumerateFileSystemEntries(folder).Take(2).ToList();
        return all.Count == 1 ? all[0] : null;
    }

    private static string Place(string temp, string folder, string name)
    {
        var only = Only(temp);
        var isFile = only is not null && File.Exists(only);
        var from = only ?? temp;
        var wanted = only is null ? name : Path.GetFileName(only);
        var ext = isFile ? Path.GetExtension(wanted) : "";
        var to = Compressor.FreeName(folder, isFile ? Path.GetFileNameWithoutExtension(wanted) : wanted, ext);
        Move(from, to, isFile);
        return to;
    }

    /// <summary>백신이 막 푼 파일을 잠깐 잡고 있으면 폴더 이름을 바꿀 수 없다. 몇 번 다시 해 본다.</summary>
    private static void Move(string from, string to, bool isFile)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                if (isFile)
                {
                    File.Move(from, to);
                }
                else
                {
                    Directory.Move(from, to);
                }

                return;
            }
            catch (Exception ex) when (i < 20 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100 + (i * 20));
            }
        }
    }

    /// <summary>7-Zip이 푼 것 마무리: 링크는 없애고(압축할 때도 넣지 않는다, 폴더 밖을 가리킬 수 있다), 내려받은 파일 표시를 옮긴다.</summary>
    private static void Finish(string temp, byte[]? zone, int threads, CancellationToken ct)
    {
        var files = new List<string>();
        var stack = new Stack<string>([temp]);
        var opts = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var e in new DirectoryInfo(stack.Pop()).EnumerateFileSystemInfos("*", opts).ToList())
            {
                if (CloudFiles.IsLink(e.FullName, e.Attributes))
                {
                    e.Delete(); // 링크만 지운다. 가리키는 것은 그대로다
                }
                else if (e is FileInfo)
                {
                    files.Add(e.FullName);
                }
                else
                {
                    stack.Push(e.FullName);
                }
            }
        }

        if (zone is not null)
        {
            Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = ct }, f => DownloadMark.Write(f, zone, File.GetLastWriteTimeUtc(f)));
        }
    }

    private static void Clear(string temp)
    {
        foreach (var e in new DirectoryInfo(temp).EnumerateFileSystemInfos())
        {
            if (e is DirectoryInfo d)
            {
                d.Delete(recursive: true);
            }
            else
            {
                e.Delete();
            }
        }
    }

    private static void CleanUp(string temp)
    {
        try
        {
            if (!Directory.Exists(temp))
            {
                return;
            }

            foreach (var f in Directory.EnumerateFiles(temp, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            {
                if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(f, FileAttributes.Normal); // 읽기 전용은 그냥 지워지지 않는다
                }
            }

            Directory.Delete(temp, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 드라이브가 빠졌거나 백신이 잡고 있다
        }
    }

    private static ExtractResult? Explain(Exception ex, string? folder) => ex switch
    {
        OperationCanceledException => new ExtractResult(ExtractEnd.Stopped, null),
        ArchiveException a => new ExtractResult(a.End, null, a.Message),
        // OverflowException: 적힌 크기를 더하면 셀 수 없이 큰, 일부러 망가뜨린 파일 (2027-01-01 정기 점검). FormatException: 크기가 숫자 범위를 벗어남
        InvalidDataException or OverflowException or FormatException => new ExtractResult(ExtractEnd.Broken, null, ex.Message),
        AggregateException { InnerException: { } inner } => Explain(inner, folder),
        // ERROR_HANDLE_DISK_FULL(39), ERROR_DISK_FULL(112). 7-Zip은 글로만 알리므로 남은 공간도 본다
        IOException when (ex.HResult & 0xFFFF) is 39 or 112 || (folder is not null && DiskSpace.Probe(folder) is { Free: < DiskSpace.Slack }) => new ExtractResult(ExtractEnd.Full, null, ex.Message),
        IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception => new ExtractResult(ExtractEnd.Failed, null, ex.Message),
        _ => null,
    };

    // ───────────── 이름 ─────────────

    /// <summary>
    /// 압축 파일 안의 이름을 푸는 폴더 안의 위치로 바꾼다. <c>..</c>, 드라이브, 맨 앞의 <c>/</c>로 폴더 밖에 쓰는 일("zip slip")이 없게
    /// 이름 조각마다 확인한다. 담을 이름이 없으면 null.
    /// </summary>
    internal static string? SafePath(string name)
    {
        var parts = name.Split('/', '\\').Where(p => p.Length > 0 && p != ".").ToList();
        return parts.Count == 0 || parts.Contains("..") ? null : string.Join(Path.DirectorySeparatorChar, parts.Select(SafeName));
    }

    /// <summary>Windows가 받지 않는 글자와 이름(CON 등), 끝의 점·빈칸을 고친다.</summary>
    internal static string SafeName(string part)
    {
        var s = new StringBuilder(part.Length);
        foreach (var c in part)
        {
            s.Append(c < ' ' || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' ? '_' : c);
        }

        var t = s.ToString().TrimEnd('.', ' ');
        if (t.Length == 0)
        {
            return "_";
        }

        var stem = t.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] is >= '1' and <= '9') ? "_" + t : t;
    }
}

/// <summary>압축 파일을 열거나 풀지 못한 까닭.</summary>
internal sealed class ArchiveException(ExtractEnd end, string message) : Exception(message)
{
    public ExtractEnd End => end;
}

/// <summary>
/// 인터넷에서 받은 파일 표시(Zone.Identifier). 압축을 풀어도 표시가 남아야 Windows가 실행 전에 경고한다.
/// NTFS가 아니면 표시할 곳이 없어 지나간다.
/// </summary>
internal static class DownloadMark
{
    public static byte[]? Read(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var b = File.ReadAllBytes(path + ":Zone.Identifier");
            return b.Length switch
            {
                0 => null,
                < 4096 => b,
                _ => Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"), // 받은 주소가 아주 길면 주소만 빼고 표시는 남긴다
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    public static void Write(string path, byte[] zone, DateTime modifiedUtc)
    {
        try
        {
            // 7-Zip은 읽기 전용까지 되살린다. 읽기 전용 파일에는 표시를 적을 수 없어 잠깐 풀었다가 되돌린다 (1.33.1)
            var attributes = File.GetAttributes(path);
            var readOnly = (attributes & FileAttributes.ReadOnly) != 0;
            if (readOnly)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }

            try
            {
                File.WriteAllBytes(path + ":Zone.Identifier", zone);
                File.SetLastWriteTimeUtc(path, modifiedUtc); // 표시를 적으면 파일 날짜도 바뀐다
            }
            finally
            {
                if (readOnly)
                {
                    File.SetAttributes(path, attributes);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // FAT·exFAT에는 표시할 곳이 없다
        }
    }
}
