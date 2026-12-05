using Foldy.Presentation.Navigation;

namespace Foldy.Presentation.Tests;

public class PathCopyTests
{
    [Fact]
    public void One_path_is_copied_as_is_without_quotes()
    {
        PathCopy.Text([@"C:\Users\me\문서\보고서 1.docx"]).Should().Be(@"C:\Users\me\문서\보고서 1.docx");
    }

    [Fact]
    public void Several_paths_go_one_per_line_in_order_without_blanks_or_duplicates()
    {
        PathCopy.Text([@"D:\b.txt", "", null, @"D:\a", @"d:\B.TXT", @"\\nas\share\c"])
            .Should().Be("D:\\b.txt\r\nD:\\a\r\n\\\\nas\\share\\c");
    }

    [Fact]
    public void Nothing_selected_means_the_current_folder()
    {
        PathCopy.Targets([], @"C:\Work").Should().Equal(@"C:\Work");
        PathCopy.Targets([@"C:\Work\x.txt"], @"C:\Work").Should().Equal(@"C:\Work\x.txt");
        PathCopy.Targets([], null).Should().BeEmpty();
        PathCopy.Text([]).Should().BeEmpty();
    }
}
