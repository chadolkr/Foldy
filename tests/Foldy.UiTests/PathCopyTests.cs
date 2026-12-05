using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>
/// 사용자 2026-12-05: "파일의 full path를 복사하는 기능과 창위에 path를 복사하는 기능", "주소창이 좁을때 전체 주소를 선택할 수 없다".
/// 위치 줄의 복사 단추는 지금 폴더 위치를 글로 복사하고, 조각이 줄을 꽉 채워도 그 옆 빈칸을 누르면 전체 위치가 골라진 채 나온다.
/// </summary>
[Collection("ui")]
public sealed partial class PathCopyTests
{
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(IntPtr owner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetClipboardData(uint format);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalLock(IntPtr mem);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(IntPtr mem);

    private static string? ClipboardText()
    {
        for (var i = 0; i < 20; i++)
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    var h = GetClipboardData(13); // CF_UNICODETEXT
                    if (h == IntPtr.Zero)
                    {
                        return null;
                    }

                    var p = GlobalLock(h);
                    try
                    {
                        return Marshal.PtrToStringUni(p);
                    }
                    finally
                    {
                        GlobalUnlock(h);
                    }
                }
                finally
                {
                    CloseClipboard();
                }
            }

            Thread.Sleep(100);
        }

        return null;
    }

    [Fact]
    public void Location_bar_copies_the_folder_path_and_shows_the_whole_location_even_when_full()
    {
        // 조각이 위치 줄을 꽉 채우도록 깊고 긴 폴더
        var leaf = "foldy-copy-" + Guid.NewGuid().ToString("N")[..8];
        var root = Path.Combine(Path.GetTempPath(), "foldy-pathcopy-" + Guid.NewGuid().ToString("N")[..8]);
        var deep = Path.Combine(root, "아주 긴 폴더 이름 하나", "Another quite long folder name", "세 번째로 긴 폴더 이름입니다", "Fourth long folder", leaf);
        Directory.CreateDirectory(deep);
        try
        {
            using var app = FoldyApp.Start(openPath: deep);
            var copy = Retry.WhileNull(() => app.Main.FindFirstDescendant(app.By.ByAutomationId("PathCopyButton")), TimeSpan.FromSeconds(15), ignoreException: true).Result;
            copy.Should().NotBeNull("위치 줄 오른쪽 끝에 복사 단추가 있어야 한다");
            copy!.Name.Should().Be("지금 폴더 위치 복사");
            copy.IsOffscreen.Should().BeFalse();

            // 복사 단추: 지금 폴더 위치가 따옴표 없이 글로 들어간다. 이 폴더를 연 창의 단추(마지막 조각과 같은 줄, 바로 오른쪽)를 누른다
            var leafCrumb = Retry.WhileNull(
                () => app.Main.FindFirstDescendant(app.By.ByName(leaf).And(app.By.ByControlType(FlaUI.Core.Definitions.ControlType.Button))),
                TimeSpan.FromSeconds(15), ignoreException: true).Result;
            leafCrumb.Should().NotBeNull("위치 줄에 마지막 폴더 조각이 보여야 한다");
            var lc = leafCrumb!.BoundingRectangle;
            var mine = app.Main.FindAllDescendants(app.By.ByAutomationId("PathCopyButton"))
                .Where(b => b.BoundingRectangle.Left >= lc.Right - 2 && Math.Abs((b.BoundingRectangle.Top + b.BoundingRectangle.Bottom) - (lc.Top + lc.Bottom)) < 30)
                .OrderBy(b => b.BoundingRectangle.Left)
                .First();
            mine.AsButton().Invoke();
            string? text = null;
            Retry.WhileFalse(() => (text = ClipboardText())?.EndsWith(leaf, StringComparison.OrdinalIgnoreCase) == true, TimeSpan.FromSeconds(5), ignoreException: true);
            text.Should().NotBeNull().And.EndWith(leaf, "복사 단추는 지금 폴더의 전체 위치를 복사한다");
            text.Should().NotContain("\"");
            Directory.Exists(text).Should().BeTrue("복사한 글이 그대로 열 수 있는 위치여야 한다");

            // 복사 단추 바로 왼쪽의 빈칸: 조각이 줄을 꽉 채워도 늘 있고, 누르면 전체 위치를 직접 적는 칸이 된다
            var r = mine.BoundingRectangle;
            Mouse.Click(new System.Drawing.Point(r.Left - 8, r.Top + (r.Height / 2)));
            string? typed = null;
            Retry.WhileFalse(
                () => (typed = app.Automation.FocusedElement()?.AsTextBox().Text)?.EndsWith(leaf, StringComparison.OrdinalIgnoreCase) == true,
                TimeSpan.FromSeconds(5), ignoreException: true);
            typed.Should().NotBeNull().And.EndWith(leaf, "빈칸을 누르면 전체 위치가 나와야 한다 (창이 좁아도)");
            Keyboard.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        }
        finally
        {
            try
            {
                Directory.Delete(root, true);
            }
            catch (IOException)
            {
            }
        }
    }
}
