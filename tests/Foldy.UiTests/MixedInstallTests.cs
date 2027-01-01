using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace Foldy.UiTests;

/// <summary>
/// 업데이트가 파일을 바꾸는 중에 Foldy를 열면 알리고 끝난다 (자동 신고 #209). 빌드한 Foldy를 복사해 dll 하나를 다른 것으로 바꿔 흉내 낸다.
/// </summary>
[Collection("ui")]
public sealed class MixedInstallTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "foldy-ui-mixed-" + Guid.NewGuid().ToString("N"));
    private Process? _foldy;

    private Process Launch(string brokenDll, params string[] args)
    {
        Assert.SkipWhen(FoldyApp.Exe is null, "Foldy.exe가 없습니다 (dotnet build Foldy.slnx -c Release 먼저)");
        var from = Path.GetDirectoryName(FoldyApp.Exe!)!;
        var app = Path.Combine(_dir, "app");
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(app, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }

        File.Copy(Path.Combine(app, "Foldy.Git.dll"), Path.Combine(app, brokenDll), overwrite: true);
        var psi = new ProcessStartInfo(Path.Combine(app, Path.GetFileName(FoldyApp.Exe!))) { UseShellExecute = false };
        psi.Environment["FOLDY_DATA_DIR"] = Path.Combine(_dir, "data");
        psi.Environment["FOLDY_LANGUAGE"] = "ko";
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        return _foldy = Process.Start(psi)!;
    }

    [Theory]
    [InlineData("Foldy.Presentation.dll")]
    [InlineData("Foldy.UI.dll")]
    public void Opening_foldy_while_its_files_are_being_replaced_says_so_and_ends(string dll)
    {
        var foldy = Launch(dll);
        using var automation = new UIA3Automation();
        var by = automation.ConditionFactory;
        var notice = Retry.WhileNull(
            () => automation.GetDesktop().FindAllChildren(by.ByProcessId(foldy.Id)).Select(w => w.FindFirstDescendant(by.ByName("업데이트 중이에요"))).FirstOrDefault(e => e is not null),
            TimeSpan.FromSeconds(30), ignoreException: true).Result;
        notice.Should().NotBeNull("파일이 섞였으면 안내가 떠야 한다");
        foldy.WaitForExit(TimeSpan.FromSeconds(30)).Should().BeTrue("안내는 스스로 닫히고 프로세스도 남지 않는다");
        foldy.ExitCode.Should().Be(3);
    }

    [Fact]
    public void Background_run_ends_without_a_window()
    {
        var foldy = Launch("Foldy.Presentation.dll", "--gather");
        foldy.WaitForExit(TimeSpan.FromSeconds(30)).Should().BeTrue();
        foldy.ExitCode.Should().Be(3);
    }

    public void Dispose()
    {
        if (_foldy is { HasExited: false })
        {
            _foldy.Kill();
            _foldy.WaitForExit();
        }

        _foldy?.Dispose();
        for (var i = 0; i < 5 && Directory.Exists(_dir); i++)
        {
            try
            {
                Directory.Delete(_dir, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(500);
            }
        }
    }
}
