using System.Text.RegularExpressions;

namespace Foldy.Core.Tests;

/// <summary>
/// 버전을 올리면 문서도 함께 (사용자 2026-12-24 "새로운 버전에 대한 설명을 매뉴얼 등 문서에 항상 현황화하면서 진행해야한다").
/// 내용이 맞는지는 볼 수 없고, 새 버전 설명이 통째로 빠지는 것을 막는다.
/// </summary>
public class DocsMatchVersionTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Version = Regex.Match(Read("Directory.Build.props"), @"<Version>(\d+\.\d+\.\d+)</Version>").Groups[1].Value;

    [Fact]
    public void Changelog_starts_with_this_version() =>
        Regex.Match(Read("CHANGELOG.md"), @"^## (\d+\.\d+\.\d+)", RegexOptions.Multiline).Groups[1].Value.Should().Be(Version);

    [Theory]
    [InlineData("ko")]
    [InlineData("en")]
    [InlineData("es")]
    [InlineData("ja")]
    [InlineData("zh-cn")]
    public void Store_and_site_describe_this_version(string language)
    {
        Regex.IsMatch(Read("docs", "store-listing", language + ".md"), $@"^{Regex.Escape(Version)}\r?$", RegexOptions.Multiline)
            .Should().BeTrue($"Store 새로운 기능({language})에 {Version}이 있어야 한다");

        // 소개 페이지의 "바뀐 점"은 기능이 바뀐 판(둘째 자리)에서만 고친다
        var feature = Version[..Version.LastIndexOf('.')];
        Read("site", "src", "i18n", language + ".ts").Should().Contain($"eyebrow: 'Foldy {feature}.", $"소개 페이지({language})의 바뀐 점이 {feature}이어야 한다");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Foldy.slnx")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }
}
