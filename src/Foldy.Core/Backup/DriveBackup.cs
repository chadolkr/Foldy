using System.Globalization;
using System.Text.Json;
using Foldy.Core.Compare;
using Foldy.Core.FileSystem;
using Foldy.Core.Space;

namespace Foldy.Core.Backup;

/// <summary>백업할 폴더 하나. <see cref="Key"/>는 바뀌지 않는 이름(Documents, 또는 직접 더한 폴더의 위치), <see cref="Name"/>은 외장하드 안에 만들 폴더 이름.</summary>
public sealed record BackupSource(string Key, string Name, string Folder);

/// <param name="Diff">새 파일·바뀐 파일·백업에만 있는 파일 (망가진 흔적을 볼 때 쓴다).</param>
/// <param name="Steps">복사할 파일.</param>
/// <param name="Sizes"><see cref="Steps"/>와 같은 순서의 크기.</param>
/// <param name="OnlineOnly">온라인에만 있어 넘어간 파일 수 (백업하느라 내려받지 않는다).</param>
/// <param name="Unreadable">열 수 없어 안을 보지 못한 폴더 수.</param>
public sealed record BackupPlan(IReadOnlyList<DiffItem> Diff, IReadOnlyList<CopyStep> Steps, IReadOnlyList<long> Sizes, int OnlineOnly, int Unreadable)
{
    public long Bytes => Sizes.Sum();
}

public readonly record struct BackupProgress(int Files, long Bytes, string Current);

public enum BackupEnd : byte
{
    /// <summary>끝까지 했다 (건너뛴 파일은 있을 수 있다).</summary>
    Done,

    /// <summary>사용자가 그만뒀다.</summary>
    Stopped,

    /// <summary>외장하드가 빠졌거나 더는 쓸 수 없다.</summary>
    DriveGone,

    /// <summary>외장하드가 가득 찼다.</summary>
    Full,
}

/// <param name="Kept">덮어쓰지 않고 "예전 것"으로 옮겨 둔 파일 수.</param>
public sealed record BackupResult(BackupEnd End, int Copied, int Kept, IReadOnlyList<string> Skipped);

/// <summary>
/// 외장하드 백업 (사용자 2026-12-23 "추천대로 진행해줘"). 새로 생기거나 바뀐 파일만 복사한다.
/// 백업에서 아무것도 지우지 않는다: 바뀐 파일의 전 것은 "예전 것\날짜"로 옮겨 두고, PC에서 지운 파일도 백업에는 남는다.
/// 그래서 잠긴 파일이나 잘못 고친 파일을 백업해도 멀쩡한 전 것을 꺼낼 수 있다.
/// 복사는 옆에 다 쓴 뒤 이름을 바꾸므로, 중간에 선을 빼도 반쯤 쓰인 파일이 백업 자리에 놓이지 않는다.
/// </summary>
public sealed class DriveBackup
{
    /// <summary>백업 폴더라는 표시와 폴더 이름 기록. 화면 언어를 바꿔도 같은 폴더에 이어서 백업한다.</summary>
    public const string MarkerName = ".foldy-backup.json";

    private const string PartSuffix = ".foldy-part";
    private const string OldKey = "\"old"; // 폴더 위치에 쓸 수 없는 글자를 넣어 다른 이름표와 겹치지 않게

    // exFAT·FAT는 드라이브가 크면 파일마다 128KB씩 차지한다: 작은 파일이 많을 때 모자라게 어림하지 않게
    private const long BigCluster = 128 * 1024;

    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(2);

    private readonly Marker _marker;

    private DriveBackup(string folder, Marker marker)
    {
        Folder = folder;
        _marker = marker;
    }

    /// <summary>외장하드 안의 백업 폴더 (예: E:\Foldy 백업 (내PC)).</summary>
    public string Folder { get; }

    public string OldFolder => Path.Combine(Folder, _marker.Names[OldKey]);

