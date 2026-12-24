using System.Windows;
using System.Windows.Automation;
using Foldy.UI.Controls;

namespace Foldy.UI.Tests;

/// <summary>창 위 단추 줄: 좁아지면 글을 줄이되, 단추가 밀려나거나 이름이 사라지지 않는다 (1.30.0).</summary>
public class ActionRowTests
{
    private static ActionRow Row()
    {
        var row = new ActionRow();
        foreach (var (label, key, keep) in new[] { ("새 폴더", "F7", 2), ("폴더 틀", "", 2), ("복사", "", 1), ("이동", "F6", 1), ("이름 바꾸기", "F2", 0), ("삭제", "Del", 0) })
        {
            row.Children.Add(new ActionButton { Glyph = "\uE8F4", Label = label, KeyText = key, KeepsLabel = keep });
        }

        return row;
    }

    private static ActionFit FitAt(ActionRow row, double width)
    {
        row.Measure(new Size(width, 100));
        row.Arrange(new Rect(0, 0, width, 40));
        row.UpdateLayout();
        return row.Fit;
    }

    [Fact]
    public void Narrower_rows_drop_the_less_important_words_first() => Sta.Run(() =>
    {
        var row = Row();
        var buttons = row.Children.Cast<ActionButton>().ToArray();
        FitAt(row, 5000).Should().Be(ActionFit.Full);
        var seen = new List<ActionFit> { row.Fit };
        for (var w = 1200; w >= 200; w -= 10)
        {
            var fit = FitAt(row, w);
            if (fit != seen[^1])
            {
                seen.Add(fit);
            }

            if (fit != ActionFit.Icons)
            {
                buttons.Sum(b => b.DesiredSize.Width).Should().BeLessThanOrEqualTo(w, "단추가 창 밖으로 나가지 않는다");
                buttons[0].LabelShown.Should().BeTrue("새 폴더는 끝까지 글이 남는다");
            }

            buttons[4].LabelShown.Should().Be(fit <= ActionFit.Labels, "이름 바꾸기가 먼저 그림이 된다");
        }

        seen.Should().Equal(ActionFit.Full, ActionFit.Labels, ActionFit.Compact, ActionFit.Tight, ActionFit.Icons);
        FitAt(row, 5000).Should().Be(ActionFit.Full, "다시 넓히면 글이 돌아온다");
    });

    [Fact]
    public void Arrow_points_to_the_other_pane_but_the_spoken_name_stays_plain() => Sta.Run(() =>
    {
        var copy = new ActionButton { Glyph = "\uE8C8", Label = "복사" };
        var plain = Width(copy);
        copy.Direction = 1;
        Width(copy).Should().BeGreaterThan(plain);
        AutomationProperties.GetName(copy).Should().Be("복사");
        copy.Direction = 0;
        Width(copy).Should().BeApproximately(plain, 0.01);

        static double Width(ActionButton b)
        {
            var row = new ActionRow();
            row.Children.Add(b);
            row.Measure(new Size(5000, 100));
            var w = b.DesiredSize.Width;
            row.Children.Clear();
            return w;
        }
    });
}
