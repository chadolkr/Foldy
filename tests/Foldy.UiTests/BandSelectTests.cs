using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Foldy.UiTests;

/// <summary>
/// 사용자 2026-12-05: "폴더에서 마우스 왼쪽버튼 드래그로 파일 여러개 선택이 안된다".
/// 진짜 마우스로: 빈 곳에서 끌면 사각형 안 파일이 골라지고, 목록 끝 밖으로 끌면 저절로 굴러가며 더 고른다.
/// 고른 것은 위치 복사(Ctrl+Shift+C)로 확인한다 (한 줄에 하나).
/// </summary>
[Collection("ui")]
public sealed partial class BandSelectTests
{
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(IntPtr owner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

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

    private static void ClearClipboard()
    {
        if (OpenClipboard(IntPtr.Zero))
        {
            EmptyClipboard();
            CloseClipboard();
        }
    }

    /// <summary>고른 파일 이름들 (위치 복사로).</summary>
    private static string[] CopySelectedNames(string folder)
    {
        ClearClipboard();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_C);
        string? text = null;
        Retry.WhileFalse(() => (text = ClipboardText())?.Contains(folder, StringComparison.OrdinalIgnoreCase) == true, TimeSpan.FromSeconds(5), ignoreException: true);
        text.Should().NotBeNull("위치 복사가 클립보드에 글을 넣어야 한다");
        return [.. text!.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries).Select(Path.GetFileName).Select(n => n!)];
    }

    private static string MakeFolder(int n)
    {
        var root = Path.Combine(Path.GetTempPath(), "foldy-band-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        for (var i = 0; i < n; i++)
        {
            File.WriteAllText(Path.Combine(root, $"f{i:000}.txt"), "x");
        }

        return root;
    }

    private static void Delete(string root)
    {
        try
        {
            Directory.Delete(root, true);
        }
        catch (IOException)
        {
        }
    }

    private static AutomationElement FindList(FoldyApp app)
    {
        var list = Retry.WhileNull(
            () => app.Main.FindAllDescendants(app.By.ByClassName("FastFileList")).OrderBy(l => l.BoundingRectangle.Left).FirstOrDefault(),
            TimeSpan.FromSeconds(15), ignoreException: true).Result;
        list.Should().NotBeNull();
        return list!;
    }

    [Fact]
    public void Dragging_from_empty_space_below_the_files_selects_them_all()
    {
        var root = MakeFolder(8);
        try
        {
            using var app = FoldyApp.Start(openPath: root);
            var list = FindList(app);
            Thread.Sleep(1000); // 목록이 다 들어올 때까지
            var r = list.BoundingRectangle;

            // 파일 아래 빈 곳에서 눌러 머리글 위까지 끈다
            Mouse.MoveTo(new System.Drawing.Point(r.Left + 60, r.Bottom - 15));
            Mouse.Down(MouseButton.Left);
            Mouse.MoveTo(new System.Drawing.Point(r.Left + 80, r.Bottom - 40));
            Mouse.MoveTo(new System.Drawing.Point(r.Left + 200, r.Top + 4));
            Thread.Sleep(200);
            Mouse.Up(MouseButton.Left);
            Wait.UntilInputIsProcessed();

            CopySelectedNames(root).Should().BeEquivalentTo(Enumerable.Range(0, 8).Select(i => $"f{i:000}.txt"), "사각형에 든 파일이 모두 골라져야 한다");
            Directory.GetFiles(root).Should().HaveCount(8, "끌어 옮기기가 아니라 고르기만");
        }
        finally
        {
            Delete(root);
        }
    }

    [Fact]
    public void Dragging_from_a_rows_empty_part_past_the_bottom_scrolls_and_keeps_selecting()
    {
        var root = MakeFolder(150);
        try
        {
            using var app = FoldyApp.Start(openPath: root);
            var list = FindList(app);
            Thread.Sleep(1000);
            var r = list.BoundingRectangle;
            var x = r.Left + (int)(r.Width * 0.6); // 이름 글자 뒤 빈 곳 (줄의 오른쪽)

            // 첫 줄 찾기: 빈 곳을 눌러도 그 줄이 골라진다 (탐색기와 같음)
            var y0 = -1;
            for (var y = 34; y <= 100; y += 7) // 머리글(정렬) 아래부터
            {
                Mouse.Click(new System.Drawing.Point(x, r.Top + y));
                Wait.UntilInputIsProcessed();
                if (Retry.WhileFalse(() => list.Name.StartsWith("f000.txt", StringComparison.Ordinal), TimeSpan.FromMilliseconds(400), ignoreException: true).Result)
                {
                    y0 = r.Top + y;
                    break;
                }
            }

            y0.Should().BePositive("이름 뒤 빈 곳을 누르면 그 줄이 골라져야 한다");
            CopySelectedNames(root).Should().Equal("f000.txt");

            // 다시 Ctrl+누르기로 풀어 두고 (고른 줄에서 끌면 파일 옮기기라서) 그 자리에서 아래 밖으로 끈다
            Thread.Sleep(800); // 두 번 누르기로 묶이지 않게
            Keyboard.Press(VirtualKeyShort.CONTROL);
            Mouse.Click(new System.Drawing.Point(x, y0));
            Keyboard.Release(VirtualKeyShort.CONTROL);
            Wait.UntilInputIsProcessed();
            Thread.Sleep(800);

            Mouse.MoveTo(new System.Drawing.Point(x, y0));
            Mouse.Down(MouseButton.Left);
            Mouse.MoveTo(new System.Drawing.Point(x + 10, y0 + 30));
            Mouse.MoveTo(new System.Drawing.Point(x + 10, r.Bottom + 30));
            Thread.Sleep(2500); // 밖에 머무는 동안 저절로 굴러간다
            Mouse.Up(MouseButton.Left);
            Wait.UntilInputIsProcessed();

            var names = CopySelectedNames(root);
            names.Should().Contain("f000.txt", "누른 줄부터");
            var visibleRows = r.Height / 18; // 화면에 보이는 줄보다 넉넉히 (줄 높이가 18px보다 작을 일은 없다)
            names.Length.Should().BeGreaterThan(visibleRows, "목록 아래 밖으로 끌면 굴러가며 화면 밖 파일까지 골라야 한다");
            names.Should().OnlyHaveUniqueItems();
            names.Should().Equal(Enumerable.Range(0, names.Length).Select(i => $"f{i:000}.txt"), "빈틈 없이 이어서");
            Directory.GetFiles(root).Should().HaveCount(150, "끌어 옮기기가 아니라 고르기만");
        }
        finally
        {
            Delete(root);
        }
    }
}
