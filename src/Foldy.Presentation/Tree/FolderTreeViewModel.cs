using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Foldy.Core.FileSystem;
using Foldy.Presentation.Services;
using Foldy.Presentation.Sidebar;

namespace Foldy.Presentation.Tree;

/// <summary>폴더 트리 노드. 펼칠 때만 하위 폴더를 불러온다 (지연 로드, 설계서 6.1 FolderTreeViewModel).</summary>
public sealed partial class FolderNode : ObservableObject
{
    private static readonly FolderNode Placeholder = new(null!, "…", "", isPlaceholder: true);
    private readonly IFileSystemProvider? _provider;
    private readonly Func<bool> _showHidden;
    private bool _loaded;
    private Task? _loading;
    private CancellationTokenSource? _cts;
    private DateTime _readAt;

    /// <summary>읽은 지 이만큼 지난 폴더를 접었다 다시 펼치면 다시 읽는다 (탐색기처럼 지금 내용이 보이게).</summary>
    public static TimeSpan RereadAfter { get; set; } = TimeSpan.FromSeconds(2);

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isLoading;

    /// <summary>지금 패널이 보고 있는 폴더 (트리에서 강조).</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>하위 폴더를 불러왔나. 읽지 못했거나 드라이브가 비어 보였으면 false라, 다시 펼칠 때 다시 읽는다.</summary>
    public bool IsLoaded => _loaded;

    /// <summary>하위 폴더를 아직 안 불러왔으면 불러온다 (이미 불러왔으면 바로 끝, 불러오는 중이면 그것을 기다린다).</summary>
    public Task EnsureLoadedAsync()
    {
        if (_loaded)
        {
            return Task.CompletedTask;
        }

        return _loading is { IsCompleted: false } running ? running : _loading = LoadAsync();
    }

    /// <param name="showHidden">숨김 폴더도 보이나 (설정, 파일 목록과 같은 값). 없으면 숨김 폴더를 뺀다.</param>
    public FolderNode(IFileSystemProvider? provider, string name, string path, bool isPlaceholder = false, string? glyph = null, Func<bool>? showHidden = null)
    {
        _provider = provider;
        _showHidden = showHidden ?? (static () => false);
        Name = name;
        Path = path;
        Glyph = glyph ?? "";
        if (!isPlaceholder)
        {
            Children.Add(Placeholder); // 펼침 화살표가 보이게
        }
    }

    public string Name { get; }

    public string Path { get; }

    /// <summary>트리 항목의 화면 낭독기 이름 (폴더 이름).</summary>
    public override string ToString() => Name;

    /// <summary>Segoe Fluent Icons 글리프.</summary>
    public string Glyph { get; }

    public ObservableCollection<FolderNode> Children { get; } = [];

    partial void OnIsExpandedChanged(bool value)
    {
        if (!value)
        {
            return;
        }

        if (!_loaded)
        {
            _ = EnsureLoadedAsync();
        }
        else if (DateTime.UtcNow - _readAt > RereadAfter)
        {
            _ = LoadAsync(); // 접어 둔 사이 바뀌었을 수 있다: 있던 것을 보이면서 뒤에서 다시 읽는다
        }
    }

