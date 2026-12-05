using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Foldy.UI.Markdown;

/// <summary>
/// 글자를 끌어 고르다가 마우스가 문서 위·아래 밖으로 나가면 문서가 저절로 굴러가게 한다.
/// WPF의 FlowDocumentScrollViewer는 이 동작이 없어(글 상자 TextBox에만 있음) 마우스를 계속 흔들어야
/// 한 줄씩 겨우 내려갔다 (사용자 2026-12-05 "Markdown 문서 뷰어에서 글자 드래그할때 너무 느리다").
/// 웹 브라우저처럼 밖으로 멀리 나갈수록 빨리 굴러가고, 마우스를 가만히 두어도 계속 간다.
/// 고른 범위는 WPF가 마우스 움직임 때와 똑같이 늘린다 (단어 단위 고르기 등 그대로).
/// </summary>
public partial class MarkdownView
{
    /// <summary>한 번에 굴리는 최소·최대 거리(px). 16ms마다 → 초당 약 360~4,800px.</summary>
    internal const double DragScrollMinStep = 6;
    internal const double DragScrollMaxStep = 80;

    private DispatcherTimer? _dragScrollTimer;

    private void SetupDragScroll()
    {
        // 고르기를 시작하면 WPF가 뷰어에 마우스를 잡는다(capture). 잡고 있는 동안만 지켜본다.
        Viewer.GotMouseCapture += (_, _) =>
        {
            if (Mouse.Captured == Viewer)
            {
                _dragScrollTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => DragScrollTick(), Dispatcher);
                _dragScrollTimer.Start();
            }
        };
        Viewer.LostMouseCapture += (_, _) => _dragScrollTimer?.Stop();
    }

    private void DragScrollTick()
    {
        if (Mouse.Captured != Viewer || Mouse.LeftButton != MouseButtonState.Pressed)
        {
            _dragScrollTimer?.Stop();
            return;
        }

        if (DragScrollBy(Mouse.GetPosition(Viewer)))
        {
            // 굴린 뒤 WPF가 평소처럼 마우스 자리까지 고른 범위를 늘리게 한다
            Viewer.UpdateLayout();
            Viewer.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseMoveEvent });
        }
    }

    /// <summary>
    /// 마우스(<paramref name="pointer"/>, 뷰어 기준)가 문서 보이는 칸 위·아래 밖이면 그만큼 굴린다. 굴렸으면 true.
    /// 테스트에서도 부른다.
    /// </summary>
    internal bool DragScrollBy(Point pointer)
    {
        if (GetScrollViewer() is not { } sv || sv.ScrollableHeight <= 0)
        {
            return false;
        }

        // 보이는 칸(ScrollViewer)의 위·아래 끝을 뷰어 좌표로
        var top = sv.TranslatePoint(new Point(0, 0), Viewer).Y;
        var bottom = top + sv.ViewportHeight;
        double distance;
        if (pointer.Y < top)
        {
            distance = pointer.Y - top;
        }
        else if (pointer.Y > bottom)
        {
            distance = pointer.Y - bottom;
        }
        else
        {
            return false;
        }

        var step = Math.Clamp(Math.Abs(distance) * 0.5, DragScrollMinStep, DragScrollMaxStep) * Math.Sign(distance);
        var target = Math.Clamp(sv.VerticalOffset + step, 0, sv.ScrollableHeight);
        if (Math.Abs(target - sv.VerticalOffset) < 0.5)
        {
            return false; // 이미 맨 위·맨 아래
        }

        sv.ScrollToVerticalOffset(target);
        return true;
    }
}
