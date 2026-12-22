using AwesomeAssertions;
using Foldy.Core.Organize;

namespace Foldy.Templates.Tests;

public class OrganizeProjectRootTests
{
    [Fact]
    public void Project_root_is_blocked_unless_allowed()
    {
        var dir = Directory.CreateTempSubdirectory("foldy-org-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, ".git"));
            OrganizeScanner.CheckRoot(dir).Should().Be(OrganizeScanner.ProjectRootReason);
            OrganizeScanner.CheckRoot(dir, allowProject: true).Should().BeNull();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Oracle 데이터 폴더와 글이 아닌 .log는 정리하지 않는다 (사용자 2026-12-22).</summary>
    [Fact]
    public void Database_folders_and_binary_logs_are_never_organized()
    {
        var dir = Directory.CreateTempSubdirectory("foldy-org-").FullName;
        try
        {
            var db = Directory.CreateDirectory(Path.Combine(dir, "mydb")).FullName;
            File.WriteAllBytes(Path.Combine(db, "control01.ctl"), new byte[64]);
            File.WriteAllText(Path.Combine(db, "readme.txt"), "a");
            var log = Path.Combine(dir, "r1.log");
            File.WriteAllBytes(log, new byte[64]);
            var note = Path.Combine(dir, "note.log");
            File.WriteAllText(note, "text");

            OrganizeScanner.CheckRoot(db).Should().NotBeNull();
            OrganizeScanner.CheckRoot(db, allowProject: true).Should().NotBeNull();
            OrganizeScanner.CheckRoot(dir).Should().BeNull("한 하위 폴더 때문에 전체를 막지 않는다");
            var scan = OrganizeScanner.Scan(dir, includeSubfolders: true);
            scan.Entries.Select(e => e.FullPath).Should().Equal(note);
            scan.Skipped.Select(s => s.FullPath).Should().BeEquivalentTo([db, log]);

            // 예전 버전이 저장해 둔 계획에 들어 있어도 옮기지 않는다
            var plan = new OrganizePlan { Root = dir };
            plan.Moves.Add(new PlannedMove { Source = log, Destination = Path.Combine(dir, "x", "r1.log"), TargetFolder = "x", Reason = "", Size = 64 });
            plan.Moves.Add(new PlannedMove { Source = db, Destination = Path.Combine(dir, "x", "mydb"), TargetFolder = "x", Reason = "", IsFolder = true });
            var r = OrganizeExecutor.Execute(plan, Path.Combine(dir, "j.journal"), LocalMoveOperations.Instance);
            r.Moved.Should().Be(0);
            r.Failed.Should().HaveCount(2);
            File.Exists(log).Should().BeTrue();
            Directory.Exists(db).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
