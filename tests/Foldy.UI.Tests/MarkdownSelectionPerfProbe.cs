#pragma warning disable
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Foldy.UI.Markdown;

namespace Foldy.UI.Tests;

// 임시 측정 (PROBE_OUT 있을 때만): 문서 뷰어에서 글자를 끌어 고를 때 한 번 움직임에 얼마나 걸리는지.
public sealed class MarkdownSelectionPerfProbe
{
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
    private const uint LeftDown = 0x0002, LeftUp = 0x0004;

    private static string Doc(int repeat)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < repeat; i++)
        {
            sb.AppendLine($"## {i}. 폴더 정리와 빠른 찾기 Quick search section");
            sb.AppendLine();
            for (var p = 0; p < 3; p++)
            {
                sb.AppendLine("Foldy는 파일을 빠르게 찾는 다기능 파일 관리자입니다. 모든 종류의 드라이브를 설정 없이 알아서 모아 **빠르게** 찾고, PC에 갑작스런 부하를 주지 않습니다. It indexes NTFS, exFAT and network drives with `low priority I/O` and shows results as you type. 바탕화면 정리, 공간 늘리기, 템플릿으로 폴더 만들기도 할 수 있습니다.");
                sb.AppendLine();
            }

            for (var l = 0; l < 5; l++)
            {
                sb.AppendLine($"- 목록 항목 {l}: 지워도 되는 폴더 찾기와 [링크](https://example.com/{l}) 설명");
            }

            sb.AppendLine();
            sb.AppendLine("```csharp");
            for (var c = 0; c < 8; c++)
            {
                sb.AppendLine($"var item{c} = await service.FindAsync(\"폴더 {c}\", cancellationToken).ConfigureAwait(false); // 찾기");
            }

            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("| 이름 | 크기 | 설명 |");
            sb.AppendLine("|---|---:|---|");
            for (var r = 0; r < 4; r++)
            {
                sb.AppendLine($"| 파일{r}.txt | {r * 3} KB | 표 안의 글자 설명 {r} |");
            }

            sb.AppendLine();
            sb.AppendLine("> 인용문: 할아버지 할머니도 쓸 수 있게 만든다.");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static Task Idle() => Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;

    private static string Stats(List<double> xs)
    {
        if (xs.Count == 0)
        {
            return "n=0";
        }

        var s = xs.OrderBy(x => x).ToList();
        return $"n={s.Count} avg={s.Average():F1} p50={s[s.Count / 2]:F1} p90={s[(int)(s.Count * 0.9)]:F1} max={s[^1]:F1} ms";
    }

    private static object? TextViewOf(FlowDocumentScrollViewer v)
    {
        var ed = typeof(FlowDocumentScrollViewer).GetField("_textEditor", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(v);
        return ed?.GetType().GetProperty("TextView", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(ed);
    }

    private static int _moves;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static double _tPre, _tPost, _tSet;
    private static readonly List<double> InputDelay = [], Editor = [], After = [];

    private static async Task<double> MoveAndWait(int x, int y)
    {
        var sw = Stopwatch.StartNew();
        var before = _moves;
        _tSet = Clock.Elapsed.TotalMilliseconds;
        SetCursorPos(x, y);
        while (_moves == before && sw.ElapsedMilliseconds < 1000)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }

        await Idle();
        var end = Clock.Elapsed.TotalMilliseconds;
        if (_moves != before)
        {
            InputDelay.Add(_tPre - _tSet);
            Editor.Add(_tPost - _tPre);
            After.Add(end - _tPost);
        }

        return sw.Elapsed.TotalMilliseconds;
    }

    private static async Task<string> Measure(string name, int repeat, bool full, double scale = 1, Action<FlowDocumentScrollViewer>? tweak = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"probe-{Guid.NewGuid():N}.md");
        File.WriteAllText(path, Doc(repeat));
        FlowDocumentScrollViewer viewer;
        FrameworkElement content;
        MarkdownView? view = null;
        if (full)
        {
            view = new MarkdownView();
            content = view;
            viewer = (FlowDocumentScrollViewer)view.FindName("Viewer");
        }
        else
        {
            var ast = MarkdownParsing.Parse(Doc(repeat));
            var renderer = new MarkdownFlowRenderer(new MarkdownRenderOptions { BaseFolder = Path.GetTempPath() }, MarkdownOutline.Extract(ast));
            viewer = new FlowDocumentScrollViewer { IsToolBarVisible = false, IsSelectionEnabled = true, IsInactiveSelectionHighlightEnabled = true, HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto, Document = renderer.Render(ast) };
            content = viewer;
        }

        if (scale != 1)
        {
            content.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        }

        tweak?.Invoke(viewer);
        var window = new Window { Width = 1000, Height = 800, Left = 40, Top = 40, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Content = content, Topmost = true };
        Foldy.UI.Theming.ThemeManager.Attach(window);
        viewer.PreviewMouseMove += (_, _) => { _moves++; _tPre = Clock.Elapsed.TotalMilliseconds; };
        viewer.AddHandler(UIElement.MouseMoveEvent, new System.Windows.Input.MouseEventHandler((_, _) => _tPost = Clock.Elapsed.TotalMilliseconds), true);
        var sb = new StringBuilder();
        try
        {
            window.Show();
            if (view is not null)
            {
                var loaded = new TaskCompletionSource();
                view.DocumentLoaded += (_, _) => loaded.TrySetResult();
                view.DataContext = new Foldy.Presentation.Tabs.MarkdownTabViewModel(path);
                await Task.WhenAny(loaded.Task, Task.Delay(10000));
            }

            window.Activate();
            viewer.Focus();
            await Idle();
            await Task.Delay(300);
            await Idle();

            var origin = viewer.PointToScreen(new Point(0, 0));
            var x0 = (int)origin.X + 60;
            var y0 = (int)origin.Y + 40;
            await MoveAndWait(x0, y0);
            mouse_event(LeftDown, 0, 0, 0, IntPtr.Zero);
            await Task.Delay(50);
            await Idle();
            InputDelay.Clear(); Editor.Clear(); After.Clear();

            var inView = new List<double>();
            var bottom = (int)viewer.PointToScreen(new Point(0, viewer.ActualHeight)).Y;
            var i = 0;
            for (var y = y0 + 6; y < bottom - 10; y += 9)
            {
                inView.Add(await MoveAndWait(x0 + 400 + (i++ % 2) * 3, y));
            }

            var scroll = new List<double>();
            for (var k = 0; k < 30; k++)
            {
                scroll.Add(await MoveAndWait(x0 + 400 + (k % 2) * 3, bottom + 20 + (k % 2) * 4));
            }

            // 문서 아래 밖에 가만히 1초
            var off0 = FindScroll(viewer)?.VerticalOffset ?? 0;
            var len0 = viewer.Selection.Text.Length;
            SetCursorPos(x0 + 400, bottom + 60);
            await Task.Delay(1000);
            await Idle();
            sb.AppendLine($"- hold below 1s: offset {off0:F0} -> {FindScroll(viewer)?.VerticalOffset:F0}, selected {len0} -> {viewer.Selection.Text.Length}");
            mouse_event(LeftUp, 0, 0, 0, IntPtr.Zero);
            await Idle();
            var selLen = viewer.Selection.Text.Length;

            var sw = new Stopwatch();
            var geo = new List<double>();
            var tv = TextViewOf(viewer);
            var iface = tv?.GetType().GetInterfaces().FirstOrDefault(t => t.Name == "ITextView");
            var mGeo = iface?.GetMethod("GetTightBoundingGeometryFromTextPositions");
            if (mGeo is not null && selLen > 0)
            {
                for (var k = 0; k < 10; k++)
                {
                    sw.Restart();
                    mGeo.Invoke(tv, [viewer.Selection.Start, viewer.Selection.End]);
                    geo.Add(sw.Elapsed.TotalMilliseconds);
                }
            }

            sb.AppendLine($"### {name} (repeat={repeat}, selected chars={selLen}, moves seen={_moves})");
            sb.AppendLine($"- drag in view: {Stats(inView)}");
            sb.AppendLine($"- drag autoscroll: {Stats(scroll)}");
            sb.AppendLine($"- geometry only: {Stats(geo)}");
            sb.AppendLine($"- split: input wait {Stats(InputDelay)} | editor {Stats(Editor)} | after (layout+render) {Stats(After)}");
        }
        catch (Exception e)
        {
            sb.AppendLine($"### {name} FAILED: {e}");
        }
        finally
        {
            mouse_event(LeftUp, 0, 0, 0, IntPtr.Zero);
            window.Close();
            _moves = 0;
        }

        return sb.ToString();
    }

    private static System.Windows.Controls.ScrollViewer? FindScroll(DependencyObject d)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
            if (c is System.Windows.Controls.ScrollViewer s)
            {
                return s;
            }

            if (FindScroll(c) is { } r)
            {
                return r;
            }
        }

        return null;
    }

    [Fact]
    public void Probe() => Sta.Run(async () =>
    {
        var outPath = Environment.GetEnvironmentVariable("PROBE_OUT");
        if (string.IsNullOrEmpty(outPath))
        {
            return;
        }

        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Foldy.UI.Theming.ThemeManager.Initialize(app, Foldy.UI.Theming.FoldyTheme.Light);
        var sb = new StringBuilder();
        sb.AppendLine($"cpu={Environment.ProcessorCount} tier={System.Windows.Media.RenderCapability.Tier >> 16}");
        sb.AppendLine(await Measure("plain viewer, large", 60, full: false));
        sb.AppendLine(await Measure("MarkdownView, large", 60, full: true));
        sb.AppendLine(await Measure("MarkdownView, large, scale 1.25", 60, full: true, scale: 1.25));
        File.WriteAllText(outPath, sb.ToString());
    });
}
