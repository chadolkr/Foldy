using Foldy.Presentation.Navigation;

namespace Foldy.Presentation.Tests;

public sealed class PathShortenerTests
{
    private static string Fit(string path, int max) => PathShortener.Fit(path, t => t.ToString().Length <= max).ToString();

    [Fact]
    public void A_short_path_is_shown_whole_with_the_last_folder_apart()
    {
        Assert.Equal(new PathText(@"C:\", "app"), PathShortener.Fit(@"C:\app", _ => true));
        Assert.Equal(new PathText("", @"D:\"), PathShortener.Fit(@"D:\", _ => true));
        Assert.Equal(@"C:\일\로고", PathShortener.Fit(@"C:\일\로고\", _ => true).ToString());
    }

    [Fact]
    public void A_long_path_loses_the_middle_but_never_the_drive_or_the_last_folder()
    {
        const string path = @"C:\일\2026년\고객\하늘카페\로고";
        Assert.Equal(path, Fit(path, 100));
        Assert.Equal(@"C:\…\고객\하늘카페\로고", Fit(path, 18));
        Assert.Equal(@"C:\…\로고", Fit(path, 8));
        Assert.Equal(@"C:\…\로고", Fit(path, 1)); // 안 들어가도 이름은 자르지 않는다
    }

    [Fact]
    public void A_shared_folder_keeps_the_server_and_share()
    {
        const string path = @"\\server\share\업무자료\로고";
        Assert.Equal(path, Fit(path, 100));
        Assert.Equal(@"\\server\share\…\로고", Fit(path, 20));
    }
}
