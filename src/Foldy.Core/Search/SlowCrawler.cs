using System.Diagnostics;
using System.IO.Enumeration;
using System.Text;

namespace Foldy.Core.Search;

/// <summary>모은 목록의 한 줄.</summary>
public readonly record struct CrawlEntry(string Path, bool IsFolder, long Size, DateTime ModifiedUtc);

/// <summary>
/// 색인이 없는 드라이브(네트워크·회사 보안 드라이브, Google Drive, NTFS가 아닌 드라이브)의 파일 목록을 모아 둔 파일.
/// 한 줄에 하나: 경로 \t 폴더(1/0) \t 크기 \t 수정시각(UTC ticks). 찾을 때는 이름만 메모리에 담은 색인(<see cref="NameIndex"/>, 1.18.0)으로 찾고,
/// 색인을 만드는 동안에는 파일을 앞에서부터 읽으며 이름을 맞춘다
/// (백만 줄도 1초 안). 다 모으면 새 파일로 바꿔 넣어, 모으는 도중에도 예전 목록으로 찾을 수 있다.
/// </summary>
public sealed class CrawlStore(string file)
{
    public string FilePath { get; } = file;

    private readonly Dictionary<string, CrawlEntry> _added = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _delta = new();

    // 변화마다 차례 번호. 다 모은 목록으로 바꿔 넣을 때 모으기 시작한 뒤의 변화는 남긴다(모으는 사이 복사한 것이 빠지지 않게).
    private readonly Dictionary<string, long> _seqOf = new(StringComparer.OrdinalIgnoreCase);
    private long _seq;

    private long _overflowSeq;

    /// <summary>변경 알림이 넘쳐(한 번에 아주 많이 복사·삭제) 빠진 변화가 있을 수 있다. 그 뒤에 시작한 모으기가 끝나면 풀린다.</summary>
    public bool MissedChanges
    {
        get
        {
            lock (_delta)
            {
                return _overflowSeq > 0;
            }
        }
    }

    /// <summary>변경 알림이 넘쳤거나 끊겼다 (<see cref="MissedChanges"/>).</summary>
    public void NoteOverflow()
    {
        lock (_delta)
        {
            _overflowSeq = ++_seq;
        }
    }

    /// <summary>지금까지 알려 온 변화의 차례 번호. 모으기를 시작할 때 적어 두었다가 <see cref="Replace"/>에 넘긴다.</summary>
    internal long DeltaMark()
    {
        lock (_delta)
        {
            return _seq;
        }
    }

    /// <summary>Windows가 알려 준 변화: 새로 생기거나 이름이 바뀐 것 (다음에 다 모을 때까지 메모리에).</summary>
    public void NoteAdded(CrawlEntry e)
    {
        lock (_delta)
        {
            _added[e.Path] = e;
            _removed.Remove(e.Path);
            _seqOf[e.Path] = ++_seq;
        }
    }

    // 내용(크기·시각)만 바뀐 파일. 알림 처리는 빨라야 해서(느리면 알림이 넘친다) 위치만 적고, 분석이 읽을 때 지금 크기를 본다.
    private readonly HashSet<string> _changed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Windows가 알려 준 변화: 이미 있던 파일의 내용이 바뀌었다(덮어쓰기 복사·저장). 크기는 분석이 읽을 때 다시 본다
    /// (사용자 2026-12-08: "파일이 변경되었을 경우도 반영된 거지?").
    /// </summary>
    public void NoteChanged(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        lock (_delta)
        {
            _changed.Add(path);
            _seqOf[path] = ++_seq;
        }
    }

    /// <summary>Windows가 알려 준 변화: 지워지거나 다른 이름으로 바뀐 것.</summary>
    public void NoteRemoved(string path)
    {
        lock (_delta)
        {
            _added.Remove(path);
            _removed.Add(path);
            _seqOf[path] = ++_seq;
        }
    }

    /// <summary>
    /// Windows가 알려 준 변화: 폴더나 파일의 이름이 바뀌었거나 같은 드라이브 안에서 옮겨졌다.
    /// 폴더를 옮기면 알림은 그 폴더 하나만 오므로, 목록에 있던 그 안의 것들도 새 위치로 옮겨 보이게 한다
    /// (예전에는 옛 위치를 지운 것으로만 보아 옮긴 폴더 안이 분석에서 빠졌다, 2026-12-08).
    /// </summary>
    public void NoteRenamed(string oldPath, CrawlEntry now)
    {
        ArgumentNullException.ThrowIfNull(oldPath);
        lock (_delta)
        {
            var seq = ++_seq;
            foreach (var k in _added.Keys.Where(k => IsUnder(k, oldPath)).ToList())
            {
                var e = _added[k];
                var to = now.Path + k[oldPath.Length..];
                _added.Remove(k);
                _added[to] = e with { Path = to };
                _seqOf[to] = seq;
            }

            foreach (var k in _changed.Where(k => IsUnder(k, oldPath)).ToList())
            {
                _changed.Remove(k);
                _changed.Add(now.Path + k[oldPath.Length..]);
            }

            _removed.RemoveWhere(r => IsUnder(r, now.Path));
            _removed.Add(oldPath); // 찾기에서 옛 이름이 보이지 않게
            _renamed.Add((oldPath, now.Path, seq));
            _added[now.Path] = now;
            _seqOf[oldPath] = seq;
            _seqOf[now.Path] = seq;
        }
    }

    private readonly List<(string From, string To, long Seq)> _renamed = [];

    private static bool IsUnder(string path, string folder) =>
        path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && (path.Length == folder.Length || path[folder.Length] == '\\');

    /// <summary>목록에 적힌 위치를 그 뒤에 알려 온 이름 바꾸기·옮기기대로 고친다 (차례대로).</summary>
    private static string Moved(string path, (string From, string To, long Seq)[] renamed)
    {
        foreach (var (from, to, _) in renamed)
        {
            if (IsUnder(path, from))
            {
                path = to + path[from.Length..];
            }
        }

        return path;
    }

    /// <summary>
    /// 다 모은 목록으로 바꿔 넣었으면 메모리의 변화는 버린다 (새 목록에 이미 들어 있다).
    /// <paramref name="since"/>를 주면 그 뒤(모으는 사이)에 알려 온 변화는 남긴다: 이미 읽고 지나간 폴더에 복사한 것은 새 목록에 없다.
    /// </summary>
    internal void ClearDelta(long since = long.MaxValue)
    {
        lock (_delta)
        {
            if (_overflowSeq <= since)
            {
                _overflowSeq = 0;
            }

            if (since >= _seq)
            {
                _added.Clear();
                _removed.Clear();
                _renamed.Clear();
                _changed.Clear();
                _seqOf.Clear();
                return;
            }

            foreach (var k in _seqOf.Where(x => x.Value <= since).Select(x => x.Key).ToList())
            {
                _seqOf.Remove(k);
                _added.Remove(k);
                _removed.Remove(k);
                _changed.Remove(k);
            }

            _renamed.RemoveAll(r => r.Seq <= since);
        }
    }

    public long Count { get; private set; } = -1;

    public bool Exists => File.Exists(FilePath);

    public DateTime? CompletedUtc => Exists ? File.GetLastWriteTimeUtc(FilePath) : null;

    /// <summary>
    /// 이름(마지막 부분)에 <paramref name="query"/>가 들어 있는 항목. 띄어 쓴 낱말은 모두 들어 있어야 한다.
    /// 다 모은 목록과, 지금 모으는 중인 목록(.part)을 함께 찾는다 (색인 중에도 모은 데까지는 찾는다, 사용자 2026-11-21).
    /// </summary>
    public IEnumerable<CrawlEntry> Search(string query, int max, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            yield break;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = 0;
        List<CrawlEntry> added;
        HashSet<string> removed;
        (string From, string To, long Seq)[] renamed;
        lock (_delta)
        {
            added = [.. _added.Values];
            removed = [.. _removed];
            renamed = [.. _renamed];
        }

        var words = query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var e in added.Where(e => words.All(w => System.IO.Path.GetFileName(e.Path).Contains(w, StringComparison.OrdinalIgnoreCase))))
        {
            if (seen.Add(e.Path))
            {
                yield return e;
                if (++found >= max)
                {
                    yield break;
                }
            }
        }

