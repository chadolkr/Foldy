using Foldy.Presentation.Services;

namespace Foldy.Presentation.Tests;

/// <summary>
/// 관리자 권한이 필요한 지우기·옮기기·복사 (사용자 제보 2026-12-08: "관리자 권한이 필요하면 묻지 않고 바로 오류가 난다").
/// 탐색기처럼 먼저 묻고, [계속]이면 관리자 권한으로, [그만두기]면 아무것도 하지 않는다. 묻는 것은 한 번뿐.
/// </summary>
public class AdminFileOperationTests
{
    private sealed class FakeOps : IFileOperationService
    {
        public List<string> Calls { get; } = [];

        public FileOpResult DeleteResult { get; set; } = FileOpResult.Ok();

        public Task<FileOpResult> CopyAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Calls.Add("copy");
            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> MoveAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Calls.Add("move");
            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> DeleteAsync(IReadOnlyList<string> paths, bool recycle, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Calls.Add(recycle ? "recycle" : "delete");
            return Task.FromResult(DeleteResult);
        }

        public Task<FileOpResult> RenameAsync(string path, string newName, CancellationToken ct) => Task.FromResult(FileOpResult.Ok());

        public Task<FileOpResult> NewFolderAsync(string parent, string name, CancellationToken ct) => Task.FromResult(FileOpResult.Ok());
    }

    private sealed class Script
    {
        public bool Needs { get; set; }

        public bool Elevated { get; set; }

        public bool Answer { get; set; } = true;

        public List<AdminRequest> Asked { get; } = [];

        public List<AdminRequest> Ran { get; } = [];

        public HashSet<string> Existing { get; } = [];

        public AdminHooks Hooks() => new()
        {
            Needs = _ => Needs,
            IsElevated = () => Elevated,
            Ask = r =>
            {
                Asked.Add(r);
                return Task.FromResult(Answer);
            },
            Run = (r, _, _) =>
            {
                Ran.Add(r);
                return Task.FromResult(FileOpResult.Ok());
            },
            Exists = Existing.Contains,
        };
    }

    [Fact]
    public async Task Nothing_is_asked_when_no_permission_is_needed()
    {
        var ops = new FakeOps();
        var s = new Script();
        var svc = new AdminFileOperationService(ops, s.Hooks());

        (await svc.MoveAsync([@"C:\a.txt"], @"D:\x", null, CancellationToken.None)).Succeeded.Should().BeTrue();
        (await svc.DeleteAsync([@"C:\a.txt"], true, null, CancellationToken.None)).Succeeded.Should().BeTrue();

        ops.Calls.Should().Equal("move", "recycle");
        s.Asked.Should().BeEmpty();
        s.Ran.Should().BeEmpty();
    }

    [Theory]
    [InlineData(AdminJob.Move)]
    [InlineData(AdminJob.Copy)]
    public async Task Copy_and_move_ask_first_and_continue_as_admin(AdminJob job)
    {
        var ops = new FakeOps();
        var s = new Script { Needs = true };
        var svc = new AdminFileOperationService(ops, s.Hooks());

        var r = job == AdminJob.Move
            ? await svc.MoveAsync([@"C:\Program Files\App\a.dll"], @"C:\Program Files\Other", null, CancellationToken.None)
            : await svc.CopyAsync([@"C:\Users\me\a.dll"], @"C:\Program Files\Other", null, CancellationToken.None);

        r.Succeeded.Should().BeTrue();
        ops.Calls.Should().BeEmpty("관리자 권한이 필요하면 보통 엔진으로 하다 실패하지 않는다");
        s.Asked.Should().ContainSingle().Which.Job.Should().Be(job);
        s.Ran.Should().ContainSingle().Which.Destination.Should().Be(@"C:\Program Files\Other");
    }

    [Fact]
    public async Task Saying_no_does_nothing_and_reports_cancelled()
    {
        var ops = new FakeOps();
        var s = new Script { Needs = true, Answer = false };
        var svc = new AdminFileOperationService(ops, s.Hooks());

        var r = await svc.DeleteAsync([@"C:\Program Files\App"], true, null, CancellationToken.None);

        r.Aborted.Should().BeTrue();
        ops.Calls.Should().BeEmpty();
        s.Ran.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_blocked_partway_asks_once_for_only_what_is_left()
    {
        var ops = new FakeOps { DeleteResult = FileOpResult.Fail("막힘") with { NeedsAdmin = true } };
        var s = new Script();
        s.Existing.Add(@"C:\Program Files\B");
        var svc = new AdminFileOperationService(ops, s.Hooks());

        var r = await svc.DeleteAsync([@"C:\Temp\A", @"C:\Program Files\B"], false, null, CancellationToken.None);

        r.Succeeded.Should().BeTrue();
        ops.Calls.Should().Equal("delete");
        s.Asked.Should().ContainSingle();
        s.Ran.Should().ContainSingle().Which.Should().Match<AdminRequest>(q => q.Job == AdminJob.Delete && q.Sources.Count == 1 && q.Sources[0] == @"C:\Program Files\B");
    }

    [Fact]
    public async Task Declining_after_a_blocked_delete_keeps_the_original_failure()
    {
        var ops = new FakeOps { DeleteResult = FileOpResult.Fail("막힘") with { NeedsAdmin = true } };
        var s = new Script { Answer = false };
        s.Existing.Add(@"C:\Program Files\B");
        var svc = new AdminFileOperationService(ops, s.Hooks());

        var r = await svc.DeleteAsync([@"C:\Program Files\B"], true, null, CancellationToken.None);

        r.Succeeded.Should().BeFalse();
        r.Aborted.Should().BeFalse();
        r.Error.Should().Be("막힘");
        r.NeedsAdmin.Should().BeFalse();
    }

    [Fact]
    public async Task Already_admin_or_in_use_failures_are_not_asked_again()
    {
        var ops = new FakeOps { DeleteResult = FileOpResult.Fail("막힘") with { NeedsAdmin = true } };
        var s = new Script { Elevated = true };
        s.Existing.Add(@"C:\x");
        var svc = new AdminFileOperationService(ops, s.Hooks());
        (await svc.DeleteAsync([@"C:\x"], true, null, CancellationToken.None)).Succeeded.Should().BeFalse();
        s.Asked.Should().BeEmpty();

        ops.DeleteResult = FileOpResult.Fail("쓰는 중"); // 다른 프로그램이 쓰는 중: 관리자 권한으로 풀리지 않는다
        s.Elevated = false;
        (await svc.DeleteAsync([@"C:\x"], true, null, CancellationToken.None)).Succeeded.Should().BeFalse();
        s.Asked.Should().BeEmpty();
    }

    [Fact]
    public void Ask_message_names_what_and_says_windows_asks_once_more()
    {
        var before = Foldy.Core.Localization.Loc.Current;
        Foldy.Core.Localization.Loc.Use("ko");
        try
        {
            var text = AdminFileOperationService.AskMessage(new AdminRequest(AdminJob.Move, [@"C:\Program Files\A\a.txt", @"C:\b", @"C:\c", @"C:\d"], @"C:\x"));
            text.Should().Contain("옮기려면").And.Contain("a.txt").And.Contain("Windows").And.Contain("외 1개");
            text.Should().NotContain(@"C:\d");
        }
        finally
        {
            Foldy.Core.Localization.Loc.Use(before);
        }
    }
}
