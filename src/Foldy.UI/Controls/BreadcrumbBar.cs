using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Foldy.Presentation.Navigation;

namespace Foldy.UI.Controls;

/// <summary>
/// 경로바: 평소엔 브레드크럼(조각 버튼), 빈 곳을 누르거나 Ctrl+L이면 직접 입력 (설계서 2장 경로바).
/// Enter로 이동 요청(<see cref="NavigateRequested"/>), Esc로 취소. 디스크에 접근하지 않는다.
/// 오른쪽 끝에는 늘 (1) 누르면 직접 입력이 되는 빈 칸과 (2) 위치 복사 단추가 있다 — 창이 좁아 조각이 칸을 꽉 채워도
/// 전체 위치를 고르거나 복사할 수 있게 (사용자 2026-12-05 "주소창이 좁을 때 전체 주소를 선택할 수 없다").
/// </summary>
public sealed class BreadcrumbBar : Border
{
    public static readonly DependencyProperty PathProperty = DependencyProperty.Register(
        nameof(Path), typeof(string), typeof(BreadcrumbBar), new PropertyMetadata("", (d, _) => ((BreadcrumbBar)d).Rebuild()));

    private readonly StackPanel _crumbs = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _edit = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Stretch };
    private readonly Grid _root = new();
    private readonly Rectangle _progress;
    private readonly Button _copy;
    private readonly System.Windows.Threading.DispatcherTimer _copiedTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };

    /// <summary>복사 단추 아이콘 (Segoe Fluent Icons): 복사 / 복사했어요(체크).</summary>
    private const string CopyGlyph = "\uE8C8";
    private const string CopiedGlyph = "\uE73E";

    public BreadcrumbBar()
    {
        SetResourceReference(StyleProperty, "Foldy.InputBorder");
        Cursor = Cursors.IBeam;
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _crumbs,
            Margin = new Thickness(4, 0, 4, 0),
            Focusable = false,
        };
        _progress = new Rectangle { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, RadiusX = 1, RadiusY = 1 };
        _progress.SetResourceReference(Shape.FillProperty, "Brush.Progress");

        // 조각이 칸을 꽉 채워도 늘 남는 빈 칸: 누르면 전체 위치를 직접 적거나 고를 수 있다
        var editSpot = new Border
        {
            Width = 22,
            Background = Brushes.Transparent, // 눌리게
            ToolTip = Foldy.Core.Localization.Loc.T("pane.path.edit.tip"),
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(editSpot, "PathEditSpot");

        _copy = new Button
        {
            Content = CopyGlyph,
            Padding = new Thickness(6, 2, 6, 2),
            MinHeight = 28,
            MinWidth = 28,
            Margin = new Thickness(0, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Cursor = Cursors.Hand,
            Focusable = false,
            ToolTip = Foldy.Core.Localization.Loc.T("pane.path.copy.tip"),
        };
        _copy.SetResourceReference(StyleProperty, "Foldy.CrumbButton");
        _copy.SetResourceReference(Control.FontFamilyProperty, "Font.Icon");
        _copy.SetResourceReference(Control.ForegroundProperty, "Brush.TextSecondary");
        _copy.FontSize = 13;
        System.Windows.Automation.AutomationProperties.SetName(_copy, Foldy.Core.Localization.Loc.T("pane.path.copy"));
        System.Windows.Automation.AutomationProperties.SetAutomationId(_copy, "PathCopyButton");
        _copy.Click += (_, _) => CopyRequested?.Invoke();
        _copiedTimer.Tick += (_, _) =>
        {
            _copiedTimer.Stop();
            _copy.Content = CopyGlyph;
            _copy.SetResourceReference(Control.ForegroundProperty, "Brush.TextSecondary");
        };

        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(editSpot, 1);
        Grid.SetColumn(_copy, 2);
        Grid.SetColumnSpan(_edit, 2);
        Grid.SetColumnSpan(_progress, 3);
        _root.Children.Add(scroller);
        _root.Children.Add(editSpot);
        _root.Children.Add(_edit);
        _root.Children.Add(_copy);
        _root.Children.Add(_progress);
        Child = _root;

        MouseLeftButtonDown += (_, e) =>
        {
            if (!IsInsideButton(e.OriginalSource as DependencyObject))
            {
                BeginEdit();
                e.Handled = true;
            }
        };
        _edit.KeyDown += OnEditKey;
        _edit.LostKeyboardFocus += (_, _) => EndEdit();
        scroller.Loaded += (_, _) => scroller.ScrollToRightEnd();
        _crumbs.SizeChanged += (_, _) => scroller.ScrollToRightEnd();
    }

    public string Path
    {
        get => (string)GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    /// <summary>위치 복사 단추를 눌렀을 때 (복사와 안내는 받는 쪽이 한다).</summary>
    public event Action? CopyRequested;

    /// <summary>복사했다고 단추에 잠깐 체크 표시 (1.5초 뒤 저절로 돌아간다).</summary>
    public void ShowCopied()
    {
        _copy.Content = CopiedGlyph;
        _copy.SetResourceReference(Control.ForegroundProperty, "Brush.Accent");
        _copiedTimer.Stop();
        _copiedTimer.Start();
    }

    private static bool IsInsideButton(DependencyObject? d)
    {
        while (d is not null and not BreadcrumbBar)
        {
            if (d is Button)
            {
                return true;
            }

            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }

        return false;
    }

    /// <summary>사용자가 입력하거나 조각을 눌러 이동을 요청했을 때.</summary>
    public event Action<string>? NavigateRequested;

    public bool IsEditing => _edit.Visibility == Visibility.Visible;

    /// <summary>0~1이면 진행선 표시, null이면 숨김 (300ms 이후에만 보이게 하는 것은 호출자 책임).</summary>
    public void SetProgress(double? fraction)
    {
        _progress.Width = fraction is { } f ? Math.Max(0, ActualWidth * f) : 0;
    }

    public void BeginEdit()
    {
        _edit.Text = Path;
        _edit.Visibility = Visibility.Visible;
        _crumbs.Visibility = Visibility.Hidden;
        _edit.Focus();
        _edit.SelectAll();
    }

    private void EndEdit()
    {
        _edit.Visibility = Visibility.Collapsed;
        _crumbs.Visibility = Visibility.Visible;
    }

    private void OnEditKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var text = _edit.Text;
            EndEdit();
            NavigateRequested?.Invoke(text);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            EndEdit();
            e.Handled = true;
        }
    }

    /// <summary>
    /// 끌어 놓기 (1.24.0, 탐색기와 같게): 이 요소(끌기 이벤트의 OriginalSource) 위에 있는 폴더 이름 칸과 그 폴더 위치.
    /// 위치를 직접 입력하는 중이거나 칸 밖이면 null.
    /// </summary>
    public (string Path, FrameworkElement Element)? SegmentAt(object? source)
    {
        if (IsEditing)
        {
            return null;
        }

        for (var d = source as DependencyObject; d is not null && d != this; d = DropOutline.Parent(d))
        {
            if (d is Button { Tag: string path } b && path.Length > 0 && _crumbs.Children.Contains(b))
            {
                return (path, b);
            }
        }

        return null;
    }

    private void Rebuild()
    {
        _crumbs.Children.Clear();
        var segs = PathUtil.Segments(Path ?? "");
        for (var i = 0; i < segs.Count; i++)
        {
            if (i > 0)
            {
                var sep = new TextBlock { Text = "", FontSize = 9, Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
                sep.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Icon");
                sep.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
                _crumbs.Children.Add(sep);
            }

            var target = segs[i].Path;
            var b = new Button
            {
                Content = segs[i].Name,
                Padding = new Thickness(6, 2, 6, 2),
                MinHeight = 28, // 누르는 곳은 넉넉하게
                MinWidth = 28,
                VerticalAlignment = VerticalAlignment.Stretch,
                Cursor = Cursors.Hand,
                ToolTip = target,
                Tag = target, // 끌어 놓을 폴더 (SegmentAt)
                Focusable = false,
            };
            b.SetResourceReference(StyleProperty, "Foldy.CrumbButton");
            b.Click += (_, _) => NavigateRequested?.Invoke(target);
            _crumbs.Children.Add(b);
        }
    }
}
