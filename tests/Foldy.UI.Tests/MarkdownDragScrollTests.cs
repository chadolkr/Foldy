using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Foldy.Presentation.Tabs;
using Foldy.UI.Markdown;

namespace Foldy.UI.Tests;

/// <summary>글자를 끌어 고르다 문서 밖으로 나가면 저절로 굴러가는지 (2026-12-05 "드래그할 때 너무 느리다").</summary>
public sealed class MarkdownDragScrollTests
{
    [Fact]
    public void Pointer_outside_the_page_scrolls_faster_the_farther_it_is() => Sta.Run(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"foldy-md-drag-{Guid.NewGuid():N}.md");
        var sb = new StringBuilder();
        for (var i = 0; i < 200; i++)
        {
            sb.Append("줄 ").Append(i).AppendLine(": 글자를 끌어 고르는 시험 문단입니다.").AppendLine();
        }

        await File.WriteAllTextAsync(path, sb.ToString());
        var view = new MarkdownView();
        var window = new Window { Width = 600, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Content = view };
        try
        {
            window.Show();
            var loaded = new TaskCompletionSource();
            view.DocumentLoaded += (_, _) => loaded.TrySetResult();
            view.DataContext = new MarkdownTabViewModel(path);
            // 다른 화면 시험과 함께 도는 CI에서는 창 하나 여는 데도 5초가 걸린 적이 있다 (2026-12-25). 끝내 안 열리면 화면에 나온 말을 함께 남긴다.
            (await Task.WhenAny(loaded.Task, Task.Delay(40000))).Should().Be(loaded.Task, "화면 상태: {0}", (view.FindName("StatusText") as TextBlock)?.Text);
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

            var viewer = (FlowDocumentScrollViewer)view.FindName("Viewer");
            var sv = FindScroll(viewer)!;
            sv.ScrollableHeight.Should().BeGreaterThan(0);

            // 안쪽이면 그대로
            view.DragScrollBy(new Point(100, viewer.ActualHeight / 2)).Should().BeFalse();

            // 아래로 조금 나가면 조금, 멀리 나가면 많이 내려간다
            view.DragScrollBy(new Point(100, viewer.ActualHeight + 4)).Should().BeTrue();
            viewer.UpdateLayout();
            var near = sv.VerticalOffset;
            near.Should().BeApproximately(MarkdownView.DragScrollMinStep, 0.5);
            view.DragScrollBy(new Point(100, viewer.ActualHeight + 400)).Should().BeTrue();
            viewer.UpdateLayout();
            (sv.VerticalOffset - near).Should().BeApproximately(MarkdownView.DragScrollMaxStep, 0.5);

            // 위로 나가면 올라가고, 맨 위에서는 더 가지 않는다
            view.DragScrollBy(new Point(100, -400)).Should().BeTrue();
            viewer.UpdateLayout();
            sv.VerticalOffset.Should().BeApproximately(near, 0.5);
            sv.ScrollToTop();
            viewer.UpdateLayout();
            view.DragScrollBy(new Point(100, -50)).Should().BeFalse();
        }
        finally
        {
            window.Close();
            File.Delete(path);
        }
    });

    private static ScrollViewer? FindScroll(DependencyObject d)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
            if (c is ScrollViewer s)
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
}
