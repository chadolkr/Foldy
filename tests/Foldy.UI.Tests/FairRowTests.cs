using Foldy.UI.Controls;

namespace Foldy.UI.Tests;

/// <summary>기능키 줄의 너비 나누기: 넉넉하면 똑같이, 모자라면 글이 긴 단추에 더 (1.29.0).</summary>
public class FairRowTests
{
    [Fact]
    public void Wide_row_gives_every_button_the_same_width() =>
        FairRow.Widths([50, 120, 80], 600).Should().Equal(200, 200, 200);

    [Fact]
    public void Tighter_row_still_fits_the_longest_text()
    {
        var w = FairRow.Widths([40, 150, 50], 300);
        w.Sum().Should().BeApproximately(300, 0.01);
        w[1].Should().BeGreaterThanOrEqualTo(150);
        w[0].Should().BeGreaterThanOrEqualTo(40);
    }

    [Fact]
    public void Too_narrow_row_shrinks_all_without_overflow()
    {
        var w = FairRow.Widths([100, 200], 150);
        w.Should().Equal(50, 100);
        FairRow.Widths([], 100).Should().BeEmpty();
    }
}
