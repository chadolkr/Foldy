using Foldy.Core.FileSystem;

namespace Foldy.Core.Tests;

/// <summary>뺀 드라이브를 연 것은 앱 오류로 신고하지 않고, 있는 드라이브를 못 연 것은 신고한다 (자동 신고 #68, #69).</summary>
public class DriveOpenErrorsTests
{
    [Theory]
    [InlineData(true, 3, true)] // 뺀 USB·외장하드: 드라이브 문자가 없다
    [InlineData(false, 21, true)] // 빈 CD 드라이브
    [InlineData(false, 1112, true)]
    [InlineData(false, 1167, true)]
    [InlineData(false, 3, false)]
    [InlineData(false, 5, false)]
    [InlineData(false, 1117, false)] // 입출력 오류: 디스크 고장일 수 있다
    public void Only_a_missing_or_empty_drive_is_not_reported(bool rootMissing, int win32, bool away) =>
        DriveOpenErrors.IsDriveAway(rootMissing, win32).Should().Be(away);
}
