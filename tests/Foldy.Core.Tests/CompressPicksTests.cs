using AwesomeAssertions;
using Foldy.Core.Compress;
using Xunit;

namespace Foldy.Core.Tests;

/// <summary>압축할 것을 체크 상자로 고르기 (사용자 2026-12-25 "여러 개의 폴더나 여러 개의 파일들을 선택할 수 있도록 왼쪽에 체크박스를").</summary>
public sealed class CompressPicksTests
{
    private static string P(string s) => s.Replace('/', Path.DirectorySeparatorChar);

    [Fact]
    public void Files_and_folders_are_picked_together_and_unpicked()
    {
        var picks = new CompressPicks();
        picks.Set(P("/a/글.txt"), true);
        picks.Set(P("/a/사진"), true);
        picks.Set(P("/b/표.xlsx"), true);
        picks.Set(P("/A/글.TXT"), true);
        picks.Paths.Should().Equal(P("/a/글.txt"), P("/a/사진"), P("/b/표.xlsx"));

        picks.Set(P("/a/글.txt"), false);
        picks.Paths.Should().Equal(P("/a/사진"), P("/b/표.xlsx"));
    }

    [Fact]
    public void A_picked_folder_covers_what_is_inside()
    {
        var picks = new CompressPicks();
        picks.Set(P("/a/사진/1.jpg"), true);
        picks.Set(P("/a/사진 2/2.jpg"), true);
        picks.Set(P("/a/사진"), true);
        picks.Paths.Should().Equal(P("/a/사진 2/2.jpg"), P("/a/사진"));
        picks.IsInsidePicked(P("/a/사진/안/3.jpg")).Should().BeTrue();
        picks.IsInsidePicked(P("/a/사진")).Should().BeFalse();
        picks.IsInsidePicked(P("/a/사진 2")).Should().BeFalse();

        picks.Set(P("/a/사진/1.jpg"), true);
        picks.Paths.Should().HaveCount(2, "이미 폴더째 들어간다");
    }
}
