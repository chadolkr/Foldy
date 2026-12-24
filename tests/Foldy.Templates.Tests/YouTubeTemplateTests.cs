using AwesomeAssertions;
using Foldy.Core.Compare;
using Foldy.Core.Managed;
using Foldy.Core.Organize;
using Foldy.Core.Templates;
using Foldy.Presentation.Templates;

namespace Foldy.Templates.Tests;

/// <summary>유튜브 영상 만들기 틀 (사용자 2026-12-24)과 편집 원본 보호.</summary>
[Collection("Loc")]
public class YouTubeTemplateTests
{
    private static readonly DateTime Now = new(2026, 12, 24);

    private static FolderTemplate YouTube() => TemplateLibrary.LoadBuiltIn().Single(t => t.Id == "youtube-video");

    private static TemplateApplyResult Make(string target, string title, string topic = "")
    {
        var t = YouTube();
        var values = new Dictionary<string, string> { ["제목"] = title, ["분야"] = topic };
        var plan = TemplatePlanner.Plan(t, target, new TemplatePlanOptions { Values = values, Now = Now }, LocalTemplateFileSystem.Instance);
        plan.CanApply.Should().BeTrue(string.Join(", ", plan.MissingVariables.Concat(plan.Issues.Select(i => i.Message))));
        return TemplateApplier.Apply(plan, t, LocalTemplateFileSystem.Instance);
    }

    [Theory]
    [InlineData("책", "2026-12-24_책_어린 왕자")]
    [InlineData("", "2026-12-24_어린 왕자")] // 한 분야만 다루는 채널
    public void Topic_goes_after_the_date_and_can_be_left_empty(string topic, string folder)
    {
        using var tmp = new TempDir();
        Make(tmp.Path, "어린 왕자", topic).Succeeded.Should().BeTrue();
        var video = Path.Combine(tmp.Path, "유튜브", "2026", folder);
        Directory.GetDirectories(video).Select(Path.GetFileName).Should()
            .BeEquivalentTo(["01_기획", "02_촬영", "03_소리", "04_그림", "05_편집", "06_올리기"]);
        Directory.Exists(Path.Combine(tmp.Path, "유튜브", "_공용")).Should().BeTrue();
    }

    [Fact]
    public void Title_is_still_required()
    {
        using var tmp = new TempDir();
        var plan = TemplatePlanner.Plan(YouTube(), tmp.Path, new TemplatePlanOptions { Now = Now }, LocalTemplateFileSystem.Instance);
        plan.CanApply.Should().BeFalse();
        plan.MissingVariables.Should().Equal("제목");
    }

    [Fact]
    public void A_name_made_only_of_an_empty_optional_value_must_be_filled()
    {
        TemplateVariables.WithoutEmpty("{{a}}", ["a"]).Should().Be("{{a}}");
        TemplateVariables.WithoutEmpty("{{a}}/{{a}}_{{b}}", ["a"]).Should().Be("{{a}}/{{b}}");
        TemplateVariables.WithoutEmpty("{{date:yyyy}}_{{a}}", ["a"]).Should().Be("{{date:yyyy}}");
    }

    [Fact]
    public void Second_video_continues_in_the_same_youtube_folder()
    {
        using var tmp = new TempDir();
        Make(tmp.Path, "첫 영상");
        var root = Path.Combine(tmp.Path, "유튜브");
        File.WriteAllText(Path.Combine(root, "_공용", "logo.png"), "mine");

        Make(root, "둘째 영상"); // 유튜브 폴더 안에서 다시 만들기
        Directory.Exists(Path.Combine(root, "유튜브")).Should().BeFalse("유튜브 안에 유튜브를 또 만들지 않는다");
        Directory.GetDirectories(Path.Combine(root, "2026")).Should().HaveCount(2);
        File.ReadAllText(Path.Combine(root, "_공용", "logo.png")).Should().Be("mine");
    }

    [Fact]
    public void Marker_is_hidden_and_undo_removes_everything()
    {
        using var tmp = new TempDir();
        var r = Make(tmp.Path, "영상");
        var marker = Path.Combine(tmp.Path, "유튜브", "2026", "2026-12-24_영상", OrganizeScanner.KeepTogetherMarker);
        File.Exists(marker).Should().BeTrue();
        File.GetAttributes(marker).HasFlag(FileAttributes.Hidden).Should().BeTrue();
        TemplateApplier.Undo(r, LocalTemplateFileSystem.Instance).Should().BeEmpty();
        Directory.Exists(Path.Combine(tmp.Path, "유튜브")).Should().BeFalse();
    }

