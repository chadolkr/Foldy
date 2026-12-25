namespace Foldy.Reporting.Tests;

/// <summary>휴대폰으로 옮기는 QR: 받는 주소와 글이 그대로 들어가고, 길면 주소만 들어간다.</summary>
public sealed class IdeaMailTests
{
    private const string Mail = "foldy@example.com";

    [Fact]
    public void Text_survives_with_line_breaks_and_special_characters()
    {
        const string text = "사진 & 문서\n50% 더? #1=빠르게";
        var (uri, hasText) = IdeaMail.Compose(Mail, text, "1.33.0");
        hasText.Should().BeTrue();
        uri.Should().StartWith($"mailto:{Mail}?subject=Foldy%201.33.0&body=");
        Uri.UnescapeDataString(uri[(uri.IndexOf("body=", StringComparison.Ordinal) + 5)..]).Should().Be("사진 & 문서\r\n50% 더? #1=빠르게");
        uri.Count(c => c is '&').Should().Be(1, "글의 &가 주소를 끊으면 안 된다");
    }

    [Fact]
    public void Long_text_leaves_only_the_address()
    {
        IdeaMail.Compose(Mail, new string('가', 130), "1.33.0").HasText.Should().BeTrue();
        var (uri, hasText) = IdeaMail.Compose(Mail, new string('가', 200), "1.33.0");
        hasText.Should().BeFalse();
        uri.Should().Be($"mailto:{Mail}?subject=Foldy%201.33.0");
    }

    [Fact]
    public void The_densest_code_stays_readable_on_a_screen()
    {
        var modules = IdeaMail.Modules(IdeaMail.Compose(Mail, new string('가', 130), "1.33.0").Uri);
        modules.Length.Should().BeLessThanOrEqualTo(117 + 8);
        modules.Should().OnlyContain(row => row.Length == modules.Length);
        modules.Take(4).SelectMany(r => r).Should().OnlyContain(black => !black, "둘레의 흰 여백이 있어야 읽힌다");
    }
}
