using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Foldy.Presentation.Navigation;
using Foldy.Presentation.Templates;

namespace Foldy.UI.Templates;

/// <summary>
/// 폴더 설명 편집기. 처음에는 세 가지만 묻는 작은 창이고, [더 적기]를 누르면 넓어져 하는 일별 칸·태그·메모(왼쪽 입력, 오른쪽 미리보기)가 나온다.
/// <see cref="TemplateDialogs.ShowDescriptionEditor"/>로 연다.
/// </summary>
public partial class DescriptionEditorWindow : Window
{
    private const double SmallWidth = 700;
    private const double BigWidth = 920;
    private const double BigHeight = 830;

    public DescriptionEditorWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            ShowFolder(SmallWidth - 60);
            if (e.OldValue is INotifyPropertyChanged old)
            {
                old.PropertyChanged -= OnModelChanged;
            }

            if (e.NewValue is INotifyPropertyChanged now)
            {
                now.PropertyChanged += OnModelChanged;
                Fit();
            }
        };
        Loaded += (_, _) => TitleBox.Focus(); // 바로 첫 칸부터 적게
    }

    private void OnFolderRowSized(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
        {
            ShowFolder(e.NewSize.Width);
        }
    }

    /// <summary>폴더 위치를 두 줄 안에 들어가는 만큼 보인다. 드라이브와 끝 폴더 이름은 늘 남는다.</summary>
    private void ShowFolder(double rowWidth)
    {
        if (DataContext is not DescriptionEditorViewModel { Folder: { Length: > 0 } folder })
        {
            return;
        }

        var room = Math.Max(120, rowWidth - 40); // 폴더 그림 자리를 뺀 폭
        var probe = new TextBlock { FontFamily = FontFamily, FontSize = FolderText.FontSize, TextWrapping = TextWrapping.Wrap };
        double Height(string before, string last)
        {
            Fill(probe, before, last);
            probe.Measure(new Size(room, double.PositiveInfinity));
            return probe.DesiredSize.Height;
        }

        var twoLines = (Height("", "가A") * 2) + 1;
        var text = PathShortener.Fit(folder, t => Height(t.Before, t.Last) <= twoLines);
        Fill(FolderText, text.Before, text.Last);
    }

    private static void Fill(TextBlock block, string before, string last)
    {
        block.Inlines.Clear();
        block.Inlines.Add(new Run(before));
        block.Inlines.Add(new Run(last) { FontWeight = FontWeights.Bold });
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DescriptionEditorViewModel.ShowMore))
        {
            Fit();
        }
    }

    /// <summary>접으면 글 높이에 맞는 작은 창, 펼치면 메모까지 보이는 큰 창. 화면 밖으로 나가지 않게 옮긴다.</summary>
    private void Fit()
    {
        var area = SystemParameters.WorkArea;
        if (DataContext is DescriptionEditorViewModel { ShowMore: true })
        {
            SizeToContent = SizeToContent.Manual;
            Width = Math.Min(BigWidth, area.Width);
            Height = Math.Min(BigHeight, area.Height);
        }
        else
        {
            Width = Math.Min(SmallWidth, area.Width);
            SizeToContent = SizeToContent.Height;
        }

        if (IsLoaded && Owner is { WindowState: WindowState.Normal } o)
        {
            // 주인 창의 가운데를 지킨다
            UpdateLayout();
            Left = o.Left + ((o.ActualWidth - ActualWidth) / 2);
            Top = Math.Max(area.Top, o.Top + ((o.ActualHeight - ActualHeight) / 2));
        }
        else if (IsLoaded)
        {
            UpdateLayout();
            Left = area.Left + ((area.Width - ActualWidth) / 2);
            Top = area.Top + ((area.Height - ActualHeight) / 2);
        }
    }
}
