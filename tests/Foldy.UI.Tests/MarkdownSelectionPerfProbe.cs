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

    private static async Task<string> Measure(string name, int repeat, Action<FlowDocumentScrollViewer, FlowDocument>? tweak = null)
    {
        var ast = MarkdownParsing.Parse(Doc(repeat));
        var renderer = new MarkdownFlowRenderer(new MarkdownRenderOptions { BaseFolder = Path.GetTempPath() }, MarkdownOutline.Extract(ast));
        var doc = renderer.Render(ast);
        var viewer = new FlowDocumentScrollViewer { IsToolBarVisible = false, IsSelectionEnabled = true, IsInactiveSelectionHighlightEnabled = true, HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto, Document = doc };
        tweak?.Invoke(viewer, doc);
        var window = new Window { Width = 1000, Height = 800, Left = 40, Top = 40, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Content = viewer, Topmost = true };
        var sb = new StringBuilder();
        try
        {
            window.Show();
            window.Activate();
            viewer.Focus();
            await Idle();
            await Task.Delay(300);
            await Idle();

            var origin = viewer.PointToScreen(new Point(0, 0));
            var x0 = (int)origin.X + 40;
            var y0 = (int)origin.Y + 30;
            SetCursorPos(x0, y0);
            await Idle();
            mouse_event(LeftDown, 0, 0, 0, IntPtr.Zero);
            await Idle();

            var inView = new List<double>();
            var sw = new Stopwatch();
            for (var y = y0; y < origin.Y + 760; y += 9)
            {
                sw.Restart();
                SetCursorPos(x0 + 500, y);
                await Idle();
                inView.Add(sw.Elapsed.TotalMilliseconds);
            }

            var scroll = new List<double>();
            for (var k = 0; k < 25; k++)
            {
                sw.Restart();
                SetCursorPos(x0 + 500, (int)origin.Y + 800 + 20);
                await Idle();
                scroll.Add(sw.Elapsed.TotalMilliseconds);
                SetCursorPos(x0 + 500, (int)origin.Y + 800 + 25);
                await Idle();
            }

            mouse_event(LeftUp, 0, 0, 0, IntPtr.Zero);
            await Idle();
            var selLen = viewer.Selection.Text.Length;

            // 쪼개 보기: 선택 모양 계산만
            var geo = new List<double>();
            var tv = TextViewOf(viewer);
            var iface = tv?.GetType().GetInterfaces().FirstOrDefault(i => i.Name == "ITextView");
            var mGeo = iface?.GetMethod("GetTightBoundingGeometryFromTextPositions");
            var mHit = iface?.GetMethod("GetTextPositionFromPoint");
            var hit = new List<double>();
            if (mGeo is not null)
            {
                for (var k = 0; k < 10; k++)
                {
                    sw.Restart();
                    mGeo.Invoke(tv, [viewer.Selection.Start, viewer.Selection.End]);
                    geo.Add(sw.Elapsed.TotalMilliseconds);
                    sw.Restart();
                    var scrollViewer = FindScroll(viewer);
                    mHit!.Invoke(tv, [new Point(300, (scrollViewer?.VerticalOffset ?? 0) + 400), true]);
                    hit.Add(sw.Elapsed.TotalMilliseconds);
                }
            }

            // 코드로 고르기 (마우스 없이) 한 줄씩 늘리기
            var prog = new List<double>();
            viewer.Selection.Select(doc.ContentStart, doc.ContentStart);
            await Idle();
            var sv = FindScroll(viewer);
            sv?.ScrollToVerticalOffset(0);
            await Idle();
            var end = doc.ContentStart;
            for (var k = 0; k < 40; k++)
            {
                var next = end.GetLineStartPosition(1) ?? end;
                end = next;
                sw.Restart();
                viewer.Selection.Select(doc.ContentStart, end);
                await Idle();
                prog.Add(sw.Elapsed.TotalMilliseconds);
            }

            sb.AppendLine($"### {name} (repeat={repeat}, blocks={doc.Blocks.Count}, selected chars={selLen})");
            sb.AppendLine($"- drag in view: {Stats(inView)}");
            sb.AppendLine($"- drag autoscroll: {Stats(scroll)}");
            sb.AppendLine($"- geometry only: {Stats(geo)}");
            sb.AppendLine($"- hit test only: {Stats(hit)}");
            sb.AppendLine($"- Select() line by line: {Stats(prog)}");
        }
        catch (Exception e)
        {
            sb.AppendLine($"### {name} FAILED: {e}");
        }
        finally
        {
            mouse_event(LeftUp, 0, 0, 0, IntPtr.Zero);
            window.Close();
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

        var sb = new StringBuilder();
        sb.AppendLine(await Measure("small", 3));
        sb.AppendLine(await Measure("large", 60));
        sb.AppendLine(await Measure("large, opacity 0", 60, (v, _) => v.SelectionOpacity = 0));
        sb.AppendLine(await Measure("large, ideal text mode", 60, (v, d) => System.Windows.Media.TextOptions.SetTextFormattingMode(v, System.Windows.Media.TextFormattingMode.Ideal)));
        sb.AppendLine(await Measure("large, optimal paragraph off + no hyphen", 60, (v, d) => d.IsOptimalParagraphEnabled = false));
        File.WriteAllText(outPath, sb.ToString());
    });
}