    private async Task LoadAsync()
    {
        if (_provider is null || string.IsNullOrEmpty(Path))
        {
            return;
        }

        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        IsLoading = true;
        var folders = new List<FsEntry>();
        try
        {
            var at = Navigation.PathUtil.IsSftp(Path) ? new FsPath(ProviderId.Sftp, Path) : FsPath.Local(Path);
            await foreach (var batch in _provider.ListBatchedAsync(at, cts.Token))
            {
                folders.AddRange(batch.Where(e =>
                    e.Kind == FsKind.Folder || (e.Kind == FsKind.Link && (e.Attributes & FileAttributes.Directory) != 0)));
            }

            if (cts != _cts)
            {
                return; // 더 새로 읽기 시작했다
            }

            var visible = Visible(folders);
            if (visible.Count == 0 && IsDriveRoot)
            {
                NotLoaded(); // 아직 준비되지 않은 드라이브(로그인 전 등)일 수 있다: 화살표를 남겨 다시 펼쳐 볼 수 있게
                return;
            }

            visible.Sort((a, b) => Files.NaturalComparer.Instance.Compare(a.Name, b.Name));
            SetChildren(visible);
            _loaded = true;
            _readAt = DateTime.UtcNow;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            if (cts == _cts && !_loaded)
            {
                NotLoaded();
            }
        }
        finally
        {
            if (cts == _cts)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>
    /// 파일 목록이 방금 읽은 이 폴더의 내용으로 하위 폴더를 맞춘다 (지운 폴더는 빼고 새 폴더는 넣는다). 디스크를 다시 읽지 않는다.
    /// 아직 펼치지 않은 폴더는 그대로 둔다: 펼칠 때 읽는다.
    /// </summary>
    internal void Sync(IReadOnlyList<FsEntry> shown)
    {
        var reading = _loading is { IsCompleted: false } || IsLoading;
        if (!_loaded && !reading)
        {
            return;
        }

        if (shown.Count == 0 && IsDriveRoot)
        {
            return; // 모두 숨김이거나 아직 준비되지 않은 드라이브: 트리는 따로 정한 대로 (Visible·NotLoaded)
        }

        if (reading)
        {
            // 먼저 시작한 읽기는 더 옛 내용일 수 있다
            _cts?.Cancel();
            _cts = null;
            IsLoading = false;
        }

        _loaded = true;
        _readAt = DateTime.UtcNow;
        if (shown.Count == Children.Count)
        {
            var names = Children.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
            if (shown.All(e => names.Contains(e.Name)))
            {
                return; // 바뀐 것이 없다 (파일만 바뀐 새로 고침이 대부분)
            }
        }

        var folders = shown.ToList();
        folders.Sort((a, b) => Files.NaturalComparer.Instance.Compare(a.Name, b.Name));
        SetChildren(folders);
    }

    /// <summary>불러온 폴더면 그 폴더만 다시 읽는다 (보고 있지 않은 폴더에서 Foldy가 지우거나 옮긴 뒤).</summary>
    internal Task ReloadAsync() => _loaded ? LoadAsync() : Task.CompletedTask;

    private bool IsDriveRoot => Path.Length == 3 && Path[1] == ':';

    /// <summary>
    /// 보일 폴더. 파일 목록과 같은 규칙: 숨김 폴더는 "숨김 파일 보기"를 켰을 때만.
    /// 맨 위 폴더가 모두 숨김인 드라이브(일부 클라우드 드라이브)는 그 폴더들을 보인다. 빼면 드라이브가 비어 보이고 펼칠 수 없다.
    /// </summary>
    private List<FsEntry> Visible(List<FsEntry> folders)
    {
        if (_showHidden())
        {
            return [.. folders];
        }

        var visible = folders.Where(e => (e.Attributes & FileAttributes.Hidden) == 0).ToList();
        return visible.Count == 0 && IsDriveRoot ? [.. folders.Where(e => !IsInternal(e.Name))] : visible;
    }

    /// <summary>Windows나 Foldy가 드라이브마다 두는 폴더 (사용자 폴더가 아니다).</summary>
    private static bool IsInternal(string name) =>
        name.StartsWith('$')
        || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)
        || name.Equals("RECYCLER", StringComparison.OrdinalIgnoreCase)
        || name.Equals(Foldy.Core.History.VersionHistory.FolderName, StringComparison.OrdinalIgnoreCase);

    /// <summary>읽지 못했다: 화살표를 되돌려 접어 둔다. 비워 두면 화살표가 사라져 다시 펼칠 수 없다.</summary>
    private void NotLoaded()
    {
        _loaded = false;
        Children.Clear();
        Children.Add(Placeholder);
        IsExpanded = false;
    }

    /// <summary>하위 폴더를 이 목록으로 맞춘다. 이미 있던 폴더는 그 노드를 그대로 써서 펼친 상태·강조를 지킨다.</summary>
    private void SetChildren(List<FsEntry> folders)
    {
        // 이름으로 견준다: 파일 목록이 준 위치는 주소에 입력한 대로라 대소문자가 트리와 다를 수 있다
        var wanted = folders.Select(f => (f.Name, Path: Navigation.PathUtil.IsSftp(Path) ? JoinSftp(Path, f.Name) : f.Path.Value)).ToList();
        var names = wanted.Select(w => w.Name).ToHashSet(StringComparer.Ordinal);
        for (var i = Children.Count - 1; i >= 0; i--)
        {
            // 지금 보는 폴더가 든 가지는 남긴다 (고른 항목을 빼면 트리가 위 폴더를 골라 패널이 옮겨 간다)
            if (Children[i].Path.Length == 0 || (!names.Contains(Children[i].Name) && !Children[i].HoldsSelection))
            {
                Children.RemoveAt(i);
            }
        }

        var old = Children.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        var at = 0;
        foreach (var (name, path) in wanted)
        {
            if (old.Contains(name))
            {
                at = Math.Max(at, Children.IndexOf(Children.First(c => c.Name == name)) + 1);
            }
            else
            {
                Children.Insert(at++, new FolderNode(_provider, name, path, glyph: Foldy.Core.Managed.ManagedFolders.IsRoot(path) ? ManagedGlyph : null, showHidden: _showHidden));
            }
        }
    }

    private bool HoldsSelection => Path.Length > 0 && (IsSelected || Children.Any(c => c.HoldsSelection));

    /// <summary>불러온 폴더들을 다시 읽는다 ("숨김 파일 보기"를 바꿨을 때). 펼친 상태는 그대로.</summary>
    public async Task RefreshAsync()
    {
        if (!_loaded)
        {
            return; // 펼칠 때 지금 설정으로 읽는다
        }

        await LoadAsync();
        foreach (var c in Children.ToList())
        {
            await c.RefreshAsync();
        }
    }

    /// <summary>관리 방식을 정한 폴더의 트리 표시 (깃발).</summary>
    public const string ManagedGlyph = "";

    private static string JoinSftp(string parent, string name) => parent.TrimEnd('/') + "/" + name;
}

/// <summary>
/// 트리 뿌리: 기본 폴더(바탕 화면·다운로드·문서·사진·동영상, <see cref="StandardFolders"/>) + 드라이브.
/// 패널의 현재 탭이 SFTP면 <see cref="ShowFor"/>가 그 서버의 트리(처음 연 폴더 + /)로 바꾸고, 로컬 탭이면 되돌린다.
/// </summary>
public sealed class FolderTreeViewModel
{
    private readonly IFileSystemProvider _provider;
    private readonly Func<bool>? _showHidden;

