using System.Collections;
using System.Windows;
using System.Windows.Input;
using Foldy.UI.Controls;

namespace Foldy.UI.Tests;

/// <summary>
/// 사용자 2026-12-05: "폴더에서 마우스 왼쪽버튼 드래그로 파일 여러개 선택이 안된다".
/// 탐색기처럼 빈 곳에서 끌면 사각형으로 여러 줄을 고르고, 이름 위에서 끌면 지금처럼 파일을 끌어 옮긴다.
/// </summary>
public class FastFileListBandSelectTests
{
    private static FastFileList Make(int n)
    {
        var list = new FastFileList();
        list.Columns.Add(new FastColumn("이름", 300, o => (string)o));
        list.Columns.Add(new FastColumn("크기", 100, _ => "1 KB", alignRight: true));
        list.ItemsSource = Enumerable.Range(0, n).Select(i => "파일" + i).ToList();
        list.Measure(new Size(400, 300));
        list.Arrange(new Rect(0, 0, 400, 300));
        return list;
    }

    private static BitArray Bits(int n, params int[] on)
    {
        var b = new BitArray(n);
        foreach (var i in on)
        {
            b[i] = true;
        }

        return b;
    }

    private static int[] On(BitArray b) => [.. Enumerable.Range(0, b.Length).Where(i => b[i])];

    [Fact]
    public void Rows_touched_by_the_box_are_found()
    {
        BandSelect.RowsIn(10, 70, 24, 100).Should().Be((0, 2));
        BandSelect.RowsIn(70, 10, 24, 100).Should().Be((0, 2), "위로 끌어도 같다");
        BandSelect.RowsIn(-50, 30, 24, 100).Should().Be((0, 1), "머리글 위로 나가도 첫 줄부터");
        BandSelect.RowsIn(2390, 9000, 24, 100).Should().Be((99, 99), "목록 아래로 나가도 마지막 줄까지");
        BandSelect.RowsIn(2500, 2600, 24, 100).Should().Be((0, -1), "목록 아래 빈 곳만이면 아무 줄도 아님");
        BandSelect.RowsIn(0, 10, 24, 0).Should().Be((0, -1));
    }

    [Fact]
    public void Plain_drag_selects_only_the_box()
    {
        var t = new BitArray(10);
        BandSelect.Apply(t, Bits(10, 0, 9), 3, 5, ModifierKeys.None);
        On(t).Should().Equal(3, 4, 5);
    }

    [Fact]
    public void Shift_drag_adds_to_the_selection()
    {
        var t = new BitArray(10);
        BandSelect.Apply(t, Bits(10, 0, 4), 3, 5, ModifierKeys.Shift);
        On(t).Should().Equal(0, 3, 4, 5);
    }

    [Fact]
    public void Ctrl_drag_flips_rows_in_the_box()
    {
        var t = new BitArray(10);
        BandSelect.Apply(t, Bits(10, 0, 4), 3, 5, ModifierKeys.Control);
        On(t).Should().Equal(0, 3, 5);
    }

    [Fact]
    public void Box_starts_from_empty_space_but_file_drag_starts_from_the_name()
    {
        Sta.Run(() =>
        {
            var list = Make(3);
            var row = list.RowRect(1);
            var mid = row.Y + (row.Height / 2);
            list.StartsBandAt(new Point(20, mid)).Should().BeFalse("이름 글자 위에서 끌면 파일을 옮긴다");
            list.StartsBandAt(new Point(250, mid)).Should().BeTrue("이름 뒤 빈칸에서 끌면 사각형으로 고른다");
            list.StartsBandAt(new Point(350, mid)).Should().BeTrue("크기 칸에서도 사각형");
            list.StartsBandAt(new Point(20, list.RowRect(5).Y + 5)).Should().BeTrue("목록 아래 빈 곳");
            list.StartsBandAt(new Point(20, 2)).Should().BeFalse("머리글은 정렬·너비 바꾸기");

            list.SelectWithModifiersForDemo([1]);
            list.StartsBandAt(new Point(250, mid)).Should().BeFalse("이미 고른 줄은 어디서 끌어도 파일을 옮긴다 (여러 개 끌기)");
        });
    }
}
