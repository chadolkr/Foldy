using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Foldy.Core.Descriptions;
using Foldy.Core.Localization;

namespace Foldy.App;

/// <summary>
/// 설명 적은 폴더 모아 보기 (1.34.0): 마감이 가까운 순서로 보이고, 낱말·#태그·상태로 거르고, 엑셀용 표로 복사한다.
/// 모으는 동안에도 전에 모은 것을 먼저 보여 준다.
/// </summary>
internal sealed partial class FolderNotesWindow : Window
{
    private const int MaxTags = 8;

    private sealed record Row(FolderNote Note, DateOnly Today)
    {
        public string Name => Note.Name;

        public string Title => Note.Description.Headline;

        public string Facts => string.Join(" · ", Note.Facts(Today));

        public string Folder => Note.Folder;

        public bool IsOver => Note.Description.DaysLeft(Today) < 0;
    }

    private readonly Func<CancellationToken, Task<IReadOnlyList<FolderNote>>> _collect;
    private readonly Action<string> _open;
    private readonly Action<Window, string> _edit;
    private readonly string? _here;
    private readonly CancellationTokenSource _cts = new();
    private readonly DateOnly _today;
    private IReadOnlyList<FolderNote> _notes;
    private string _filter = "all";
    private bool _loading;

    public FolderNotesWindow(IReadOnlyList<FolderNote> known, Func<CancellationToken, Task<IReadOnlyList<FolderNote>>> collect, Action<string> open, Action<Window, string> edit, DateOnly? today = null, string? here = null)
    {
        InitializeComponent();
        _today = today ?? DateOnly.FromDateTime(DateTime.Today);
        _notes = known;
        _collect = collect;
        _open = open;
        _edit = edit;
        _here = here;
        Loaded += (_, _) =>
        {
            Query.Focus();
            _ = LoadAsync();
        };
        Closed += (_, _) => _cts.Cancel();
        Render();
    }

    private async Task LoadAsync()
    {
        _loading = true;
        Render();
        try
        {
            _notes = await _collect(_cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        _loading = false;
        Render();
    }

    private bool InFilter(FolderNote n) => _filter switch
    {
        "all" => true,
        "soon" => n.Description.DaysLeft(_today) <= 7,
        ['#', .. var tag] => n.Description.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase),
        _ => n.Description.Fields.TryGetValue(FolderFields.Status, out var s) && s == _filter,
    };

    private void Render()
    {
        BuildChips();
        var keep = (List.SelectedItem as Row)?.Folder;
        var rows = FolderNoteBook.InOrder(_notes.Where(n => InFilter(n) && n.Matches(Query.Text))).Select(n => new Row(n, _today)).ToList();
        List.ItemsSource = rows;
        List.SelectedItem = rows.FirstOrDefault(r => r.Folder == keep) ?? rows.FirstOrDefault();
        Count.Text = _loading ? Loc.T("note.win.loading") : Loc.F("note.win.count", rows.Count);
        Empty.Text = Loc.T(_notes.Count == 0 ? "note.win.none" : "note.win.nomatch");
        Empty.Visibility = rows.Count == 0 && !_loading ? Visibility.Visible : Visibility.Collapsed;
        StartButton.Visibility = _notes.Count == 0 && !_loading && _here is not null ? Visibility.Visible : Visibility.Collapsed;
        StartButton.ToolTip = _here;
        CopyButton.IsEnabled = rows.Count > 0;
        OnSelected(this, null);
    }

    /// <summary>거르기 단추: 모두 · 마감 7일 안 · 쓰인 상태 · 많이 쓰인 태그. 해당하는 폴더가 없는 단추는 만들지 않는다.</summary>
    private void BuildChips()
    {
        List<(string Id, string Name)> chips = [("all", Loc.T("note.win.all"))];
        void Add(string id, string name, int count)
        {
            if (count > 0)
            {
                chips.Add((id, $"{name} {count:N0}"));
            }
        }

        Add("soon", Loc.T("note.win.soon"), _notes.Count(n => n.Description.DaysLeft(_today) <= 7));
        foreach (var s in FolderFields.Statuses)
        {
            Add(s, FolderFields.StatusName(s), _notes.Count(n => n.Description.Fields.TryGetValue(FolderFields.Status, out var v) && v == s));
        }

        foreach (var t in _notes.SelectMany(n => n.Description.Tags).GroupBy(t => t, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCulture).Take(MaxTags))
        {
            Add("#" + t.Key, "#" + t.Key, t.Count());
        }

        if (chips.TrueForAll(c => c.Id != _filter))
        {
            _filter = "all"; // 고쳐서 없어진 태그·상태
        }

        Chips.Children.Clear();
        foreach (var (id, name) in chips)
        {
            var chip = new ToggleButton { Content = name, IsChecked = id == _filter, Style = (Style)FindResource("Tpl.Chip") };
            System.Windows.Automation.AutomationProperties.SetName(chip, name);
            chip.Click += (_, _) =>
            {
                _filter = _filter == id ? "all" : id;
                Render();
                Query.Focus();
            };
            Chips.Children.Add(chip);
        }
    }

    private void OnQueryChanged(object sender, TextChangedEventArgs e)
    {
        QueryHint.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Render();
    }

    private void OnQueryKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Down or Key.Up && List.Items.Count > 0)
        {
            List.SelectedIndex = Math.Clamp(List.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, List.Items.Count - 1);
            List.ScrollIntoView(List.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            OnOpen(sender, e);
            e.Handled = true;
        }
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnOpen(sender, e);
            e.Handled = true;
        }
    }

    private void OnSelected(object sender, SelectionChangedEventArgs? e) =>
        OpenButton.IsEnabled = EditButton.IsEnabled = List.SelectedItem is not null;

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(List, d) is not null)
        {
            OnOpen(sender, e);
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is Row r)
        {
            Close();
            _open(r.Folder);
        }
    }

    /// <summary>아직 적은 폴더가 없을 때: 지금 연 폴더부터 적어 본다.</summary>
    private void OnStart(object sender, RoutedEventArgs e)
    {
        if (_here is not null)
        {
            _edit(this, _here);
            _ = LoadAsync();
        }
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is Row r)
        {
            _edit(this, r.Folder);
            _ = LoadAsync();
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        var rows = List.Items.OfType<Row>().ToList();
        try
        {
            Clipboard.SetText(FolderNoteBook.ToTable(rows.Select(r => r.Note)));
            Result.Text = Loc.F("note.win.copied", rows.Count);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Result.Text = Loc.T("note.win.copyFail");
        }

        Result.Visibility = Visibility.Visible;
    }
}
