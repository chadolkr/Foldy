using Foldy.Core.Compare;
using Foldy.Core.Desktop;
using Foldy.Core.Downloads;
using Foldy.Core.FileSystem;
using Foldy.Core.Organize;
using Foldy.Core.Threading;
using Foldy.Core.Vault;
using Foldy.Providers.Local;
using Foldy.Tests.Cloud;

namespace Foldy.Core.Tests;

/// <summary>OneDrive 같은 클라우드 파일: 링크로 잘못 보지 않고, 저절로 내려받지 않는다. 진짜 Cloud Files API로 만든 파일로 본다.</summary>
public sealed class CloudFilesTests : IDisposable
{
    private static readonly DateTime Old = DateTime.UtcNow.AddDays(-200);
    private readonly CloudPlaceholders _cloud = new();

    public void Dispose() => _cloud.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Test_folder_behaves_like_OneDrive()
    {
        var online = _cloud.OnlineOnly("사진.jpg", 5000);
        var local = _cloud.Downloaded("메모.txt", "안녕");
        File.GetAttributes(online).HasFlag(FileAttributes.ReparsePoint).Should().BeTrue();
        File.GetAttributes(local).HasFlag(FileAttributes.ReparsePoint).Should().BeTrue("내려받은 파일도 재분석 지점이라 속성만 보면 링크로 잘못 안다");
        CloudFiles.IsOnlineOnly(online).Should().BeTrue();
        CloudFiles.IsOnlineOnly(local).Should().BeFalse();
        var read = () => File.ReadAllBytes(online);
        read.Should().Throw<IOException>("내려받아 줄 프로그램이 없다");
    }

    [Fact]
    public async Task Listing_shows_cloud_items_as_files_and_folders_and_real_links_as_links()
    {
        _cloud.OnlineOnly("사진.jpg", 5000);
        _cloud.Downloaded("메모.txt", "abc");
        _cloud.Folder("문서");
        await using var reg = new DriveQueueRegistry();
        var all = await ListAsync(new LocalProvider(reg), _cloud.Root);
        all.Single(e => e.Name == "사진.jpg").Should().Match<FsEntry>(e => e.Kind == FsKind.File && e.Size == 5000 && CloudFiles.IsOnlineOnly(e.Attributes));
        all.Single(e => e.Name == "메모.txt").Should().Match<FsEntry>(e => e.Kind == FsKind.File && e.Size == 3 && !CloudFiles.IsOnlineOnly(e.Attributes));
        all.Single(e => e.Name == "문서").Kind.Should().Be(FsKind.Folder);

        var plain = Directory.CreateTempSubdirectory("foldy-junction-").FullName;
        try
        {
            var junction = Path.Combine(plain, "정션");
            Junction(junction, _cloud.Root);
            (await ListAsync(new LocalProvider(reg), plain)).Single().Kind.Should().Be(FsKind.Link);
            CloudFiles.IsLink(junction, File.GetAttributes(junction)).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(Path.Combine(plain, "정션"));
            Directory.Delete(plain);
        }
    }

    [Fact]
    public async Task Slow_drive_is_not_read_twice()
    {
        _cloud.Folder("문서");
        await using var reg = new DriveQueueRegistry();
        (await ListAsync(new LocalProvider(reg) { IsSlow = _ => true }, _cloud.Root)).Single().Kind.Should().Be(FsKind.Link);
    }

    [Fact]
    public void Organize_compare_and_vault_go_into_cloud_folders_without_downloading()
    {
        _cloud.Folder("문서");
        var online = _cloud.OnlineOnly(@"문서\보고서.pdf", 7000);
        _cloud.Downloaded(@"문서\메모.txt", "abc");

        OrganizeScanner.CheckRoot(Path.Combine(_cloud.Root, "문서")).Should().BeNull();
        var scan = OrganizeScanner.Scan(_cloud.Root, includeSubfolders: true, ct: Ct);
        scan.Entries.Select(e => Path.GetFileName(e.FullPath)).Should().Contain(["보고서.pdf", "메모.txt"]);
        VaultMaker.Scan(_cloud.Root, Ct).Files.Should().HaveCount(2);

        var other = Directory.CreateTempSubdirectory("foldy-cmp-").FullName;
        try
        {
            FolderCompare.Compare(_cloud.Root, other, ct: Ct).Should().HaveCount(2);
        }
        finally
        {
            Directory.Delete(other);
        }

        CloudFiles.IsOnlineOnly(online).Should().BeTrue("훑기만으로는 내려받지 않는다");
    }

    [Fact]
    public void Downloads_cleanup_leaves_online_only_files_alone()
    {
        var a = _cloud.OnlineOnly("a.iso", 9000, Old);
        _cloud.OnlineOnly("b.iso", 9000, Old);
        var local = _cloud.Downloaded("c.iso", "abc", Old);
        DownloadsPlanner.Plan(_cloud.Root, _ => null, DateTime.UtcNow.AddDays(400), findDuplicates: true, Ct).Select(i => i.Path).Should().Equal(local);
        CloudFiles.IsOnlineOnly(a).Should().BeTrue();
    }

    [Fact]
    public void Desktop_backed_up_by_OneDrive_can_be_tidied()
    {
        _cloud.Downloaded("오래된 문서.docx", "abc", Old);
        DesktopTidy.Plan(_cloud.Root, Path.Combine(_cloud.Root, "보관"), DateTime.UtcNow.AddDays(400)).Should().ContainSingle();
    }

    [Fact]
    public void Fast_delete_removes_cloud_folders_with_their_files()
    {
        var folder = _cloud.Folder("지울 폴더");
        _cloud.OnlineOnly(@"지울 폴더\a.txt", 100);
        _cloud.Downloaded(@"지울 폴더\b.txt", "abc");
        FastDelete.Count([folder], TimeSpan.FromSeconds(5), Ct).Files.Should().Be(2);
        FastDelete.Delete([folder], ct: Ct).FailedCount.Should().Be(0);
        Directory.Exists(folder).Should().BeFalse();
    }

    [Theory]
    [InlineData(0x9000001Au, false)] // 클라우드 파일
    [InlineData(0x9000601Au, false)] // OneDrive가 실제로 쓰는 번호 가운데 하나
    [InlineData(0xA0000003u, true)] // 정션
    [InlineData(0xA000000Cu, true)] // 심볼릭 링크
    public void Only_tags_that_point_elsewhere_are_links(uint tag, bool link) => CloudFiles.IsLinkTag(tag).Should().Be(link);

    [Fact]
    public void OneDrive_folders_are_found_once_and_matched_by_whole_name()
    {
        var found = OneDriveFolders.Find([@"C:\Users\me\OneDrive", null, @"c:\users\me\onedrive\", @"C:\Users\me\OneDrive - 회사", @"D:\없음"], p => !p.StartsWith('D'));
        found.Should().Equal(@"C:\Users\me\OneDrive", @"C:\Users\me\OneDrive - 회사");
        OneDriveFolders.Contains(found, @"C:\Users\me\onedrive\사진").Should().BeTrue();
        OneDriveFolders.Contains(found, @"C:\Users\me\OneDriveBackup").Should().BeFalse();
    }

    private static async Task<List<FsEntry>> ListAsync(LocalProvider p, string dir)
    {
        var all = new List<FsEntry>();
        await foreach (var b in p.ListBatchedAsync(FsPath.Local(dir), Ct))
        {
            all.AddRange(b);
        }

        return all;
    }

    private static void Junction(string link, string target)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit();
        p.ExitCode.Should().Be(0);
    }
}
