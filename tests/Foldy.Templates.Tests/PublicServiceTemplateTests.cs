using AwesomeAssertions;
using Foldy.Core.Templates;
using Foldy.Presentation.Templates;

namespace Foldy.Templates.Tests;

/// <summary>공무원 업무 자료 틀 (사용자 2026-12-25: 업무 먼저, 그 안에 연도).</summary>
[Collection("Loc")]
public class PublicServiceTemplateTests
{
    private static readonly DateTime Now = new(2026, 12, 25);

    private static FolderTemplate PublicService() => TemplateLibrary.LoadBuiltIn().Single(t => t.Id == "public-service");

    private static TemplateApplyResult Make(string target, string duty, string? number = null, DateTime? now = null)
    {
        var t = PublicService();
        var values = new Dictionary<string, string> { ["업무"] = duty };
        if (number is not null)
        {
            values["번호"] = number;
        }

        var plan = TemplatePlanner.Plan(t, target, new TemplatePlanOptions { Values = values, Now = now ?? Now }, LocalTemplateFileSystem.Instance);
        plan.CanApply.Should().BeTrue(string.Join(", ", plan.MissingVariables.Concat(plan.Issues.Select(i => i.Message))));
        return TemplateApplier.Apply(plan, t, LocalTemplateFileSystem.Instance);
    }

    private static string?[] Folders(params string[] path) => [.. Directory.GetDirectories(Path.Combine(path)).Select(Path.GetFileName).Order(StringComparer.Ordinal)];

    [Fact]
    public void Duty_comes_first_and_years_go_inside()
    {
        using var tmp = new TempDir();
        Make(tmp.Path, "청년 지원사업").Succeeded.Should().BeTrue();
        Folders(tmp.Path, "업무자료").Should().Equal("01_청년 지원사업", "98_자료 요구", "99_공통");
        Folders(tmp.Path, "업무자료", "01_청년 지원사업").Should().Equal("00_편람·인계", "2026");
        Folders(tmp.Path, "업무자료", "01_청년 지원사업", "2026").Should().Equal("01_계획", "02_추진", "03_결과");
        Folders(tmp.Path, "업무자료", "98_자료 요구").Should().Equal("2026");
    }

    [Fact]
    public void Duty_name_is_required()
    {
        using var tmp = new TempDir();
        var plan = TemplatePlanner.Plan(PublicService(), tmp.Path, new TemplatePlanOptions { Now = Now }, LocalTemplateFileSystem.Instance);
        plan.CanApply.Should().BeFalse();
        plan.MissingVariables.Should().Equal("업무");
    }

    [Fact]
    public void Next_duty_and_next_year_continue_in_the_same_folder()
    {
        using var tmp = new TempDir();
        Make(tmp.Path, "청년 지원사업");
        var root = Path.Combine(tmp.Path, "업무자료");
        var mine = Path.Combine(root, "01_청년 지원사업", "2026", "01_계획", "계획서.hwpx");
        File.WriteAllText(mine, "mine");

        Make(root, "민원 제도 개선", "02"); // 업무자료 안에서 다음 업무
        Make(root, "청년 지원사업", "01", new DateTime(2027, 1, 4)); // 새해에 같은 업무

        Folders(root).Should().Equal("01_청년 지원사업", "02_민원 제도 개선", "98_자료 요구", "99_공통");
        Folders(root, "01_청년 지원사업").Should().Equal("00_편람·인계", "2026", "2027");
        File.ReadAllText(mine).Should().Be("mine");
    }

    [Fact]
    public void Wizard_recommends_it_for_public_office_work()
    {
        using var tmp = new TempDir();
        var vm = new FolderWizardViewModel(TemplateLibrary.LoadWizard(), new TemplateLibrary(tmp["user"]).Reload(), tmp.Dir("target"), clock: () => Now);
        vm.SelectPurpose("work");
        vm.NextCommand.Execute(null);
        vm.Answer("deadlines", "yes");
        vm.Answer("numbers", "yes");
        vm.Answer("clients", "public");
        vm.Answer("share", "no");
        vm.NextCommand.Execute(null);
        vm.Recommendations[0].Template.Id.Should().Be("public-service");
        vm.Recommendations[0].ReasonText.Should().NotBeEmpty();
    }

    [Fact]
    public void Guide_names_its_source_and_does_not_claim_to_be_a_standard()
    {
        var t = PublicService();
        t.Guide.Should().Contain("인사혁신처").And.Contain("정부가 정한 표준은 아닙니다").And.Contain("비밀과 대외비는 이 폴더에 넣지 않습니다");
        t.Organize.Should().BeEmpty("업무 이름이 기관마다 달라 저절로 나누지 않는다");
    }
}
