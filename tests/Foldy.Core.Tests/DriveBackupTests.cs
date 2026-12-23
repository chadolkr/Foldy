using Foldy.Core.Backup;
using Foldy.Core.Compare;

namespace Foldy.Core.Tests;

/// <summary>외장하드에 백업하기 (2026-12-23): 바뀐 것만, 예전 것은 남기고, 아무것도 지우지 않는다.</summary>
public sealed class DriveBackupTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 12, 23, 15, 0, 0, DateTimeKind.Local);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-bk-" + Guid.NewGuid().ToString("N"));

    public DriveBackupTests()
    {
        Directory.CreateDirectory(Docs);
        Directory.CreateDirectory(Drive);
    }

    private string Docs => Path.Combine(_root, "pc", "docs");

    private string Drive => Path.Combine(_root, "drive");

    private BackupSource Source => new("Documents", "문서", Docs);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private DriveBackup Open(string owner = "PC\\me", string name = "Foldy 백업 (PC)") => DriveBackup.Open(Drive, owner, name, "예전 것");

    private void Put(string rel, string text, DateTime utc)
    {
        var p = Path.Combine(Docs, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, text);
        File.SetLastWriteTimeUtc(p, utc);
    }

    private (DriveBackup Backup, BackupPlan Plan, BackupResult Result) Run(DateTime? now = null, Action<BackupProgress>? progress = null, CancellationToken ct = default)
    {
        var b = Open();
        var plan = b.Plan(b.Prepare([Source]), CancellationToken.None);
        return (b, plan, b.Apply(plan, now ?? Now, progress, ct));
    }

    private static string Read(DriveBackup b, params string[] rel) => File.ReadAllText(Path.Combine([b.Folder, .. rel]));

    [Fact]
    public void First_copies_everything_then_only_what_changed()
    {
        Put("a.txt", "a", T0);
        Put(Path.Combine("sub", "b.txt"), "b", T0);

        var (b, _, first) = Run();
        first.Should().BeEquivalentTo(new BackupResult(BackupEnd.Done, 2, 0, []));
        Read(b, "문서", "sub", "b.txt").Should().Be("b");
        File.GetLastWriteTimeUtc(Path.Combine(b.Folder, "문서", "a.txt")).Should().Be(T0);

        Run().Result.Copied.Should().Be(0);

        Put("c.txt", "c", T0);
        Run().Plan.Steps.Should().ContainSingle().Which.RelPath.Should().Be(Path.Combine("문서", "c.txt"));
    }

    [Fact]
    public void Changed_file_keeps_the_older_backup()
    {
        Put("a.txt", "good", T0);
        Run();
        Put("a.txt", "changed", T0.AddDays(1));

        var (b, _, r) = Run();

        r.Kept.Should().Be(1);
        Read(b, "문서", "a.txt").Should().Be("changed");
        Read(b, "예전 것", "2026-12-23 15.00.00", "문서", "a.txt").Should().Be("good");
    }

    [Fact]
    public void A_file_put_back_to_an_older_one_is_backed_up_too()
    {
        Put("a.txt", "newer", T0.AddDays(1));
        Run();
        Put("a.txt", "old", T0);

        Read(Run().Backup, "문서", "a.txt").Should().Be("old");
    }

    [Fact]
    public void Files_deleted_on_the_pc_stay_in_the_backup()
    {
        Put("a.txt", "a", T0);
        Run();
        File.Delete(Path.Combine(Docs, "a.txt"));

        var (b, plan, _) = Run();

        plan.Steps.Should().BeEmpty();
        Read(b, "문서", "a.txt").Should().Be("a");
    }

    [Fact]
    public void Finds_its_folder_again_even_in_another_language()
    {
        Put("a.txt", "a", T0);
        var folder = Run().Backup.Folder;

        var again = DriveBackup.Open(Drive, "PC\\me", "Foldy backup (PC)", "Older versions");

        again.Folder.Should().Be(folder);
        again.LastUtc.Should().Be(Now.ToUniversalTime());
        again.Chosen.Should().Equal("Documents");
        again.Prepare([Source with { Name = "Documents" }]).Single().Name.Should().Be("문서");
        Path.GetFileName(again.OldFolder).Should().Be("예전 것");
    }

    [Fact]
    public void Another_person_gets_a_folder_of_their_own()
    {
        Put("a.txt", "a", T0);
        var mine = Run().Backup.Folder;

        var other = Open("PC\\you");

        other.Folder.Should().Be(mine + " 2");
        other.LastUtc.Should().BeNull();
    }

    [Fact]
    public void Does_not_trust_names_that_point_outside()
    {
        var bad = Directory.CreateDirectory(Path.Combine(Drive, "bad")).FullName;
        File.WriteAllText(Path.Combine(bad, DriveBackup.MarkerName), """{"Owner":"PC\\me","Names":{"Documents":"..\\..\\pc"},"Chosen":["Documents"]}""");

        Open().Folder.Should().NotBe(bad);
    }

    [Fact]
    public void Two_folders_with_the_same_name_do_not_mix()
    {
        var names = Open().Prepare([new BackupSource(@"D:\a\일", "일", @"D:\a\일"), new BackupSource(@"D:\b\일", "일", @"D:\b\일"), new BackupSource("x", "예전 것", "x")]).Select(s => s.Name);

        names.Should().Equal("일", "일 2", "예전 것 2");
    }

    [Fact]
    public void Stopping_keeps_what_was_copied_and_leaves_no_half_file()
    {
        Put("a.txt", "a", T0);
        Put("b.txt", "b", T0);
        using var cts = new CancellationTokenSource();

        var (b, _, r) = Run(progress: p =>
        {
            if (p.Files == 1)
            {
                cts.Cancel();
            }
        }, ct: cts.Token);

        r.End.Should().Be(BackupEnd.Stopped);
        r.Copied.Should().Be(1);
        Directory.GetFiles(Path.Combine(b.Folder, "문서")).Select(Path.GetFileName).Should().Equal("a.txt");
        Open().LastUtc.Should().BeNull();
        Run().Result.Copied.Should().Be(1);
    }

    [Fact]
    public void Notices_when_the_drive_is_gone()
    {
        Put("a.txt", "a", T0);
        Put("b.txt", "b", T0);
        var b = Open();
        var plan = b.Plan(b.Prepare([Source]));
        Directory.Delete(b.Folder, recursive: true);
        File.WriteAllText(b.Folder, ""); // 폴더를 다시 만들 수 없게

        b.Apply(plan, Now).End.Should().Be(BackupEnd.DriveGone);
    }

    [Fact]
    public void A_missing_file_is_skipped_and_the_rest_goes_on()
    {
        Put("a.txt", "a", T0);
        Put("b.txt", "b", T0);
        var b = Open();
        var plan = b.Plan(b.Prepare([Source]));
        File.Delete(Path.Combine(Docs, "a.txt"));

        var r = b.Apply(plan, Now);

        r.End.Should().Be(BackupEnd.Done);
        r.Copied.Should().Be(1);
        r.Skipped.Should().Equal(Path.Combine("문서", "a.txt"));
    }

    [Fact]
    public void Locked_looking_files_are_noticed_before_copying()
    {
        for (var i = 0; i < 5; i++)
        {
            Put($"{i}.jpg", "photo", T0);
        }

        Run();
        for (var i = 0; i < 5; i++)
        {
            File.Move(Path.Combine(Docs, $"{i}.jpg"), Path.Combine(Docs, $"{i}.jpg.locked"));
        }

        var b = Open();
        var plan = b.Plan(b.Prepare([Source]));
        DamageSigns.Check(plan.Diff, plan.Steps).Suspicious.Should().BeTrue();
    }

    [Fact]
    public void Online_only_files_are_counted_not_downloaded()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows 전용");
        Put("a.txt", "a", T0);
        File.SetAttributes(Path.Combine(Docs, "a.txt"), FileAttributes.Offline);

        var plan = Run().Plan;

        plan.OnlineOnly.Should().Be(1);
        plan.Steps.Should().BeEmpty();
    }

    [Fact]
    public void Overlap_is_about_folders_not_similar_names()
    {
        DriveBackup.Overlaps(Docs, Path.Combine(Docs, "sub")).Should().BeTrue();
        DriveBackup.Overlaps(Docs, Docs + "2").Should().BeFalse();
        DriveBackup.Overlaps(Path.GetPathRoot(Docs)!, Docs).Should().BeTrue();
    }
}
