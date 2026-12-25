using System.Diagnostics;
using System.IO.Compression;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>
/// 압축 풀기 (사용자 2026-12-25 "압축풀기도 있어야지"): 압축 파일을 고르고 [정리하기] → [압축 풀기]를 누르면
/// 어디에 풀지만 묻고, 있던 파일은 덮어쓰지 않는다. 암호가 걸렸으면 맞을 때까지 다시 묻는다.
/// </summary>
[Collection("ui")]
public sealed class ExtractTests
{
    [Fact]
    public void A_zip_is_extracted_next_to_it_without_overwriting()
    {
        var root = NewFolder();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "자료"));
            File.WriteAllText(Path.Combine(root, "자료", "보고서.txt"), "먼저 있던 것");
            using (var z = ZipFile.Open(Path.Combine(root, "묶음.zip"), ZipArchiveMode.Create))
            {
                using var w = new StreamWriter(z.CreateEntry("자료/보고서.txt").Open());
                w.Write("압축에서 나온 것");
            }

            using var app = FoldyApp.Start(openPath: root);
            var win = Open(app, "묶음.zip");
            app.Find("여기에 풀기", win).AsButton().Invoke();
            app.Find("폴더에서 보기", win, 30).Should().NotBeNull("다 풀면 [폴더에서 보기]가 나온다");

            File.ReadAllText(Path.Combine(root, "자료", "보고서.txt")).Should().Be("먼저 있던 것", "있던 파일은 덮어쓰지 않는다");
            File.ReadAllText(Path.Combine(root, "자료 (2)", "보고서.txt")).Should().Be("압축에서 나온 것");
            File.Exists(Path.Combine(root, "묶음.zip")).Should().BeTrue("압축 파일은 그대로 둔다");
            Directory.GetFileSystemEntries(root).Should().HaveCount(3, "임시 폴더가 남지 않는다");
            app.Find("닫기", win).AsButton().Invoke();
        }
        finally
        {
            Delete(root);
        }
    }

    [Fact]
    public void A_password_is_asked_again_until_it_is_right()
    {
        Assert.SkipWhen(FoldyApp.Exe is null, "Foldy.exe가 없습니다 (dotnet build Foldy.slnx -c Release 먼저)");
        var root = NewFolder();
        try
        {
            var file = Path.Combine(root, "비밀.txt");
            File.WriteAllText(file, "비밀 내용");
            var psi = new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(FoldyApp.Exe)!, "tools", "7zip", "7za.exe")) { WorkingDirectory = root, CreateNoWindow = true };
            foreach (var a in new[] { "a", "-pright123", "-mhe=on", "잠긴.7z", "비밀.txt" })
            {
                psi.ArgumentList.Add(a);
            }

            using (var p = Process.Start(psi)!)
            {
                p.WaitForExit(30_000).Should().BeTrue();
                p.ExitCode.Should().Be(0);
            }

            File.Delete(file);
            using var app = FoldyApp.Start(openPath: root);
            var win = Open(app, "잠긴.7z");
            Answer(app, win, "wrong", 1);
            Answer(app, win, "right123", 2);
            app.Find("여기에 풀기", win, 20).AsButton().Invoke();
            app.Find("폴더에서 보기", win, 30).Should().NotBeNull();
            File.ReadAllText(file).Should().Be("비밀 내용");
            app.Find("닫기", win).AsButton().Invoke();
        }
        finally
        {
            Delete(root);
        }
    }

    [Fact]
    public void A_rar_is_extracted_too()
    {
        var root = NewFolder();
        try
        {
            File.Copy(RepoFile("engine/foldy-unpack/tests/samples/rar5.rar"), Path.Combine(root, "묶음.rar"));
            using var app = FoldyApp.Start(openPath: root);
            var win = Open(app, "묶음.rar");
            app.Find("여기에 풀기", win, 20).AsButton().Invoke();
            app.Find("폴더에서 보기", win, 30).Should().NotBeNull();
            File.ReadAllText(Path.Combine(root, "자료", "보고서.txt")).Should().Be("내용입니다");
            app.Find("닫기", win).AsButton().Invoke();
        }
        finally
        {
            Delete(root);
        }
    }

    /// <summary>아무것도 고르지 않고 [압축하기]를 누르면 왼쪽 체크 상자로 파일과 폴더를 함께 고르게 안내한다 (사용자 2026-12-25).</summary>
    [Fact]
    public void Compress_without_a_selection_guides_to_pick()
    {
        var root = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(root, "글.txt"), "내용");
            Directory.CreateDirectory(Path.Combine(root, "사진"));
            File.WriteAllText(Path.Combine(root, "사진", "1.txt"), "사진");
            using var app = FoldyApp.Start(openPath: root);
            var win = Tidy(app, "🗜 압축하기… · 암호·나누기", "압축하기");
            app.Find("다음", win).AsButton().Invoke();
            app.Find("글.txt", win, 20).AsCheckBox().IsChecked = true;
            app.Find("사진", win).AsCheckBox().IsChecked = true;
            Retry.WhileFalse(() => app.Find("✓ 2개 골랐어요: 글.txt, 사진", win) is not null, TimeSpan.FromSeconds(5), ignoreException: true).Result.Should().BeTrue();
            win.FindAllDescendants(app.By.ByName("다음").And(app.By.ByControlType(ControlType.Button))).Last().AsButton().Invoke();
            app.Find("다음에 할게요", win, 20).AsButton().Invoke();
            win.Close();
        }
        finally
        {
            Delete(root);
        }
    }

    /// <summary>미리 고르고 눌러도 같은 목록이 먼저 나오고, 고른 것은 체크되어 있다 (사용자 2026-12-25).</summary>
    [Fact]
    public void Compress_with_a_selection_shows_it_ticked_and_lets_more_be_added()
    {
        var root = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(root, "가.txt"), "1");
            File.WriteAllText(Path.Combine(root, "나.txt"), "2");
            using var app = FoldyApp.Start(openPath: root);
            Select(app, "가.txt");
            var win = Tidy(app, "🗜 압축하기… · 암호·나누기", "압축하기");
            Retry.WhileFalse(() => app.Find("가.txt", win).AsCheckBox().IsChecked == true, TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue("미리 고른 것은 체크되어 있다");
            app.Find("나.txt", win).AsCheckBox().IsChecked = true;
            Retry.WhileFalse(() => app.Find("✓ 2개 골랐어요: 가.txt, 나.txt", win) is not null, TimeSpan.FromSeconds(5), ignoreException: true).Result.Should().BeTrue();
            win.Close();
        }
        finally
        {
            Delete(root);
        }
    }

    private static string RepoFile(string relative)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, relative)))
            {
                return Path.Combine(d.FullName, relative);
            }
        }

        throw new FileNotFoundException(relative);
    }

    /// <summary>n번째로 나온 암호 칸에 넣고 [다음]을 누른다.</summary>
    private static void Answer(FoldyApp app, Window win, string password, int n)
    {
        var box = Retry.WhileNull(
            () => win.FindAllDescendants(app.By.ByClassName("PasswordBox")) is var all && all.Length == n && all[^1].IsEnabled ? all[^1] : null,
            TimeSpan.FromSeconds(20), ignoreException: true).Result;
        box.Should().NotBeNull($"{n}번째 암호 칸이 나와야 한다");
        box!.Patterns.Value.Pattern.SetValue(password);
        win.FindAllDescendants(app.By.ByName("다음").And(app.By.ByControlType(ControlType.Button))).Last(b => b.IsEnabled).AsButton().Invoke();
    }

    /// <summary>폴더에서 이름으로 파일을 고르고 [정리하기] → [압축 풀기]를 누른다.</summary>
    private static Window Open(FoldyApp app, string name)
    {
        Select(app, name);
        return Tidy(app, "📂 압축 풀기… · zip·rar·alz·egg", "압축 풀기");
    }

    private static void Select(FoldyApp app, string name)
    {
        var list = Retry.WhileNull(
            () => app.Main.FindAllDescendants(app.By.ByClassName("FastFileList")).OrderBy(l => l.BoundingRectangle.Left).FirstOrDefault(),
            TimeSpan.FromSeconds(15), ignoreException: true).Result;
        list.Should().NotBeNull();
        var picked = false;
        for (var y = 20; y <= 150 && !picked; y += 7) // 화면 배율과 상관없이: 목록이 알리는 이름으로 확인
        {
            Mouse.Click(new System.Drawing.Point(list!.BoundingRectangle.Left + 60, list.BoundingRectangle.Top + y));
            Wait.UntilInputIsProcessed();
            picked = Retry.WhileFalse(() => list.Name.Contains(name, StringComparison.Ordinal), TimeSpan.FromMilliseconds(400), ignoreException: true).Result;
        }

        picked.Should().BeTrue($"{name} 줄을 고를 수 있어야 한다");
    }

    /// <summary>[정리하기]를 열고 메뉴를 눌러 창을 연다.</summary>
    private static Window Tidy(FoldyApp app, string menu, string title)
    {
        app.Find("정리하기").AsButton().Invoke();
        var item = Retry.WhileNull(
            () => app.Automation.GetDesktop().FindFirstDescendant(app.By.ByName(menu).And(app.By.ByControlType(ControlType.MenuItem))),
            TimeSpan.FromSeconds(10), ignoreException: true).Result;
        item.Should().NotBeNull($"[정리하기]에 [{title}]가 있어야 한다");
        item!.AsMenuItem().Invoke();
        return app.FindWindow(title, 20);
    }

    private static string NewFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "foldy-extract-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        return root;
    }

    private static void Delete(string root)
    {
        try
        {
            Directory.Delete(root, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
