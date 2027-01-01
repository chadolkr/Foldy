using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Foldy.Core.Descriptions;
using Foldy.Core.Localization;
using Serilog;

namespace Foldy.App;

/// <summary>
/// 인수인계용 폴더 목차 (1.36.0, 사용자: "인수인계서에 포함할 폴더 목차(설명포함) 문서 파일이 있으면 좋겠다",
/// "hwpx docx xlsx text md 이것 중에 하나 선택받고 저장"). 문서에 붙일 표로 복사하거나 다섯 가지 파일로 저장한다.
/// </summary>
internal sealed partial class FolderOutlineWindow : Window
{
    private sealed record Row(OutlineRow Source, IReadOnlyList<FieldDef> Fields)
    {
        public string Name => $"{Source.Number}  {Source.Name}";

        public string Text => FolderOutline.Cells(Source)[2];

        public double Shade => Source.Text.Length > 0 ? 1 : 0.7;

        public string Facts => string.Join(" · ", Fields.Zip(Source.Values).Where(f => f.Second.Length > 0).Select(f => $"{f.First.Label}: {f.Second}"));

        public Thickness Indent => new((Source.Depth - 1) * 24, 0, 0, 0);
    }

    private readonly Func<string, FolderNote?> _note;
    private readonly Action<string> _show;
    private readonly DateOnly _today;
    private CancellationTokenSource _cts = new();
    private string _folder;
    private int _depth = 2;
    private FolderOutline? _outline;
    private string? _saved;

    public FolderOutlineWindow(string folder, Func<string, FolderNote?> note, Action<string> show, DateOnly? today = null)
    {
        InitializeComponent();
        _folder = folder;
        _note = note;
        _show = show;
        _today = today ?? DateOnly.FromDateTime(DateTime.Today);
        for (var i = 1; i <= FolderOutline.MaxDepth; i++)
        {
            var depth = i;
            var chip = new ToggleButton { Content = Loc.F("outline.level", i), Tag = i, Style = (Style)FindResource("Tpl.Chip") };
            System.Windows.Automation.AutomationProperties.SetName(chip, Loc.F("outline.level", i));
            chip.Click += (_, _) =>
            {
                _depth = depth;
                _ = LoadAsync();
            };
            Depths.Children.Add(chip);
        }

        Loaded += (_, _) =>
        {
            _ = LoadAsync();
            CopyButton.Focus();
        };
        Closed += (_, _) => _cts.Cancel();
    }

    /// <summary>폴더 이름과 설명을 뒤에서 모은다. 느린 드라이브에서도 창이 멈추지 않고, 다시 고르면 앞의 것은 그만둔다.</summary>
    private async Task LoadAsync()
    {
        await _cts.CancelAsync();
        var cts = _cts = new CancellationTokenSource();
        foreach (var c in Depths.Children.OfType<ToggleButton>())
        {
            c.IsChecked = (int)c.Tag == _depth;
        }

        _outline = null;
        FolderText.Text = _folder;
        Count.Text = Loc.T("outline.loading");
        List.ItemsSource = null;
        Empty.Visibility = Result.Visibility = ShowButton.Visibility = Visibility.Collapsed;
        CopyButton.IsEnabled = SaveButton.IsEnabled = false;
        FolderOutline o;
        try
        {
            var (folder, depth) = (_folder, _depth);
            o = await Task.Run(() => FolderOutline.Build(folder, depth, _today, _note, ct: cts.Token), cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        _outline = o;
        List.ItemsSource = o.Rows.Select(r => new Row(r, o.Fields)).ToList();
        var written = o.Rows.Count(r => r.Text.Length > 0 || r.Values.Any(v => v.Length > 0));
        Count.Text = Loc.F("outline.count", o.Rows.Count, written) + (o.Truncated ? " " + Loc.F("outline.cut", o.Rows.Count) : "");
        Empty.Visibility = o.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CopyButton.IsEnabled = SaveButton.IsEnabled = o.Rows.Count > 0;
    }

    private void OnPick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("outline.pick"), InitialDirectory = _folder };
        if (dlg.ShowDialog(this) == true)
        {
            _folder = dlg.FolderName;
            _ = LoadAsync();
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_outline is not { } o)
        {
            return;
        }

        try
        {
            // 표를 아는 프로그램(한글·워드·엑셀·메일)은 HTML을, 메모장은 글을 가져간다
            var data = new DataObject();
            data.SetData(DataFormats.Html, FolderOutlineFile.ToClipboardHtml(o));
            data.SetData(DataFormats.UnicodeText, FolderOutlineFile.ToText(o));
            Clipboard.SetDataObject(data, copy: true);
            Say(Loc.F("outline.copied", o.Rows.Count));
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Say(Loc.T("note.win.copyFail"));
        }
    }

    /// <summary>[파일로 저장]: 다섯 가지 가운데 고르게 한다. 한국어에서는 한글 문서를, 다른 언어에서는 워드를 먼저 보인다.</summary>
    private void OnSave(object sender, RoutedEventArgs e)
    {
        OutlineFormat[] order = Loc.Current == "ko"
            ? [OutlineFormat.Hwpx, OutlineFormat.Docx, OutlineFormat.Xlsx, OutlineFormat.Text, OutlineFormat.Markdown]
            : [OutlineFormat.Docx, OutlineFormat.Xlsx, OutlineFormat.Text, OutlineFormat.Markdown, OutlineFormat.Hwpx];
        var menu = new ContextMenu { PlacementTarget = SaveButton, Placement = PlacementMode.Top };
        foreach (var f in order)
        {
            var item = new MenuItem { Header = FormatName(f), MinHeight = 32 };
            item.Click += (_, _) => Save(f);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private static string FormatName(OutlineFormat f) => Loc.T("outline.f." + FolderOutlineFile.Extension(f)[1..]) + $" (*{FolderOutlineFile.Extension(f)})";

    private void Save(OutlineFormat format)
    {
        if (_outline is not { } o)
        {
            return;
        }

        var ext = FolderOutlineFile.Extension(format);
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = Loc.T("outline.save"),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), // 읽기만 되는 공용 폴더일 수 있어 그 폴더를 권하지 않는다
            FileName = string.Concat(o.Title.Split(Path.GetInvalidFileNameChars())).Trim() + ext,
            DefaultExt = ext,
            Filter = FormatName(format) + "|*" + ext,
            AddExtension = true,
        };
        if (dlg.ShowDialog(this) == true)
        {
            SaveTo(dlg.FileName, format);
        }
    }

    private void SaveTo(string path, OutlineFormat format)
    {
        try
        {
            File.WriteAllBytes(path, FolderOutlineFile.Create(_outline!, format));
            _saved = path;
            Say(Loc.F("outline.saved", Path.GetFileName(path)));
            ShowButton.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Saving the folder outline failed");
            Say(Loc.T("outline.saveFail"));
        }
    }

    private void OnShow(object sender, RoutedEventArgs e)
    {
        if (_saved is not null)
        {
            Close();
            _show(_saved);
        }
    }

    private void Say(string text)
    {
        Result.Text = text;
        Result.Visibility = Visibility.Visible;
    }
}