    [Fact]
    public void Tidying_never_touches_footage_inside_a_video_folder()
    {
        using var tmp = new TempDir();
        Make(tmp.Path, "영상");
        var video = Path.Combine(tmp.Path, "유튜브", "2026", "2026-12-24_영상");
        var footage = Path.Combine(video, "02_촬영");
        var clip = Path.Combine(footage, "C0001.mp4");
        File.WriteAllText(clip, "x");
        File.WriteAllText(Path.Combine(tmp.Path, "loose.mp4"), "x");

        // 위 폴더를 하위 폴더까지 정리해도 원본은 목록에 오르지 않는다
        var scan = OrganizeScanner.Scan(tmp.Path, includeSubfolders: true);
        scan.Entries.Where(e => !e.IsFolder).Select(e => e.Name).Should().Equal("loose.mp4");
        scan.Entries.Should().Contain(e => e.IsProjectFolder && e.FullPath == video);

        // 영상 폴더나 02_촬영을 바로 골라도 막는다
        OrganizeScanner.CheckRoot(video).Should().Be(OrganizeScanner.MediaProjectReason);
        OrganizeScanner.CheckRoot(footage).Should().Be(OrganizeScanner.MediaProjectReason);
        OrganizeScanner.CheckRoot(Path.Combine(tmp.Path, "유튜브", "_공용")).Should().BeNull();
        ManagedFolders.CannotManage(footage).Should().Be(OrganizeScanner.MediaProjectReason);
    }

    [Theory]
    [InlineData("a.prproj")]
    [InlineData("a.drp")]
    [InlineData("a.VEG")]
    [InlineData("a.wfp")]
    [InlineData("a.pds")]
    [InlineData("a.kdenlive")]
    [InlineData("a.mlt")]
    [InlineData("a.osp")]
    [InlineData("draft_content.json")]
    public void Folders_with_editing_files_are_kept_together_but_can_be_compared(string file)
    {
        using var tmp = new TempDir();
        tmp.File(Path.Combine("L", "work", file));
        tmp.File(Path.Combine("L", "work", "clip.mp4"));
        tmp.Dir("R");
        var work = Path.Combine(tmp["L"], "work");
        OrganizeScanner.IsProjectFolder(work).Should().BeTrue();
        OrganizeScanner.IsCodeProject(work).Should().BeFalse();

        // 두 폴더 맞추기에서 빠지면 원본이 복사되지 않았는데 "똑같아요"가 된다
        FolderCompare.Compare(tmp["L"], tmp["R"]).Select(d => Path.GetFileName(d.RelPath)).Should().BeEquivalentTo([file, "clip.mp4"]);
    }

    [Fact]
    public void Video_folder_is_copied_when_two_folders_are_matched()
    {
        using var tmp = new TempDir();
        Make(tmp.Dir("L"), "영상");
        tmp.Dir("R");
        File.WriteAllText(Path.Combine(tmp["L"], "유튜브", "2026", "2026-12-24_영상", "02_촬영", "C0001.mp4"), "x");
        FolderCompare.Compare(tmp["L"], tmp["R"]).Should().ContainSingle(d => d.RelPath.EndsWith("C0001.mp4"));
    }

    [Fact]
    public void Wizard_recommends_it_for_youtube_videos()
    {
        using var tmp = new TempDir();
        var vm = new FolderWizardViewModel(TemplateLibrary.LoadWizard(), new TemplateLibrary(tmp["user"]).Reload(), tmp.Dir("target"), clock: () => Now);
        vm.SelectPurpose("media");
        vm.NextCommand.Execute(null);
        vm.Answer("media-kind", "youtube");
        vm.Answer("share", "yes");
        vm.NextCommand.Execute(null);
        vm.Recommendations[0].Template.Id.Should().Be("youtube-video");
        vm.Recommendations[0].ReasonText.Should().NotBeEmpty();
    }

    [Fact]
    public void It_says_it_is_a_suggestion_and_never_sorts_videos_by_itself()
    {
        var t = YouTube();
        t.Guide.Should().Contain("정해진 표준은 아닙니다");
        t.Organize.Should().BeEmpty("편집 원본을 저절로 나누지 않는다");
    }
}
