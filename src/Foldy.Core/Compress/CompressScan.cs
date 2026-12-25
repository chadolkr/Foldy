using Foldy.Core.FileSystem;

namespace Foldy.Core.Compress;

/// <summary>압축 파일에 넣을 것 하나. <see cref="Name"/>은 압축 파일 안의 이름(<c>/</c>로 나눔), 빈 폴더는 <see cref="IsFolder"/>.</summary>
public sealed record CompressEntry(string FullPath, string Name, bool IsFolder, long Length, DateTime Modified, FileAttributes Attributes);

/// <param name="BaseFolder">안의 이름이 시작되는 폴더.</param>
/// <param name="OnlineOnly">온라인에만 있어 넣지 않은 파일 수 (압축하느라 내려받지 않는다).</param>
/// <param name="Unreadable">열 수 없던 폴더.</param>
/// <param name="Runnable">메일이 막는 실행 파일 (암호 안내에 쓴다).</param>
public sealed record CompressSelection(string BaseFolder, IReadOnlyList<CompressEntry> Entries, int Files, long Bytes, long Biggest, int OnlineOnly, IReadOnlyList<string> Unreadable, IReadOnlyList<string> Runnable)
{
    /// <summary>용량이 큰 파일이 대부분인가. 한꺼번에 처리할 개수를 고를 때 쓴다 (<see cref="CompressTuning"/>).</summary>
    public bool MostlyBig => Entries.Where(e => e.Length > ParallelZip.BlockSize).Sum(e => e.Length) * 2 >= Bytes;
}

/// <summary>고른 파일·폴더 안을 모두 살펴본다. 링크는 따라가지 않고, 온라인에만 있는 파일은 내려받지 않는다.</summary>
public static class CompressScan
{
    /// <summary>
    /// Gmail과 네이버메일이 첨부를 막는 파일 형식. Gmail 목록: https://support.google.com/mail/answer/6590 (2026-12-25 확인, 자주 바뀐다고 적혀 있다).
    /// </summary>
    private static readonly HashSet<string> MailBlocked = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ade", ".adp", ".apk", ".appx", ".appxbundle", ".bat", ".cab", ".chm", ".cmd", ".com", ".cpl", ".dll", ".dmg", ".exe", ".hta", ".img", ".ins", ".iso", ".isp",
        ".jar", ".js", ".jse", ".lib", ".lnk", ".mde", ".msc", ".msi", ".msix", ".msixbundle", ".msp", ".mst", ".pif", ".ps1", ".scr", ".sct", ".shb", ".sys",
        ".vb", ".vbe", ".vbs", ".vhd", ".vxd", ".wsc", ".wsf", ".wsh",
    };

    public static bool IsMailBlocked(string path) => MailBlocked.Contains(Path.GetExtension(path));

    /// <summary>고른 것이 서로 다른 드라이브에 있으면 null (한 압축 파일에 넣을 이름을 정할 수 없다).</summary>
    public static CompressSelection? Scan(IReadOnlyList<string> paths, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var tops = TopMost(paths);
        if (tops.Count == 0 || CommonFolder(tops) is not { } root)
        {
            return null;
        }

        var entries = new List<CompressEntry>();
        var unreadable = new List<string>();
        var online = 0;
        foreach (var p in tops)
        {
            FileSystemInfo info = Directory.Exists(p) ? new DirectoryInfo(p) : new FileInfo(p);
            if (!info.Exists)
            {
                unreadable.Add(p);
            }
            else if (info is FileInfo f)
            {
                AddFile(f);
            }
            else
            {
                Walk((DirectoryInfo)info);
            }
        }

        var files = entries.Where(e => !e.IsFolder).ToList();
        return new CompressSelection(root, entries, files.Count, files.Sum(e => e.Length), files.Count == 0 ? 0 : files.Max(e => e.Length), online, unreadable,
            [.. files.Where(e => IsMailBlocked(e.Name)).Select(e => Path.GetFileName(e.FullPath))]);

        void Walk(DirectoryInfo top)
        {
            var stack = new Stack<DirectoryInfo>([top]);
            var opts = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
            while (stack.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                var dir = stack.Pop();
                try
                {
                    var any = false;
                    foreach (var e in dir.EnumerateFileSystemInfos("*", opts))
                    {
                        any = true;
                        if (e is FileInfo f)
                        {
                            AddFile(f);
                        }
                        else if (!CloudFiles.IsLink(e.FullName, e.Attributes))
                        {
                            stack.Push((DirectoryInfo)e);
                        }
                    }

                    if (!any)
                    {
                        entries.Add(new CompressEntry(dir.FullName, NameOf(dir.FullName), true, 0, dir.LastWriteTime, dir.Attributes));
                    }
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    unreadable.Add(dir.FullName);
                }
            }
        }

        void AddFile(FileInfo f)
        {
            if (CloudFiles.IsOnlineOnly(f.Attributes))
            {
                online++;
            }
            else if (!CloudFiles.IsLink(f.FullName, f.Attributes))
            {
                entries.Add(new CompressEntry(f.FullName, NameOf(f.FullName), false, f.Length, f.LastWriteTime, f.Attributes));
            }
        }

        string NameOf(string full) => Path.GetRelativePath(root, full).Replace('\\', '/');
    }

    /// <summary>폴더와 그 안의 파일을 함께 골랐으면(찾기 결과 등) 두 번 넣지 않는다.</summary>
    private static List<string> TopMost(IReadOnlyList<string> paths)
    {
        var all = paths.Select(p => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var set = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
        return [.. all.Where(p =>
        {
            for (var up = Path.GetDirectoryName(p); up is not null; up = Path.GetDirectoryName(up))
            {
                if (set.Contains(up))
                {
                    return false;
                }
            }

            return true;
        })];
    }

    private static string? CommonFolder(List<string> tops)
    {
        // 드라이브 전체를 골랐으면 그 드라이브가 바탕이다
        var root = Path.GetDirectoryName(tops[0]) ?? tops[0];
        foreach (var p in tops.Skip(1))
        {
            while (!Within(p, root))
            {
                if (Path.GetDirectoryName(root) is not { } up)
                {
                    return null;
                }

                root = up;
            }
        }

        return root;

        static bool Within(string path, string folder) =>
            path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
