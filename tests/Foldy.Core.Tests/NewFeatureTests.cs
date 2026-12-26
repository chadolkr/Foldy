using Foldy.Core.Tour;

namespace Foldy.Core.Tests;

public sealed class NewFeatureTests
{
    private static readonly DateOnly Day = new(2026, 12, 27);

    [Fact]
    public void Top_goes_away_when_opened_and_the_place_when_used()
    {
        var n = NewFeature.Read(null, "a", Day);
        Assert.True(n.ShowAtTop(Day));
        Assert.True(n.ShowInPlace(Day));
        var opened = NewFeature.Read((n with { Opened = true }).Save(), "a", Day);
        Assert.False(opened.ShowAtTop(Day));
        Assert.True(opened.ShowInPlace(Day)); // 소개만 보고 아직 안 써 봤으면 어디 있는지는 계속 알려 준다
        Assert.False((opened with { Used = true }).ShowInPlace(Day));
    }

    [Fact]
    public void Both_go_away_after_two_weeks()
    {
        var saved = NewFeature.Read(null, "a", Day).Save();
        Assert.True(NewFeature.Read(saved, "a", Day.AddDays(13)).ShowAtTop(Day.AddDays(13)));
        Assert.False(NewFeature.Read(saved, "a", Day.AddDays(14)).ShowAtTop(Day.AddDays(14)));
        Assert.False(NewFeature.Read(saved, "a", Day.AddDays(14)).ShowInPlace(Day.AddDays(14)));
    }

    [Fact]
    public void The_next_feature_starts_over()
    {
        var old = new NewFeature("a", Day.AddDays(-30), Opened: true, Used: true).Save();
        Assert.True(NewFeature.Read(old, "b", Day).ShowAtTop(Day));
        Assert.True(NewFeature.Read(old, "b", Day).ShowInPlace(Day));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("a|어제|0|0")]
    public void An_unreadable_record_starts_today(string saved) => Assert.Equal(new NewFeature("a", Day), NewFeature.Read(saved, "a", Day));

    [Fact]
    public void A_clock_that_was_ahead_does_not_keep_it_longer() =>
        Assert.Equal(Day, NewFeature.Read(new NewFeature("a", Day.AddYears(1)).Save(), "a", Day).Since);
}
