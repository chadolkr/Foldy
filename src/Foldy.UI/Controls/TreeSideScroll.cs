using System.Windows;
using System.Windows.Controls;

namespace Foldy.UI.Controls;

/// <summary>
/// 폴더 트리를 옆으로는 사용자가 옮길 때만 움직이게 한다 (2027-01-02 사용자: "기본적으로는 왼쪽 처음부터 보이는게 좋겠다").
/// WPF 트리가 저절로 옆으로 밀리는 길은 둘이다.
/// 1) 항목을 보이게 할 때(따라가기·누르기·화살표 키) 옆으로도 민다 → <see cref="BringVertically"/>.
/// 2) 내용이 칸에 다 들어갈 때 위아래로 스크롤하면 "오른쪽 끝에 붙어 있음"으로 기억했다가, 긴 이름이 나타나거나
///    칸이 좁아지면 맨 오른쪽으로 튄다 (VirtualizingStackPanel의 ScrollType.ToEnd) → <see cref="UndoJump"/>.
/// </summary>
public static class TreeSideScroll
{
    private const double Far = 100_000;

    /// <summary>TreeViewItem의 RequestBringIntoView에: 위아래로만 보이게 한다.</summary>
    public static void BringVertically(RequestBringIntoViewEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.TargetRect.Width >= 2 * Far || e.TargetObject is not FrameworkElement target)
        {
            return; // 이미 바꿔 보낸 요청
        }

        // 보여 달라는 범위가 화면 양옆을 모두 덮으면 WPF는 그 방향으로 움직이지 않는다 (ComputeScrollOffsetWithMinimalScroll).
        // 좌표를 재거나 뒤에 되돌리는 방법은 안 된다: 가상화된 항목은 아직 자리가 안 잡혔고, WPF가 자리 잡은 뒤 같은 요청을 되풀이한다
        var (y, height) = e.TargetRect.IsEmpty ? (0.0, target.RenderSize.Height) : (e.TargetRect.Y, e.TargetRect.Height);
        e.Handled = true;
        target.BringIntoView(new Rect(-Far, y, 2 * Far, height));
    }

    /// <summary>
    /// 트리의 ScrollViewer.ScrollChanged에: 내용이나 칸의 너비가 바뀌면서 오른쪽으로 튄 것을 되돌린다.
    /// 사용자가 옮길 때는 너비가 바뀌지 않는다. 그리기 전에 끝나 깜박이지 않는다.
    /// </summary>
    public static void UndoJump(ScrollChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.HorizontalChange > 0 && (e.ExtentWidthChange != 0 || e.ViewportWidthChange != 0) && e.OriginalSource is ScrollViewer scroller)
        {
            scroller.ScrollToHorizontalOffset(e.HorizontalOffset - e.HorizontalChange);
        }
    }
}
