using Foldy.App.Diagnostics;

namespace Foldy.Update.Tests;

/// <summary>업데이트가 파일을 바꾸는 중에 켜진 것을 알아본다 (자동 신고 #209).</summary>
public class MixedInstallTests
{
    private const string Presentation = "Foldy.Presentation, Version=1.35.3.0, Culture=neutral, PublicKeyToken=null";

    [Fact]
    public void Missing_or_mismatched_foldy_dll_is_a_mixed_install()
    {
        MixedInstall.IsCause(new FileNotFoundException("Could not load file or assembly", Presentation)).Should().BeTrue();
        MixedInstall.IsCause(new FileLoadException("manifest mismatch", Presentation)).Should().BeTrue();
        MixedInstall.IsCause(new TypeInitializationException("X", new FileNotFoundException("x", Presentation))).Should().BeTrue();
        MixedInstall.IsCause(new MissingMethodException("Method not found: 'Void Foldy.UI.Views.PaneView.Show()'.")).Should().BeTrue();
    }

    [Fact]
    public void Other_errors_are_still_reported()
    {
        MixedInstall.IsCause(null).Should().BeFalse();
        MixedInstall.IsCause(new InvalidOperationException("Foldy.Core")).Should().BeFalse();
        MixedInstall.IsCause(new FileNotFoundException("x", @"C:\Foldy.Notes\a.txt")).Should().BeFalse();
        MixedInstall.IsCause(new FileNotFoundException("x", "Foldy.Notes.txt")).Should().BeFalse();
        MixedInstall.IsCause(new FileNotFoundException("x", "Other.Lib, Version=1.0.0.0")).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(true, @"C:\work")]
    [InlineData(true, "--quick-search")]
    [InlineData(false, "--gather")]
    [InlineData(false, "--mcp")]
    [InlineData(false, "--file-op")]
    public void Only_runs_opened_by_a_person_show_the_notice(bool tell, params string[] args) =>
        MixedInstall.ShouldTell(args).Should().Be(tell);
}