        seen.UnionWith(removed); // 지워진 것은 목록에 있어도 보이지 않게
        foreach (var f in new[] { FilePath + ".part", FilePath })
        {
            if (!File.Exists(f) || (SkipPart && f != FilePath && Exists))
            {
                continue;
            }

            var hits = f == FilePath && ReadyIndex() is { } ix ? SearchIndex(ix, query, ct) : SearchFile(f, query, ct);
            foreach (var hit in hits)
            {
                // 옮긴 폴더 안의 것은 새 위치로 보인다
                var e = renamed.Length > 0 && !removed.Contains(hit.Path) ? hit with { Path = Moved(hit.Path, renamed) } : hit;
                if (seen.Add(e.Path))
                {
                    yield return e;
                    if (++found >= max)
                    {
                        yield break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 참이면 다 모은 목록이 있을 때 모으는 중인 목록(.part)은 찾지 않는다. 변경 기록으로 다시 모을 때(바뀐 폴더 몇 개만 새로 읽고 나머지는
    /// 지난 목록을 옮겨 적는다) .part는 거의 같은 내용이라, 함께 훑으면 몇 초 동안 찾기가 0.7초씩 느려진다. 모으는 쪽이 켜고 끈다.
    /// </summary>
    internal bool SkipPart { get; set; }

    private NameIndex? _index;
    private int _building;

    /// <summary>이름을 메모리에 담아 찾을지 (기본 켬, 시험에서 끈다).</summary>
    internal static bool UseMemoryIndex { get; set; } = true;

    /// <summary>다 모은 목록의 이름 색인 (파일이 그대로일 때만). 없거나 낡았으면 뒤에서 만들기 시작하고 이번에는 null (파일을 훑는다).</summary>
    private NameIndex? ReadyIndex()
    {
        if (!UseMemoryIndex)
        {
            return null;
        }

        var ix = Volatile.Read(ref _index);
        if (ix is not null && ix.StillFits())
        {
            return ix;
        }

        StartIndex();
        return null;
    }

    private void StartIndex()
    {
        if (Interlocked.CompareExchange(ref _building, 1, 0) != 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                BuildIndexNow();
            }
            finally
            {
                Volatile.Write(ref _building, 0);
            }
        });
    }

    /// <summary>지금 이름 색인을 만든다 (시험·미리 준비). 만들었으면 true.</summary>
    internal bool BuildIndexNow()
    {
        var ix = NameIndex.Build(FilePath);
        Volatile.Write(ref _index, ix);
        return ix is not null;
    }

    private static IEnumerable<CrawlEntry> SearchIndex(NameIndex ix, string query, CancellationToken ct)
    {
        var words = query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(NameIndex.Key).ToList();
        FileStream fs;
        try
        {
            fs = new FileStream(ix.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using (fs)
        {
            if (fs.Length != ix.Length)
            {
                // 그사이 새 목록으로 바뀌었다: 이번에는 파일을 훑는다
                foreach (var e in SearchFile(ix.File, query, ct))
                {
                    yield return e;
                }

                yield break;
            }

            var scratch = new byte[4096];
            foreach (var offset in ix.Find(words, ct))
            {
                if (NameIndex.ReadLineAt(fs, offset, scratch) is { } line && Parse(line) is { } e)
                {
                    yield return e;
                }
            }
        }
    }

    private static IEnumerable<CrawlEntry> SearchFile(string file, string query, CancellationToken ct)
    {
        var words = query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        FileStream fs;
        try
        {
            fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using var reader = new StreamReader(fs, Encoding.UTF8);
        string? line;
        var n = 0;
        while ((line = reader.ReadLine()) is not null)
        {
            if ((++n & 4095) == 0)
            {
                ct.ThrowIfCancellationRequested();
            }

            var tab = line.IndexOf('\t', StringComparison.Ordinal);
            if (tab <= 0)
            {
                continue;
            }

            var slash = line.LastIndexOf('\\', tab - 1);
            var name = line.AsSpan(slash + 1, tab - slash - 1);
            var ok = true;
            foreach (var w in words)
            {
                if (!name.Contains(w, StringComparison.OrdinalIgnoreCase))
                {
                    ok = false;
                    break;
                }
            }

            if (ok && Parse(line) is { } e)
            {
                yield return e;
            }
        }
    }

    /// <summary>
    /// 다 모은 목록 전부 + Windows가 알려 준 변화(새로 생긴 것은 더하고, 지워진 것과 그 안은 뺀다).
    /// 디스크 분석이 드라이브를 다시 읽지 않고 쓴다 (사용자 2026-11-23: "K 드라이브 분석이 폴더 읽는 중으로 나온다").
    /// 모으는 중인 목록(.part)은 쓰지 않는다 (아직 반쪽이라 크기가 작게 보인다).
    /// </summary>
    public IEnumerable<CrawlEntry> ReadAll(CancellationToken ct = default)
    {
        List<CrawlEntry> added;
        string[] removed;
        (string From, string To, long Seq)[] renamed;
        HashSet<string> changed;
        lock (_delta)
        {
            added = [.. _added.Values];
            removed = [.. _removed];
            renamed = [.. _renamed];
            changed = new HashSet<string>(_changed, StringComparer.OrdinalIgnoreCase);
        }

        bool Gone(string path)
        {
            foreach (var r in removed)
            {
                if (IsUnder(path, r))
                {
                    return true;
                }
            }

            return false;
        }

        var addedPaths = new HashSet<string>(added.Select(a => a.Path), StringComparer.OrdinalIgnoreCase);
        FileStream fs;
        try
        {
            fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using (var reader = new StreamReader(fs, Encoding.UTF8))
        {
            string? line;
            var n = 0;
            while ((line = reader.ReadLine()) is not null)
            {
                if ((++n & 4095) == 0)
                {
                    ct.ThrowIfCancellationRequested();
                }

                if (Parse(line) is not { } e)
                {
                    continue;
                }

                if (renamed.Length > 0)
                {
                    e = e with { Path = Moved(e.Path, renamed) };
                }

                if (!addedPaths.Contains(e.Path) && (removed.Length == 0 || !Gone(e.Path)))
                {
                    if (changed.Count > 0 && changed.Contains(e.Path))
                    {
                        if (Fresh(e) is { } now)
                        {
                            yield return now;
                        }

                        continue;
                    }

                    yield return e;
                }
            }
        }

        foreach (var a in added)
        {
            if ((removed.Length == 0 || !Gone(a.Path)) && Fresh(a) is { } now)
            {
                yield return now;
            }
        }
    }

    /// <summary>
    /// 알림으로 더한 항목의 지금 크기·시각. 복사하는 동안 "생겼다"는 알림이 먼저 와서 크기가 0으로 적혀 있을 수 있다
    /// (사용자 2026-12-08: 복사한 뒤 분석에 새 폴더가 안 보임). 그 사이 없어졌으면 null.
    /// </summary>
    private static CrawlEntry? Fresh(CrawlEntry e)
    {
        try
        {
            if (e.IsFolder)
            {
                return Directory.Exists(e.Path) ? e : null;
            }

            var f = new FileInfo(e.Path);
            return f.Exists ? e with { Size = f.Length, ModifiedUtc = f.LastWriteTimeUtc } : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return e;
        }
    }

    public long CountLines()
    {
        if (!Exists)
        {
            Count = 0;
            return 0;
        }

        long c = 0;
        using var reader = new StreamReader(new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is not null)
        {
            c++;
        }

        Count = c;
        return c;
    }

    internal static string Format(CrawlEntry e) =>
        string.Concat(e.Path, "\t", e.IsFolder ? "1" : "0", "\t", e.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), "\t", e.ModifiedUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));

    internal static CrawlEntry? Parse(string line)
    {
        var p = line.Split('\t');
        if (p.Length < 4 || !long.TryParse(p[2], out var size) || !long.TryParse(p[3], out var ticks))
        {
            return null;
        }

        return new CrawlEntry(p[0], p[1] == "1", size, new DateTime(ticks, DateTimeKind.Utc));
    }

    /// <summary>찾기가 예전 목록을 다 읽기를 기다리는 최대 시간.</summary>
    private static readonly TimeSpan MoveWait = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 찾기나 이름 색인이 예전 목록을 읽는 중이면 Windows가 바꿔 넣기를 거절한다(지우기를 허락하고 열었어도 "권한 없음", 2026-12-26 확인).
    /// 읽기는 곧 끝나므로 잠깐씩 기다려 다시 한다. 끝내 안 되면 예전처럼 알리고, 다음번에 끊긴 곳부터 이어서 한다.
    /// </summary>
    private static void MoveIn(string from, string to)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                File.Move(from, to, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && waited.Elapsed < MoveWait && File.Exists(from))
            {
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>다 모은 목록을 한 번에 바꿔 넣는다 (찾는 도중이어도 안전하게).</summary>
    internal void Replace(string tempFile, long count, long since = long.MaxValue)
    {
        MoveIn(tempFile, FilePath);
        Count = count;
        ClearDelta(since);
        if (Volatile.Read(ref _index) is not null)
        {
            StartIndex(); // 찾기에 쓰던 색인이면 새 목록으로 바로 다시 만든다 (모으기만 하는 Foldy는 만들지 않는다)
        }
    }
}

/// <summary>모으는 상태 (사이드바 한 줄).</summary>
public sealed record CrawlStatus(string Drive, bool Running, long Found, bool Complete, DateTime? CompletedUtc, string? Error = null)
{
    /// <summary>복사 같은 작업이 끝나기를 기다리며 쉬는 중.</summary>
    public bool Paused { get; init; }

    /// <summary>끊긴 곳(.resume)부터 이어서 모으는 중 (처음부터가 아님).</summary>
    public bool Resumed { get; init; }

    /// <summary>모으는 중의 빠르기 (드라이브에 마우스를 올리면 보인다: 느린 까닭을 찾으려고).</summary>
    public CrawlSpeed? Speed { get; init; }

    /// <summary>
    /// 대략의 진행률, 천분율 0~990 (1.19.0, 사용자 "얼마나 진행되고 있는지 궁금할꺼다"). 다시 모을 때는 지난번 파일 수에 견주고,
    /// 처음 모을 때는 이 PC에 꽂힌 드라이브만 모은 파일 크기 ÷ 드라이브 사용 용량으로. 알 수 없으면(처음 모으는 네트워크·클라우드 드라이브) null: 그때는 수와 빠르기만.
    /// 빼는 것(휴지통·시스템 폴더 등)이 있어 다 모으기 전에는 99%를 넘지 않는다. 큰 외장하드는 몇 분 동안 1%도 안 되어 천분율로 둔다.
    /// </summary>
    public int? Permille { get; init; }
}

/// <summary>모으는 빠르기: 이번에 1분에 몇 개, 읽은 폴더 수, 폴더 하나 답에 걸린 시간, 같이 읽는 수, 쉰 시간의 몫(0~1), 같이 읽는 수를 재 본 결과.</summary>
public sealed record CrawlSpeed(double PerMinute, long Folders, double AskMs, int Width, double RestShare, string? Tried = null);

/// <summary>
/// 색인 없는 드라이브를 "살살" 모은다 (사용자 2026-11-21: "회사 드라이브도 부하 주지 않게 살살 수집해 줘").
/// 가까운 드라이브는 다른 프로그램에 비켜 주며(<see cref="GiveWay"/>) 쉬지 않고 읽고, 먼 드라이브는 짧게 쉬며 읽는다(<see cref="CrawlPace"/>).
/// <see cref="ShouldPause"/>가 참이면(복사 같은 작업 중) 기다린다. Windows 폴더(휴지통·시스템 볼륨 정보)와 숨김+시스템 파일, 링크(정션·심볼릭 링크) 안은 들어가지 않는다.
/// 다 모으면 <see cref="RescanEvery"/> 뒤에 다시 모으고, <see cref="RequestNow"/>로 지금 모으게 할 수도 있다.
/// </summary>
public sealed class SlowCrawler : IDisposable
{
    /// <summary>클라우드 드라이브에서 폴더마다 적어도 이만큼 쉰다 (모아서 한 번에).</summary>
    public static TimeSpan MinPause { get; set; } = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// 네트워크 드라이브에서 폴더마다 적어도 쉬는 시간. 클라우드 드라이브는 이 PC에서 도는 프로그램이 답하지만,
    /// 네트워크 드라이브는 여럿이 쓰는 서버라 더 쉰다 (PC 여러 대가 함께 모아도 몰리지 않게).
    /// </summary>
    public static TimeSpan MinNetworkPause { get; set; } = TimeSpan.FromMilliseconds(5);

    /// <summary>다 모은 뒤 다시 모으기까지 (다시 모을 때는 바뀐 폴더만 읽어서 가볍다).</summary>
    public static TimeSpan RescanAfter { get; set; } = TimeSpan.FromHours(1);

    /// <summary>한 드라이브에서 같이 읽는 폴더 수의 최대 (먼 드라이브에서 4·8·16개를 재 보고 가장 빠른 수로, <see cref="CrawlPace.Tries"/>). 가까운 드라이브는 하나씩.</summary>
    public static int MaxWidth => CrawlPace.Tries[^1];

    /// <summary>먼저 모을 폴더 (자주 쓰는 폴더·최근 폴더). 그 폴더로 가는 길을 먼저 읽어 찾기에 빨리 나온다.</summary>
    public Func<IReadOnlyList<string>>? PreferFirst { get; set; }

    private readonly string _dir;
    private readonly Func<IReadOnlyList<string>> _drives;
    private readonly CancellationTokenSource _cts = new();
    private readonly Dictionary<string, CrawlStatus> _status = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();
    private Thread? _thread;

    /// <param name="dir">목록을 둘 폴더.</param>
    /// <param name="drives">모을 드라이브 뿌리(예: "K:\")를 돌려준다. 바뀌면 다음 차례부터 따른다.</param>
    public SlowCrawler(string dir, Func<IReadOnlyList<string>> drives)
    {
        _dir = dir;
        _drives = drives;
        IsNear = LooksNear;
        UseJournal = root => IsWholeDrive(root) && IsNear(root);
        Directory.CreateDirectory(dir);
    }

    /// <summary>참이면 잠시 쉰다 (복사·이동 같은 작업 중).</summary>
    public Func<bool>? ShouldPause { get; set; }

    /// <summary>
    /// 참이면 그 드라이브는 다시 모을 때도 늘 모든 폴더를 읽는다. 안에 파일이 생겨도 폴더 수정 시각이 안 바뀌는 드라이브(Google Drive)는
    /// 시각만 보면 변화를 놓친다 (2026-11-23 노트북에서 재 봄: 나중에 뭔가 생긴 폴더 19개 중 11개가 안 바뀜).
    /// </summary>
    public Func<string, bool>? AlwaysReadAll { get; set; }

    /// <summary>
    /// 이 PC에 바로 꽂힌 드라이브(디스크·USB·SD)인가. 네트워크와, Windows가 "고정 드라이브"라고 하는 클라우드 드라이브(Google Drive)는 아니다.
    /// 시험에서 바꾼다.
    /// </summary>
    internal Func<string, bool> IsNear { get; set; }

    /// <summary>여럿이 쓰는 서버의 드라이브인가 (네트워크 드라이브, \\서버\공유). 시험에서 바꾼다.</summary>
    internal Func<string, bool> IsNetwork { get; set; } = root =>
    {
        try
        {
            return root.StartsWith(@"\\", StringComparison.Ordinal)
                || (Path.GetPathRoot(root) is { Length: > 0 } drive && new DriveInfo(drive).DriveType == DriveType.Network);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    };

    private bool LooksNear(string root)
    {
        try
        {
            return !root.StartsWith(@"\\", StringComparison.Ordinal)
                && Path.GetPathRoot(root) is { Length: > 0 } drive
                && new DriveInfo(drive).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram
                && AlwaysReadAll?.Invoke(root) != true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    public event Action<CrawlStatus>? Changed;

    /// <summary>드라이브 하나를 모으기 시작했다 (드라이브, 까닭: 처음·주기·끊긴 곳부터 이어서·직접 누름 등). 모으기 스레드에서 불린다. 시험용 (로그에는 남기지 않는다).</summary>
    public event Action<string, string>? Starting;

    private readonly Dictionary<string, CrawlStore> _stores = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);

    // 변경 알림이 넘치거나 끊긴 드라이브: 1시간을 기다리지 않고 곧 다시 모은다 (바뀐 폴더만 읽어서 가볍다)
    private readonly HashSet<string> _dirty = new(StringComparer.OrdinalIgnoreCase);

    // 싼 신호로 "바뀐 것 없음"을 마지막으로 확인한 때 (정기 색인 주기를 여기서부터 센다)
    private readonly Dictionary<string, DateTime> _quiet = new(StringComparer.OrdinalIgnoreCase);
    private readonly AutoResetEvent _kick = new(false);

    // 사용자가 [지금 색인하기]를 누른 드라이브 (누른 순서대로)
    private readonly List<string> _requested = [];
    private HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    private TimeSpan? _rescanEvery = RescanAfter;

    /// <summary>
    /// 정기 색인 주기: 마지막으로 다 모은 뒤 이만큼 지나면 다시 모은다. null이면 저절로 모으지 않고 <see cref="RequestNow"/>로만 모은다.
    /// 다 모은 시각은 파일에 남으므로 Foldy를 껐다 켜도 이어서 센다.
    /// </summary>
    public TimeSpan? RescanEvery
    {
        get
        {
            lock (_gate)
            {
                return _rescanEvery;
            }
        }

        set
        {
            lock (_gate)
            {
                if (_rescanEvery == value)
                {
                    return;
                }

                _rescanEvery = value;
            }

            _kick.Set(); // 바꾼 주기로 바로 다시 본다
        }
    }

    /// <summary>
    /// 지금 모은다 (사용자 2026-11-23: "수동으로 색인 시작하는 기능"). 다른 드라이브를 모으는 중이면 끊지 않고 그다음 차례다.
    /// 이때는 지난 목록을 믿지 않고 모든 폴더를 다시 읽는다 (폴더 시각으로 알 수 없는 크기 변화까지 맞춘다).
    /// 이미 그 드라이브를 모으는 중이거나 차례를 기다리면 false.
    /// </summary>
    public bool RequestNow(string drive)
    {
        var root = Root(drive);
        lock (_gate)
        {
            if (_requested.Contains(root, StringComparer.OrdinalIgnoreCase) || (_status.TryGetValue(root, out var s) && s.Running))
            {
                return false;
            }

            _requested.Add(root);
        }

        _kick.Set();
        return true;
    }

    /// <summary>[지금 색인하기]를 눌러 차례를 기다리는 드라이브인가.</summary>
    public bool IsRequested(string drive)
    {
        lock (_gate)
        {
            return _requested.Contains(Root(drive), StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>모으는 대상인 드라이브 (마지막으로 살펴본 때). 화면 스레드에서 물어도 드라이브를 건드리지 않는다.</summary>
    public IReadOnlyList<string> KnownDrives
    {
        get
        {
            lock (_gate)
            {
                return [.. _known];
            }
        }
    }

    /// <summary>변경 알림이 넘쳤을 때처럼, 이 드라이브를 곧 다시 모으라고 표시한다 (시험에서도 쓴다).</summary>
    public void MarkDirty(string drive)
    {
        lock (_gate)
        {
            _dirty.Add(Root(drive));
        }

        _kick.Set();
    }

    /// <summary>곧 다시 모아야 하는 드라이브인가 (시험·진단용).</summary>
    public bool IsDirty(string drive)
    {
        lock (_gate)
        {
            return _dirty.Contains(Root(drive));
        }
    }

    /// <summary>
    /// 그 드라이브의 목록. 목록은 글자 + 볼륨 일련번호로 구분한다 (1.18.1): 외장하드를 빼고 다른 것을 꽂아 같은 글자가 되면 새 목록,
    /// 같은 디스크가 다른 글자로 꽂히면 예전 목록을 그 글자로 고쳐 이어 쓴다(<see cref="Adopt"/>). 쓰는 중에 디스크가 바뀌면
    /// 그 글자의 상태·변경 알림을 지우고 새 목록으로 바꾼다.
    /// </summary>
    public CrawlStore StoreFor(string drive)
    {
        var root = Root(drive);
        var key = KeyFor(root); // 드라이브에 묻는 일은 잠그기 전에
        var file = Path.Combine(_dir, key + ".txt");
        var discarded = CheckOnce(root, file);
        lock (_gate)
        {
            if (discarded)
            {
                _status.Remove(root); // 버린 목록의 파일 수를 보이지 않는다
                _caughtUp.Remove(root);
            }

            if (_stores.TryGetValue(root, out var s) && string.Equals(s.FilePath, file, StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }

            if (s is not null)
            {
                VolumeChanged(root);
            }

            if (!File.Exists(file))
            {
                Adopt(root, key, file);
            }

            _stores[root] = s = new CrawlStore(file);
            return s;
        }
    }

    // 이번에 켠 뒤 "정말 이 디스크의 목록인가"를 본 목록 파일
    private readonly HashSet<string> _checked = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 켠 뒤 처음 쓰는 목록이 정말 지금 디스크의 것인지 한 번 본다 (1.19.2, 이 PC에 꽂힌 드라이브만).
    /// 1.18.1은 예전(글자로만 저장한) 목록을 가져올 때 끊긴 모으기 기록(.part·.resume)도 함께 옮겼는데, 그 기록은 다른 외장하드의 것일 수 있어
    /// 다른 디스크의 파일이 섞인 목록이 생겼다 (사용자 제보: 외장하드 두 개의 목록이 같다. 노트북에서 뽑아 본 300개가 모두 지금 디스크에 없었다).
    /// 목록 곳곳에서 뽑은 줄의 절반도 지금 디스크에 없으면 그 목록과 기록을 지우고 새로 모은다.
    /// </summary>
    private bool CheckOnce(string root, string file)
    {
        lock (_gate)
        {
            if (!_checked.Add(file))
            {
                return false;
            }
        }

        if (LetterOf(root) is null || VolumeId.IsNetwork(root) || !File.Exists(file))
        {
            return false;
        }

        try
        {
            // 디스크 번호가 같아도 파일 시스템 종류가 다르면(다시 포맷, 복제한 디스크) 다른 디스크로 본다 (1.19.3, 사용자 "디스크 id가 같은지 타입이 다른지")
            var fsNow = VolumeId.FileSystem(root);
            var fsFile = file + ".fs";
            var fsBefore = File.Exists(fsFile) ? File.ReadAllText(fsFile).Trim() : null;
            var otherType = fsNow is not null && fsBefore is { Length: > 0 } && !string.Equals(fsNow, fsBefore, StringComparison.OrdinalIgnoreCase);
            if (fsNow is not null && fsBefore != fsNow)
            {
                File.WriteAllText(fsFile, fsNow);
            }

            if (otherType || (SampleHere(file) is { } share && share < 0.5))
            {
                foreach (var ext in new[] { "", ".idx", ".usn", ".part", ".marks", ".resume" })
                {
                    TryDelete(file + ext);
                }

                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return false;
    }

    /// <summary>목록 곳곳(앞·가운데·끝)에서 고른 줄 중 지금 그 자리에 있는 몫 (0~1). 고를 줄이 없으면 null.</summary>
    internal static double? SampleHere(string list, int samples = 60)
    {
        using var fs = new FileStream(list, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length == 0)
        {
            return null;
        }

        int seen = 0, here = 0;
        var scratch = new byte[4096];
        for (var i = 0; i < samples; i++)
        {
            var at = fs.Length * i / samples;
            if (i > 0)
            {
                // 그 자리의 줄은 중간부터일 수 있어 다음 줄로 넘어간다
                fs.Seek(at, SeekOrigin.Begin);
                int b;
                while ((b = fs.ReadByte()) is not -1 and not '\n')
                {
                }

                at = fs.Position;
                if (at >= fs.Length)
                {
                    break;
                }
            }

            if (NameIndex.ReadLineAt(fs, at, scratch) is not { } line || CrawlStore.Parse(line) is not { } e)
            {
                continue;
            }

            seen++;
            if (e.IsFolder ? Directory.Exists(e.Path) : File.Exists(e.Path))
            {
                here++;
            }
        }

        return seen == 0 ? null : (double)here / seen;
    }

    /// <summary>같은 글자에 다른 디스크가 꽂혔다: 앞 디스크의 상태·변경 알림·따라잡기 기록을 버린다 (잠근 채로 부른다).</summary>
    private void VolumeChanged(string root)
    {
        _status.Remove(root);
        _caughtUp.Remove(root);
        _retriedEmpty.Remove(root);
        _dirty.Remove(root);
        _quiet.Remove(root);
        if (_watchers.Remove(root, out var w))
        {
            w.Dispose();
        }
    }

    /// <summary>볼륨 일련번호 (시험에서 바꿔 디스크를 갈아 끼운 것처럼 한다).</summary>
    internal Func<string, uint?> VolumeSerialOf { get; set; } = VolumeId.Serial;

    // 글자마다 마지막으로 본 목록 이름. 네트워크 드라이브는 끊긴 서버에 묻다 멈출 수 있어 한 번만 본다, 나머지는 5초마다
    private readonly Dictionary<string, (string Key, long At)> _keys = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Windows가 디스크를 꽂거나 뺐다고 알렸다 (WM_DEVICECHANGE, 1.19.3): 기억해 둔 디스크 번호를 버리고 바로 드라이브를 다시 살펴본다.
    /// 다른 디스크면 다음 <see cref="StatusOf"/>·<see cref="StoreFor"/>에서 앞 디스크의 상태를 지우고 새 목록으로 바꾼다.
    /// </summary>
    public void DevicesChanged()
    {
        lock (_gate)
        {
            foreach (var root in _keys.Keys.Where(r => !VolumeId.IsNetwork(r)).ToList())
            {
                _keys.Remove(root); // 네트워크 드라이브는 남긴다: 끊긴 서버에 묻다 멈추지 않게
            }

            _checked.Clear(); // 꽂힌 디스크의 목록이 정말 그 디스크의 것인지(번호·파일 시스템 종류·내용) 다시 본다
        }

        try
        {
            _kick.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>디스크가 바뀌었는지 다시 보는 간격 (ms, 시험에서 0).</summary>
    internal long KeyRecheckMs { get; set; } = 5000;

    private string KeyFor(string root)
    {
        lock (_gate)
        {
            if (_keys.TryGetValue(root, out var k) && (Environment.TickCount64 - k.At < KeyRecheckMs || VolumeId.IsNetwork(root)))
            {
                return k.Key;
            }
        }

        var key = KeyOf(root);
        lock (_gate)
        {
            _keys[root] = (key, Environment.TickCount64);
        }

        return key;
    }

    /// <summary>
    /// 이 이름의 목록이 아직 없을 때 쓸 만한 예전 목록을 가져온다 (잠근 채로 부른다).
    /// <list type="number">
    /// <item>같은 디스크(같은 일련번호)가 다른 글자로 모아 둔 목록: 줄마다 글자를 고쳐 옮긴다. 그 글자에 같은 디스크가 아직 꽂혀 있으면 두지 않는다.</item>
    /// <item>1.18.0까지의 글자(+이름표)만 쓴 목록: 맨 위 몇 줄이 지금 디스크에 정말 있으면 이 디스크의 것으로 본다 (아니면 다른 디스크의 것이라 그대로 둔다:
    /// 그 디스크가 다시 꽂히면 그때 가져간다).</item>
    /// </list>
    /// </summary>
    private void Adopt(string root, string key, string file)
    {
        try
        {
            var hash = key.LastIndexOf('#');
            var letter = LetterOf(root);
            if (hash > 0 && letter is not null)
            {
                foreach (var other in Directory.EnumerateFiles(_dir, "?_" + key[hash..] + ".txt"))
                {
                    var otherLetter = Path.GetFileName(other)[0];
                    if (char.ToUpperInvariant(otherLetter) == char.ToUpperInvariant(letter.Value)
                        || VolumeSerialOf($"{otherLetter}:\\") is { } s && key.EndsWith("#" + s.ToString("X8", System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase))
                    {
                        continue; // 그 글자에 같은 디스크가 아직 있다
                    }

                    MoveList(other, file, $"{otherLetter}:", $"{letter}:");
                    return;
                }
            }

            var legacy = Path.Combine(_dir, LegacyKeyOf(root));
            foreach (var old in new[] { legacy + ".txt" }.Concat(Directory.EnumerateFiles(_dir, Path.GetFileName(legacy) + "-*.txt")))
            {
                if (File.Exists(old) && !Path.GetFileNameWithoutExtension(old).Contains('#', StringComparison.Ordinal) && BelongsHere(old))
                {
                    MoveList(old, file, null, null);
                    return;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 못 가져오면 새로 모은다
        }
    }

    private static char? LetterOf(string root) =>
        root.Length >= 2 && root[1] == ':' && char.IsAsciiLetter(root[0]) && string.Equals(Path.GetPathRoot(root), root, StringComparison.OrdinalIgnoreCase) ? char.ToUpperInvariant(root[0]) : null;

    /// <summary>목록 맨 위 몇 줄(드라이브 맨 위 폴더의 것)이 지금 그 자리에 있나: 80% 넘게 있으면 이 디스크의 목록.</summary>
    private static bool BelongsHere(string list) => SampleHere(list) is { } share && share >= 0.8; // 1.19.2: 맨 위 50줄만 보면 같은 회사 외장하드끼리(맨 위에 같은 설치 파일) 같다고 봤다

    /// <summary>목록과 폴더 기록·변경 기록 위치를 새 이름으로 옮긴다. 글자가 다르면 줄마다 앞 글자를 고친다 (끊긴 곳 기록은 버린다).</summary>
    internal static void MoveList(string from, string to, string? oldDrive, string? newDrive)
    {
        var fromBase = from[..^4];
        var toBase = to[..^4];
        foreach (var ext in new[] { ".txt", ".txt.idx", ".txt.usn" })
        {
            var src = fromBase + ext;
            if (!File.Exists(src))
            {
                continue;
            }

            if (oldDrive is null || ext == ".txt.usn")
            {
                File.Move(src, toBase + ext, overwrite: true);
                continue;
            }

            var temp = toBase + ext + ".move";
            using (var w = new StreamWriter(temp, append: false, new UTF8Encoding(false)))
            {
                foreach (var line in File.ReadLines(src, Encoding.UTF8))
                {
                    w.Write(line.StartsWith(oldDrive, StringComparison.OrdinalIgnoreCase) ? newDrive + line[oldDrive.Length..] : line);
                    w.Write('\n');
                }
            }

            File.Move(temp, toBase + ext, overwrite: true);
            File.Delete(src);
        }

        foreach (var ext in new[] { ".txt.part", ".txt.marks", ".txt.resume" })
        {
            // 끊긴 모으기 기록은 옮기지 않는다 (1.19.2): 글자로만 저장하던 때의 기록은 다른 디스크를 모으다 끊긴 것일 수 있다
            TryDelete(fromBase + ext);
        }
    }

    /// <summary>
    /// Windows의 변경 알림(만들기·지우기·이름 바꾸기)을 받아 바로 반영한다 (사용자 2026-11-21: "생성·삭제 이벤트를 받을 수 있나?").
    /// 네트워크 공유·Google Drive는 알림이 빠지거나 늦을 수 있어, 주기적으로 다시 살살 모으는 것으로 메운다.
    /// </summary>
    private void Watch(string root)
    {
        lock (_gate)
        {
            if (_watchers.ContainsKey(root))
            {
                return;
            }
        }

        try
        {
            var store = StoreFor(root);
            var w = new FileSystemWatcher(root)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite,
            };
            void Added(string path)
            {
                try
                {
                    var info = new FileInfo(path);
                    var isDir = (info.Attributes & FileAttributes.Directory) != 0;
                    store.NoteAdded(new CrawlEntry(path, isDir, isDir ? 0 : info.Length, info.LastWriteTimeUtc));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }

            w.Created += (_, e) => Added(e.FullPath);
            w.Deleted += (_, e) => store.NoteRemoved(e.FullPath);
            w.Changed += (_, e) => store.NoteChanged(e.FullPath); // 덮어쓰기·저장으로 크기만 바뀐 것 (위치만 적는다, 빠르게)
            w.Renamed += (_, e) =>
            {
                try
                {
                    var info = new FileInfo(e.FullPath);
                    var isDir = (info.Attributes & FileAttributes.Directory) != 0;
                    store.NoteRenamed(e.OldFullPath, new CrawlEntry(e.FullPath, isDir, isDir ? 0 : info.Length, info.LastWriteTimeUtc));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    store.NoteRemoved(e.OldFullPath);
                }
            };
            w.Error += (_, _) =>
            {
                store.NoteOverflow();
                MarkDirty(root);
            }; // 알림이 넘치거나 끊기면(SMB·Google Drive에서 생길 수 있다) 곧 다시 모아 메운다
            w.EnableRaisingEvents = true;
            lock (_gate)
            {
                _watchers[root] = w;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or PlatformNotSupportedException)
        {
            // 알림을 지원하지 않는 드라이브: 다시 모으기만으로
        }
    }

    /// <summary>지금 모으고 있는 드라이브 (없으면 null). 한 번에 하나씩 모은다.</summary>
    public CrawlStatus? Current()
    {
        lock (_gate)
        {
            return _status.Values.FirstOrDefault(s => s.Running);
        }
    }

    public CrawlStatus? StatusOf(string drive)
    {
        var root = Root(drive);
        var file = Path.Combine(_dir, KeyFor(root) + ".txt");
        lock (_gate)
        {
            if (_stores.TryGetValue(root, out var store) && !string.Equals(store.FilePath, file, StringComparison.OrdinalIgnoreCase))
            {
                // 다른 디스크가 꽂혔다 (1.19.2): 앞 디스크의 상태(파일 수)를 보이지 않고 곧 새 디스크를 살펴본다 (전에는 1분까지 앞 디스크의 수가 남았다)
                _status.Remove(root);
                _kick.Set();
                return null;
            }

            return _status.TryGetValue(root, out var s) ? s : null;
        }
    }

    public void Start()
    {
        _thread ??= new Thread(Loop) { IsBackground = true, Name = "SlowCrawler", Priority = ThreadPriority.BelowNormal };
        if (!_thread.IsAlive)
        {
            _thread.Start();
        }
    }

    private int _idlePasses;

    /// <summary>
    /// 모을 것이 없어 쉬고 지나간 횟수 (모든 드라이브를 살펴봤는데 시작한 것도, 모으는 중인 것도 없음).
    /// 창 없이 뜬 Foldy(--gather)는 이 값이 늘면 할 일을 다 한 것으로 보고 끝난다.
    /// </summary>
    public int IdlePasses => Volatile.Read(ref _idlePasses);

    private void Loop()
    {
        while (!_cts.IsCancellationRequested)
        {
            var did = false;
            var drives = RefreshDrives();
            did |= CrawlRequested(drives);
            foreach (var d in drives)
            {
                if (_cts.IsCancellationRequested)
                {
                    return;
                }

                var store = StoreFor(d);
                var root = Root(d);
                Watch(root);
                if (IsCrawling(root))
                {
                    continue; // 이 드라이브는 지금 모으는 중
                }

                bool due, onSchedule = false;
                string why;
                var done = store.CompletedUtc;
                var unfinished = HasUnfinished(root); // 모으다 끊긴 것은 주기를 기다리지 않고 이어서 한다 (직접 누를 때만 설정이어도: 사용자가 시작한 것)
                var retryEmpty = false;
                lock (_gate)
                {
                    retryEmpty = !_retriedEmpty.Contains(root);
                }

                retryEmpty = retryEmpty && LooksWronglyEmpty(root, store);
                lock (_gate)
                {
                    if (retryEmpty)
                    {
                        _retriedEmpty.Add(root);
                    }

                    due = unfinished || retryEmpty;
                    why = unfinished ? "끊긴 곳부터 이어서" : retryEmpty ? "목록이 비어 보여 다시" : "";
                    // 저절로 모으지 않는 설정이면 알림이 넘친 것도 표시만 해 둔다 (주기를 다시 켜면 그때 모은다).
                    // 알림이 넘치거나 끊겨도 주기보다 자주 다시 모으지 않는다: 회사 클라우드 드라이브(K:)는 다시 모으기도 1시간 넘게 걸려,
                    // 끊길 때마다 바로 다시 모으면 쉬지 않고 읽게 된다 (2026-11-25, 다 만든 지 7분 만에 다시 시작한 기록).
                    // 알림이 끊긴 드라이브는 주기가 되면 "바뀐 것 없어 보임"으로 건너뛰지 않고 꼭 모은다
                    if (!due && _rescanEvery is { } every)
                    {
                        var last = done is { } dd && _quiet.TryGetValue(root, out var q) && q > dd ? q : done;
                        if (done is null)
                        {
                            due = true;
                            why = "처음";
                        }
                        else if (DateTime.UtcNow - last!.Value >= every)
                        {
                            due = true;
                            onSchedule = !_dirty.Remove(root);
                            why = onSchedule ? "주기" : "주기 (변경 알림이 끊겼음)";
                        }
                    }
                }

                if (onSchedule && LooksQuiet(root, done!.Value))
                {
                    // 남은 공간·맨 위 폴더 시각이 그대로: 이번 정기 색인은 건너뛴다
                    lock (_gate)
                    {
                        _quiet[root] = DateTime.UtcNow;
                    }

                    due = false;
                }

                if (!due && done is not null)
                {
                    // 켠 뒤 한 번: Foldy가 꺼져 있던 동안 바뀐 것을 변경 기록으로 따라잡는다 (바뀐 폴더만 읽어서 C:도 1~2초, 2026-11-28 Store 판).
                    // 직접 누를 때만 모으는 설정이면 하지 않는다
                    bool first;
                    lock (_gate)
                    {
                        first = _rescanEvery is not null && _caughtUp.Add(root);
                    }

                    if (first && JournalMoved(root))
                    {
                        due = true;
                        why = "꺼져 있던 동안 바뀐 것";
                    }
                }

                if (!due)
                {
                    if (StatusOf(d) is null)
                    {
                        Report(new CrawlStatus(Root(d), false, done is null ? 0 : store.Count >= 0 ? store.Count : store.CountLines(), done is not null, done));
                    }

                    continue;
                }

                if (TryStart(d, full: false))
                {
                    did = true;
                    Starting?.Invoke(root, why);
                }
            }

            if (!did && Current() is null)
            {
                Interlocked.Increment(ref _idlePasses);
            }

            if (WaitHandle.WaitAny([_cts.Token.WaitHandle, _kick], did ? TimeSpan.FromSeconds(5) : TimeSpan.FromMinutes(1)) == 0)
            {
                return;
            }
        }
    }

    private IReadOnlyList<string> RefreshDrives()
    {
        var drives = _drives();
        var now = new HashSet<string>(drives.Select(Root), StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            if (!now.SetEquals(_known))
            {
                _known = now;
            }
        }

        return drives;
    }

    /// <summary>
    /// [지금 색인하기]를 누른 드라이브를 누른 순서대로 시작한다. 그사이 뽑힌 드라이브는 넘어간다.
    /// 그 드라이브를 이미 모으는 중이거나 한꺼번에 모으는 드라이브 수가 꽉 찼으면 차례를 기다린다.
    /// </summary>
    private bool CrawlRequested(IReadOnlyList<string> drives)
    {
        var did = false;
        List<string> queue;
        lock (_gate)
        {
            queue = [.. _requested];
        }

        foreach (var next in queue)
        {
            if (_cts.IsCancellationRequested)
            {
                break;
            }

            var ready = drives.Any(d => string.Equals(Root(d), next, StringComparison.OrdinalIgnoreCase));
            if (ready && (IsCrawling(next) || CrawlingCount() >= MaxDrivesAtOnce))
            {
                continue; // 차례를 기다린다
            }

            if (ready)
            {
                Watch(next);
                // 차례 기다림 → 모으는 중: 사이에 빈틈이 없게 상태를 먼저 바꾼 뒤 목록에서 뺀다
                Report(new CrawlStatus(next, true, 0, false, StoreFor(next).CompletedUtc));
            }

            lock (_gate)
            {
                _requested.Remove(next);
                _dirty.Remove(next);
            }

            if (ready)
            {
                if (TryStart(next, full: true))
                {
                    did = true;
                    Starting?.Invoke(next, "직접 누름");
                }
            }
        }

        return did;
    }

    /// <summary>
    /// 한꺼번에 모으는 드라이브 수의 최대. 드라이브끼리는 서로 다른 장치·서버라 같이 모아도 한 곳에 몰리지 않는다
    /// (사용자 2026-11-24: K:를 모으는 동안 M:은 "K: 다음"으로 기다리기만 했다).
    /// </summary>
    public const int MaxDrivesAtOnce = 3;

    private readonly HashSet<string> _crawling = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Thread> _workers = [];

    private bool IsCrawling(string root)
    {
        lock (_gate)
        {
            return _crawling.Contains(Root(root));
        }
    }

    private int CrawlingCount()
    {
        lock (_gate)
        {
            return _crawling.Count;
        }
    }

    /// <summary>드라이브 하나를 따로 스레드에서 모으기 시작한다. 이미 모으는 중이거나 꽉 찼으면 false.</summary>
    private bool TryStart(string drive, bool full)
    {
        var root = Root(drive);
        Thread t;
        lock (_gate)
        {
            if (_crawling.Contains(root) || _crawling.Count >= MaxDrivesAtOnce || _cts.IsCancellationRequested)
            {
                return false;
            }

            _crawling.Add(root);
            t = new Thread(() =>
            {
                try
                {
                    CrawlOnce(drive, _cts.Token, full);
                }
                finally
                {
                    lock (_gate)
                    {
                        _crawling.Remove(root);
                    }

                    try
                    {
                        _kick.Set(); // 기다리던 드라이브가 있으면 바로 시작
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                }
            })
            { IsBackground = true, Name = "SlowCrawler " + root, Priority = ThreadPriority.BelowNormal };
            _workers.RemoveAll(w => !w.IsAlive);
            _workers.Add(t);
        }

        t.Start();
        return true;
    }

    /// <summary>폴더 하나의 기록: 그때의 수정 시각, 목록 파일 안 위치, 연속으로 안 바뀐 횟수.</summary>
    private sealed record DirMark(long MTime, long Offset, int Length, int Unchanged);

    /// <summary>
    /// 지난번 모은 것과 비교한 이번 결과 (시험·진단용).
    /// Listed: 목록을 새로 읽은 폴더, Reused: 지난 목록을 그대로 쓴 폴더, Skipped: 그중 드라이브에 아무것도 묻지 않은 폴더(위 폴더 목록에 딸려 온 시각으로 판단),
    /// Resumed: 끊긴 곳부터 이어서 했나, TrustTimes: 이 드라이브의 폴더 시각을 믿었나.
    /// </summary>
    public sealed record PassStats(long Found, int Listed, int Reused, int Skipped, bool Resumed = false, bool TrustTimes = true, bool Journal = false);

    /// <summary>마지막으로 모은 결과 (시험·진단용).</summary>
    public PassStats? LastPass { get; private set; }

    /// <summary>모으던 중 끊긴 곳을 이만큼 지나기 전이면 이어서 한다. 더 오래되면 처음부터.</summary>
    public static TimeSpan ResumeWithin { get; set; } = TimeSpan.FromDays(7);

    /// <summary>모으는 동안 끊긴 곳을 이 간격마다 남긴다 (Foldy가 갑자기 꺼져도 여기서부터).</summary>
    public static TimeSpan CheckpointEvery { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// 남은 공간·맨 위 폴더 시각이 그대로면 정기 색인을 건너뛰지만, 마지막으로 다 모은 뒤 이만큼 지나면 그래도 모은다
    /// (이름만 바뀐 것은 이 신호로 알 수 없어서).
    /// </summary>
    public static TimeSpan QuietAtMost { get; set; } = TimeSpan.FromHours(6);

    /// <summary>
    /// 다 읽었는데 하나도 없을 때 알리는 오류 (<see cref="CrawlStatus.Error"/>). 화면은 이것을 보고 "읽지 못했어요"라고 쉬운 말로 알린다.
    /// </summary>
    public const string NothingReadable = "nothing-readable";

    /// <summary>모으는 사이 같은 글자에 다른 디스크가 꽂혔을 때의 오류 (1.18.1). 곧 새 디스크를 처음부터 모은다.</summary>
    public const string DriveChanged = "drive-changed";

    /// <summary>드라이브에서 쓰고 있는 공간이 이보다 많은데 하나도 못 읽으면 문제로 본다.</summary>
    internal const long NothingFoundBytes = 64L * 1024 * 1024;

    /// <summary>드라이브에서 쓰고 있는 공간 (시험에서 바꾼다). 알 수 없으면 0.</summary>
    internal Func<string, long> UsedSpaceOf { get; set; } = DefaultUsedSpace;

    private static long DefaultUsedSpace(string root)
    {
        try
        {
            var d = new DriveInfo(root);
            return d.TotalSize - d.TotalFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 0;
        }
    }

    /// <summary>드라이브 전체(예: "K:\\")인가 (시험에서 바꾼다: 시험은 임시 폴더를 드라이브처럼 쓴다).</summary>
    internal Func<string, bool> IsWholeDrive { get; set; } = root => string.Equals(Path.GetPathRoot(root), root, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// NTFS 변경 기록으로 바뀐 폴더만 다시 읽어 볼 드라이브인가 (<see cref="UsnChanges"/>). 이 PC에 바로 꽂힌 드라이브 전체만.
    /// 변경 기록이 없는 드라이브(FAT·exFAT·네트워크)는 물어봐도 없다고 나와 평소처럼 모은다. 시험에서 바꾼다.
    /// </summary>
    internal Func<string, bool> UseJournal { get; set; }

    /// <summary>
    /// 가까운 드라이브의 처음 목록을 같이 읽는 폴더 수 (1.18.0). 드라이브 전체만: USB·SD는 4개(2026-11-24 SD 카드 1개 9.7초 → 4개 4.5초),
    /// 디스크는 CPU 수까지 8개. 일꾼 스레드마다 다른 프로그램에 비켜 주며(<see cref="GiveWay"/>) 읽는다. 시험에서 바꾼다.
    /// </summary>
    internal Func<string, int> NearWidth { get; set; } = DefaultNearWidth;

    private int NearWidthOf(string root) => Math.Clamp(NearWidth(root), 1, MaxWidth);

    private static int DefaultNearWidth(string root)
    {
        try
        {
            if (!string.Equals(Path.GetPathRoot(root), root, StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            return new DriveInfo(root).DriveType == DriveType.Removable ? 4 : Math.Clamp(Environment.ProcessorCount, 2, 8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 1;
        }
    }

    /// <summary>
    /// 가까운 드라이브를 같이 읽는 일꾼 스레드들. 스레드마다 처음 한 번 비켜 주기(디스크 순서 맨 뒤)를 켜고 끝날 때까지 둔다
    /// (폴더마다 켰다 끄면 그때마다 CPU 순서가 잠깐 낮아진다, <see cref="GiveWay"/>).
    /// </summary>
    private sealed class NearPool : IDisposable
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(Func<Fetched> Work, TaskCompletionSource<Fetched> Done)> _jobs = [];
        private readonly Thread[] _threads;

        public NearPool(int width)
        {
            _threads = new Thread[width];
            for (var i = 0; i < width; i++)
            {
                _threads[i] = new Thread(() => GiveWay.Run(Work)) { IsBackground = true, Name = "SlowCrawler near", Priority = ThreadPriority.BelowNormal };
                _threads[i].Start();
            }
        }

        public Task<Fetched> Run(Func<Fetched> work)
        {
            var done = new TaskCompletionSource<Fetched>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                _jobs.Add((work, done));
            }
            catch (InvalidOperationException)
            {
                done.SetCanceled();
            }

            return done.Task;
        }

        private void Work()
        {
            foreach (var (work, done) in _jobs.GetConsumingEnumerable())
            {
                try
                {
                    done.SetResult(work());
                }
#pragma warning disable CA1031 // 읽다 난 뜻밖의 오류는 모으는 쪽으로 넘긴다
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    done.SetException(ex);
                }
            }
        }

        public void Dispose()
        {
            _jobs.CompleteAdding();
            while (_jobs.TryTake(out var left))
            {
                left.Done.TrySetCanceled();
            }

            foreach (var t in _threads)
            {
                t.Join(TimeSpan.FromSeconds(5));
            }

            _jobs.Dispose();
        }
    }

    private static UsnChanges.Mark? LoadUsn(string path)
    {
        try
        {
            var parts = File.Exists(path) ? File.ReadAllText(path).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
            return parts.Length == 2
                && ulong.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
                && long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var usn)
                ? new UsnChanges.Mark(id, usn) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void SaveUsn(string path, UsnChanges.Mark m)
    {
        try
        {
            File.WriteAllText(path, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{m.JournalId} {m.NextUsn}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// 지난번 다 모은 뒤로 이 드라이브에 바뀐 것이 있나 (변경 기록의 위치만 비교해서 싸다). 기록을 쓰지 않는 드라이브면 false.
    /// </summary>
    private bool JournalMoved(string root)
    {
        if (!UseJournal(root) || LoadUsn(StoreFor(root).FilePath + ".usn") is not { } since)
        {
            return false;
        }

        return UsnChanges.Now(root) is { } now && (now.JournalId != since.JournalId || now.NextUsn != since.NextUsn);
    }

    // 이번에 켠 뒤 "꺼져 있던 동안 바뀐 것"을 이미 따라잡은 드라이브 (그다음은 변경 알림이 바로 반영한다)
    private readonly HashSet<string> _caughtUp = new(StringComparer.OrdinalIgnoreCase);

    // 목록이 비어 있는데 드라이브에는 파일이 있는 경우 한 번만 곧바로 다시 모아 본다 (계속 실패해도 드라이브를 두드리지 않게)
    private readonly HashSet<string> _retriedEmpty = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>다 모은 목록이 0개인데 드라이브에는 파일이 있다 (1.8.0까지 회사 클라우드 드라이브 같은 클라우드 드라이브에서 생겼다).</summary>
    private bool LooksWronglyEmpty(string root, CrawlStore store) =>
        store.Exists && (store.Count >= 0 ? store.Count : store.CountLines()) == 0 && IsWholeDrive(root) && UsedSpaceOf(root) > NothingFoundBytes;

    /// <summary>드라이브의 남은 공간 (시험에서 바꾼다). null이면 알 수 없음 → 건너뛰지 않는다.</summary>
    internal Func<string, long?> FreeSpaceOf { get; set; } = DefaultFreeSpace;

    /// <summary>
    /// 이 드라이브의 폴더 시각을 믿을 수 있나 (스스로 시험한 결과).
    /// 다시 모을 때 하위 폴더가 있는 폴더는 늘 목록을 새로 읽으므로, 그때 "시각은 그대로인데 안 목록이 바뀐" 폴더를 센다.
    /// 그런 폴더가 3개 넘고 10%를 넘으면 믿지 않고 전부 읽는다 (FAT의 2초 시각 단위 같은 우연은 넘어가게).
    /// </summary>
    internal static bool TimesTrusted(long checks, long misses) => misses < 3 || misses * 10 <= checks;

    /// <summary>
    /// 드라이브 하나를 끝까지 모은다 (시험에서도 쓴다). 취소되거나 드라이브가 끊기면 모은 데까지 남겨 두고, 다음에 거기서부터 이어서 한다
    /// (사용자 2026-11-23: K:처럼 크고 느린 드라이브는 Foldy를 끄거나 업데이트하면 처음부터 다시 해서 끝을 못 봤다). 그동안 찾기는 예전 목록 + 모은 데까지로.
    /// <para>부하는 적게, 그래도 빨리 (사용자 2026-11-21, 2026-11-23):</para>
    /// <list type="bullet">
    /// <item>폴더 목록은 한 번에 크게(64KB) 받아 오고 파일을 하나씩 열지 않는다. 요청은 한 번에 하나만.</item>
    /// <item>속도 조절(TCP처럼): 폴더를 읽은 시간을 평소와 비교해, 평소처럼 빠르면 쉬는 비율을 조금씩 줄이고(빨리), 느려지면 바로 두 배로(살살).</item>
    /// <item>다시 모을 때, 하위 폴더가 있는 폴더는 목록을 새로 읽는다.
    /// 하위 폴더가 없는 끝 폴더는 그 폴더의 수정 시각만 묻고(목록보다 훨씬 가볍다), 지난번과 같으면 지난 목록을 쓴다.
    /// 위 폴더 목록에 딸려 오는 시각은 쓰지 않는다: NTFS(네트워크 드라이브 뒤의 서버 포함)는 위 폴더에 적힌 하위 폴더 시각을 늦게 고쳐서 바뀐 것을 놓친다(CI 실측)
    /// (폴더 시각은 바로 안의 것이 생기거나 지워지거나 이름이 바뀔 때만 바뀌므로, 하위 폴더 통째 건너뛰기는 하지 않는다).
    /// 노트북 SD카드 실측: 폴더 21,130개 중 하위 폴더가 있는 9,947개만 읽으면 된다.</item>
    /// <item>폴더 시각을 믿을 수 없는 드라이브(<see cref="TimesTrusted"/>, <see cref="AlwaysReadAll"/>)는 늘 모든 폴더를 읽는다.</item>
    /// <item>최근에 바뀐 폴더부터 읽어, 바뀐 것이 찾기에 먼저 나온다.</item>
    /// </list>
    /// </summary>
    /// <param name="full">지난 목록을 쓰지 않고 모든 폴더를 다시 읽는다.</param>
    public long CrawlOnce(string drive, CancellationToken ct, bool full = false)
    {
        if (!IsNear(Root(drive)))
        {
            return Crawl(drive, full, near: false, ct);
        }

        long found = 0;
        GiveWay.Run(() => found = Crawl(drive, full, near: true, ct));
        return found;
    }

    private long Crawl(string drive, bool full, bool near, CancellationToken ct)
    {
        var root = Root(drive);
        var store = StoreFor(root);
        var deltaMark = store.DeltaMark(); // 이 뒤에 알려 온 변화는 새 목록에 없을 수 있어 남긴다
        var temp = store.FilePath + ".part";
        var idxPath = store.FilePath + ".idx";
        var idxTemp = idxPath + ".part";
        var marksPath = store.FilePath + ".marks";
        var resumePath = store.FilePath + ".resume";
        var ix = LoadIndex(idxPath);
        var old = ix.Marks;
        var trusted = TimesTrusted(ix.Checks, ix.Misses);
        var readAll = full || old.Count == 0 || !trusted || AlwaysReadAll?.Invoke(root) == true;
        var ck = LoadCheckpoint(resumePath);
        if (ck is not null && !CanResume(ck, readAll, temp, marksPath))
        {
            ck = null;
        }

        if (ck is not null)
        {
            readAll = ck.ReadAll;
        }

        // NTFS 변경 기록(관리자 없이): 지난번 다 모은 뒤로 안이 바뀐 폴더만 다시 읽고, 나머지는 지난 목록을 그대로 쓴다 (2026-11-28, Store 판).
        // 이번 위치는 모으기 전에 잡는다: 모으는 동안 바뀐 것은 다음번에 또 나온다. 이어서 하는 것은 앞서 읽은 폴더가 이 위치보다 옛것이라 남기지 않는다
        var usnPath = store.FilePath + ".usn";
        var usnStart = ck is null && UseJournal(root) ? UsnChanges.Now(root) : null;
        HashSet<string>? changed = null;
        if (usnStart is not null && !readAll && old.Count > 0 && LoadUsn(usnPath) is { } since)
        {
            changed = UsnChanges.ChangedFolders(root, since, out _);
        }

        Func<string, bool>? journalSame = changed is null ? null : d => !changed.Contains(d);
        store.SkipPart = journalSame is not null; // 다시 쓰는 .part는 지난 목록과 거의 같다: 찾기는 다 모은 목록(메모리 색인)으로
        var pass = ck?.Pass ?? ix.Pass + 1;
        long found = ck?.Found ?? 0, checks = ck?.Checks ?? 0, misses = ck?.Misses ?? 0;
        int listed = ck?.Listed ?? 0, reused = ck?.Reused ?? 0, skipped = ck?.Skipped ?? 0;

        var resumed = ck is not null;
        Report(new CrawlStatus(root, true, found, false, store.CompletedUtc) { Resumed = resumed });
        // 가까운 드라이브의 처음 목록(전부 읽기)은 폴더 여럿을 같이 읽는다 (1.18.0: 노트북 C: 8개 19초, 하나씩 47초). 다시 모을 때는 하나씩
        var pace = new CrawlPace(near, IsNetwork(root) ? MinNetworkPause : MinPause, near && readAll ? NearWidthOf(root) : 1);
        using var nearPool = near && readAll && NearWidthOf(root) > 1 ? new NearPool(NearWidthOf(root)) : null;
        var preferred = PreferFirst?.Invoke() ?? [];

        var running = Stopwatch.StartNew();
        var rested = TimeSpan.Zero;
        var foundAtStart = found;
        var foldersAtStart = listed + reused;
        // 진행률의 기준: 지난번 다 모은 파일 수, 없으면 (가까운 드라이브 전체일 때) 사용 용량
        long lastCount = old.Count > 0 && store.Exists ? (store.Count >= 0 ? store.Count : store.CountLines()) : 0;
        long used = lastCount == 0 && near && IsWholeDrive(root) ? UsedSpaceOf(root) : 0;
        long bytes = 0;
        int? PercentNow() => lastCount > 0 ? (int)Math.Min(990, found * 1000 / lastCount) : used > 0 ? (int)Math.Min(990, bytes * 1000 / used) : null;

        void Breathe(TimeSpan batch, int folders, TimeSpan perAsk)
        {
            var pause = pace.After(batch, folders, perAsk);
            if (pause > TimeSpan.Zero)
            {
                var slept = Stopwatch.StartNew();
                try
                {
                    if (ct.WaitHandle.WaitOne(pause))
                    {
                        ct.ThrowIfCancellationRequested();
                    }
                }
                finally
                {
                    rested += slept.Elapsed;
                }

                pace.Slept(slept.Elapsed);
            }
        }

        CrawlSpeed SpeedNow()
        {
            var min = Math.Max(running.Elapsed.TotalMinutes, 1.0 / 60);
            return new CrawlSpeed((found - foundAtStart) / min, listed + reused - foldersAtStart, pace.AskMs, pace.Width, rested / running.Elapsed, pace.Tried);
        }

        try
        {
            FileStream? oldData = old.Count > 0 && store.Exists ? new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete) : null;
            try
            {
                var marks = new Dictionary<string, DirMark>(StringComparer.OrdinalIgnoreCase);
                var stack = new Stack<(string Dir, long Time)>();
                FileStream data;
                StreamWriter marksOut;
                if (ck is not null)
                {
                    // 이어서: 마지막으로 남긴 곳 뒤에 반쯤 쓴 것은 잘라 낸다
                    data = new FileStream(temp, FileMode.Open, FileAccess.Write, FileShare.Read);
                    data.SetLength(ck.DataLength);
                    data.Seek(0, SeekOrigin.End);
                    using (var mf = new FileStream(marksPath, FileMode.Open, FileAccess.Write, FileShare.Read))
                    {
                        mf.SetLength(ck.MarksLength);
                    }

                    foreach (var line in File.ReadLines(marksPath, Encoding.UTF8))
                    {
                        if (ParseMark(line) is { } pm)
                        {
                            marks[pm.Dir] = pm.Mark;
                        }
                    }

                    marksOut = new StreamWriter(new FileStream(marksPath, FileMode.Append, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
                    for (var i = ck.Stack.Count - 1; i >= 0; i--)
                    {
                        stack.Push(ck.Stack[i]);
                    }
                }
                else
                {
                    data = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.Read);
                    marksOut = new StreamWriter(new FileStream(marksPath, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
                    stack.Push((root, 0));
                }

                // 읽고 있지만 아직 기록하지 않은 폴더들 (끊기면 다시 쌓아 다음에 이어서 한다)
                List<(string Dir, long Time)> pending = [];
                void SaveProgress()
                {
                    data.Flush(flushToDisk: true);
                    marksOut.Flush();
                    // 읽는 중인 폴더도 아직 안 남겼으니 맨 위에 넣어 둔다 (다음에 그것부터)
                    SaveCheckpoint(resumePath, new Checkpoint(pass, readAll, found, data.Length, marksOut.BaseStream.Length, checks, misses, listed, reused, skipped, DateTime.UtcNow, [.. pending, .. stack]));
                }

                var reading = new List<(FetchJob Job, Task<Fetched> Task)>();
                try
                {
                    var lastReport = Stopwatch.StartNew();
                    var lastSave = Stopwatch.StartNew();
                    var window = Stopwatch.StartNew();
                    int done = 0, asked = 0;
                    var askedTime = TimeSpan.Zero;
                    while (stack.Count > 0 || reading.Count > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (reading.Count == 0 && ShouldPause?.Invoke() == true)
                        {
                            // 복사 같은 작업 중엔 쉰다. 화면에 "작업이 끝나면 이어서 해요"라고 보이게 알린다
                            Report(new CrawlStatus(root, true, found, false, store.CompletedUtc) { Paused = true, Resumed = resumed });
                            while (ShouldPause?.Invoke() == true)
                            {
                                if (ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(2)))
                                {
                                    ct.ThrowIfCancellationRequested();
                                }
                            }

                            Report(new CrawlStatus(root, true, found, false, store.CompletedUtc) { Resumed = resumed });
                            window.Restart();
                        }

                        // 자리가 비는 대로 다음 폴더를 읽기 시작한다: 묶음이 다 끝나기를 기다리면 느린 폴더 하나 때문에 나머지 자리가 논다
                        while (reading.Count < pace.Width && stack.Count > 0 && (reading.Count == 0 || ShouldPause?.Invoke() != true))
                        {
                            var p = stack.Pop();
                            var before = old.TryGetValue(p.Dir, out var o) ? o : null;
                            var job = new FetchJob(p.Dir, p.Time, before, before is not null && oldData is not null ? ReadBlock(oldData, before) : null);
                            pending.Add(p);

                            // 하나씩 읽을 때는 이 스레드에서 (가까운 드라이브는 이 스레드가 남에게 비켜 주며 읽는다).
                            // 같이 읽을 때는 폴더마다 제 스레드: 기다리는 읽기 16개가 공용 스레드를 차지하면 Windows가 스레드를 천천히 늘려 재는 값이 틀어진다
                            reading.Add((job, pace.Width == 1 && reading.Count == 0 ? Task.FromResult(Fetch(job, root, readAll, journalSame))
                                : nearPool is not null ? nearPool.Run(() => Fetch(job, root, readAll, journalSame)) // 가까운 드라이브: 비켜 주는 일꾼 스레드에서
                                : Task.Factory.StartNew(() => Fetch(job, root, readAll, journalSame), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
                        }

                        // 다 읽은 것이 있으면 먼저 기록한다 (끊으라는 말이 와도 읽은 것은 남긴다). 기다리는 동안 끊으면 읽는 중인 폴더는 다시 쌓아 다음에 읽는다
                        var at = reading.FindIndex(x => x.Task.IsCompleted);
                        if (at < 0)
                        {
                            at = Task.WaitAny(reading.Select(x => x.Task).ToArray(), ct);
                        }
                        var (doneJob, task) = reading[at];
                        reading.RemoveAt(at);
                        pending.RemoveAll(x => x.Dir == doneJob.Dir);
                        var got = task.Result;
                        var results = new[] { got };
                        var jobs = new[] { doneJob };

                        // 여기서부터 이 폴더를 다 기록할 때까지는 끊기지 않는다 (남기는 기록이 늘 맞게)
                        if (got.RootError is { } rootError)
                        {
                            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(rootError).Throw();
                        }

                        var newChildren = new List<(string Dir, long Time)>();
                        for (var i = 0; i < results.Length; i++)
                        {
                            var r = results[i];
                            var job = jobs[i];
                            var unchanged = 0;
                            if (r.Reused)
                            {
                                unchanged = job.Before!.Unchanged + 1;
                                reused++;
                                skipped++;
                                found += CountLines(r.Block);
                                newChildren.AddRange(r.Children); // 변경 기록으로 그대로 쓴 폴더는 지난 목록의 하위 폴더로 내려간다 (끝 폴더는 없음)
                            }
                            else
                            {
                                asked++;
                                askedTime += r.Took;
                                listed++;
                                found += r.Count;
                                bytes += r.Bytes;
                                if (r.Ok && r.SameTime && job.OldBlock is not null)
                                {
                                    // 스스로 시험: 시각은 그대로인데 안 목록이 바뀌었나
                                    checks++;
                                    if (!r.SameNames)
                                    {
                                        misses++;
                                    }

                                    unchanged = r.SameNames ? job.Before!.Unchanged + 1 : 0;
                                }

                                newChildren.AddRange(r.Children);
                            }

                            var offset = data.Position;
                            data.Write(r.Block);
                            var mark = new DirMark(r.MTime, offset, r.Block.Length, unchanged);
                            marks[job.Dir] = mark;
                            marksOut.WriteLine(FormatMark(job.Dir, mark));
                        }

                        // 자주 쓰는 폴더로 가는 길은 맨 먼저, 그다음 최근에 바뀐 폴더: 나중에 쌓은 것이 먼저 나온다
                        foreach (var c in newChildren
                            .OrderBy(c => preferred.Count > 0 && LeadsTo(c.Dir, preferred))
                            .ThenByDescending(c => old.TryGetValue(c.Dir, out var m) ? m.Unchanged : -1))
                        {
                            stack.Push(c);
                        }

                        done++;
                        if (lastReport.Elapsed > TimeSpan.FromSeconds(1))
                        {
                            data.Flush(); // 모으는 중에도 찾을 수 있게
                            Report(new CrawlStatus(root, true, found, false, store.CompletedUtc) { Speed = SpeedNow(), Resumed = resumed, Permille = PercentNow() });
                            lastReport.Restart();
                        }

                        if (lastSave.Elapsed > CheckpointEvery)
                        {
                            SaveProgress();
                            lastSave.Restart();
                        }

                        // 같이 읽는 수만큼 끝날 때마다 빠르기를 고른다: 그동안 걸린 시간(쉰 시간 빼고) ÷ 끝난 폴더 수가 폴더 하나에 든 실제 시간
                        if (done >= pace.Width || (stack.Count == 0 && reading.Count == 0))
                        {
                            Breathe(window.Elapsed, done, asked == 0 ? TimeSpan.Zero : askedTime / asked);
                            window.Restart();
                            (done, asked, askedTime) = (0, 0, TimeSpan.Zero);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    for (var i = pending.Count - 1; i >= 0; i--)
                    {
                        stack.Push(pending[i]);
                    }

                    pending = [];
                    SaveProgress();
                    throw;
                }
                finally
                {
                    marksOut.Dispose();
                    data.Dispose();
                }

                oldData?.Dispose();
                oldData = null;
                if (found == 0 && IsWholeDrive(root) && UsedSpaceOf(root) > NothingFoundBytes)
                {
                    // 드라이브에 파일이 있는데 하나도 못 읽었다: "완료 · 0개" 대신 문제로 알리고, 예전 목록은 그대로 둔다
                    TryDelete(temp);
                    TryDelete(marksPath);
                    TryDelete(resumePath);
                    throw new IOException(NothingReadable);
                }

                var (tc, tm) = (ix.Checks + checks, ix.Misses + misses);
                if (tc > 2000)
                {
                    // 오래된 시험 결과는 반씩 잊는다 (드라이브가 바뀌면 다시 믿을 수도 있게)
                    (tc, tm) = (tc / 2, tm / 2);
                }

                if (!string.Equals(KeyOf(root), Path.GetFileNameWithoutExtension(store.FilePath), StringComparison.OrdinalIgnoreCase))
                {
                    // 모으는 사이 디스크를 갈아 끼웠다: 두 디스크가 섞였을 수 있어 남기지 않는다 (새 디스크는 다음에 처음부터)
                    TryDelete(temp);
                    TryDelete(marksPath);
                    TryDelete(resumePath);
                    throw new IOException(DriveChanged);
                }

                SaveIndex(idxTemp, new IndexFile(pass, marks, tc, tm, Signal(root)));
                store.Replace(temp, found, deltaMark);
                File.Move(idxTemp, idxPath, overwrite: true);
                TryDelete(marksPath);
                TryDelete(resumePath);
                if (usnStart is { } journalMark)
                {
                    SaveUsn(usnPath, journalMark);
                }
                else
                {
                    TryDelete(usnPath);
                }
                trusted = TimesTrusted(tc, tm);
            }
            finally
            {
                oldData?.Dispose();
            }

            store.SkipPart = false;
            LastPass = new PassStats(found, listed, reused, skipped, ck is not null, trusted, changed is not null);
            Report(new CrawlStatus(root, false, found, true, DateTime.UtcNow));
            return found;
        }
        catch (OperationCanceledException)
        {
            // 모은 데까지(.part)와 끊긴 곳(.resume)은 남긴다: 다음에 이어서 한다
            store.SkipPart = false;
            TryDelete(idxTemp);
            Report(new CrawlStatus(root, false, store.Count, store.Exists, store.CompletedUtc));
            return found;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 드라이브가 끊긴 경우 등: 마지막으로 남긴 곳부터 다음에 이어서 한다
            store.SkipPart = false;
            TryDelete(idxTemp);
            Report(new CrawlStatus(root, false, store.Count, store.Exists, store.CompletedUtc, ex.Message));
            return found;
        }
    }

    /// <summary>끊긴 곳에서 이어서 해도 되나: 너무 오래되지 않았고, 남긴 파일이 기록한 길이만큼 있고, 전부 다시 읽기를 바랄 때는 그때도 전부 읽던 중이어야.</summary>
    private static bool CanResume(Checkpoint ck, bool readAll, string temp, string marksPath)
    {
        try
        {
            return DateTime.UtcNow - ck.SavedUtc <= ResumeWithin
                && (!readAll || ck.ReadAll)
                && File.Exists(temp) && new FileInfo(temp).Length >= ck.DataLength
                && File.Exists(marksPath) && new FileInfo(marksPath).Length >= ck.MarksLength;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>이 드라이브를 모으다 끊긴 곳이 남아 있나 (Foldy를 켜면 주기를 기다리지 않고 이어서 한다).</summary>
    public bool HasUnfinished(string drive) => File.Exists(StoreFor(drive).FilePath + ".resume");

    private sealed record FetchJob(string Dir, long Time, DirMark? Before, byte[]? OldBlock);

    /// <summary>폴더 하나를 읽은 결과 (여러 폴더를 같이 읽고, 기록은 차례대로 한다).</summary>
    private sealed class Fetched
    {
        public long MTime { get; set; }

        public byte[] Block { get; set; } = [];

        public bool Reused { get; set; }

        public bool Ok { get; set; } = true;

        public bool SameTime { get; set; }

        public bool SameNames { get; set; }

        public long Count { get; set; }

        public long Bytes { get; set; }

        public TimeSpan Took { get; set; }

        public List<(string Dir, long Time)> Children { get; } = [];

        public Exception? RootError { get; set; }
    }

    /// <summary>폴더 하나: 시각을 보고 그대로인 끝 폴더면 지난 목록을, 아니면 목록을 새로 읽는다. 여러 스레드에서 같이 불린다(공유하는 것을 건드리지 않는다).</summary>
    private static Fetched Fetch(FetchJob job, string root, bool readAll, Func<string, bool>? journalSame = null)
    {
        var r = new Fetched();
        var sw = Stopwatch.StartNew();
        if (journalSame is not null && job.Before is not null && job.OldBlock is not null && journalSame(job.Dir))
        {
            // 변경 기록에 이 폴더 안의 일이 없다: 드라이브에 묻지 않고 지난 목록을 쓰고, 하위 폴더도 지난 목록에서 내려간다
            r.MTime = job.Before.MTime;
            r.SameTime = true;
            r.Block = job.OldBlock;
            r.Reused = true;
            foreach (var line in Encoding.UTF8.GetString(job.OldBlock).Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (CrawlStore.Parse(line.TrimEnd('\r')) is { IsFolder: true } e)
                {
                    r.Children.Add((e.Path, e.ModifiedUtc.Ticks));
                }
            }

            return r;
        }

        // 폴더 자신의 시각을 본다. 위 폴더 목록에 적힌 시각은 NTFS에서 늦게 고쳐져서, 그것을 기록하면 다음에 거의 모든 폴더를 다시 읽게 된다(CI 확인).
        // 목록을 안 읽어도 될 수 있는 끝 폴더만 시각을 따로 묻고, 나머지는 목록의 "." 줄에 딸려 오는 것을 쓴다
        // (Google Drive는 한 번 묻는 데 0.7ms. 2026-11-24 D:·G:·C: 11,681개 폴더에서 "." 시각이 따로 물은 시각과 모두 같음)
        if (!readAll && job.Dir != root && job.Before is not null && job.OldBlock is not null && !HasFolder(job.OldBlock))
        {
            r.MTime = DirTime(job.Dir);
            if (r.MTime != 0 && r.MTime == job.Before.MTime)
            {
                // 끝 폴더, 시각 그대로: 지난 목록을 쓴다
                r.SameTime = true;
                r.Block = job.OldBlock;
                r.Reused = true;
                return r;
            }
        }

        List<CrawlEntry> entries;
        try
        {
            entries = List(job.Dir, out var time);
            r.MTime = time;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (job.Dir == root)
            {
                r.RootError = ex;
                return r;
            }

            entries = [];
            r.Ok = false;
        }

        r.MTime = r.MTime != 0 ? r.MTime : DirTime(job.Dir); // 드라이브 맨 위에는 "."이 없다
        r.SameTime = job.Before is not null && r.MTime != 0 && r.MTime == job.Before.MTime;
        r.Took = sw.Elapsed;
        var sb = new StringBuilder();
        foreach (var e in entries)
        {
            sb.Append(CrawlStore.Format(e)).Append('\n');
            r.Count++;
            r.Bytes += e.IsFolder ? 0 : e.Size;
            if (e.IsFolder)
            {
                r.Children.Add((e.Path, e.ModifiedUtc.Ticks));
            }
        }

        r.Block = Encoding.UTF8.GetBytes(sb.ToString());
        if (r.Ok && r.SameTime && job.OldBlock is not null)
        {
            r.SameNames = SameNames(job.OldBlock, entries);
        }

        return r;
    }

    /// <summary>이 폴더가 먼저 모을 폴더이거나 그리로 가는 길인가.</summary>
    private static bool LeadsTo(string dir, IReadOnlyList<string> preferred)
    {
        foreach (var p in preferred)
        {
            if (p.Length >= dir.Length && p.StartsWith(dir, StringComparison.OrdinalIgnoreCase)
                && (p.Length == dir.Length || p[dir.Length] == '\\' || dir.EndsWith('\\')))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasFolder(byte[] block)
    {
        foreach (var line in Encoding.UTF8.GetString(block).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (CrawlStore.Parse(line.TrimEnd('\r')) is { IsFolder: true })
            {
                return true;
            }
        }

        return false;
    }

    private static int CountLines(byte[] block)
    {
        var n = 0;
        foreach (var b in block)
        {
            if (b == (byte)'\n')
            {
                n++;
            }
        }

        return n;
    }

    private static bool SameNames(byte[] oldBlock, List<CrawlEntry> now)
    {
        var before = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in Encoding.UTF8.GetString(oldBlock).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (CrawlStore.Parse(line.TrimEnd('\r')) is { } e)
            {
                before.Add(e.Path);
            }
        }

        return before.Count == now.Count && now.All(e => before.Contains(e.Path));
    }

    private static long DirTime(string dir)
    {
        try
        {
            return Directory.GetLastWriteTimeUtc(dir).Ticks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 0;
        }
    }

    private static byte[] ReadBlock(FileStream f, DirMark m)
    {
        var buf = new byte[m.Length];
        f.Seek(m.Offset, SeekOrigin.Begin);
        f.ReadExactly(buf);
        return buf;
    }

    private static long? DefaultFreeSpace(string root)
    {
        try
        {
            return new DriveInfo(root).TotalFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// 싼 변경 신호: 남은 공간과 맨 위 폴더 시각. 알 수 없으면 null.
    /// 남은 공간이 1PB가 넘으면 진짜가 아니라 늘 같은 가짜 값이다(네이버웍스 드라이브는 1EB): 바뀌었는지 알 수 없으므로 null.
    /// </summary>
    private long[]? Signal(string root)
    {
        var free = FreeSpaceOf(root);
        var t = DirTime(root);
        return free is { } f and < 1L << 50 && t != 0 ? [f, t] : null;
    }

    /// <summary>
    /// 정기 색인 때가 됐어도 남은 공간과 맨 위 폴더 시각이 다 모은 때와 같으면 이번은 건너뛴다 (드라이브를 거의 읽지 않는다).
    /// 이 신호로는 이름만 바뀐 것을 알 수 없으므로 <see cref="QuietAtMost"/>가 지나면 그래도 모은다.
    /// </summary>
    private bool LooksQuiet(string root, DateTime done)
    {
        if (DateTime.UtcNow - done >= QuietAtMost)
        {
            return false;
        }

        var saved = LoadIndex(StoreFor(root).FilePath + ".idx").Signal;
        return saved is not null && Signal(root) is { } now && saved.AsSpan().SequenceEqual(now);
    }

    private sealed record IndexFile(int Pass, Dictionary<string, DirMark> Marks, long Checks, long Misses, long[]? Signal);

    private static IndexFile LoadIndex(string path)
    {
        var marks = new Dictionary<string, DirMark>(StringComparer.OrdinalIgnoreCase);
        var pass = 0;
        long checks = 0, misses = 0;
        long[]? signal = null;
        try
        {
            if (!File.Exists(path))
            {
                return new IndexFile(0, marks, 0, 0, null);
            }

            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                if (line.StartsWith('#'))
                {
                    var p = line.Split(' ');
                    switch (p[0])
                    {
                        case "#pass" when p.Length == 2:
                            _ = int.TryParse(p[1], out pass);
                            break;
                        case "#trust" when p.Length == 3:
                            _ = long.TryParse(p[1], out checks);
                            _ = long.TryParse(p[2], out misses);
                            break;
                        case "#sig" when p.Length == 3 && long.TryParse(p[1], out var a) && long.TryParse(p[2], out var b):
                            signal = [a, b];
                            break;
                    }

                    continue;
                }

                if (ParseMark(line) is { } pm)
                {
                    marks[pm.Dir] = pm.Mark;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            marks.Clear();
        }

        return new IndexFile(pass, marks, checks, misses, signal);
    }

    private static string FormatMark(string dir, DirMark m) =>
        string.Join('\t', dir, m.MTime.ToString(System.Globalization.CultureInfo.InvariantCulture), m.Offset.ToString(System.Globalization.CultureInfo.InvariantCulture),
            m.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), m.Unchanged.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static (string Dir, DirMark Mark)? ParseMark(string line)
    {
        var p = line.Split('\t');
        return p.Length == 5 && long.TryParse(p[1], out var mt) && long.TryParse(p[2], out var off) && int.TryParse(p[3], out var len) && int.TryParse(p[4], out var un)
            ? (p[0], new DirMark(mt, off, len, un))
            : null;
    }

    private static void SaveIndex(string path, IndexFile ix)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        using var w = new StreamWriter(path, append: false, new UTF8Encoding(false));
        w.WriteLine("#pass " + ix.Pass.ToString(inv));
        w.WriteLine("#trust " + ix.Checks.ToString(inv) + " " + ix.Misses.ToString(inv));
        if (ix.Signal is [var a, var b])
        {
            w.WriteLine("#sig " + a.ToString(inv) + " " + b.ToString(inv));
        }

        foreach (var (dir, m) in ix.Marks)
        {
            w.WriteLine(FormatMark(dir, m));
        }
    }

    /// <summary>모으다 끊긴 곳. 목록(.part)과 폴더 기록(.marks)은 적어 둔 길이까지만 믿는다.</summary>
    private sealed record Checkpoint(int Pass, bool ReadAll, long Found, long DataLength, long MarksLength, long Checks, long Misses, int Listed, int Reused, int Skipped, DateTime SavedUtc, List<(string Dir, long Time)> Stack);

    private static void SaveCheckpoint(string path, Checkpoint c)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var tmp = path + ".tmp";
        using (var w = new StreamWriter(tmp, append: false, new UTF8Encoding(false)))
        {
            w.WriteLine("#resume 1");
            w.WriteLine(string.Join(' ', c.Pass.ToString(inv), c.ReadAll ? "1" : "0", c.Found.ToString(inv), c.DataLength.ToString(inv), c.MarksLength.ToString(inv),
                c.Checks.ToString(inv), c.Misses.ToString(inv), c.Listed.ToString(inv), c.Reused.ToString(inv), c.Skipped.ToString(inv), c.SavedUtc.Ticks.ToString(inv)));
            foreach (var (dir, t) in c.Stack)
            {
                w.WriteLine(dir + "\t" + t.ToString(inv));
            }
        }

        File.Move(tmp, path, overwrite: true);
    }

    private static Checkpoint? LoadCheckpoint(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var r = new StreamReader(path, Encoding.UTF8);
            if (r.ReadLine() != "#resume 1" || r.ReadLine()?.Split(' ') is not { Length: 11 } h)
            {
                return null;
            }

            var n = new long[11];
            for (var i = 0; i < 11; i++)
            {
                if (!long.TryParse(h[i], out n[i]))
                {
                    return null;
                }
            }

            var stack = new List<(string, long)>();
            string? line;
            while ((line = r.ReadLine()) is not null)
            {
                var tab = line.LastIndexOf('\t');
                if (tab > 0 && long.TryParse(line.AsSpan(tab + 1), out var t))
                {
                    stack.Add((line[..tab], t));
                }
            }

            return new Checkpoint((int)n[0], n[1] == 1, n[2], n[3], n[4], n[5], n[6], (int)n[7], (int)n[8], (int)n[9], new DateTime(n[10], DateTimeKind.Utc), stack);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    // 목록은 한 번에 크게 받는다 (네트워크 왕복을 줄인다)
    private static readonly EnumerationOptions Flat = new() { RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = 0, ReturnSpecialDirectories = true, BufferSize = 64 * 1024 };

    /// <summary>폴더 하나의 목록과 그 폴더 자신의 수정 시각 (목록의 "." 줄, 없으면 0).</summary>
    internal static List<CrawlEntry> List(string dir, out long time)
    {
        if (OperatingSystem.IsWindows())
        {
            // 하위 폴더가 링크인지 목록의 재분석 태그로 안다: 폴더를 따로 열지 않는다 (WinDirList)
            return WinDirList.List(dir, n => IsWindowsFolder(n), out time);
        }

        return ListPortable(dir, out time);
    }

    /// <summary>.NET 폴더 읽기로 읽는다 (Windows가 아닐 때, 시험에서 비교할 때). 재분석 지점인 하위 폴더는 따로 열어 링크인지 본다.</summary>
    internal static List<CrawlEntry> ListPortable(string dir, out long time)
    {
        long self = 0;
        List<CrawlEntry> entries = [.. new FileSystemEnumerable<CrawlEntry?>(dir, (ref FileSystemEntry e) =>
        {
            if (e.FileName is "." or "..")
            {
                self = e.FileName.Length == 1 ? e.LastWriteTimeUtc.UtcDateTime.Ticks : self;
                return null;
            }

            var path = e.ToFullPath();
            // 링크(정션·심볼릭 링크) 안은 들어가지 않는다 (다른 곳을 두 번 세거나 끝없이 돌지 않게).
            // 클라우드 드라이브(OneDrive 같은 Windows 클라우드 파일)의 폴더도 "재분석 지점"이지만 링크가 아니라 진짜 폴더라 들어간다
            // (2026-11-23 회사 PC: 클라우드 드라이브 K:가 "색인 완료 · 0개"로 나왔다. 맨 위 폴더가 모두 이런 폴더라 다 건너뛴 것으로 본다).
            // 숨김 폴더도 들어간다: 회사 클라우드 드라이브(K:)는 맨 위 폴더가 숨김이다 (사용자 2026-11-23 "K 드라이브는 폴더가 히든 이라서 그럴까?").
            // 빼는 것은 Windows가 쓰는 폴더(휴지통·시스템 볼륨 정보)와 숨김+시스템 파일(desktop.ini·thumbs.db)뿐이다
            var skip = e.IsDirectory
                ? IsWindowsFolder(e.FileName) || ((e.Attributes & FileAttributes.ReparsePoint) != 0 && IsLink(path))
                : (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System);
            return skip
                ? null
                : new CrawlEntry(path, e.IsDirectory, e.IsDirectory ? 0 : e.Length, e.LastWriteTimeUtc.UtcDateTime);
        }, Flat)
            .OfType<CrawlEntry>()];
        time = self;
        return entries;
    }

    /// <summary>Windows가 드라이브마다 두는 폴더 (사용자 파일이 아니다)</summary>
    internal static bool IsWindowsFolder(ReadOnlySpan<char> name) =>
        name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase) || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)
        || name.Equals("RECYCLER", StringComparison.OrdinalIgnoreCase) || name.Equals("$WinREAgent", StringComparison.OrdinalIgnoreCase);

    /// <summary>정션·심볼릭 링크인가. 클라우드 파일 같은 다른 재분석 지점은 링크가 아니다. 알 수 없으면 링크로 보고 들어가지 않는다.</summary>
    private static bool IsLink(string path)
    {
        try
        {
            return new DirectoryInfo(path).LinkTarget is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return true;
        }
    }

    private void Report(CrawlStatus s)
    {
        lock (_gate)
        {
            _status[s.Drive] = s;
        }

        Changed?.Invoke(s);
    }

    private static string Root(string drive) => drive.Length == 2 && drive[1] == ':' ? drive + "\\" : drive;

    /// <summary>목록 이름: 글자(위치) + # + 볼륨 일련번호 (1.18.1). 일련번호를 알 수 없으면 예전처럼 글자 + 이름표.</summary>
    private string KeyOf(string root)
    {
        var r = root.TrimEnd('\\').Replace(':', '_').Replace('\\', '_');
        return VolumeSerialOf(root) is { } serial
            ? r + "#" + serial.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)
            : LegacyKeyOf(root);
    }

    /// <summary>1.18.0까지의 목록 이름 (글자 + 이름표).</summary>
    private static string LegacyKeyOf(string drive)
    {
        var r = Root(drive).TrimEnd('\\').Replace(':', '_').Replace('\\', '_');
        string label;
        try
        {
            label = new DriveInfo(Root(drive)).VolumeLabel;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            label = "";
        }

        // 같은 글자에 다른 드라이브가 연결되면 다른 목록이 되게 이름표도 넣는다
        var safe = string.Concat(label.Where(char.IsLetterOrDigit));
        return safe.Length > 0 ? $"{r}-{safe}" : r;
    }

    private static void TryDelete(string f)
    {
        try
        {
            File.Delete(f);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var w in _watchers.Values)
            {
                w.Dispose();
            }

            _watchers.Clear();
        }

        _cts.Cancel();
        // 1초 안에 끝나지 않으면(느린 드라이브를 읽는 중) 돌던 스레드가 아직 _cts·_kick을 쓰므로 버리지 않는다.
        // 먼저 버리면 그 스레드가 ObjectDisposedException으로 프로세스를 죽인다(CI Foldy.Core.Tests 2026-11-23). 남은 것은 GC가 치운다.
        List<Thread> workers;
        lock (_gate)
        {
            workers = [.. _workers];
        }

        var until = Environment.TickCount64 + 1000;
        var stopped = (_thread is null || _thread.Join(1000))
            && workers.All(w => w.Join(TimeSpan.FromMilliseconds(Math.Max(0, until - Environment.TickCount64))));
        if (stopped)
        {
            _cts.Dispose();
            _kick.Dispose();
        }
    }
}
