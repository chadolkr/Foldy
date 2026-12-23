using Foldy.Core.Compare;

namespace Foldy.Core.Tests;

/// <summary>맞추기 전에 망가진 흔적 보기 (2026-12-23 랜섬웨어 대비): 멀쩡한 백업을 잠긴 파일로 덮어쓰지 않게.</summary>
public sealed class DamageSignsTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 0, 0, 1];
    private static readonly byte[] Locked = [0x3B, 0x91, 0x07, 0xC2, 0x5E, 0x18, 0xA4, 0x6D, 0xF0, 0x22, 0x9A, 0x71, 0x0C, 0xE3, 0x48, 0xB5, 0x66];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-dmg-" + Guid.NewGuid().ToString("N"));

    private string Pc => Path.Combine(_root, "pc");

    private string Backup => Path.Combine(_root, "backup");

    public DamageSignsTests()
    {
        Directory.CreateDirectory(Pc);
        Directory.CreateDirectory(Backup);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static void Put(string side, string name, byte[] bytes, DateTime utc)
    {
        var p = Path.Combine(side, name);
        File.WriteAllBytes(p, bytes);
        File.SetLastWriteTimeUtc(p, utc);
    }

    private DamageReport Check(MergeDirection dir = MergeDirection.LeftToRight)
    {
        var diff = FolderCompare.Compare(Pc, Backup);
        return DamageSigns.Check(diff, FolderCompare.Plan(Pc, Backup, diff, dir));
    }

    [Fact]
    public void Photos_that_are_no_longer_photos_stop_the_sync()
    {
        for (var i = 0; i < 3; i++)
        {
            Put(Backup, $"{i}.jpg", Jpg, T0);
            Put(Pc, $"{i}.jpg", Locked, T0.AddDays(1));
        }

        var r = Check();
        r.Broken.Should().Be(3);
        r.Suspicious.Should().BeTrue();
        r.Examples.Should().Contain("0.jpg");
    }

    [Fact]
    public void Online_only_files_are_not_opened()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows 전용");
        for (var i = 0; i < 3; i++)
        {
            Put(Backup, $"{i}.jpg", Jpg, T0);
            Put(Pc, $"{i}.jpg", Locked, T0.AddDays(1));
            File.SetAttributes(Path.Combine(Backup, $"{i}.jpg"), FileAttributes.Offline);
        }

        // 읽었다면 3개가 망가진 것으로 나온다: 온라인에만 있는 쪽은 열지 않으므로 0
        Check().Broken.Should().Be(0);
    }

    [Fact]
    public void Many_edited_photos_are_fine()
    {
        for (var i = 0; i < 300; i++)
        {
            Put(Backup, $"{i}.jpg", Jpg, T0);
            Put(Pc, $"{i}.jpg", [.. Jpg, 1, 2, 3], T0.AddDays(1));
        }

        Check().Suspicious.Should().BeFalse("한꺼번에 고친 것만으로는 묻지 않는다");
    }

    [Fact]
    public void Checks_a_spread_of_files_when_there_are_very_many()
    {
        for (var i = 0; i < 450; i++)
        {
            Put(Backup, $"{i:000}.jpg", Jpg, T0);
            Put(Pc, $"{i:000}.jpg", i >= 400 ? Locked : [.. Jpg, 1], T0.AddDays(1));
        }

        Check().Suspicious.Should().BeTrue("뒤쪽 파일만 잠겼어도 고르게 뽑아 본다");
    }

    [Theory]
    [InlineData(".locked", true)]
    [InlineData(".id-1A2B.[mail@example.com].xyz", true)]
    [InlineData(".bak", false)] // 사람이 만든 백업
    [InlineData(".foldylock", false)] // Foldy로 잠근 파일
    public void Names_that_all_gained_the_same_ending(string ending, bool suspicious)
    {
        for (var i = 0; i < 5; i++)
        {
            Put(Backup, $"보고서{i}.docx", "PK"u8.ToArray(), T0);
            Put(Pc, $"보고서{i}.docx{ending}", Locked, T0.AddDays(1));
        }

        Check().Suspicious.Should().Be(suspicious);
    }

    [Fact]
    public void Bringing_the_good_copies_back_is_not_stopped()
    {
        for (var i = 0; i < 5; i++)
        {
            Put(Backup, $"{i}.docx", "PK"u8.ToArray(), T0);
            Put(Pc, $"{i}.docx.locked", Locked, T0.AddDays(1));
        }

        Check(MergeDirection.RightToLeft).Suspicious.Should().BeFalse("백업에서 되가져오는 방향");
    }

    [Fact]
    public void One_broken_file_is_not_enough()
    {
        Put(Backup, "a.jpg", Jpg, T0);
        Put(Pc, "a.jpg", Locked, T0.AddDays(1));
        Check().Suspicious.Should().BeFalse();
    }
}
