using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Foldy.Analysis;
using Foldy.Presentation.Tabs;

namespace Foldy.Presentation.Analysis;

/// <summary>
/// 폴더 분석 탭 (설계서 7.3, DESIGN.md "디스크 정리"). 분석 스냅샷 DB 하나를 읽기 전용으로 열고 트리맵, 큰 폴더·파일 Top N,
/// 확장자별 용량, 오래된 파일, 정리 제안, 지난 분석 대비 증감을 보여 준다. 화면은 Foldy.UI의 AnalysisView.
/// 이 ViewModel은 아무것도 지우지 않는다: [휴지통으로]는 <see cref="RecycleRequested"/>로 호스트에 넘긴다.
/// DB 조회는 백그라운드에서 하나씩(_gate) 하고, 결과는 await 뒤(UI 컨텍스트)에 반영한다. 스레드 소유권: UI 스레드 전용.
/// </summary>
public sealed partial class AnalysisTabViewModel : TabBase
{
    /// <summary>짧은 날짜: 오늘이면 시각("오후 5:50"), 아니면 "11-23". 도구 줄에서 날짜가 잘렸다 (사용자 2026-11-23)</summary>
    internal static string ShortWhen(DateTime local) =>
        local.Date == DateTime.Today ? local.ToString("t", System.Globalization.CultureInfo.CurrentCulture) : local.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>목록마다 보여 줄 개수.</summary>
    public const int TopN = 100;

    private readonly AnalysisCoordinator _coordinator;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, string> _ruleTitles;
    private CancellationTokenSource _cts = new();
    private AnalysisDb? _db;
    private bool _loaded;
    private string? _currentPath;

