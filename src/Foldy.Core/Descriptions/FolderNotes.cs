using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Foldy.Core.FileSystem;
using Foldy.Core.Localization;

namespace Foldy.Core.Descriptions;

/// <summary>설명을 적은 폴더 하나.</summary>
public sealed record FolderNote(string Folder, FolderDescription Description)
{
    public string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder)) is { Length: > 0 } n ? n : Folder;

    /// <summary>한 줄: "제목 · 진행 중 · 고객 · 12월 31일까지 (5일 남음) · #태그".</summary>
    public string Summary(DateOnly today) => string.Join(" · ", new[] { Description.Headline }.Concat(Facts(today)).Where(s => s.Length > 0));

    /// <summary>제목을 뺀 칸들. 상태는 이름만, 나머지는 "이름: 값".</summary>
    public IEnumerable<string> Facts(DateOnly today)
    {
        foreach (var f in FolderFields.All)
        {
            if (Description.Fields.TryGetValue(f.Key, out var v))
            {
                yield return f.Kind == FieldKind.Status ? FolderFields.StatusName(v)
                    : f.Label + ": " + v + (f.Key == FolderFields.Due && Description.DaysLeft(today) is { } n ? $" ({FolderFields.DaysText(n)})" : "");
            }
        }

        foreach (var t in Description.Tags)
        {
            yield return "#" + t;
        }
    }

    /// <summary>마우스를 올렸을 때의 풀이: 제목, 칸, 메모 첫 문단.</summary>
    public string Tip(DateOnly today)
    {
        var sb = new StringBuilder(Description.Headline);
        foreach (var f in Facts(today))
        {
            sb.Append(sb.Length > 0 ? "\n" : "").Append(f);
        }

        if (Description.FirstParagraph() is { Length: > 0 } p && p != Description.Headline)
        {
            sb.Append(sb.Length > 0 ? "\n\n" : "").Append(p);
        }

        return sb.ToString();
    }

    /// <summary>찾는 낱말이 모두 (폴더 이름, 제목, 태그, 칸, 메모 어디에든) 있나. "#태그"는 태그에서만 찾는다.</summary>
    public bool Matches(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var all = string.Join('\n', new[] { Name, Description.Title ?? "", Description.Body }
            .Concat(Description.Tags).Concat(Description.Fields.Select(f => FolderFields.Display(f.Key, f.Value))));
        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).All(w =>
            w.Length > 1 && w[0] == '#'
                ? Description.Tags.Any(t => t.Contains(w[1..], StringComparison.CurrentCultureIgnoreCase))
                : all.Contains(w, StringComparison.CurrentCultureIgnoreCase));
    }
}

/// <summary>
/// 설명을 적은 폴더 모아 보기 (1.34.0). 새 색인을 만들지 않는다: 이미 있는 파일 이름 목록에서 <c>.folder_description.md</c>를 찾고,
/// 그 목록이 없을 때도 되도록 Foldy가 본 폴더의 위치만 이 PC에 적어 둔다 (내용은 적지 않음).
/// </summary>
public sealed class FolderNoteBook(string knownPath, JsonFolderNoteStore local)
{
    private const int MaxKnown = 5000;
    private const long MaxBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Lock _gate = new();
    private readonly FolderDescriptionService _service = new(local);
    private readonly Dictionary<string, (FolderNote? Note, DateTime Read)> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _queued = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _queue = new();
    private bool _working;
    private HashSet<string>? _known;

    /// <summary>목록 줄에 보일 설명은 이만큼 지나면 다시 읽는다 (다른 PC나 프로그램이 고쳤을 수 있다).</summary>
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public FolderDescriptionService Service => _service;

    /// <summary>마지막으로 모은 것 (무엇이든 찾기가 바로 쓴다).</summary>
    public IReadOnlyList<FolderNote> Notes { get; private set; } = [];

    /// <summary>뒤에서 읽은 설명이 새로 생기거나 바뀌었다 (배경 스레드에서 부른다).</summary>
    public event Action? Changed;

