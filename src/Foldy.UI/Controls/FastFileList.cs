using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Foldy.UI.Controls;

public sealed class FileListContextEventArgs(int index, Point screenPoint) : EventArgs
{
    public int Index { get; } = index;

    public Point ScreenPoint { get; } = screenPoint;
}

/// <summary>목록 열 정의. 텍스트는 처음 보일 때 한 번만 만들어 캐시한다.</summary>
public sealed class FastColumn(string header, double width, Func<object, string> text, bool alignRight = false)
{
    public string Header { get; } = header;
    public double Width { get; set; } = width;
    public Func<object, string> Text { get; } = text;
    public bool AlignRight { get; } = alignRight;

    /// <summary>글자 크기 배율 (덜 중요한 열을 작게, 예: 수정한 날짜 0.85).</summary>
    public double FontScale { get; init; } = 1;
}

/// <summary>
/// 직접 그리는 대용량 파일 목록 (설계서 6.2의 FastFileList).
/// <list type="bullet">
/// <item>보이는 행만 DrawingContext로 그리고, 행마다 만든 FormattedText를 캐시한다. 컨테이너·바인딩·템플릿이 없다.</item>
/// <item>IScrollInfo를 직접 구현해 ScrollViewer 안에서 픽셀 단위로 스크롤한다.</item>
/// <item>선택은 비트 배열로 저장해 10만 개 전체 선택도 즉시 끝난다.</item>
/// </list>
/// 스레드 소유권: UI 스레드 전용.
/// </summary>
public sealed class FastFileList : FrameworkElement, IScrollInfo
{
    private const double CellPadding = 10;
    private const int TextCacheLimit = 2048;

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IList), typeof(FastFileList),
        new FrameworkPropertyMetadata(null, (d, e) => ((FastFileList)d).OnItemsSourceChanged((IList?)e.OldValue, (IList?)e.NewValue)));

    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight), typeof(double), typeof(FastFileList),
        new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((FastFileList)d).ResetVisuals()));

    public static readonly DependencyProperty BackgroundProperty = Panel.BackgroundProperty.AddOwner(
        typeof(FastFileList), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(FastFileList), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits, (d, _) => ((FastFileList)d).ResetVisuals()));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(
        typeof(FastFileList), new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.Inherits, (d, _) => ((FastFileList)d).ResetVisuals()));

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(
        typeof(FastFileList), new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.Inherits, (d, _) => ((FastFileList)d).ResetVisuals()));

    public static readonly DependencyProperty SecondaryForegroundProperty = Register<Brush>(nameof(SecondaryForeground), Brushes.Gray, resetText: true);
    public static readonly DependencyProperty SelectionBrushProperty = Register<Brush>(nameof(SelectionBrush), Brushes.LightBlue);
    public static readonly DependencyProperty SelectionForegroundProperty = Register<Brush>(nameof(SelectionForeground), Brushes.Black, resetText: true);
    public static readonly DependencyProperty HoverBrushProperty = Register<Brush>(nameof(HoverBrush), Brushes.WhiteSmoke);
    public static readonly DependencyProperty HeaderBackgroundProperty = Register<Brush>(nameof(HeaderBackground), Brushes.White);
    public static readonly DependencyProperty HeaderForegroundProperty = Register<Brush>(nameof(HeaderForeground), Brushes.Gray, resetText: true);
    public static readonly DependencyProperty GridLineBrushProperty = Register<Brush>(nameof(GridLineBrush), Brushes.LightGray);
    public static readonly DependencyProperty FocusBrushProperty = Register<Brush>(nameof(FocusBrush), Brushes.DodgerBlue);

    private readonly Dictionary<int, RowText> _textCache = [];
    private readonly Stopwatch _renderWatch = new();
    private INotifyCollectionChanged? _observed;
    private BitArray _selected = new(0);
    private int _selectedCount;
    private int _anchor = -1;
    private int _focus = -1;
    private int _hover = -1;
    private int _dropTarget = -1;
    private Vector _offset;
    private Size _viewport;
    private int _revealPending = -1; // 찾은 항목: 목록 크기가 정해지거나 바뀌어도 보이게 (사용자가 직접 움직이기 전까지)
    private double _renderTotalMs;
    private int _renderCount;
    private Typeface? _typeface;
    private int _resizeColumn = -1;
    private double _resizeStartX;
    private double _resizeStartWidth;
    private Point _dragStart;
    private int _dragCandidate = -1;
    private int _pendingClick = -1;
    private int _renameCandidate = -1;
    private System.Windows.Threading.DispatcherTimer? _renameTimer;
    private FormattedText[]? _headerCache;

    // 빈 곳에서 끌어 사각형으로 여러 줄 고르기 (탐색기와 같음). 좌표는 내용 기준(BandSelect 참고)
    private bool _bandCandidate;
    private bool _banding;
    private Point _bandStart;
    private Point _bandEndView;
    private BitArray? _bandBefore;
    private ModifierKeys _bandMods;
    private (int First, int Last) _bandRows = (0, -1);
    private System.Windows.Threading.DispatcherTimer? _bandTimer;

    public FastFileList()
    {
        Focusable = true;
        FocusVisualStyle = null;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(this, System.Windows.Automation.AutomationLiveSetting.Polite);
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); // Display는 Pretendard 한글 획을 빠뜨린다 (스·레·드 → ㅅㄹㄷ)
    }

    public event EventHandler? SelectionChanged;

    public event EventHandler<int>? ItemActivated;

    /// <summary>열 머리글을 눌렀을 때 (정렬). 값은 열 번호.</summary>
    public event EventHandler<int>? HeaderClicked;

    /// <summary>열 너비를 끌어서 바꾼 뒤.</summary>
    public event EventHandler? ColumnsChanged;

    /// <summary>우클릭·메뉴 키. 항목이 없는 곳이면 Index = -1 (폴더 배경 메뉴).</summary>
    public event EventHandler<FileListContextEventArgs>? ContextRequested;

    /// <summary>선택한 항목을 끌기 시작했을 때. 처리기가 DoDragDrop을 호출한다.</summary>
    public event EventHandler? DragRequested;

    /// <summary>글자를 입력했을 때 (Type-ahead).</summary>
    public event EventHandler<string>? TypeAhead;

    /// <summary>
    /// 이미 선택된 항목의 이름을 한 번 더 천천히 눌렀을 때 (탐색기와 같은 이름 바꾸기). 값은 행 번호.
    /// 두 번 누르기(열기)와 헷갈리지 않게 Windows의 두 번 누르기 시간만큼 기다린 뒤에 알린다.
    /// </summary>
    public event EventHandler<int>? RenameRequested;

    /// <summary>이름 열 앞에 그릴 아이콘 (null이면 아이콘 칸 없음).</summary>
    public Func<object, ImageSource?>? IconSelector { get; set; }

    /// <summary>이름 끝에 붙일 작은 배지 (Git 상태 M/A/?/! 등). 글자와 색.</summary>
    public Func<object, (string Text, Brush Brush)?>? BadgeSelector { get; set; }

    /// <summary>마우스를 올린 행의 설명 (예: Git 상태 뜻). null이면 툴팁 없음.</summary>
    public Func<object, string?>? ToolTipSelector { get; set; }

    /// <summary>이름 뒤 작은 상태 칩 ("작업 완료" 등). 이름을 가리지 않게 남는 자리에만 그린다.</summary>
    public Func<object, IReadOnlyList<(string Text, Brush Brush)>>? ChipSelector { get; set; }

    /// <summary>흐리게 그릴 항목 (숨김 파일 등).</summary>
    public Func<object, bool>? IsDimmed { get; set; }

    public const double IconSize = 16;

    /// <summary>첫 열(이름)이 남는 너비를 채운다. 사용자가 이름 열 너비를 직접 바꾸면 그 값을 따른다.</summary>
    public bool FillFirstColumn { get; set; } = true;

    private bool _userResizedFirst;

    /// <summary>정렬 표시를 그릴 열 (-1이면 없음).</summary>
    public int SortColumn { get; set; } = -1;

    public bool SortDescending { get; set; }

    /// <summary>행 하나의 화면 위치 (컨트롤 좌표). 이름 바꾸기 입력칸 배치용.</summary>
    /// <summary>포커스가 있는 줄의 자리 (없으면 null). 포인터가 창 밖일 때 안내(CursorHint)가 쓴다.</summary>
    public Rect? FocusedRowRect => ItemsSource is { } items && _focus >= 0 && _focus < items.Count ? RowRect(_focus) : null;

    /// <summary>
    /// 이 점(컨트롤 좌표)에 있는 항목 번호 (머리글·빈 곳이면 -1). 끌어 놓을 때 커서 아래 폴더를 찾는 데 쓴다.
    /// </summary>
    public int IndexAtPoint(Point p) => IndexAt(p);

    /// <summary>
    /// 끌어 놓으면 들어갈 폴더 줄 (없으면 -1). 그 줄에 테두리를 그려 "여기에 넣어요"를 보여 준다.
    /// </summary>
    public int DropTargetIndex
    {
        get => _dropTarget;
        set
        {
            var v = value >= 0 && value < Count ? value : -1;
            if (v != _dropTarget)
            {
                _dropTarget = v;
                InvalidateVisual();
            }
        }
    }

    public Rect RowRect(int index) => new(0, HeaderHeight + index * RowHeight - _offset.Y, ActualWidth, RowHeight);

    /// <summary>이름 칸(아이콘 뒤)의 위치.</summary>
    public Rect NameCellRect(int index)
    {
        var r = RowRect(index);
        var iconSpace = IconSelector is null ? 0 : IconSize + 6;
        var w = Columns.Count > 0 ? Columns[0].Width : r.Width;
        return new Rect(-_offset.X + CellPadding + iconSpace - 4, r.Y + 1, Math.Max(40, w - CellPadding - iconSpace), r.Height - 2);
    }

    /// <summary>한 항목에 포커스·선택을 두고 보이게 스크롤한다.</summary>
    public void FocusIndex(int index, bool select = true)
    {
        if (index < 0 || index >= Count)
        {
            return;
        }

        if (select)
        {
            SelectWithModifiers(index, ModifierKeys.None);
        }
        else
        {
            _focus = _anchor = index;
            InvalidateVisual();
        }

        ScrollIntoView(index);
    }

    /// <summary>
    /// 찾은 항목을 고르고 화면 가운데쯤 보이게 한다 (무엇이든 찾기 Ctrl+Enter·위로 가기 등, 1.14.4).
    /// 창을 막 띄워 목록 크기가 아직 0이거나 나중에 바뀌어도, 사용자가 직접 움직이기 전까지는 다시 맞춘다.
    /// </summary>
    public void RevealIndex(int index)
    {
        if (index < 0 || index >= Count)
        {
            return;
        }

        SelectWithModifiers(index, ModifierKeys.None);
        _revealPending = index;
        CenterIfHidden(index);
    }

    private void CenterIfHidden(int index)
    {
        if (_viewport.Height <= 0)
        {
            return; // 아직 크기가 없다: ArrangeOverride에서 다시
        }

        var top = index * RowHeight;
        if (top < _offset.Y || top + RowHeight > _offset.Y + _viewport.Height)
        {
            _offset.Y = top - Math.Max(0, (_viewport.Height - RowHeight) / 2);
            InvalidateScroll();
        }
    }

    /// <summary>행 텍스트가 바뀌었을 때 (폴더 크기가 늦게 채워지는 등) 캐시를 비우고 다시 그린다.</summary>
    public void InvalidateText()
    {
        _textCache.Clear();
        InvalidateVisual();
    }

    /// <summary>아이콘이 늦게 도착했을 때 다시 그린다.</summary>
    public void Redraw() => InvalidateVisual();

    public List<FastColumn> Columns { get; } = [];

    public IList? ItemsSource { get => (IList?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

    public double RowHeight { get => (double)GetValue(RowHeightProperty); set => SetValue(RowHeightProperty, value); }

    public Brush Background { get => (Brush)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }

    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    public FontFamily FontFamily { get => (FontFamily)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

    public Brush SecondaryForeground { get => (Brush)GetValue(SecondaryForegroundProperty); set => SetValue(SecondaryForegroundProperty, value); }

    public Brush SelectionBrush { get => (Brush)GetValue(SelectionBrushProperty); set => SetValue(SelectionBrushProperty, value); }

    public Brush SelectionForeground { get => (Brush)GetValue(SelectionForegroundProperty); set => SetValue(SelectionForegroundProperty, value); }

    public Brush HoverBrush { get => (Brush)GetValue(HoverBrushProperty); set => SetValue(HoverBrushProperty, value); }

    public Brush HeaderBackground { get => (Brush)GetValue(HeaderBackgroundProperty); set => SetValue(HeaderBackgroundProperty, value); }

    public Brush HeaderForeground { get => (Brush)GetValue(HeaderForegroundProperty); set => SetValue(HeaderForegroundProperty, value); }

    public Brush GridLineBrush { get => (Brush)GetValue(GridLineBrushProperty); set => SetValue(GridLineBrushProperty, value); }

    public Brush FocusBrush { get => (Brush)GetValue(FocusBrushProperty); set => SetValue(FocusBrushProperty, value); }

    public int Count => ItemsSource?.Count ?? 0;

    public int SelectedCount => _selectedCount;

    public int FocusedIndex => _focus;

    /// <summary>OnRender 평균 시간(ms). 벤치 진단용.</summary>
    public double AverageRenderMs => _renderCount == 0 ? 0 : _renderTotalMs / _renderCount;

    public void ResetRenderStats() => (_renderTotalMs, _renderCount) = (0, 0);

    private double HeaderHeight => RowHeight + 2;

    public bool IsSelected(int index) => index >= 0 && index < _selected.Length && _selected[index];

    public IEnumerable<int> SelectedIndices()
    {
        for (var i = 0; i < _selected.Length && i < Count; i++)
        {
            if (_selected[i])
            {
                yield return i;
            }
        }
    }

    private static DependencyProperty Register<T>(string name, T def, bool resetText = false) =>
        DependencyProperty.Register(name, typeof(T), typeof(FastFileList), new FrameworkPropertyMetadata(
            def,
            FrameworkPropertyMetadataOptions.AffectsRender,
            resetText ? (d, _) => ((FastFileList)d).ResetVisuals() : null));

    // ───────────── 데이터 ─────────────

    private void OnItemsSourceChanged(IList? oldList, IList? newList)
    {
        if (_observed is not null)
        {
            _observed.CollectionChanged -= OnCollectionChanged;
        }

        _observed = newList as INotifyCollectionChanged;
        if (_observed is not null)
        {
            _observed.CollectionChanged += OnCollectionChanged;
        }

        _textCache.Clear();
        CancelSlowRename();
        EndBand();
        _selected = new BitArray(newList?.Count ?? 0);
        _selectedCount = 0;
        _anchor = _focus = _hover = _dropTarget = _revealPending = -1;
        _offset = default;
        InvalidateScroll();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        _ = oldList;
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // BatchedList는 뒤에 붙이기만 하므로 캐시와 선택은 유지하고 크기만 늘린다.
        var n = Count;
        if (n < _selected.Length)
        {
            EndBand();
            _textCache.Clear();
            _selected = new BitArray(n);
            _selectedCount = 0;
            _anchor = _focus = _hover = _dropTarget = _revealPending = -1;
        }
        else if (n > _selected.Length)
        {
            _selected.Length = n;
        }

        InvalidateScroll();
    }

    private void ResetVisuals()
    {
        _textCache.Clear();
        _typeface = null;
        _headerCache = null;
        InvalidateVisual();
    }

    private void InvalidateScroll()
    {
        CoerceOffset();
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateVisual();
    }

    // ───────────── 그리기 ─────────────

    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsInfinity(availableSize.Width) ? Columns.Sum(c => c.Width) : availableSize.Width,
        double.IsInfinity(availableSize.Height) ? Math.Min(Count * RowHeight + HeaderHeight, 600) : availableSize.Height);

    protected override Size ArrangeOverride(Size finalSize)
    {
        _viewport = new Size(finalSize.Width, Math.Max(0, finalSize.Height - HeaderHeight));
        if (_revealPending >= 0 && _revealPending < Count)
        {
            CenterIfHidden(_revealPending);
        }
        if (FillFirstColumn && Columns.Count > 1 && !_userResizedFirst)
        {
            // 이름 열이 남는 너비를 채운다 (좁은 패널에서 가로 스크롤 없이)
            var others = Columns.Skip(1).Sum(c => c.Width);
            var w = Math.Max(120, finalSize.Width - others - 2);
            if (Math.Abs(Columns[0].Width - w) > 0.5)
            {
                Columns[0].Width = w;
                _textCache.Clear();
                _headerCache = null;
            }
        }

        InvalidateScroll();
        return finalSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var dc = drawingContext;
        _renderWatch.Restart();
        var w = ActualWidth;
        var h = ActualHeight;
        dc.DrawRectangle(Background, null, new Rect(0, 0, w, h));

        var rh = RowHeight;
        var list = ItemsSource;
        var count = Count;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var x0 = -_offset.X;

        if (list is not null && count > 0)
        {
            var first = (int)(_offset.Y / rh);
            var yStart = HeaderHeight - (_offset.Y - first * rh);
            var visible = (int)Math.Ceiling(_viewport.Height / rh) + 1;
            var last = Math.Min(count - 1, first + visible);

            dc.PushClip(new RectangleGeometry(new Rect(0, HeaderHeight, w, Math.Max(0, h - HeaderHeight))));
            for (var i = first; i <= last; i++)
            {
                var y = Math.Round(yStart + (i - first) * rh);
                var rowRect = new Rect(0, y, w, rh);
                var selected = _selected.Length > i && _selected[i];
                if (selected)
                {
                    dc.DrawRoundedRectangle(SelectionBrush, null, Inset(rowRect), 4, 4);
                }
                else if (i == _hover)
                {
                    dc.DrawRoundedRectangle(HoverBrush, null, Inset(rowRect), 4, 4);
                }

                if (i == _dropTarget)
                {
                    // 끌어 놓을 폴더: 선택돼 있어도 보이게 굵은 테두리
                    dc.DrawRoundedRectangle(i == _hover || selected ? null : HoverBrush, new Pen(FocusBrush, 2), Inset(rowRect, 1), 4, 4);
                }

                if (i == _focus && IsKeyboardFocused)
                {
                    dc.DrawRoundedRectangle(null, new Pen(FocusBrush, 1), Inset(rowRect, 0.5), 4, 4);
                }

                var texts = GetRowText(list, i, selected, dpi);
                var item = list[i]!;
                var dim = IsDimmed?.Invoke(item) == true;
                if (dim)
                {
                    dc.PushOpacity(0.55);
                }

                var x = x0;
                for (var c = 0; c < Columns.Count; c++)
                {
                    var col = Columns[c];
                    var ft = texts[c];
                    var tx = col.AlignRight ? x + col.Width - CellPadding - ft.Width : x + CellPadding;
                    if (c == 0 && IconSelector is not null)
                    {
                        if (IconSelector(item) is { } icon)
                        {
                            dc.DrawImage(icon, new Rect(Math.Round(x + CellPadding), Math.Round(y + (rh - IconSize) / 2), IconSize, IconSize));
                        }

                        tx += IconSize + 6;
                    }

                    dc.DrawText(ft, new Point(Math.Round(tx), Math.Round(y + (rh - ft.Height) / 2)));
                    var after = tx + ft.Width + 8;
                    if (c == 0 && BadgeSelector?.Invoke(item) is { } badge)
                    {
                        var bt = new FormattedText(badge.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, FontSize - 1.5, badge.Brush, dpi);
                        if (after + bt.Width <= x + col.Width - 4) // 자리가 없으면 그리지 않는다 (이름을 덮지 않게, 설명은 툴팁)
                        {
                            dc.DrawText(bt, new Point(Math.Round(after), Math.Round(y + (rh - bt.Height) / 2)));
                            after += bt.Width + 8;
                        }
                    }

                    if (c == 0 && ChipSelector?.Invoke(item) is { Count: > 0 } chips)
                    {
                        foreach (var (text, brush) in chips)
                        {
                            var ct = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, FontSize - 2, Brushes.White, dpi);
                            var cw = ct.Width + 10;
                            var chh = Math.Min(rh - 6, ct.Height + 2);
                            if (after + cw > x + col.Width - 4)
                            {
                                break; // 자리가 없으면 그리지 않는다 (이름이 먼저)
                            }

                            var top = y + (rh - chh) / 2;
                            dc.DrawRoundedRectangle(brush, null, new Rect(Math.Round(after), Math.Round(top), Math.Round(cw), Math.Round(chh)), chh / 2, chh / 2);
                            dc.DrawText(ct, new Point(Math.Round(after + 5), Math.Round(top + (chh - ct.Height) / 2)));
                            after += cw + 4;
                        }
                    }

                    x += col.Width;
                }

                if (dim)
                {
                    dc.Pop();
                }
            }

            dc.Pop();
        }

        if (_banding)
        {
            DrawBand(dc, w, h);
        }

        DrawHeader(dc, w, dpi, x0);
        _renderWatch.Stop();
        _renderTotalMs += _renderWatch.Elapsed.TotalMilliseconds;
        _renderCount++;
    }

    private void DrawBand(DrawingContext dc, double w, double h)
    {
        var a = new Point(_bandStart.X - _offset.X, _bandStart.Y + HeaderHeight - _offset.Y);
        var b = new Point(Math.Clamp(_bandEndView.X, 0, w), Math.Clamp(_bandEndView.Y, HeaderHeight, h));
        var r = new Rect(a, b);
        if (r.Width < 1 && r.Height < 1)
        {
            return;
        }

        var fill = FocusBrush.CloneCurrentValue();
        fill.Opacity = 0.18;
        dc.PushClip(new RectangleGeometry(new Rect(0, HeaderHeight, w, Math.Max(0, h - HeaderHeight))));
        dc.DrawRectangle(fill, new Pen(FocusBrush, 1), new Rect(Math.Round(r.X) + 0.5, Math.Round(r.Y) + 0.5, Math.Round(r.Width), Math.Round(r.Height)));
        dc.Pop();
    }

    private static Rect Inset(Rect r, double d = 1) => new(r.X + 4 + d - 1, r.Y + d, Math.Max(0, r.Width - 8 - 2 * (d - 1)), Math.Max(0, r.Height - 2 * d));

    private void DrawHeader(DrawingContext dc, double w, double dpi, double x0)
    {
        var hh = HeaderHeight;
        dc.DrawRectangle(HeaderBackground, null, new Rect(0, 0, w, hh));
        dc.DrawRectangle(GridLineBrush, null, new Rect(0, hh - 1, w, 1));
        var x = x0;
        var tf = Typeface;
        if (_headerCache is null || _headerCache.Length != Columns.Count)
        {
            _headerCache = [.. Columns.Select(col => new FormattedText(col.Header, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, FontSize, HeaderForeground, dpi)
            {
                MaxTextWidth = Math.Max(1, col.Width - 2 * CellPadding),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            })];
        }

        for (var c = 0; c < Columns.Count; c++)
        {
            var col = Columns[c];
            var ft = _headerCache[c];
            var tx = col.AlignRight ? x + col.Width - CellPadding - ft.Width : x + CellPadding;
            if (c == 0 && IconSelector is not null)
            {
                tx += IconSize + 6;
            }

            dc.DrawText(ft, new Point(Math.Round(tx), Math.Round((hh - ft.Height) / 2)));
            if (c == SortColumn)
            {
                // 정렬 방향 표시: 작은 꺾쇠
                var ax = col.AlignRight ? tx - 12 : tx + ft.Width + 6;
                var ay = hh / 2;
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    var d = SortDescending ? 1.5 : -1.5;
                    gc.BeginFigure(new Point(ax, ay - d), false, false);
                    gc.LineTo(new Point(ax + 3.5, ay + d), true, false);
                    gc.LineTo(new Point(ax + 7, ay - d), true, false);
                }

                g.Freeze();
                dc.DrawGeometry(null, new Pen(HeaderForeground, 1.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
            }

            x += col.Width;
            dc.DrawRectangle(GridLineBrush, null, new Rect(Math.Round(x) - 1, 6, 1, hh - 12));
        }
    }

    private Typeface Typeface => _typeface ??= new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private FormattedText[] GetRowText(IList list, int index, bool selected, double dpi)
    {
        if (!_textCache.TryGetValue(index, out var rt))
        {
            if (_textCache.Count >= TextCacheLimit)
            {
                _textCache.Clear(); // 단순 전체 비우기: 화면 몇 장 분량만 다시 만들면 된다
            }

            rt = new RowText();
            _textCache[index] = rt;
        }

        ref var slot = ref selected ? ref rt.Selected : ref rt.Normal;
        if (slot is null)
        {
            var item = list[index]!;
            slot = new FormattedText[Columns.Count];
            var tf = Typeface;
            var fs = FontSize;
            for (var c = 0; c < Columns.Count; c++)
            {
                var col = Columns[c];
                var brush = selected ? SelectionForeground : c == 0 ? Foreground : SecondaryForeground;
                var iconSpace = c == 0 && IconSelector is not null ? IconSize + 6 : 0;
                slot[c] = new FormattedText(col.Text(item), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, fs * col.FontScale, brush, dpi)
                {
                    MaxTextWidth = Math.Max(1, col.Width - 2 * CellPadding - iconSpace),
                    MaxLineCount = 1,
                    Trimming = TextTrimming.CharacterEllipsis,
                };
            }
        }

        return slot;
    }

    private sealed class RowText
    {
        public FormattedText[]? Normal;
        public FormattedText[]? Selected;
    }

    // ───────────── 입력 ─────────────

    private int IndexAt(Point p)
    {
        if (p.Y < HeaderHeight)
        {
            return -1;
        }

        var i = (int)((p.Y - HeaderHeight + _offset.Y) / RowHeight);
        return i >= 0 && i < Count ? i : -1;
    }

    /// <summary>머리글에서 열 경계(±4px) 위면 그 열 번호, 아니면 -1.</summary>
    private int ColumnEdgeAt(double x)
    {
        var edge = -_offset.X;
        for (var c = 0; c < Columns.Count; c++)
        {
            edge += Columns[c].Width;
            if (Math.Abs(x - edge) <= 4)
            {
                return c;
            }
        }

        return -1;
    }

    private int ColumnAt(double x)
    {
        var left = -_offset.X;
        for (var c = 0; c < Columns.Count; c++)
        {
            if (x >= left && x < left + Columns[c].Width)
            {
                return c;
            }

            left += Columns[c].Width;
        }

        return -1;
    }

    /// <summary>
    /// 여기서 왼쪽 버튼을 누르고 끌면 사각형으로 고르기를 시작하는가 (아니면 파일 끌어 놓기).
    /// 탐색기처럼: 목록 아래 빈 곳, 그리고 아직 고르지 않은 줄의 이름 글자 밖(이름 뒤 빈칸·날짜·크기 칸).
    /// 이름(아이콘·글자) 위나 이미 고른 줄 위에서 끌면 지금처럼 파일을 끌어 옮긴다.
    /// </summary>
    public bool StartsBandAt(Point p)
    {
        if (p.Y < HeaderHeight)
        {
            return false;
        }

        var i = IndexAt(p);
        return i < 0 || (!IsSelected(i) && !IsOnName(i, p.X));
    }

    /// <summary>사각형으로 고르는 중인가 (화면 테스트용).</summary>
    public bool IsBandSelecting => _banding;

    /// <summary>이 줄의 아이콘·이름 글자 위인가 (글자 뒤 빈칸은 아님).</summary>
    private bool IsOnName(int i, double x)
    {
        if (ItemsSource is not { } list || i < 0 || i >= list.Count || Columns.Count == 0)
        {
            return true;
        }

        var left = -_offset.X;
        var iconSpace = IconSelector is null ? 0 : IconSize + 6;
        var text = GetRowText(list, i, IsSelected(i), VisualTreeHelper.GetDpi(this).PixelsPerDip)[0];
        var right = Math.Min(left + Columns[0].Width, left + CellPadding + iconSpace + text.WidthIncludingTrailingWhitespace + 8);
        return x >= left && x < right;
    }

    private Point ToContent(Point view) => new(view.X + _offset.X, view.Y - HeaderHeight + _offset.Y);

    private void BeginBandCandidate(Point view, BitArray before, ModifierKeys mods)
    {
        _bandCandidate = true;
        _banding = false;
        _bandStart = ToContent(view);
        _bandEndView = view;
        _bandBefore = before;
        _bandMods = mods;
        _bandRows = (0, -1);
        CaptureMouse(); // 목록 밖으로 나가도 계속 따라간다 (위·아래로 나가면 저절로 굴러감)
    }

    private void StartBanding()
    {
        _banding = true;
        CancelSlowRename();
        _bandTimer ??= new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(30),
        };
        _bandTimer.Tick -= OnBandTick;
        _bandTimer.Tick += OnBandTick;
        _bandTimer.Start();
        UpdateBand();
    }

    /// <summary>끄는 동안: 위·아래 끝 밖이면 거리만큼 빠르게 굴리고, 굴러간 만큼 사각형도 늘린다.</summary>
    private void OnBandTick(object? sender, EventArgs e)
    {
        if (!_banding)
        {
            return;
        }

        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            EndBand();
            return;
        }

        var p = Mouse.GetPosition(this);
        var top = HeaderHeight + 4;
        var bottom = ActualHeight - 4;
        var dy = p.Y < top ? -(top - p.Y) : p.Y > bottom ? p.Y - bottom : 0;
        if (dy != 0)
        {
            SetVerticalOffset(_offset.Y + (Math.Sign(dy) * Math.Clamp((Math.Abs(dy) / 2) + 4, 4, RowHeight * 4)));
        }

        _bandEndView = p;
        UpdateBand();
    }

    private void UpdateBand()
    {
        if (_bandBefore is null)
        {
            return;
        }

        var end = ToContent(_bandEndView);
        var rows = BandSelect.RowsIn(Math.Min(_bandStart.Y, end.Y), Math.Max(_bandStart.Y, end.Y), RowHeight, Count);
        if (rows != _bandRows)
        {
            _bandRows = rows;
            BandSelect.Apply(_selected, _bandBefore, rows.First, rows.Last, _bandMods);
            if (rows.Last >= rows.First)
            {
                _focus = end.Y >= _bandStart.Y ? rows.Last : rows.First;
                if ((_bandMods & ModifierKeys.Shift) == 0)
                {
                    _anchor = end.Y >= _bandStart.Y ? rows.First : rows.Last;
                }
            }

            RecountSelection();
        }
        else
        {
            InvalidateVisual();
        }
    }

    /// <summary>사각형 고르기를 끝낸다. cancel이면 끌기 전 선택으로 되돌린다 (Esc).</summary>
    private void EndBand(bool cancel = false)
    {
        if (!_bandCandidate && !_banding)
        {
            return;
        }

        var wasBanding = _banding;
        _bandCandidate = false;
        _banding = false;
        _bandTimer?.Stop();
        if (cancel && wasBanding && _bandBefore is { } before && before.Length == _selected.Length)
        {
            _selected = (BitArray)before.Clone();
            RecountSelection();
        }

        _bandBefore = null;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        InvalidateVisual();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndBand();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);

        if (_resizeColumn >= 0)
        {
            Columns[_resizeColumn].Width = Math.Max(48, _resizeStartWidth + p.X - _resizeStartX);
            _userResizedFirst |= _resizeColumn == 0;
            _textCache.Clear();
            _headerCache = null;
            InvalidateScroll();
            return;
        }

        if (_bandCandidate)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndBand();
            }
            else
            {
                _bandEndView = p;
                var start = new Point(_bandStart.X - _offset.X, _bandStart.Y + HeaderHeight - _offset.Y);
                if (_banding)
                {
                    UpdateBand();
                }
                else if (Math.Abs(p.X - start.X) > SystemParameters.MinimumHorizontalDragDistance ||
                         Math.Abs(p.Y - start.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    StartBanding();
                }
            }

            return;
        }

        Cursor = p.Y < HeaderHeight && ColumnEdgeAt(p.X) >= 0 ? Cursors.SizeWE : null;

        if (_dragCandidate >= 0 && e.LeftButton == MouseButtonState.Pressed &&
            (Math.Abs(p.X - _dragStart.X) > SystemParameters.MinimumHorizontalDragDistance ||
             Math.Abs(p.Y - _dragStart.Y) > SystemParameters.MinimumVerticalDragDistance))
        {
            _dragCandidate = -1;
            _pendingClick = -1;
            DragRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        var i = IndexAt(p);
        if (i != _hover)
        {
            _hover = i;
            InvalidateVisual();
            var tip = ToolTipSelector is { } sel && i >= 0 && ItemsSource is { } src && i < src.Count && src[i] is { } item ? sel(item) : null;
            ToolTip = tip; // 행이 바뀌면 설명도 바뀐다 (없으면 감춤)
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_resizeColumn >= 0)
        {
            _resizeColumn = -1;
            ReleaseMouseCapture();
            ColumnsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (_bandCandidate)
        {
            // 끌지 않고 뗐으면 누를 때 한 선택 그대로 (빈 곳이면 선택 지움, 줄이면 그 줄)
            EndBand();
            _renameCandidate = _pendingClick = _dragCandidate = -1;
            e.Handled = true;
            return;
        }

        if (_pendingClick >= 0)
        {
            // 이미 선택된 항목을 눌렀다 뗐으면(끌지 않았으면) 그 항목만 선택
            SelectWithModifiers(_pendingClick, ModifierKeys.None);
        }

        // 끌지 않고 뗐으면: 두 번 누르기 시간이 지나도 다음 클릭이 없을 때 이름 바꾸기
        if (_renameCandidate >= 0 && _dragCandidate == _renameCandidate)
        {
            StartSlowRename(_renameCandidate);
        }

        _renameCandidate = -1;
        _pendingClick = -1;
        _dragCandidate = -1;
    }

    /// <summary>
    /// 탐색기의 "천천히 두 번 클릭": 이 목록에 이미 포커스가 있고, 그 항목 하나만 선택돼 있고,
    /// 꾸밈 키 없이 이름 칸을 눌렀을 때만.
    /// </summary>
    private bool IsSlowRenameClick(int i, Point pos, bool hadFocus)
    {
        if (!hadFocus || RenameRequested is null || Keyboard.Modifiers != ModifierKeys.None || _selectedCount != 1 || !IsSelected(i) || _focus != i)
        {
            return false;
        }

        var name = NameCellRect(i);
        return pos.X >= name.Left && pos.X <= name.Right;
    }

    private void StartSlowRename(int index)
    {
        CancelSlowRename();
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(DoubleClickTime() + 50),
        };
        timer.Tick += (_, _) =>
        {
            CancelSlowRename();
            // 기다리는 사이 다른 것을 골랐거나, 다른 데로 갔거나, 끌기 시작했으면 하지 않는다
            if (IsKeyboardFocusWithin && _focus == index && _selectedCount == 1 && IsSelected(index) && Mouse.LeftButton == MouseButtonState.Released)
            {
                RenameRequested?.Invoke(this, index);
            }
        };
        _renameTimer = timer;
        timer.Start();
    }

    /// <summary>기다리던 이름 바꾸기를 취소한다 (두 번째 클릭·키 입력·목록 바뀜).</summary>
    public void CancelSlowRename()
    {
        _renameTimer?.Stop();
        _renameTimer = null;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    private static int DoubleClickTime()
    {
        try
        {
            var ms = (int)GetDoubleClickTime();
            return ms is > 100 and < 5000 ? ms : 500;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return 500;
        }
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        Focus();
        var i = IndexAt(e.GetPosition(this));
        if (i >= 0 && !IsSelected(i))
        {
            SelectWithModifiers(i, ModifierKeys.None);
        }
        else if (i < 0 && e.GetPosition(this).Y >= HeaderHeight)
        {
            ClearSelection();
        }

        e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        var p = e.GetPosition(this);
        if (p.Y >= HeaderHeight)
        {
            ContextRequested?.Invoke(this, new FileListContextEventArgs(IndexAt(p), PointToScreen(p)));
        }

        e.Handled = true;
    }

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (!string.IsNullOrEmpty(e.Text) && !char.IsControl(e.Text[0]) && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            TypeAhead?.Invoke(this, e.Text);
            e.Handled = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != -1)
        {
            _hover = -1;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _revealPending = -1;
        var hadFocus = IsKeyboardFocusWithin; // 다른 곳에서 넘어온 첫 클릭은 이름 바꾸기가 아니다 (탐색기와 같음)
        CancelSlowRename();
        Focus();
        var pos = e.GetPosition(this);
        if (pos.Y < HeaderHeight)
        {
            var edge = ColumnEdgeAt(pos.X);
            if (edge >= 0)
            {
                _resizeColumn = edge;
                _resizeStartX = pos.X;
                _resizeStartWidth = Columns[edge].Width;
                CaptureMouse();
            }
            else if (ColumnAt(pos.X) is var col and >= 0)
            {
                HeaderClicked?.Invoke(this, col);
            }

            e.Handled = true;
            return;
        }

        var i = IndexAt(pos);
        if (e.ClickCount == 2 && i >= 0)
        {
            ItemActivated?.Invoke(this, i);
            e.Handled = true;
            return;
        }

        var mods = Keyboard.Modifiers;
        if (i < 0)
        {
            // 목록 아래 빈 곳: 누르면 선택을 지우고(Ctrl·Shift면 그대로), 끌면 사각형으로 고른다
            var before = (BitArray)_selected.Clone();
            if ((mods & (ModifierKeys.Control | ModifierKeys.Shift)) == 0)
            {
                ClearSelection();
            }

            BeginBandCandidate(pos, before, mods);
            e.Handled = true;
            return;
        }

        _dragStart = pos;
        if (StartsBandAt(pos))
        {
            // 고르지 않은 줄의 이름 밖: 누르면 그 줄을 고르고(지금처럼), 끌면 사각형으로 고른다
            var before = (BitArray)_selected.Clone();
            _dragCandidate = -1;
            _renameCandidate = -1;
            SelectWithModifiers(i, mods);
            BeginBandCandidate(pos, before, mods);
            e.Handled = true;
            return;
        }

        _dragCandidate = i;
        _renameCandidate = IsSlowRenameClick(i, pos, hadFocus) ? i : -1;
        if (IsSelected(i) && Keyboard.Modifiers == ModifierKeys.None)
        {
            _pendingClick = i; // 여러 개를 끌 수 있게 선택 변경은 버튼을 뗄 때
            _focus = i;
        }
        else
        {
            SelectWithModifiers(i, Keyboard.Modifiers);
        }

        e.Handled = true;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _revealPending = -1;
        CancelSlowRename();
        if (_banding && e.Key == Key.Escape)
        {
            EndBand(cancel: true);
            e.Handled = true;
            return;
        }

        var n = Count;
        if (n == 0)
        {
            return;
        }

        var page = Math.Max(1, (int)(_viewport.Height / RowHeight) - 1);
        var cur = _focus < 0 ? 0 : _focus;
        int? target = e.Key switch
        {
            Key.Down => Math.Min(n - 1, _focus < 0 ? 0 : cur + 1),
            Key.Up => Math.Max(0, cur - 1),
            Key.PageDown => Math.Min(n - 1, cur + page),
            Key.PageUp => Math.Max(0, cur - page),
            Key.Home => 0,
            Key.End => n - 1,
            _ => null,
        };

        if (target is { } t)
        {
            var mods = Keyboard.Modifiers;
            if ((mods & ModifierKeys.Control) != 0 && (mods & ModifierKeys.Shift) == 0)
            {
                _focus = t; // Ctrl+이동: 선택은 그대로, 포커스만
                InvalidateVisual();
            }
            else
            {
                SelectWithModifiers(t, mods & ModifierKeys.Shift);
            }

            ScrollIntoView(t);
            e.Handled = true;
        }
        else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control && _focus >= 0)
        {
            SelectWithModifiers(_focus, ModifierKeys.Control);
            e.Handled = true;
        }
        else if ((e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) && _focus >= 0)
        {
            var r = RowRect(_focus);
            ContextRequested?.Invoke(this, new FileListContextEventArgs(_focus, PointToScreen(new Point(r.X + 40, r.Bottom))));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _focus >= 0)
        {
            ItemActivated?.Invoke(this, _focus);
            e.Handled = true;
        }
    }

    private void SelectWithModifiers(int i, ModifierKeys mods)
    {
        if ((mods & ModifierKeys.Shift) != 0 && _anchor >= 0)
        {
            if ((mods & ModifierKeys.Control) == 0)
            {
                _selected.SetAll(false);
            }

            var (a, b) = _anchor <= i ? (_anchor, i) : (i, _anchor);
            for (var k = a; k <= b; k++)
            {
                _selected[k] = true;
            }
        }
        else if ((mods & ModifierKeys.Control) != 0)
        {
            _selected[i] = !_selected[i];
            _anchor = i;
        }
        else
        {
            _selected.SetAll(false);
            _selected[i] = true;
            _anchor = i;
        }

        _focus = i;
        RecountSelection();
    }

    /// <summary>화면 캡처·UI 테스트용: 주어진 행들을 선택하고 첫 행에 포커스를 둔다.</summary>
    public void SelectWithModifiersForDemo(IReadOnlyList<int> indices)
    {
        _selected.SetAll(false);
        foreach (var i in indices.Where(i => i >= 0 && i < _selected.Length))
        {
            _selected[i] = true;
        }

        _focus = _anchor = indices.Count > 0 ? indices[0] : -1;
        _hover = indices.Count > 0 ? indices[^1] + 2 : -1;
        RecountSelection();
    }

    public void SelectAll()
    {
        _selected.SetAll(true);
        RecountSelection();
    }

    public void ClearSelection()
    {
        _selected.SetAll(false);
        RecountSelection();
    }

    private void RecountSelection()
    {
        var c = 0;
        var n = Math.Min(_selected.Length, Count);
        for (var k = 0; k < n; k++)
        {
            if (_selected[k])
            {
                c++;
            }
        }

        _selectedCount = c;
        InvalidateVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        AnnounceFocus();
    }

    public void ScrollIntoView(int index)
    {
        var top = index * RowHeight;
        if (top < _offset.Y)
        {
            SetVerticalOffset(top);
        }
        else if (top + RowHeight > _offset.Y + _viewport.Height)
        {
            SetVerticalOffset(top + RowHeight - _viewport.Height);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ListPeer(this);

    /// <summary>
    /// 화면 읽기 지원: 행마다 자동화 피어를 만들지 않는 대신(M0 성능 결과), 포커스 행을 목록의 이름으로 알리고
    /// 라이브 영역 변경 이벤트를 보낸다. 내레이터 등은 "이름, 유형, 크기, 3/120, 선택됨"처럼 읽는다.
    /// </summary>
    private void AnnounceFocus()
    {
        if (ItemsSource is not { } list || _focus < 0 || _focus >= list.Count || list[_focus] is not { } item)
        {
            return;
        }

        var parts = Columns.Select(c => c.Text(item)).Where(t => t.Length > 0);
        var text = $"{string.Join(", ", parts)}, {_focus + 1}/{list.Count}{(IsSelected(_focus) ? Foldy.Core.Localization.Loc.T("list.a11ySelected") : "")}";
        System.Windows.Automation.AutomationProperties.SetName(this, text);
        if (UIElementAutomationPeer.FromElement(this) is { } peer)
        {
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private sealed class ListPeer(FastFileList owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;

        protected override string GetClassNameCore() => nameof(FastFileList);

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }

    // ───────────── IScrollInfo ─────────────

    public bool CanVerticallyScroll { get; set; } = true;

    public bool CanHorizontallyScroll { get; set; } = true;

    public double ExtentWidth => Math.Max(Columns.Sum(c => c.Width), _viewport.Width);

    public double ExtentHeight => Count * RowHeight;

    public double ViewportWidth => _viewport.Width;

    public double ViewportHeight => _viewport.Height;

    public double HorizontalOffset => _offset.X;

    public double VerticalOffset => _offset.Y;

    public ScrollViewer? ScrollOwner { get; set; }

    public void LineUp() => SetVerticalOffset(_offset.Y - RowHeight);

    public void LineDown() => SetVerticalOffset(_offset.Y + RowHeight);

    public void LineLeft() => SetHorizontalOffset(_offset.X - 16);

    public void LineRight() => SetHorizontalOffset(_offset.X + 16);

    public void PageUp() => SetVerticalOffset(_offset.Y - _viewport.Height);

    public void PageDown() => SetVerticalOffset(_offset.Y + _viewport.Height);

    public void PageLeft() => SetHorizontalOffset(_offset.X - _viewport.Width);

    public void PageRight() => SetHorizontalOffset(_offset.X + _viewport.Width);

    public void MouseWheelUp() => SetVerticalOffset(_offset.Y - 3 * RowHeight);

    public void MouseWheelDown() => SetVerticalOffset(_offset.Y + 3 * RowHeight);

    public void MouseWheelLeft() => LineLeft();

    public void MouseWheelRight() => LineRight();

    public void SetHorizontalOffset(double offset)
    {
        _offset.X = offset;
        InvalidateScroll();
    }

    public void SetVerticalOffset(double offset)
    {
        _revealPending = -1; // 사용자가 (또는 키로) 움직였다
        _offset.Y = offset;
        InvalidateScroll();
    }

    private void CoerceOffset()
    {
        _offset.Y = Math.Max(0, Math.Min(_offset.Y, ExtentHeight - _viewport.Height));
        _offset.X = Math.Max(0, Math.Min(_offset.X, ExtentWidth - _viewport.Width));
    }

    public Rect MakeVisible(Visual visual, Rect rectangle) => rectangle;
}