    /// <summary>끝까지 마친 마지막 백업. 처음이면 null.</summary>
    public DateTime? LastUtc => _marker.LastUtc;

    /// <summary>지난번에 고른 폴더. 처음이면 비어 있다.</summary>
    public IReadOnlyList<string> Chosen => _marker.Chosen;

    /// <summary>
    /// 이 드라이브에 있는 이 사람의 백업 폴더. 없으면 새로 정하기만 하고, 만드는 것은 <see cref="Prepare"/>.
    /// PC와 사용자 이름이 모두 같을 때만 이어서 쓴다: 한 외장하드를 식구가 함께 써도 섞이지 않는다.
    /// </summary>
    public static DriveBackup Open(string driveRoot, string owner, string newName, string oldName)
    {
        ArgumentException.ThrowIfNullOrEmpty(driveRoot);
        try
        {
            foreach (var d in Directory.EnumerateDirectories(driveRoot))
            {
                if (ReadMarker(d) is { } m && string.Equals(m.Owner, owner, StringComparison.OrdinalIgnoreCase))
                {
                    m.Names.TryAdd(OldKey, oldName);
                    return new DriveBackup(d, m);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 읽을 수 없는 드라이브: 만들 때(Prepare) 오류로 알린다
        }

        var safe = SafeName(newName);
        var folder = Path.Combine(driveRoot, safe);
        for (var i = 2; Path.Exists(folder); i++)
        {
            folder = Path.Combine(driveRoot, $"{safe} {i}");
        }

        return new DriveBackup(folder, new Marker { Owner = owner, Names = { [OldKey] = SafeName(oldName) } });
    }

    /// <summary>백업 폴더와 표시를 만들고 고른 폴더를 적어 둔다. 쓸 수 없는 드라이브면 예외.</summary>
    public IReadOnlyList<BackupSource> Prepare(IEnumerable<BackupSource> chosen)
    {
        var list = new List<BackupSource>();
        foreach (var s in chosen)
        {
            if (!_marker.Names.TryGetValue(s.Key, out var name))
            {
                var safe = name = SafeName(s.Name);
                for (var i = 2; _marker.Names.Values.Contains(name, StringComparer.OrdinalIgnoreCase); i++)
                {
                    name = $"{safe} {i}";
                }

                _marker.Names[s.Key] = name;
            }

            list.Add(s with { Name = name });
        }

        _marker.Chosen = [.. list.Select(s => s.Key)];
        Directory.CreateDirectory(Folder);
        Save();
        return list;
    }

    /// <summary>무엇을 복사할지 본다. 백업 쪽에만 있는 파일은 복사하지도 지우지도 않는다.</summary>
    public BackupPlan Plan(IReadOnlyList<BackupSource> sources, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var diff = new List<DiffItem>();
        var steps = new List<CopyStep>();
        var sizes = new List<long>();
        var online = 0;
        var unreadable = 0;
        foreach (var s in sources)
        {
            var to = Path.Combine(Folder, s.Name);
            var pc = Scan(s.Folder, Folder, skipOnline: true, ct, out var o, out var u);
            var saved = Directory.Exists(to) ? Scan(to, null, skipOnline: false, ct, out _, out _) : [];
            online += o;
            unreadable += u;
            foreach (var (rel, a) in pc.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                var has = saved.TryGetValue(rel, out var b);
                if (has && a.Size == b.Size && (a.Utc - b.Utc).Duration() <= Tolerance)
                {
                    continue;
                }

                // PC에 있는 것이 기준이다: 예전 파일로 되돌려 놓았어도(더 오래된 시각) 그것을 백업한다
                var shown = Path.Combine(s.Name, rel);
                diff.Add(new DiffItem(shown, has ? DiffKind.LeftNewer : DiffKind.LeftOnly, a.Size, b.Size, a.Utc, b.Utc));
                steps.Add(new CopyStep(Path.Combine(s.Folder, rel), Path.Combine(to, rel), shown));
                sizes.Add(a.Size);
            }

            diff.AddRange(saved.Where(p => !pc.ContainsKey(p.Key)).Select(p => new DiffItem(Path.Combine(s.Name, p.Key), DiffKind.RightOnly, 0, p.Value.Size, default, p.Value.Utc)));
        }

        return new BackupPlan(diff, steps, sizes, online, unreadable);
    }

    /// <summary>시작 전에 공간을 본다. 바뀐 파일의 전 것도 남기므로 복사할 크기를 다 센다.</summary>
    public SpaceCheck CheckSpace(BackupPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var ntfs = string.Equals(DiskSpace.Probe(Folder)?.Format, "NTFS", StringComparison.OrdinalIgnoreCase);
        var need = plan.Sizes.Sum(s => ntfs ? DiskSpace.OnDisk(s) : (s + BigCluster - 1) / BigCluster * BigCluster);
        return DiskSpace.Check(Folder, need + DiskSpace.Slack, plan.Sizes.DefaultIfEmpty().Max());
    }

    /// <summary>복사한다. 그만두거나 외장하드가 빠져도 그때까지 복사한 것은 온전히 남고, 다음에 이어서 한다.</summary>
    public BackupResult Apply(BackupPlan plan, DateTime now, Action<BackupProgress>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var old = Path.Combine(OldFolder, now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture));
        var skipped = new List<string>();
        var copied = 0;
        var kept = 0;
        long bytes = 0;
        for (var i = 0; i < plan.Steps.Count; i++)
        {
            if (ct.IsCancellationRequested)
            {
                return new BackupResult(BackupEnd.Stopped, copied, kept, skipped);
            }

            var s = plan.Steps[i];
            var before = bytes;
            progress?.Invoke(new BackupProgress(i, bytes, s.RelPath));
            try
            {
                if (CopyOne(s, Path.Combine(old, s.RelPath), n => progress?.Invoke(new BackupProgress(i, before + n, s.RelPath)), ct))
                {
                    kept++;
                }

                copied++;
            }
            catch (OperationCanceledException)
            {
                return new BackupResult(BackupEnd.Stopped, copied, kept, skipped);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (IsFull(ex))
                {
                    return new BackupResult(BackupEnd.Full, copied, kept, skipped);
                }

                if (!File.Exists(Path.Combine(Folder, MarkerName)))
                {
                    return new BackupResult(BackupEnd.DriveGone, copied, kept, skipped);
                }

                skipped.Add(s.RelPath);
            }

            bytes = before + plan.Sizes[i];
        }

        progress?.Invoke(new BackupProgress(plan.Steps.Count, bytes, ""));
        try
        {
            _marker.LastUtc = now.ToUniversalTime();
            Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new BackupResult(IsFull(ex) ? BackupEnd.Full : BackupEnd.DriveGone, copied, kept, skipped);
        }

        return new BackupResult(BackupEnd.Done, copied, kept, skipped);
    }

    /// <summary>두 폴더 가운데 하나가 다른 하나 안에 있나 (같은 파일을 두 번 백업하지 않게).</summary>
    public static bool Overlaps(string a, string b)
    {
        var x = Full(a);
        var y = Full(b);
        return x.StartsWith(y, StringComparison.OrdinalIgnoreCase) || y.StartsWith(x, StringComparison.OrdinalIgnoreCase);

        // 드라이브 루트(D:\)는 이미 \로 끝난다
        static string Full(string p) => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    /// <summary>한 파일. 전 것을 "예전 것"으로 옮겼으면 true.</summary>
    private static bool CopyOne(CopyStep s, string oldPath, Action<long> written, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(s.Dst)!);
        var part = s.Dst + PartSuffix;
        try
        {
            DateTime utc;
            using (var from = new FileStream(s.Src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan))
            {
                utc = File.GetLastWriteTimeUtc(from.SafeFileHandle);
                using var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1);
                var buffer = new byte[1 << 20];
                long total = 0;
                int n;
                while ((n = from.Read(buffer)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    to.Write(buffer, 0, n);
                    written(total += n);
                }
            }

            File.SetLastWriteTimeUtc(part, utc);
            if (!File.Exists(s.Dst))
            {
                File.Move(part, s.Dst);
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(oldPath)!);
            File.Move(s.Dst, oldPath);
            try
            {
                File.Move(part, s.Dst);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                File.Move(oldPath, s.Dst); // 새 것을 놓지 못했으면 전 것을 제자리로
                throw;
            }

            return true;
        }
        catch
        {
            TryDelete(part);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 외장하드가 빠졌다: 다음 백업이 같은 이름에 덮어쓴다
        }
    }

    // ERROR_HANDLE_DISK_FULL, ERROR_DISK_FULL
    private static bool IsFull(Exception ex) => (ex.HResult & 0xFFFF) is 0x27 or 0x70 && ex is IOException;

    private readonly record struct Info(long Size, DateTime Utc);

    private static Dictionary<string, Info> Scan(string root, string? except, bool skipOnline, CancellationToken ct, out int online, out int unreadable)
    {
        online = 0;
        unreadable = 0;
        var map = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = stack.Pop();
            try
            {
                foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos("*", new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = 0 }))
                {
                    if ((e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || CloudFiles.IsLink(e.FullName, e.Attributes))
                    {
                        continue;
                    }

                    if (e is FileInfo f)
                    {
                        if (skipOnline && CloudFiles.IsOnlineOnly(f.Attributes))
                        {
                            online++;
                        }
                        else if (!f.Name.EndsWith(PartSuffix, StringComparison.OrdinalIgnoreCase))
                        {
                            map[Path.GetRelativePath(root, f.FullName)] = new Info(f.Length, f.LastWriteTimeUtc);
                        }
                    }
                    else if (except is null || !string.Equals(e.FullName, except, StringComparison.OrdinalIgnoreCase))
                    {
                        stack.Push(e.FullName);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unreadable++;
            }
        }

        return map;
    }

    /// <summary>폴더 이름으로 쓸 수 없는 글자를 바꾼다 (외장하드는 어느 PC에서나 읽혀야 하므로 Windows 규칙으로).</summary>
    private static string SafeName(string name)
    {
        var s = string.Concat(name.Select(c => c < ' ' || "\\/:*?\"<>|".Contains(c, StringComparison.Ordinal) ? '_' : c)).Trim().TrimEnd('.');
        return s.Length == 0 ? "_" : s;
    }

    private static Marker? ReadMarker(string folder)
    {
        try
        {
            var p = Path.Combine(folder, MarkerName);
            var m = File.Exists(p) ? JsonSerializer.Deserialize<Marker>(File.ReadAllText(p)) : null;
            if (m is not { Owner: not null, Names: not null, Chosen: not null })
            {
                return null;
            }

            // 외장하드는 남이 고칠 수 있다: 적힌 이름이 백업 폴더 밖을 가리키지 않게
            return m.Names.Values.All(n => n is { Length: > 0 } && n == SafeName(n) && n != "..") ? m : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private void Save()
    {
        var p = Path.Combine(Folder, MarkerName);
        var part = p + PartSuffix;
        File.WriteAllText(part, JsonSerializer.Serialize(_marker));
        File.Move(part, p, overwrite: true);
        try
        {
            File.SetAttributes(p, File.GetAttributes(p) | FileAttributes.Hidden); // 모르는 파일이 보여 지우지 않게
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 보여도 백업에는 문제없다
        }
    }

    private sealed class Marker
    {
        public string Owner { get; set; } = "";

        public Dictionary<string, string> Names { get; set; } = [];

        public List<string> Chosen { get; set; } = [];

        public DateTime? LastUtc { get; set; }
    }
}
