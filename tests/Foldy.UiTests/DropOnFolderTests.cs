using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>
/// 1.24.0 (탐색기와 같게): 파일 목록 밖의 폴더에도 끌어 놓을 수 있다.
/// 진짜 마우스로 파일을 위치 줄의 위 폴더 이름 위에 놓으면 그 폴더로 옮겨진다 (같은 드라이브라 옮기기).
/// </summary>
[Collection("ui")]
public sealed partial class DropOnFolderTests
{
    [Fact]
    public void Dropping_a_file_on_a_parent_folder_in_the_location_bar_moves_it_there()
    {
        // 위치 줄에 위 폴더 이름이 다 보이게 짧은 위치(드라이브 바로 아래)에 만든다. 못 만들면 임시 폴더
        var name = "fd" + Guid.NewGuid().ToString("N")[..4]; // 위치 줄이 좁아도 다 보이게 짧게
        var root = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, name);
        try
        {
            Directory.CreateDirectory(root);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            root = Path.Combine(Path.GetTempPath(), name);
        }

        var sub = Path.Combine(root, "sub");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "a.txt"), "x");
        try
        {
            using var app = FoldyApp.Start(openPath: sub);
            // CI 화면(1024x768)에서는 창 일부가 화면 밖에 걸쳐 위치 줄이 좁다: 화면 가득 채워 위 폴더 칸이 보이게
            app.Main.Patterns.Window.Pattern.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Maximized);
            Thread.Sleep(500);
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
            // 위치가 길면 앞쪽 칸은 가려진다(스크롤): 실제로 그 칸이 보이는 점을 고른다
            var c = crumb!.BoundingRectangle;
            var cy = c.Top + (c.Height / 2);
            var visibleX = Enumerable.Range(0, Math.Max(1, c.Width / 4)).Select(i => c.Right - 4 - (i * 4))
                .Where(px => px > c.Left)
                .FirstOrDefault(px =>
                {
                    try
                    {
                        return app.Automation.FromPoint(new System.Drawing.Point(px, cy)) is { } el &&
                               (el.Name == rootName || el.Parent?.Name == rootName);
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                });
            visibleX.Should().BePositive($"위치 줄의 위 폴더 이름 칸이 화면에 보여야 한다 칸={c} 창={app.Main.BoundingRectangle} 목록={r} 위치={root}");
            var target = new System.Drawing.Point(Math.Max(c.Left + 2, visibleX - 6), cy);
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

            var moved = Retry.WhileFalse(() => File.Exists(Path.Combine(root, "a.txt")), TimeSpan.FromSeconds(10), ignoreException: true).Result;
            moved.Should().BeTrue("위치 줄의 위 폴더에 놓으면 그 폴더로 옮겨져야 한다\n" + (moved ? "" : Diagnose(app, target, root, sub)) + FoldyApp.LogTail(app.DataDir));
            File.Exists(Path.Combine(sub, "a.txt")).Should().BeFalse("같은 드라이브라 복사가 아니라 옮기기");
        }
        finally
        {
            // 끌기가 남아 있으면 다음 화면 시험까지 망가지지 않게 끝낸다
            if ((GetAsyncKeyState(0x01) & 0x8000) != 0)
            {
                Mouse.Up(MouseButton.Left);
            }

            try
            {
                Directory.Delete(root, true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>진단: 놓은 자리에 무엇이 있었는지, 마우스·키가 눌린 채인지, 화면 글자, 폴더 안.</summary>
    private static string Diagnose(FoldyApp app, System.Drawing.Point at, string root, string sub)
    {
        var sb = new System.Text.StringBuilder("[진단] 놓은 자리: ");
        try
        {
            var depth = 0;
            for (var el = app.Automation.FromPoint(at); el is not null && depth < 8; el = el.Parent, depth++)
            {
                sb.Append(el.ControlType).Append(':').Append(el.Name).Append(':').Append(el.ClassName).Append(" < ");
            }
        }
        catch (Exception ex)
        {
            sb.Append(ex.GetType().Name);
        }

        sb.Append("\n왼쪽 단추 눌림=").Append((GetAsyncKeyState(0x01) & 0x8000) != 0)
          .Append(" Shift=").Append((GetAsyncKeyState(0x10) & 0x8000) != 0)
          .Append(" Ctrl=").Append((GetAsyncKeyState(0x11) & 0x8000) != 0);
        sb.Append("\nFoldy 프로세스: ").Append(string.Join(", ", System.Diagnostics.Process.GetProcessesByName("Foldy").Select(p => p.Id + "(" + p.MainWindowTitle + ")")));
        sb.Append("\nroot: ").Append(string.Join(", ", Directory.GetFileSystemEntries(root).Select(Path.GetFileName)));
        sb.Append("\nsub: ").Append(string.Join(", ", Directory.GetFileSystemEntries(sub).Select(Path.GetFileName)));
        try
        {
            var texts = app.Main.FindAllDescendants(app.By.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
                .Select(t => t.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Take(60);
            sb.Append("\n화면 글자: ").Append(string.Join(" | ", texts));
        }
        catch (Exception ex)
        {
            sb.Append(ex.GetType().Name);
        }

        return sb.Append('\n').ToString();
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int vKey);
}
