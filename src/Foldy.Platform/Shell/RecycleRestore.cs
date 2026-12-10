using System.Buffers.Binary;
using System.Security.Principal;
using System.Text;

namespace Foldy.Platform.Shell;

/// <summary>휴지통 안 항목 하나: 이름표 파일($I…)과 내용($R…), 원래 위치, 지운 시각.</summary>
public sealed record RecycledItem(string InfoFile, string DataPath, string OriginalPath, DateTime DeletedUtc);

/// <summary>
/// 휴지통에서 되살리기 (Ctrl+Z 되돌리기, 1.25.0). 탐색기의 [복원]과 같은 일을 한다: 드라이브마다
/// <c>X:\$Recycle.Bin\&lt;내 SID&gt;\</c>의 <c>$I…</c> 이름표에서 원래 위치·지운 시각을 읽고, 짝인 <c>$R…</c>를
/// 원래 자리로 옮긴 뒤 이름표를 지운다. 원래 자리에 같은 이름이 이미 있으면 덮어쓰지 않고 그대로 둔다.
/// </summary>
public static class RecycleRestore
{
    /// <summary>
    /// <c>$I</c> 이름표를 읽는다. 형식 1(Vista·7: 이름 260자 고정)과 2(8.1 뒤: 이름 길이 + 이름).
    /// 머리 8바이트 형식, 8바이트 크기, 8바이트 지운 시각(FILETIME), 그 뒤 원래 위치.
    /// </summary>
    public static (string OriginalPath, DateTime DeletedUtc)? ParseInfo(ReadOnlySpan<byte> b)
    {
        if (b.Length < 24)
        {
            return null;
        }

        var version = BinaryPrimitives.ReadInt64LittleEndian(b);
        var fileTime = BinaryPrimitives.ReadInt64LittleEndian(b[16..]);
        DateTime deleted;
        try
        {
            deleted = DateTime.FromFileTimeUtc(fileTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }

        string path;
        if (version == 2)
        {
            if (b.Length < 28)
            {
                return null;
            }

            var chars = BinaryPrimitives.ReadInt32LittleEndian(b[24..]);
            if (chars <= 0 || 28 + ((long)chars * 2) > b.Length)
            {
                return null;
            }

            path = Encoding.Unicode.GetString(b.Slice(28, chars * 2));
        }
        else if (version == 1)
        {
            var n = Math.Min(b.Length - 24, 520);
            path = Encoding.Unicode.GetString(b.Slice(24, n - (n % 2)));
        }
        else
        {
            return null;
        }

        path = path.TrimEnd('\0');
        var nul = path.IndexOf('\0', StringComparison.Ordinal);
        if (nul >= 0)
        {
            path = path[..nul];
        }

        return path.Length == 0 ? null : (path, deleted);
    }

    /// <summary>한 휴지통 폴더(<c>…\$Recycle.Bin\&lt;SID&gt;</c>) 안의 항목들. 못 읽는 것은 건너뛴다.</summary>
    public static List<RecycledItem> Read(string binFolder)
    {
        var list = new List<RecycledItem>();
        IEnumerable<string> infos;
        try
        {
            infos = Directory.EnumerateFiles(binFolder, "$I*");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return list;
        }

        try
        {
            foreach (var info in infos)
            {
                try
                {
                    var bytes = File.ReadAllBytes(info);
                    if (ParseInfo(bytes) is not { } parsed)
                    {
                        continue;
                    }

                    var data = Path.Combine(binFolder, "$R" + Path.GetFileName(info)[2..]);
                    if (File.Exists(data) || Directory.Exists(data))
                    {
                        list.Add(new RecycledItem(info, data, parsed.OriginalPath, parsed.DeletedUtc));
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return list;
    }

    /// <summary>원래 위치가 있는 드라이브의 내 휴지통 폴더. 휴지통이 없는 드라이브(네트워크 등)면 null.</summary>
    public static string? BinFolderFor(string path)
    {
        var root = Path.GetPathRoot(path);
        var sid = WindowsIdentity.GetCurrent().User?.Value;
        if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal) || sid is null)
        {
            return null;
        }

        var bin = Path.Combine(root, "$Recycle.Bin", sid);
        return Directory.Exists(bin) ? bin : null;
    }

    /// <summary>
    /// 원래 위치들 중 <paramref name="deletedAfterUtc"/> 뒤에 지운 것을 되살린다 (같은 위치가 여러 번 지워졌으면 가장 최근 것).
    /// 되살린 원래 위치들을 돌려준다. <paramref name="binFolderFor"/>는 시험용(기본은 드라이브의 내 휴지통).
    /// </summary>
    public static List<string> Restore(IReadOnlyList<string> originalPaths, DateTime deletedAfterUtc, Func<string, string?>? binFolderFor = null)
    {
        binFolderFor ??= BinFolderFor;
        var restored = new List<string>();
        var bins = new Dictionary<string, List<RecycledItem>>(StringComparer.OrdinalIgnoreCase);
        foreach (var original in originalPaths)
        {
            var target = original.TrimEnd('\\');
            if (binFolderFor(target) is not { } bin)
            {
                continue;
            }

            if (!bins.TryGetValue(bin, out var items))
            {
                bins[bin] = items = Read(bin);
            }

            var hit = items.Where(i => i.DeletedUtc >= deletedAfterUtc && string.Equals(i.OriginalPath.TrimEnd('\\'), target, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(i => i.DeletedUtc).FirstOrDefault();
            if (hit is null || File.Exists(target) || Directory.Exists(target))
            {
                continue; // 휴지통에 없거나, 그사이 같은 이름이 새로 생겼으면 덮어쓰지 않는다
            }

            try
            {
                if (Path.GetDirectoryName(target) is { Length: > 0 } parent)
                {
                    Directory.CreateDirectory(parent); // 원래 폴더가 없어졌으면 탐색기처럼 다시 만든다
                }

                if (Directory.Exists(hit.DataPath))
                {
                    Directory.Move(hit.DataPath, target);
                }
                else
                {
                    File.Move(hit.DataPath, target);
                }

                try
                {
                    File.Delete(hit.InfoFile);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // 이름표만 남으면 휴지통에 빈 항목이 보일 수 있지만, 파일은 이미 제자리에 있다
                }

                items.Remove(hit);
                restored.Add(original);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        return restored;
    }
}