    public FolderTreeViewModel(IFileSystemProvider provider, IEnumerable<DriveItem> drives, Func<bool>? showHidden = null)
    {
        _provider = provider;
        _showHidden = showHidden;
        foreach (var f in StandardFolders.All())
        {
            Roots.Add(new FolderNode(provider, f.Name, f.Path, glyph: f.Glyph, showHidden: _showHidden));
        }

        SetDrives(drives);
    }

    private readonly List<FolderNode> _local = [];
    private readonly Dictionary<string, string> _sftpStart = new(StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<FolderNode> Roots { get; } = [];

    /// <summary>지금 보여 주는 SFTP 서버 뿌리(sftp://user@host:port/). 로컬 트리면 null.</summary>
    public string? SftpRoot { get; private set; }

    /// <summary>패널의 현재 위치에 맞춰 트리를 고른다. 같은 서버 안에서 옮겨 다닐 때는 그대로 둔다.</summary>
    public void ShowFor(string? location)
    {
        var root = Navigation.PathUtil.SftpRoot(location);
        if (root is null)
        {
            if (SftpRoot is not null)
            {
                SftpRoot = null;
                Replace(_local);
            }

            return;
        }

        _sftpStart.TryAdd(root, location!);
        if (string.Equals(root, SftpRoot, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SftpRoot = root;
        var server = root[Navigation.PathUtil.SftpScheme.Length..].TrimEnd('/');
        var nodes = new List<FolderNode>();
        var start = _sftpStart[root];
        if (!string.Equals(start.TrimEnd('/'), root.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
        {
            nodes.Add(new FolderNode(_provider, Navigation.PathUtil.DisplayName(start), start, glyph: "\uE80F", showHidden: _showHidden));
        }

        nodes.Add(new FolderNode(_provider, server + " (/)", root, glyph: "\uE968", showHidden: _showHidden));
        Replace(nodes);

        // 접힌 채로 두면 서버에 무엇이 있는지 안 보인다: 처음 연 폴더와 / 를 한 단계 펼친다 (폴더마다 목록 한 번, 느린 서버는 각자 불러오는 중 표시)
        foreach (var n in nodes)
        {
            n.IsExpanded = true;
        }
    }

    /// <summary>"숨김 파일 보기"가 바뀌었다: 불러온 폴더를 새 설정으로 다시 읽는다 (SFTP에는 숨김 표시가 없어 그대로).</summary>
    public Task RefreshAsync() => Task.WhenAll(_local.ToList().Select(n => n.RefreshAsync()));

    /// <summary>파일 목록이 읽은 내용과 Foldy가 한 바꾸기를 따라간다.</summary>
    public void Follow(Tabs.TabEnvironment env)
    {
        env.FoldersListed += Sync;
        env.ChangedUnseen += f => _ = ReloadAsync(f);
    }

    /// <summary>파일 목록이 folder를 다 읽었다: 트리의 같은 폴더도 그 내용으로 맞춘다 (사용자 2027-01-02: 지운 폴더가 트리에 남아 있었다).</summary>
    public void Sync(string folder, IReadOnlyList<FsEntry> shownFolders)
    {
        foreach (var n in LoadedAt(folder))
        {
            n.Sync(shownFolders);
        }
    }

    /// <summary>Foldy가 folder 안을 바꿨는데 그 폴더를 보는 목록이 없다: 트리에 펼친 적이 있으면 다시 읽는다.</summary>
    public Task ReloadAsync(string folder) => Task.WhenAll(LoadedAt(folder).Select(n => n.ReloadAsync()));

    /// <summary>트리에서 그 폴더인 노드들. 다운로드처럼 즐겨찾기와 드라이브 아래 두 곳에 있을 수 있다.</summary>
    private List<FolderNode> LoadedAt(string folder)
    {
        var found = new List<FolderNode>();
        void Walk(IEnumerable<FolderNode> nodes)
        {
            foreach (var n in nodes)
            {
                if (string.IsNullOrEmpty(n.Path) || !Under(folder, n.Path))
                {
                    continue;
                }

                if (Same(folder, n.Path))
                {
                    found.Add(n);
                }
                else
                {
                    Walk(n.Children);
                }
            }
        }

        Walk(_local.Union(Roots));
        return found;
    }

    private void Replace(IEnumerable<FolderNode> nodes)
    {
        Roots.Clear();
        foreach (var n in nodes)
        {
            Roots.Add(n);
        }
    }

    private int _revealVersion;
    private FolderNode? _selected;

    /// <summary>
    /// 패널의 지금 폴더를 트리에서 찾아 위 폴더들을 펼치고 그 폴더를 강조한다 (사용자 2026-11-21: "양쪽 탐색기에 현재 폴더 위치가 표시되어야").
    /// 폴더 목록은 펼칠 때처럼 비동기로 불러온다(느린 드라이브도 화면을 막지 않음). 더 새 요청이 오면 그만둔다.
    /// 돌려주는 것: 뿌리부터 그 폴더까지의 노드 (화면이 스크롤해 보이게 할 때 쓴다). 트리에 없는 곳이면 빈 목록.
    /// </summary>
    public async Task<IReadOnlyList<FolderNode>> RevealAsync(string? path)
    {
        var version = ++_revealVersion;
        if (string.IsNullOrEmpty(path))
        {
            Select(null);
            return [];
        }

        // 가장 깊이 맞는 뿌리 (문서·바탕 화면 같은 즐겨찾기가 드라이브보다 가깝다)
        var node = Roots.Where(r => Under(path, r.Path)).OrderByDescending(r => r.Path.TrimEnd('\\', '/').Length).FirstOrDefault();
        var chain = new List<FolderNode>();
        while (node is not null)
        {
            chain.Add(node);
            if (Same(node.Path, path))
            {
                break;
            }

            await node.EnsureLoadedAsync();
            if (version != _revealVersion)
            {
                return [];
            }

            if (!node.IsLoaded)
            {
                break; // 읽지 못했다: 접힌 채로 두고, 다시 펼치거나 다시 옮겨 오면 다시 읽는다
            }

            node.IsExpanded = true;
            node = node.Children.FirstOrDefault(c => !string.IsNullOrEmpty(c.Path) && Under(path, c.Path));
        }

        if (version != _revealVersion)
        {
            return [];
        }

        Select(chain.Count > 0 && Same(chain[^1].Path, path) ? chain[^1] : null);
        return chain;
    }

    private void Select(FolderNode? node)
    {
        if (ReferenceEquals(_selected, node))
        {
            return;
        }

        if (_selected is not null)
        {
            _selected.IsSelected = false;
        }

        _selected = node;
        if (node is not null)
        {
            node.IsSelected = true;
        }
    }

    private static string Norm(string p) => p.Length > 3 || Navigation.PathUtil.IsSftp(p) ? p.TrimEnd('\\', '/') : p;

    public static bool Same(string a, string b) => string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>path가 folder 자신이거나 그 아래인가.</summary>
    public static bool Under(string path, string folder)
    {
        if (Same(path, folder))
        {
            return true;
        }

        var f = folder.TrimEnd('\\', '/');
        if (!path.StartsWith(f, StringComparison.OrdinalIgnoreCase) || path.Length <= f.Length)
        {
            return false;
        }

        var c = path[f.Length];
        return c is '\\' or '/';
    }

    public void SetDrives(IEnumerable<DriveItem> drives)
    {
        if (_local.Count == 0)
        {
            _local.AddRange(Roots); // 즐겨찾기 (생성자에서 넣은 것)
        }

        // 드라이브 목록은 색인 상태 글 등으로 자주 다시 온다: 같은 드라이브는 그 노드를 그대로 써서 펼친 상태·강조를 지킨다
        // (예전에는 매번 새 노드로 바꿔 트리가 저절로 접혔다)
        var old = _local.Where(n => n.Path.Length == 3 && n.Path[1] == ':').ToList();
        _local.RemoveAll(n => n.Path.Length == 3 && n.Path[1] == ':');

        foreach (var d in drives)
        {
            var glyph = d.Kind switch
            {
                DriveKind.Network => "",
                DriveKind.Removable => "",
                DriveKind.CdRom => "",
                _ => "",
            };
            var keep = old.FirstOrDefault(n => string.Equals(n.Path, d.Root, StringComparison.OrdinalIgnoreCase) && n.Name == d.Display && n.Glyph == glyph);
            _local.Add(keep ?? new FolderNode(_provider, d.Display, d.Root, glyph: glyph, showHidden: _showHidden));
        }

        if (SftpRoot is null && !Roots.SequenceEqual(_local))
        {
            Replace(_local);
        }
    }
}