    public AnalysisTabViewModel(AnalysisCoordinator coordinator, string root)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        ArgumentNullException.ThrowIfNull(root);
        _coordinator = coordinator;
        Root = root;
        Title = Foldy.Core.Localization.Loc.F("an.title", root);
        _ruleTitles = coordinator.Rules.Rules.ToDictionary(r => r.Id, r => r.Title ?? r.Id, StringComparer.Ordinal);
    }

    public override TabKind Kind => TabKind.Analysis;

    public override string? Location => Root;

    /// <summary>분석할 폴더나 드라이브 ("C:\", "E:\", "D:\작업").</summary>
    public string Root { get; }

    /// <summary>[휴지통으로]를 눌렀을 때. 호스트가 확인 후 휴지통으로 옮기고 <see cref="MarkRecycled"/>를 부른다.</summary>
    public event EventHandler<RecycleRequestEventArgs>? RecycleRequested;

    /// <summary>목록 항목을 두 번 눌렀을 때 (호스트가 패널에서 연다).</summary>
    public event EventHandler<OpenPathEventArgs>? OpenRequested;

    /// <summary>[로그 정리]·[다운로드 정리]를 눌렀을 때 ("logs" / "downloads"). 호스트가 정리 창을 연다.</summary>
    public event EventHandler<string>? ToolRequested;

    [RelayCommand]
    private void OpenTool(string? tool) => ToolRequested?.Invoke(this, tool ?? "");

    // ───────────── 상태 ─────────────

    [ObservableProperty]
    private string _status = "";

    /// <summary>0~1. 분석 중일 때만 의미 있다.</summary>
    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    private bool _hasSnapshot;

    [ObservableProperty]
    private string _scanText = "";

    public bool HasError => ErrorText.Length > 0;

    public bool ShowEmpty => !HasSnapshot && !IsBusy;

    public bool IsIdle => !IsBusy;

    /// <summary>IsBusy는 TabBase 속성이라 partial 훅 대신 여기서 딸린 속성을 알린다.</summary>
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy))
        {
            OnPropertyChanged(nameof(IsIdle));
            OnPropertyChanged(nameof(ShowEmpty));
            AnalyzeCommand.NotifyCanExecuteChanged();
        }
    }

    // ───────────── 트리맵 ─────────────

    public ObservableCollection<BreadcrumbItem> Breadcrumb { get; } = [];

    [ObservableProperty]
    private IReadOnlyList<TreemapNode> _treemapItems = [];

    [ObservableProperty]
    private long _currentFolderId;

    [ObservableProperty]
    private string _currentFolderText = "";

    // ───────────── 목록 ─────────────

    [ObservableProperty]
    private IReadOnlyList<FolderListItem> _topFolders = [];

    [ObservableProperty]
    private IReadOnlyList<FileListItem> _topFiles = [];

    [ObservableProperty]
    private IReadOnlyList<FolderListItem> _mostFilesFolders = [];

    [ObservableProperty]
    private IReadOnlyList<ExtensionListItem> _extensions = [];

    [ObservableProperty]
    private IReadOnlyList<ExtensionListItem> _groups = [];

    [ObservableProperty]
    private IReadOnlyList<FileListItem> _oldFiles = [];

    public ObservableCollection<CandidateItem> Candidates { get; } = [];

    [ObservableProperty]
    private string _reclaimText = "";

    [ObservableProperty]
    private IReadOnlyList<GrowthItem> _growth = [];

    [ObservableProperty]
    private string _growthText = "";

    [ObservableProperty]
    private IReadOnlyList<SnapshotRef> _previousSnapshots = [];

    /// <summary>비교할 이전 스냅샷 (기본: 바로 이전).</summary>
    [ObservableProperty]
    private SnapshotRef? _selectedPrevious;

    /// <summary>큰 폴더를 "자신 제외 크기"로 (하위 폴더와 중복 제거).</summary>
    [ObservableProperty]
    private bool _ownSizeOnly;

    /// <summary>오래된 파일 기준 (년).</summary>
    [ObservableProperty]
    private int _oldFileYears = 1;

    /// <summary>비교 대상 스냅샷 고르기 (화면의 날짜 버튼).</summary>
    [RelayCommand]
    public void SelectPrevious(SnapshotRef? snapshot)
    {
        if (snapshot is not null)
        {
            SelectedPrevious = snapshot;
        }
    }

    /// <summary>오래된 파일 기준 바꾸기 ("1", "2", "5" 년).</summary>
    [RelayCommand]
    public void SetOldFileYears(string? years)
    {
        if (int.TryParse(years, NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) && y > 0)
        {
            OldFileYears = y;
        }
    }

    partial void OnOwnSizeOnlyChanged(bool value) => _ = RefreshListAsync(LoadTopFolders, r => TopFolders = r);

    partial void OnOldFileYearsChanged(int value) => _ = RefreshListAsync(LoadOldFiles, r => OldFiles = r);

    partial void OnSelectedPreviousChanged(SnapshotRef? value) => _ = RefreshGrowthAsync(value);

    private Task RefreshGrowthAsync(SnapshotRef? prev) => RefreshListAsync(db => LoadGrowth(db, prev), ApplyGrowth);

    // ───────────── 수명 ─────────────

    public override void OnActivated()
    {
        if (!_loaded)
        {
            _loaded = true;
            _ = OpenLatestAsync();
        }
    }

    public override void Close()
    {
        _cts.Cancel();
        _ = DisposeDbAsync();
    }

    private async Task DisposeDbAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _db?.Dispose();
            _db = null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 지난 분석 결과를 먼저 보여 주고, 곧바로 바뀐 내용을 반영해 다시 분석한다. 지난 결과가 없으면 분석만 한다.
    /// 다시 분석은 드라이브 종류에 맞는 방법으로 한다(<see cref="AnalysisCoordinator.AnalyzeAsync"/>): NTFS는 색인 서비스가 색인에서,
    /// 서비스가 없거나 NTFS가 아니면 앱이 모아 둔 목록(변경 알림·변경 기록 반영)으로, 그것도 없으면 폴더를 직접 읽는다.
    /// (사용자 2026-12-08: "D 드라이브를 분석한 뒤 폴더를 복사하고 다시 폴더 분석을 했는데 새로 복사한 폴더가 안 보인다")
    /// </summary>
    public async Task OpenLatestAsync()
    {
        ErrorText = "";
        IsBusy = true;
        Status = Foldy.Core.Localization.Loc.T("an.findingLast");
        try
        {
            var set = await _coordinator.FindLatestAsync(Root, _cts.Token);
            if (set is not null)
            {
                await LoadSnapshotAsync(set);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        finally
        {
            IsBusy = false;
        }

        await AnalyzeAsync();
    }

    private bool CanAnalyze() => !IsBusy;

    /// <summary>새로 분석한다 (서비스가 있으면 색인에서, 없으면 폴더를 직접 읽어서).</summary>
    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    public async Task AnalyzeAsync()
    {
        ErrorText = "";
        IsBusy = true;
        Progress = 0;
        Status = Foldy.Core.Localization.Loc.T("an.starting");
        var progress = new Progress<AnalysisProgress>(p =>
        {
            Progress = p.Fraction;
            // 분석 엔진(앱·색인 서비스)의 진행 글은 한국어라, 다른 언어에서는 "분석하는 중… 45%"로 보인다
            Status = Foldy.Core.Localization.Loc.Current == "ko" ? p.Message : Foldy.Core.Localization.Loc.F("an.progressPct", (int)Math.Round(p.Fraction * 100));
        });
        try
        {
            // 지난 결과를 보던 폴더는 다시 분석한 뒤에도 그대로 본다
            var keep = HasSnapshot ? _currentPath : null;
            var set = await _coordinator.AnalyzeAsync(Root, progress, _cts.Token);
            await LoadSnapshotAsync(set, keep);
        }
        catch (OperationCanceledException)
        {
            Status = Foldy.Core.Localization.Loc.T("an.cancelled");
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>분석 중이면 멈춘다 (만들던 임시 파일은 지워지고 이전 결과는 그대로).</summary>
    [RelayCommand]
    public void Cancel()
    {
        _cts.Cancel();
        _cts = new CancellationTokenSource();
    }

    private void Fail(Exception ex)
    {
        ErrorText = ex is UnauthorizedAccessException
            ? Foldy.Core.Localization.Loc.T("an.noAccess") + ex.Message
            : ex.Message;
        Status = "";
    }

    /// <summary>스냅샷 하나를 열고 모든 목록을 채운다.</summary>
    /// <param name="keepFolder">이 폴더가 새 결과에도 있으면 그 폴더를 연다 (다시 분석해도 보던 곳 그대로).</param>
    public async Task LoadSnapshotAsync(SnapshotSet set, string? keepFolder = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        Status = Foldy.Core.Localization.Loc.T("an.opening");
        var root = Root;
        var loaded = await WithDbAsync(set, db =>
        {
            var scan = db.Scan();
            var start = (keepFolder is null ? null : db.FindDir(keepFolder)) ?? db.FindDir(root) ?? db.RootId;
            var r = new Loaded(
                scan,
                start,
                LoadTopFolders(db),
                [.. db.TopFiles(TopN).Select(f => new FileListItem(f))],
                [.. db.MostFilesFolders(TopN).Select(f => new FolderListItem(f, f.TotalFiles))],
                ToExtItems(db.ExtensionStats().Take(TopN).Select(e => (e.Ext.Length == 0 ? Foldy.Core.Localization.Loc.T("an.noExt") : "." + e.Ext, e.Files, e.Alloc, GroupName(ExtensionGroups.GroupOf(e.Ext)))), scan.TotalAlloc),
                ToExtItems(db.GroupStats().Select(g => (GroupName(g.Group), g.Files, g.Alloc, string.Join(", ", g.Extensions.Select(x => x.Length == 0 ? "-" : "." + x)))), scan.TotalAlloc),
                LoadOldFiles(db),
                [.. db.Candidates().Where(IsSafeToSuggest)]);
            return r;
        });
        if (loaded is null)
        {
            return;
        }

        HasSnapshot = true;
        var s = loaded.Scan;
        var source = Foldy.Core.Localization.Loc.T(set.FromService ? "an.fromService" : set.FromList ? "an.fromList" : "an.fromScan");
        ScanText = Foldy.Core.Localization.Loc.F("an.summary", ShortWhen(s.StartedUtc.ToLocalTime()), s.TotalFiles, s.TotalDirs, AnalysisText.FormatSize(s.TotalAlloc), source);
        TopFolders = loaded.TopFolders;
        TopFiles = loaded.TopFiles;
        MostFilesFolders = loaded.MostFiles;
        Extensions = loaded.Extensions;
        Groups = loaded.Groups;
        OldFiles = loaded.OldFiles;
        Candidates.Clear();
        foreach (var c in loaded.Candidates)
        {
            Candidates.Add(new CandidateItem(c, _ruleTitles.TryGetValue(c.Rule, out var t) ? t : c.Rule));
        }

        UpdateReclaimText();
        PreviousSnapshots = set.Previous;
        // SelectedPrevious 변경이 증감 목록을 다시 읽는다
        var first = set.Previous.Count > 0 ? set.Previous[0] : null;
        if (SelectedPrevious == first)
        {
            await RefreshGrowthAsync(SelectedPrevious);
        }
        else
        {
            SelectedPrevious = first;
        }

        await ShowFolderAsync(loaded.Start);
        Status = "";
    }

    private sealed record Loaded(
        ScanInfo Scan, long Start, IReadOnlyList<FolderListItem> TopFolders, IReadOnlyList<FileListItem> TopFiles, IReadOnlyList<FolderListItem> MostFiles,
        IReadOnlyList<ExtensionListItem> Extensions, IReadOnlyList<ExtensionListItem> Groups, IReadOnlyList<FileListItem> OldFiles, IReadOnlyList<CandidateRow> Candidates);

    private static IReadOnlyList<ExtensionListItem> ToExtItems(IEnumerable<(string Label, long Files, long Alloc, string Detail)> rows, long total) =>
        [.. rows.Select(r => new ExtensionListItem(r.Label, r.Files, r.Alloc, total > 0 ? (double)r.Alloc / total : 0, r.Detail))];

    // 아래 Load* 는 백그라운드에서 돌므로 속성에 쓰지 않고 결과만 돌려준다.
    private IReadOnlyList<FolderListItem> LoadTopFolders(AnalysisDb db)
    {
        var own = OwnSizeOnly;
        return [.. db.TopFolders(TopN, own).Select(f => new FolderListItem(f, own ? f.OwnAlloc : f.Alloc))];
    }

    private IReadOnlyList<FileListItem> LoadOldFiles(AnalysisDb db) =>
        [.. db.OldFiles(DateTime.UtcNow.AddYears(-Math.Max(1, OldFileYears)), TopN).Select(f => new FileListItem(f))];

    private sealed record GrowthResult(IReadOnlyList<GrowthItem> Items, string Text);

    private static GrowthResult LoadGrowth(AnalysisDb db, SnapshotRef? prev)
    {
        if (prev is null)
        {
            return new GrowthResult([], Foldy.Core.Localization.Loc.T("an.noPrev"));
        }

        var rows = db.Growth(prev.DbPath, TopN);
        var total = db.Scan().TotalAlloc - db.PreviousTotal(prev.DbPath);
        return new GrowthResult(
            [.. rows.Where(r => r.Delta != 0).Select(r => new GrowthItem(r))],
            Foldy.Core.Localization.Loc.F("an.vsPrev", prev.ScanTimeUtc.ToLocalTime(), (total >= 0 ? "+" : ""), AnalysisText.FormatSize(total)));
    }

    private void ApplyGrowth(GrowthResult r)
    {
        Growth = r.Items;
        GrowthText = r.Text;
    }

    /// <summary>DB 작업을 백그라운드에서 하나씩. <paramref name="set"/>을 주면 그 스냅샷으로 바꿔 연다. 실패하면 ErrorText에 쓰고 default.</summary>
    private async Task<T?> WithDbAsync<T>(SnapshotSet? set, Func<AnalysisDb, T?> work)
        where T : class
    {
        await _gate.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                if (set is not null && !string.Equals(_db?.FilePath, set.Latest.DbPath, StringComparison.OrdinalIgnoreCase))
                {
                    var db = AnalysisDb.Open(set.Latest.DbPath);
                    _db?.Dispose();
                    _db = db;
                }

                return _db is null ? null : work(_db);
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Fail(ex);
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>목록 하나만 다시 읽는다 (설정 토글). 조회는 백그라운드, 대입은 돌아와서(UI 스레드).</summary>
    private async Task RefreshListAsync<T>(Func<AnalysisDb, T> query, Action<T> apply)
        where T : class
    {
        if (_db is null)
        {
            return;
        }

        if (await WithDbAsync(null, query) is { } r)
        {
            apply(r);
        }
    }

    // ───────────── 트리맵 탐색 ─────────────

    /// <summary>폴더 칸을 누르면 그 폴더로 들어간다.</summary>
    [RelayCommand]
    public Task DrillDownAsync(TreemapNode? node) =>
        node is { IsDir: true, IsRemainder: false } ? ShowFolderAsync(node.Id) : Task.CompletedTask;

    /// <summary>브레드크럼 항목으로 올라간다.</summary>
    [RelayCommand]
    public Task NavigateToAsync(BreadcrumbItem? item) => item is null ? Task.CompletedTask : ShowFolderAsync(item.Id);

    /// <summary>한 단계 위로.</summary>
    [RelayCommand]
    public Task UpAsync() => Breadcrumb.Count >= 2 ? ShowFolderAsync(Breadcrumb[^2].Id) : Task.CompletedTask;

    /// <summary>목록의 폴더를 트리맵에서 본다.</summary>
    [RelayCommand]
    public Task ShowInTreemapAsync(FolderListItem? item) => item is null ? Task.CompletedTask : ShowFolderAsync(item.Row.Id);

    public async Task ShowFolderAsync(long dirId)
    {
        var r = await WithDbAsync(null, db =>
        {
            var folder = db.Folder(dirId);
            if (folder is null)
            {
                return null;
            }

            var children = db.Children(dirId);
            var chain = db.Chain(dirId);
            return new FolderView(folder, children, chain);
        });
        if (r is null)
        {
            return;
        }

        CurrentFolderId = dirId;
        _currentPath = r.Folder.Path;
        TreemapItems = BuildNodes(r.Folder.Alloc, r.Children);
        Breadcrumb.Clear();
        foreach (var (id, name) in r.Chain)
        {
            Breadcrumb.Add(new BreadcrumbItem(id, name));
        }

        CurrentFolderText = Foldy.Core.Localization.Loc.F("an.folderRow", r.Folder.Path, AnalysisText.FormatSize(r.Folder.Alloc), r.Folder.TotalFiles);
    }

    private sealed record FolderView(FolderRow Folder, IReadOnlyList<TreemapChild> Children, IReadOnlyList<(long Id, string Name)> Chain);

    /// <summary>자식 칸 + 나머지(작은 파일·시스템 메타, 부모 크기와의 차이). 크기 0인 칸은 뺀다.</summary>
    public static IReadOnlyList<TreemapNode> BuildNodes(long folderAlloc, IReadOnlyList<TreemapChild> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var list = new List<TreemapNode>(children.Count + 1);
        var dirIndex = 0;
        long shown = 0;
        foreach (var c in children)
        {
            if (c.Alloc <= 0)
            {
                continue;
            }

            shown += c.Alloc;
            list.Add(new TreemapNode(c.Id, c.IsDir, c.Name, c.Alloc, c.IsDir ? dirIndex++ % 8 : -1, c.Tag));
        }

        var rest = folderAlloc - shown;
        if (rest > 0 && rest >= folderAlloc / 200)
        {
            list.Add(new TreemapNode(-1, false, Foldy.Core.Localization.Loc.T("an.other"), rest, -2, null, IsRemainder: true));
            list.Sort((a, b) => b.Alloc.CompareTo(a.Alloc));
        }

        return list;
    }

    // ───────────── 정리 제안 ─────────────

    /// <summary>
    /// [휴지통으로]: 호스트에 요청만 한다. 이 ViewModel은 파일을 지우지 않는다 (설계서 8.3 "삭제는 기본 휴지통").
    /// </summary>
    [RelayCommand]
    public void Recycle(CandidateItem? item)
    {
        if (item is null || item.IsPending)
        {
            return;
        }

        item.IsPending = true;
        RecycleRequested?.Invoke(this, new RecycleRequestEventArgs([item]));
    }

    /// <summary>호스트가 휴지통으로 옮기기를 마쳤을 때 (실패하거나 취소하면 <paramref name="done"/>=false).</summary>
    public void MarkRecycled(CandidateItem item, bool done = true)
    {
        ArgumentNullException.ThrowIfNull(item);
        item.IsPending = false;
        if (done)
        {
            Candidates.Remove(item);
            UpdateReclaimText();
        }
    }

    /// <summary>
    /// 규칙은 이름·날짜만 본다. 보여 주기 전에 디스크에서 한 번 더: 충돌 덤프는 진짜 Windows 덤프일 때만(Oracle 백업도 .dmp),
    /// 데이터베이스 파일이나 데이터베이스가 든 임시 폴더는 제안하지 않는다 (사용자 2026-12-22).
    /// </summary>
    internal static bool IsSafeToSuggest(CandidateRow c)
    {
        if (c.Kind != "dir")
        {
            return !Foldy.Core.Safety.DataFileGuard.MustNotTouch(c.Path)
                && (!c.Path.EndsWith(".dmp", StringComparison.OrdinalIgnoreCase) || Foldy.Core.Safety.DataFileGuard.IsWindowsCrashDump(c.Path));
        }

        return !Foldy.Core.Safety.DataFileGuard.InDataFolder(c.Path) && (c.Rule != "temp-named" || !Foldy.Core.Safety.DataFileGuard.DatabaseInside(c.Path));
    }

    private void UpdateReclaimText()
    {
        var total = Candidates.Sum(c => c.Row.Reclaim);
        ReclaimText = Candidates.Count == 0
            ? Foldy.Core.Localization.Loc.T("an.nothing")
            : Foldy.Core.Localization.Loc.F("an.suggestions", Candidates.Count, AnalysisText.FormatSize(total));
    }

    [RelayCommand]
    public void Open(object? item)
    {
        var (path, folder) = item switch
        {
            FolderListItem f => (f.Path, true),
            FileListItem f => (f.Path, false),
            CandidateItem c => (c.Path, c.IsFolder),
            GrowthItem g => (g.Path, true),
            _ => ((string?)null, false),
        };
        if (path is not null)
        {
            OpenRequested?.Invoke(this, new OpenPathEventArgs(path, folder));
        }
    }

    /// <summary>분석 엔진(Foldy.Analysis)이 주는 종류 이름(한국어)을 앱 언어로.</summary>
    private static string GroupName(string group) => group switch
    {
        "확장자 없음" => Foldy.Core.Localization.Loc.T("at.noExt"), // i18n:skip
        "기타" => Foldy.Core.Localization.Loc.T("at.other"), // i18n:skip
        "동영상" => Foldy.Core.Localization.Loc.T("at.video"), // i18n:skip
        "이미지" => Foldy.Core.Localization.Loc.T("at.image"), // i18n:skip
        "음악" => Foldy.Core.Localization.Loc.T("at.music"), // i18n:skip
        "압축" => Foldy.Core.Localization.Loc.T("at.archive"), // i18n:skip
        "설치 파일" => Foldy.Core.Localization.Loc.T("at.installer"), // i18n:skip
        "문서" => Foldy.Core.Localization.Loc.T("at.document"), // i18n:skip
        "코드" => Foldy.Core.Localization.Loc.T("at.code"), // i18n:skip
        "프로그램 파일" => Foldy.Core.Localization.Loc.T("at.program"), // i18n:skip
        "디스크 이미지" => Foldy.Core.Localization.Loc.T("at.diskImage"), // i18n:skip
        "로그·덤프" => Foldy.Core.Localization.Loc.T("at.logs"), // i18n:skip
        _ => group,
    };
}
