using Foldy.Core.FileSystem;

namespace Foldy.Core.Compare;

/// <param name="Broken">내용이 그 형식이 아니게 된 파일 수 (반대쪽 것은 멀쩡함).</param>
/// <param name="Renamed">이름 뒤에 같은 글자가 한꺼번에 붙은 파일 수 (예: 사진.jpg → 사진.jpg.locked).</param>
/// <param name="Examples">보여 줄 파일 몇 개.</param>
public sealed record DamageReport(int Broken, int Renamed, IReadOnlyList<string> Examples)
{
    /// <summary>한두 개는 우연일 수 있어 묻지 않는다.</summary>
    public bool Suspicious => Broken >= DamageSigns.MinBroken || Renamed >= DamageSigns.MinRenamed;
}

/// <summary>
/// 맞추기 전에 보는 망가진 흔적 (2026-12-23 랜섬웨어 대비). 랜섬웨어로 잠긴 파일은 "더 최신"으로 보여서, 그대로 맞추면 멀쩡한 백업을 덮어쓴다.
/// 바뀐 개수만으로는 묻지 않는다: 사진을 한꺼번에 고치는 일은 흔하다. 문서·사진의 첫머리가 그 형식이 아닌지, 이름이 한꺼번에 바뀌었는지 본다.
/// </summary>
public static class DamageSigns
{
    public const int MinBroken = 3;
    public const int MinRenamed = 5;

    /// <summary>열어 보는 파일 수 상한 (느린 USB에서도 금방 끝나게). 넘으면 고르게 뽑는다.</summary>
    public const int MaxOpened = 200;

    private const int MaxExamples = 5;
    private const int MaxSuffixes = 6;

    /// <summary>사람이나 프로그램이 흔히 붙이는 것 (백업·압축·Foldy 잠그기).</summary>
    private static readonly HashSet<string> Ordinary = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bak", ".old", ".orig", ".tmp", ".zip", ".7z", ".rar", ".gz", ".xmp", ".txt", ".foldylock", ".foldyvault",
    };

    public static DamageReport Check(IEnumerable<DiffItem> diff, IReadOnlyList<CopyStep> steps, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(steps);
        var broken = Broken(steps, ct);
        var renamed = Renamed(diff, steps);
        return new DamageReport(broken.Count, renamed.Count, [.. broken.Concat(renamed).Take(MaxExamples)]);
    }

    private static List<string> Broken(IReadOnlyList<CopyStep> steps, CancellationToken ct)
    {
        var known = steps.Where(s => Knows(s.Src) && File.Exists(s.Dst)).ToList();
        var every = Math.Max(1.0, known.Count / (double)MaxOpened);
        var list = new List<string>();
        for (var i = 0.0; (int)i < known.Count; i += every)
        {
            ct.ThrowIfCancellationRequested();
            var s = known[(int)i];
            if (Head(s.Src) is { } a && Head(s.Dst) is { } b && !Fits(s.Src, a) && Fits(s.Dst, b))
            {
                list.Add(s.RelPath);
            }
        }

        return list;
    }

    private static List<string> Renamed(IEnumerable<DiffItem> diff, IReadOnlyList<CopyStep> steps)
    {
        var left = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var right = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in diff)
        {
            if (d.Kind is DiffKind.LeftOnly)
            {
                left.Add(d.RelPath);
            }
            else if (d.Kind is DiffKind.RightOnly)
            {
                right.Add(d.RelPath);
            }
        }

        // 한쪽에만 있는 "이름.형식.무엇"의 원래 이름이 반대쪽에만 있으면 이름이 바뀐 것이다
        return steps
            .Where(s => left.Contains(s.RelPath) ? HasOriginal(s.RelPath, right) : right.Contains(s.RelPath) && HasOriginal(s.RelPath, left))
            .GroupBy(s => Path.GetExtension(s.RelPath), StringComparer.OrdinalIgnoreCase)
            .Where(g => !Ordinary.Contains(g.Key))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault()?.Select(s => s.RelPath).ToList() ?? [];
    }

    private static bool HasOriginal(string rel, HashSet<string> other)
    {
        var name = rel;
        for (var i = 0; i < MaxSuffixes; i++)
        {
            var ext = Path.GetExtension(name);
            if (ext.Length < 2)
            {
                return false;
            }

            name = name[..^ext.Length];
            if (Path.HasExtension(name) && other.Contains(name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Knows(string path) => Signature(path) is not null;

    private static bool Fits(string path, byte[] head)
    {
        var (at, bytes) = Signature(path)!.Value;
        return head.Length >= at + bytes.Length && head.AsSpan(at, bytes.Length).SequenceEqual(bytes);
    }

    /// <summary>문서·사진·영상 형식의 첫머리 (늘 같은 것만).</summary>
    private static (int At, byte[] Bytes)? Signature(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".docx" or ".xlsx" or ".pptx" or ".hwpx" or ".odt" or ".ods" or ".odp" or ".zip" => (0, "PK"u8.ToArray()),
        ".doc" or ".xls" or ".ppt" or ".hwp" => (0, [0xD0, 0xCF, 0x11, 0xE0]),
        ".pdf" => (0, "%PDF"u8.ToArray()),
        ".jpg" or ".jpeg" => (0, [0xFF, 0xD8, 0xFF]),
        ".png" => (0, [0x89, 0x50, 0x4E, 0x47]),
        ".gif" => (0, "GIF8"u8.ToArray()),
        ".mp4" or ".mov" or ".heic" => (4, "ftyp"u8.ToArray()),
        _ => null,
    };

    private static byte[]? Head(string path)
    {
        if (CloudFiles.IsOnlineOnly(path))
        {
            return null; // 온라인에만 있는 파일을 보느라 내려받지 않는다
        }

        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
            var buf = new byte[16];
            var n = f.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false);
            return buf[..n];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // 열 수 없으면 판단하지 않는다 (맞추기가 따로 건너뛴다)
        }
    }
}
