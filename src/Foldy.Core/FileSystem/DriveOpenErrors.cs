namespace Foldy.Core.FileSystem;

/// <summary>
/// 드라이브를 열지 못했을 때, 앱 오류로 신고할 일인지 나눈다 (자동 신고 #68, #69).
/// 뺀 USB·외장하드, 빈 CD 드라이브처럼 드라이브가 없거나 비어서 못 여는 것은 화면에 안내하면 되고 신고할 오류가 아니다.
/// </summary>
public static class DriveOpenErrors
{
    /// <param name="rootMissing">Windows에 그 드라이브 문자가 없다 (DRIVE_NO_ROOT_DIR).</param>
    /// <param name="win32">Win32 오류 코드.</param>
    public static bool IsDriveAway(bool rootMissing, int win32) =>
        rootMissing || win32 is 21 or 1112 or 1167; // ERROR_NOT_READY, ERROR_NO_MEDIA_IN_DRIVE, ERROR_DEVICE_NOT_CONNECTED
}
