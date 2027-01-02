using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Foldy.UI.Controls;

namespace Foldy.UI.Tests;

/// <summary>폴더 트리는 저절로 옆으로 밀리지 않는다 (1.36.2, 2027-01-02 사용자 "왼쪽 트리가 잘려보인다").</summary>
public class TreeSideScrollTests
{
    private static readonly string Long = new('w', 80);

    [Theory]
    [InlineData(false)] // WPF 그대로: 정말 튀는지 (이 시험이 뜻이 있는지)
    [InlineData(true)]
    public void A_long_name_appearing_after_a_vertical_scroll_does_not_jump_to_the_right_end(bool guarded) => Run(guarded, async (tree, scroller) =>
    {
        Bring(tree, 30);
        tree.UpdateLayout();
        scroller.VerticalOffset.Should().BeGreaterThan(0, "위아래로는 따라가야 한다");
        ((TreeViewItem)tree.Items[29]).Header = Long; // 화면 안의 한 줄이 길어진다
        tree.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        scroller.ScrollableWidth.Should().BeGreaterThan(0);
        Check(scroller, guarded);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Following_a_long_deep_folder_scrolls_only_vertically(bool guarded) => Run(guarded, async (tree, scroller) =>
    {
        var parent = (TreeViewItem)tree.Items[30];
        var deep = new TreeViewItem { Header = Long };
        parent.Items.Add(deep);
        parent.IsExpanded = true;
        Bring(tree, 30);
        tree.UpdateLayout();
        deep.BringIntoView();
        tree.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        deep.BringIntoView();
        tree.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        scroller.VerticalOffset.Should().BeGreaterThan(0);
        Check(scroller, guarded);
    });

    [Fact]
    public void A_place_chosen_by_hand_is_kept() => Run(guarded: true, async (tree, scroller) =>
    {
        ((TreeViewItem)tree.Items[1]).Header = Long;
        tree.UpdateLayout();
        scroller.ScrollToHorizontalOffset(60);
        tree.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        scroller.HorizontalOffset.Should().BeApproximately(60, 1, "손으로는 옮길 수 있어야 한다");
        ((TreeViewItem)tree.Items[2]).BringIntoView();
        tree.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        scroller.HorizontalOffset.Should().BeApproximately(60, 1);
    });

    private static void Check(ScrollViewer scroller, bool guarded)
    {
        if (guarded)
        {
            scroller.HorizontalOffset.Should().Be(0, "왼쪽 처음부터 보여야 한다");
        }
        else
        {
            scroller.HorizontalOffset.Should().BeGreaterThan(0, "막지 않으면 WPF는 옆으로 민다");
        }
    }

    private static void Run(bool guarded, Func<TreeView, ScrollViewer, Task> body) => Sta.Run(async () =>
    {
        var tree = new TreeView { Width = 200, Height = 150 };
        VirtualizingPanel.SetIsVirtualizing(tree, true);
        VirtualizingPanel.SetVirtualizationMode(tree, VirtualizationMode.Recycling);
        if (guarded)
        {
            tree.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) => TreeSideScroll.UndoJump(e)));
        }

        for (var i = 0; i < 60; i++)
        {
            tree.Items.Add(Item("a" + i, guarded));
        }

        var window = new Window { Content = tree, Width = 300, Height = 300, Left = -5000, Top = -5000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            tree.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ContextIdle);
            await body(tree, Find<ScrollViewer>(tree)!);
        }
        finally
        {
            window.Close();
        }
    });

    private static TreeViewItem Item(string name, bool guarded)
    {
        var item = new TreeViewItem { Header = name };
        if (guarded)
        {
            item.RequestBringIntoView += (_, e) => TreeSideScroll.BringVertically(e); // 안쪽 항목의 요청도 위 항목을 거쳐 온다
        }

        return item;
    }

    /// <summary>앱과 같은 길: 가상화된 항목은 아직 화면 나무에 없어 번호로 만들며 보이게 한다.</summary>
    private static void Bring(TreeView tree, int index) => Find<VirtualizingStackPanel>(tree)!.BringIndexIntoViewPublic(index);

    private static T? Find<T>(DependencyObject d)
        where T : DependencyObject
    {
        if (d is T s)
        {
            return s;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            if (Find<T>(VisualTreeHelper.GetChild(d, i)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
