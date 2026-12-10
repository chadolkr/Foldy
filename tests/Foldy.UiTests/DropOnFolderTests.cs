using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>
/// 1.24.0 (탐색기와 같게): 파일 목록 밖의 폴더에도 끌어 놓을 수 있다.
/// 진짜 마우스로 파일을 위치 줄의 위 폴더 이름 위에 놓으면 그 폴더로 옮겨진다 (같은 드라이브라 옮기기).
/// </summary>
[Collection("ui")]
public sealed class DropOnFolderTests
{
    [Fact]
    public void Dropping_a_file_on_a_parent_folder_in_the_location_bar_moves_it_there()
    {
        var root = Path.Combine(Path.GetTempPath(), "foldy-drop-" + Guid.NewGuid().ToString("N")[..8]);
        var sub = Path.Combine(root, "sub");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "a.txt"), "x");
        try
        {
            using var app = FoldyApp.Start(openPath: sub);
            var list = Retry.WhileNull(
                () => app.Main.FindAllDescendants(app.By.ByClassName("FastFileList")).OrderBy(l => l.BoundingRectangle.Left).FirstOrDefault(),
                TimeSpan.FromSeconds(15), ignoreException: true).Result;
            list.Should().NotBeNull();
            Thread.Sleep(1000); // 목록이 다 들어올 때까지
            var r = list!.BoundingRectangle;

            // 위치 줄에서 위 폴더(root) 이름 칸: 왼쪽 창의 것
            var rootName = Path.GetFileName(root);
            var crumb = Retry.WhileNull(
                () => app.Main.FindAllDescendants(app.By.ByControlType(FlaUI.Core.Definitions.ControlType.Button).And(app.By.ByName(rootName)))
                    .Where(b => b.BoundingRectangle.Left < r.Right).OrderBy(b => b.BoundingRectangle.Left).FirstOrDefault(),
                TimeSpan.FromSeconds(10), ignoreException: true).Result;
            crumb.Should().NotBeNull("위치 줄에 위 폴더 이름 칸이 있어야 한다");

            // 첫 줄(a.txt)을 눌러 고른다: 이름 뒤 빈 곳을 눌러도 그 줄이 골라진다
            var x = r.Left + 40;
            var y0 = -1;
            for (var y = 34; y <= 100; y += 7)
            {
                Mouse.Click(new System.Drawing.Point(x, r.Top + y));
                Wait.UntilInputIsProcessed();
                if (Retry.WhileFalse(() => list.Name.StartsWith("a.txt", StringComparison.Ordinal), TimeSpan.FromMilliseconds(400), ignoreException: true).Result)
                {
                    y0 = r.Top + y;
                    break;
                }
            }

            y0.Should().BePositive("a.txt 줄을 고를 수 있어야 한다");
            Thread.Sleep(800); // 두 번 누르기·천천히 누르기 이름 바꾸기로 묶이지 않게

            // 고른 줄에서 끌어 위치 줄의 root 칸 위에 놓는다
            var c = crumb!.BoundingRectangle;
            var target = new System.Drawing.Point(c.Left + (c.Width / 2), c.Top + (c.Height / 2));
            Mouse.MoveTo(new System.Drawing.Point(x, y0));
            Mouse.Down(MouseButton.Left);
            Mouse.MoveTo(new System.Drawing.Point(x + 15, y0 + 5));
            Mouse.MoveTo(new System.Drawing.Point(x + 40, y0 - 20));
            Thread.Sleep(200);
            Mouse.MoveTo(new System.Drawing.Point(target.X, target.Y + 4));
            Thread.Sleep(200);
            Mouse.MoveTo(target);
            Thread.Sleep(400);
            Mouse.Up(MouseButton.Left);
            Wait.UntilInputIsProcessed();

            Retry.WhileFalse(() => File.Exists(Path.Combine(root, "a.txt")), TimeSpan.FromSeconds(10), ignoreException: true).Result
                .Should().BeTrue("위치 줄의 위 폴더에 놓으면 그 폴더로 옮겨져야 한다\n" + FoldyApp.LogTail(app.DataDir));
            File.Exists(Path.Combine(sub, "a.txt")).Should().BeFalse("같은 드라이브라 복사가 아니라 옮기기");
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