    /// <summary>폴더 하나의 설명. 온라인에만 있는 파일은 내려받지 않으려고 읽지 않는다.</summary>
    public FolderNote? Read(string folder)
    {
        FolderNote? note = null;
        try
        {
            if (IsSafe(new FileInfo(Path.Combine(folder, FolderDescription.FileName))) && _service.Read(folder).Description is { } d)
            {
                note = new FolderNote(folder, d);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
        }

        lock (_gate)
        {
            _cache[Norm(folder)] = (note, DateTime.UtcNow);
        }

        return note;
    }

    /// <summary>
    /// 폴더를 보기만 해도 읽으므로 조심한다: 온라인에만 있는 파일은 내려받지 않고, 다른 곳(예: 모르는 서버)을 가리키는 링크는 따라가지 않으며,
    /// 이름만 같은 아주 큰 파일은 읽지 않는다. 파일이 없으면 true (이 PC에만 적은 설명을 본다).
    /// </summary>
    private static bool IsSafe(FileInfo f) =>
        !f.Exists || (f.Length <= MaxBytes && !CloudFiles.IsOnlineOnly(f.FullName) && !CloudFiles.IsLink(f.FullName, f.Attributes));

    /// <summary>
    /// 목록 한 줄에 쓸 설명: 알고 있는 것을 바로 돌려주고, 없거나 오래됐으면 뒤에서 읽는다. 화면 스레드에서 디스크를 읽지 않는다.
    /// </summary>
    public FolderNote? Peek(string folder)
    {
        var key = Norm(folder);
        lock (_gate)
        {
            _cache.TryGetValue(key, out var c);
            if (DateTime.UtcNow - c.Read > CacheFor && _queued.Add(key))
            {
                _queue.Enqueue(key);
                if (!_working)
                {
                    _working = true;
                    _ = Task.Run(Work);
                }
            }

            return c.Note;
        }
    }

    private void Work()
    {
        var changed = false;
        while (true)
        {
            string key;
            FolderNote? before;
            lock (_gate)
            {
                if (_queue.Count == 0)
                {
                    _working = false;
                    break;
                }

                key = _queue.Dequeue();
                before = _cache.TryGetValue(key, out var c) ? c.Note : null;
            }

            var now = Read(key);
            if (now is not null)
            {
                Remember(key, true); // 파일 목록이 없는 드라이브라도 한 번 본 설명은 모아 보기에 나온다
            }

            changed |= Text(before) != Text(now);
            lock (_gate)
            {
                _queued.Remove(key);
            }
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    private static string? Text(FolderNote? n) => n is null ? null : FolderDescriptionParser.Serialize(n.Description);

    /// <summary>설명을 저장하거나 지운 뒤: 다음에 다시 읽고, 위치를 기억하거나 잊는다.</summary>
    public void Touch(string folder)
    {
        var note = Read(folder);
        Remember(folder, note is not null);
        var key = Norm(folder);
        Notes = [.. Notes.Where(n => !Norm(n.Folder).Equals(key, StringComparison.OrdinalIgnoreCase)), .. note is null ? [] : new[] { note }];
        Changed?.Invoke();
    }

    /// <summary>설명이 있는 폴더의 위치를 기억한다 (파일 목록이 아직 없는 드라이브를 위해).</summary>
    public void Remember(string folder, bool has)
    {
        lock (_gate)
        {
            var known = Known();
            var key = Norm(folder);
            if (has ? known.Count < MaxKnown && known.Add(key) : known.Remove(key))
            {
                SaveKnown();
            }
        }
    }

    /// <summary>
    /// 설명 있는 폴더를 모두 모은다. <paramref name="found"/>는 파일 이름 목록에서 찾은 <c>.folder_description.md</c>의 위치.
    /// 연결되지 않은 드라이브의 폴더는 기억만 해 두고 빼며, 설명이 없어진 폴더는 잊는다.
    /// </summary>
    public IReadOnlyList<FolderNote> Collect(IEnumerable<string> found, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(found);
        List<string> known;
        lock (_gate)
        {
            known = [.. Known()];
        }

        var folders = found.Where(f => Path.GetFileName(f).Equals(FolderDescription.FileName, StringComparison.OrdinalIgnoreCase))
            .Select(f => Path.GetDirectoryName(f) ?? "")
            .Where(f => f.Length > 0 && !f.Contains("$Recycle.Bin", StringComparison.OrdinalIgnoreCase))
            .Concat(known).Concat(local.Folders).Select(Norm).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var list = new List<FolderNote>();
        var gone = new List<string>();
        foreach (var f in folders)
        {
            ct.ThrowIfCancellationRequested();
            if (Read(f) is { } n)
            {
                list.Add(n);
            }
            else if (Directory.Exists(Path.GetPathRoot(f)) && !File.Exists(Path.Combine(f, FolderDescription.FileName)))
            {
                gone.Add(f);
            }
        }

        lock (_gate)
        {
            var set = Known();
            var before = set.Count;
            set.ExceptWith(gone);
            var dirty = set.Count != before;
            foreach (var n in list)
            {
                dirty |= set.Count < MaxKnown && set.Add(Norm(n.Folder));
            }

            if (dirty)
            {
                SaveKnown();
            }
        }

        return Notes = list;
    }

    /// <summary>할 일 순서: 끝나지 않은 것 중 마감이 가까운(지난) 것부터, 마감 없는 것, 끝난 것. 같으면 이름 순.</summary>
    public static IEnumerable<FolderNote> InOrder(IEnumerable<FolderNote> notes) =>
        notes.OrderBy(n => n.Description.IsDone).ThenBy(n => n.Description.DueDate ?? DateOnly.MaxValue).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>
    /// 엑셀에 붙여 넣을 표 (탭으로 나눔): 폴더, 제목, 칸 아홉, 태그, 위치. 수식으로 읽힐 수 있는 글은 앞에 '를 붙인다.
    /// </summary>
    public static string ToTable(IEnumerable<FolderNote> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        var sb = new StringBuilder();
        void Row(IEnumerable<string> cells) => sb.AppendJoin('\t', cells.Select(Cell)).Append("\r\n");
        Row([Loc.T("note.col.folder"), Loc.T("desc.title"), .. FolderFields.All.Select(f => f.Label), Loc.T("note.col.tags"), Loc.T("note.col.path")]);
        foreach (var n in notes)
        {
            Row([n.Name, n.Description.Headline,
                .. FolderFields.All.Select(f => n.Description.Fields.TryGetValue(f.Key, out var v) ? FolderFields.Display(f.Key, v) : ""),
                string.Join(", ", n.Description.Tags), n.Folder]);
        }

        return sb.ToString();
    }

    private static string Cell(string s)
    {
        s = s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length > 0 && s[0] is '=' or '+' or '-' or '@' ? "'" + s : s;
    }

    private HashSet<string> Known()
    {
        if (_known is null)
        {
            _known = new(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(knownPath))
                {
                    _known.UnionWith(JsonSerializer.Deserialize<List<string>>(File.ReadAllText(knownPath)) ?? []);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
            }
        }

        return _known;
    }

    private void SaveKnown()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(knownPath))!);
            FolderDescriptionService.AtomicWrite(knownPath, JsonSerializer.Serialize(Known().Order(StringComparer.OrdinalIgnoreCase), Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 기억하지 못해도 파일 목록에서 다시 찾는다
        }
    }

    private static string Norm(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
}
