using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Foldy.Core.Compress;
using Foldy.Core.Localization;
using Foldy.Presentation.Files;

namespace Foldy.App;

/// <summary>
/// 폴더 안의 파일과 폴더를 한 목록에 보여 주고 왼쪽 체크 상자로 여러 개를 고르게 한다 (사용자 2026-12-25).
/// 폴더 안으로 들어가거나 다른 폴더로 가도 고른 것은 남는다.
/// </summary>
public partial class PickList : UserControl
{
    private readonly CompressPicks _picks = new();
    private IReadOnlyList<PickRow> _rows = [];
    private string _folder = "";
    private int _loads;
    private bool _updatingAll;

    public PickList(string folder, IReadOnlyList<string> chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        InitializeComponent();
        foreach (var p in chosen)
        {
            _picks.Set(p, true);
        }

        Loading = OpenAsync(folder);
        ShowSummary();
    }

    /// <summary>지금 폴더를 다 읽으면 끝난다 (화면 시험·그림 찍기용).</summary>
    internal Task Loading { get; private set; }

    public IReadOnlyList<string> Picked => _picks.Paths;

    private async Task OpenAsync(string folder)
    {
        var load = ++_loads;
        _folder = folder;
        Here.Text = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) is { Length: > 0 } n ? n : folder;
        Here.ToolTip = folder;
        UpButton.IsEnabled = Path.GetDirectoryName(folder) is not null;
        Rows.ItemsSource = _rows = [];
        Notice.Text = Loc.T("cz.looking");
        IReadOnlyList<PickRow> rows;
        string notice;
        try
        {
            rows = await Task.Run(() => Read(folder));
            notice = rows.Count == 0 ? Loc.T("cz.pick.empty") : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            rows = [];
            notice = Loc.F("cz.pick.cantOpen", ex.Message);
        }

        if (load != _loads)
        {
            return; // 읽는 동안 다른 폴더로 갔다
        }

        foreach (var r in rows)
        {
            r.Changed = OnRowChanged;
        }

        Rows.ItemsSource = _rows = rows;
        Notice.Text = notice;
        if (rows.FirstOrDefault(r => r.IsPicked) is { } first)
        {
            Rows.ScrollIntoView(first); // 미리 고른 것이 아래쪽에 있어도 바로 보이게
        }
    }

    /// <summary>숨긴 것과 시스템 파일은 탐색기처럼 보이지 않는다.</summary>
    private IReadOnlyList<PickRow> Read(string folder)
    {
        var opts = new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, IgnoreInaccessible = false };
        var picked = _picks.Paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var inside = picked.Contains(folder) || _picks.IsInsidePicked(folder);
        return [.. new DirectoryInfo(folder).EnumerateFileSystemInfos("*", opts)
            .Select(i => new PickRow(i.FullName, i.Name, i is DirectoryInfo, i is FileInfo f ? FileItem.FormatBytes(f.Length) : "", inside || picked.Contains(i.FullName), !inside))
            .OrderBy(r => !r.IsFolder).ThenBy(r => r.Name, new NaturalComparer())];
    }

    private void Go(string folder) => Loading = OpenAsync(folder);

    private void OnRowChanged(PickRow row)
    {
        _picks.Set(row.Path, row.IsPicked);
        if (!_updatingAll)
        {
            ShowSummary();
        }
    }

    private void ShowSummary()
    {
        var names = string.Join(", ", _picks.Paths.Take(5).Select(p => Path.GetFileName(p)));
        Summary.Text = _picks.Paths.Count == 0 ? Loc.T("cz.pick.none") : Loc.F("cz.pick.count", _picks.Paths.Count, _picks.Paths.Count > 5 ? names + "…" : names);
    }

    private void OnUp(object sender, RoutedEventArgs e)
    {
        if (Path.GetDirectoryName(_folder) is { } up)
        {
            Go(up);
        }
    }

    private void OnOther(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("cz.pick.other"), InitialDirectory = _folder };
        if (d.ShowDialog(Window.GetWindow(this)) == true)
        {
            Go(d.FolderName);
        }
    }

    private void OnToggleAll(object sender, RoutedEventArgs e)
    {
        var can = _rows.Where(r => r.CanChange).ToList();
        var on = can.Any(r => !r.IsPicked);
        _updatingAll = true;
        can.ForEach(r => r.IsPicked = on);
        _updatingAll = false;
        ShowSummary();
    }

    private void OnOpenRow(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PickRow { IsFolder: true } row)
        {
            Go(row.Path);
        }
    }

    /// <summary>폴더 이름을 두 번 누르면 들어간다. 체크는 두 번 바뀌어 처음 그대로다.</summary>
    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && (e.OriginalSource as FrameworkElement)?.DataContext is PickRow { IsFolder: true } row)
        {
            Go(row.Path);
        }
    }
}

/// <summary>고르는 목록의 한 줄.</summary>
public sealed class PickRow(string path, string name, bool isFolder, string size, bool isPicked, bool canChange) : INotifyPropertyChanged
{
    private bool _isPicked = isPicked;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal Action<PickRow>? Changed { get; set; }

    public string Path { get; } = path;

    public string Name { get; } = name;

    public string Label => (IsFolder ? "📁 " : "📄 ") + Name;

    public string OpenName => $"{Loc.T("cz.pick.open")}: {Name}";

    public bool IsFolder { get; } = isFolder;

    public string Size { get; } = size;

    /// <summary>위 폴더를 이미 골랐으면 저절로 들어가므로 바꿀 수 없다.</summary>
    public bool CanChange { get; } = canChange;

    public bool IsPicked
    {
        get => _isPicked;
        set
        {
            if (_isPicked != value)
            {
                _isPicked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPicked)));
                Changed?.Invoke(this);
            }
        }
    }
}
