using System.Runtime.CompilerServices;
using Foldy.Core.FileSystem;
using Foldy.Presentation.Services;
using Foldy.Presentation.Tree;

namespace Foldy.Presentation.Tests;

public class FolderTreeTests
{
    private const string Server = "sftp://me@example.test:22/";

    [Fact]
    public void Sftp_tab_shows_that_servers_tree_and_local_tab_brings_the_drives_back()
    {
        var tree = new FolderTreeViewModel(new FakeProvider(), [new DriveItem(@"C:\", DriveKind.Fixed)]);
        var local = tree.Roots.Select(r => r.Path).ToList();
        local.Should().Contain(@"C:\");

        tree.ShowFor(Server + "home/me");
        tree.SftpRoot.Should().Be(Server);
        tree.Roots.Select(r => r.Path).Should().Equal(Server + "home/me", Server);

        tree.ShowFor(Server + "var/log"); // 같은 서버 안에서는 트리를 그대로 둔다
        tree.Roots.Select(r => r.Path).Should().Equal(Server + "home/me", Server);

        tree.SetDrives([new DriveItem(@"C:\", DriveKind.Fixed), new DriveItem(@"D:\", DriveKind.Fixed)]);
        tree.Roots.Select(r => r.Path).Should().Equal([Server + "home/me", Server], "SFTP를 보는 동안 드라이브 변화는 로컬 트리에만");

        tree.ShowFor(@"C:\Users");
        tree.SftpRoot.Should().BeNull();
        tree.Roots.Select(r => r.Path).Should().Contain(@"D:\").And.Contain(@"C:\");
    }

    [Fact]
    public async Task Sftp_tree_opens_expanded_and_lists_through_the_sftp_provider()
    {
        var fake = new FakeProvider();
        var tree = new FolderTreeViewModel(fake, []);
        tree.ShowFor(Server);
        var root = tree.Roots.Single();

        // 접속하면 서버 맨 위가 저절로 펼쳐져 폴더가 보인다 (0.9.7, 사용자 요청)
        root.IsExpanded.Should().BeTrue();
        for (var i = 0; i < 100 && root.Children.Count < 2; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        fake.Requests.Should().ContainSingle().Which.Should().Be(new FsPath(ProviderId.Sftp, Server));
        root.Children.Select(c => c.Path).Should().Equal(Server + "etc", Server + "home");
    }

    [Fact]
    public async Task Tree_follows_the_current_folder_expanding_parents_and_highlighting_it()
    {
        // 사용자 2026-11-21: "양쪽 탐색기에 현재 폴더 위치가 표시되어야": 주소 입력·Ctrl+Space 등 어떻게 옮겨도 트리가 따라간다
        var fake = new LocalTreeProvider();
        var tree = new FolderTreeViewModel(fake, [new DriveItem(@"X:\", DriveKind.Fixed)]);
        var chain = await tree.RevealAsync(@"X:\프로젝트\2026\보고서");
        chain.Select(n => n.Path).Should().Equal(@"X:\", @"X:\프로젝트", @"X:\프로젝트\2026", @"X:\프로젝트\2026\보고서");
        chain.Take(3).Should().OnlyContain(n => n.IsExpanded);
        chain[^1].IsSelected.Should().BeTrue();

        // 다른 곳으로 옮기면 강조도 옮겨 간다
        var next = await tree.RevealAsync(@"X:\프로젝트");
        next[^1].IsSelected.Should().BeTrue();
        chain[^1].IsSelected.Should().BeFalse();

        // 트리에 없는 곳(숨김 폴더 등)은 아무것도 강조하지 않는다
        await tree.RevealAsync(@"X:\없는폴더\a");
        next[^1].IsSelected.Should().BeFalse();
        FolderTreeViewModel.Under(@"X:\프로젝트2", @"X:\프로젝트").Should().BeFalse("이름이 앞부분만 같은 폴더는 아래가 아니다");
        FolderTreeViewModel.Same(@"X:\프로젝트\", @"x:\프로젝트").Should().BeTrue();
    }

    [Fact]
    public async Task Drive_whose_top_folders_are_all_hidden_still_expands()
    {
        // 사용자 2026-12-23: 클라우드 드라이브의 화살표가 사라지고 펼쳐지지 않았다. 맨 위 폴더가 모두 숨김이라 트리가 다 뺐다
        var fake = new ScriptedProvider(Hidden("My files"), Hidden("Shared files"), Hidden("System Volume Information"), Hidden(".foldy"));
        var root = Drive(fake);
        await root.EnsureLoadedAsync();
        root.Children.Select(c => c.Name).Should().Equal("My files", "Shared files");
    }

    [Fact]
    public async Task Hidden_folders_follow_the_show_hidden_setting_and_keep_expanded_branches()
    {
        var show = false;
        var fake = new ScriptedProvider(Plain("b"), Hidden("a"));
        var tree = new FolderTreeViewModel(fake, [new DriveItem(@"X:\", DriveKind.Fixed)], () => show);
        var root = tree.Roots.Single(r => r.Path == @"X:\");
        await root.EnsureLoadedAsync();
        root.Children.Select(c => c.Name).Should().Equal("b");
        var b = root.Children[0];

        show = true;
        await tree.RefreshAsync();
        root.Children.Select(c => c.Name).Should().Equal("a", "b");
        root.Children[1].Should().BeSameAs(b);

        show = false;
        root.Children[0].IsSelected = true;
        await tree.RefreshAsync();
        root.Children.Select(c => c.Name).Should().Equal(["a", "b"], "지금 보는 폴더는 빼지 않는다");

        root.Children[0].IsSelected = false;
        await tree.RefreshAsync();
        root.Children.Select(c => c.Name).Should().Equal("b");
    }

    [Fact]
    public async Task Folder_that_could_not_be_read_keeps_its_arrow_and_reads_again_when_expanded()
    {
        var fake = new ScriptedProvider(Plain("a")) { Fail = true };
        var root = Drive(fake);
        await root.EnsureLoadedAsync();
        root.IsExpanded.Should().BeFalse();
        root.Children.Should().ContainSingle("화살표가 남아 있어야 다시 펼칠 수 있다").Which.Path.Should().BeEmpty();

        fake.Fail = false;
        root.IsExpanded = true;
        await root.EnsureLoadedAsync();
        root.Children.Select(c => c.Name).Should().Equal("a");
        root.IsExpanded.Should().BeTrue();
    }

    [Fact]
    public async Task Drive_that_looked_empty_is_read_again()
    {
        var fake = new ScriptedProvider();
        var root = Drive(fake);
        await root.EnsureLoadedAsync();
        root.Children.Should().ContainSingle();

        fake.Entries = [Plain("a")];
        await root.EnsureLoadedAsync();
        root.Children.Select(c => c.Name).Should().Equal("a");
    }

    private static FolderNode Drive(IFileSystemProvider p) =>
        new FolderTreeViewModel(p, [new DriveItem(@"X:\", DriveKind.Network)]).Roots.Single(r => r.Path == @"X:\");

    private static (string, FileAttributes) Plain(string name) => (name, FileAttributes.Directory);

    private static (string, FileAttributes) Hidden(string name) => (name, FileAttributes.Directory | FileAttributes.Hidden);

    /// <summary>맨 위 폴더만 있는 드라이브. 하위 폴더는 비어 있다.</summary>
    private sealed class ScriptedProvider(params (string Name, FileAttributes Attributes)[] entries) : IFileSystemProvider
    {
        public (string Name, FileAttributes Attributes)[] Entries { get; set; } = entries;

        public bool Fail { get; set; }

        public ProviderId Id => ProviderId.Local;

        public async IAsyncEnumerable<IReadOnlyList<FsEntry>> ListBatchedAsync(FsPath path, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            if (Fail)
            {
                throw new IOException("응답 없음");
            }

            yield return path.Value.Length > 3
                ? []
                : [.. Entries.Select(e => new FsEntry(e.Name, FsPath.Local(path.Value + e.Name), FsKind.Folder, 0, null, default, default, e.Attributes, null))];
        }
    }

    private sealed class LocalTreeProvider : IFileSystemProvider
    {
        private static readonly Dictionary<string, string[]> Dirs = new(StringComparer.OrdinalIgnoreCase)
        {
            [@"X:\"] = ["프로젝트", "사진"],
            [@"X:\프로젝트"] = ["2025", "2026"],
            [@"X:\프로젝트\2026"] = ["보고서"],
        };

        public ProviderId Id => ProviderId.Local;

        public async IAsyncEnumerable<IReadOnlyList<FsEntry>> ListBatchedAsync(FsPath path, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            var names = Dirs.TryGetValue(path.Value.Length > 3 ? path.Value.TrimEnd('\\') : path.Value, out var n) ? n : [];
            yield return [.. names.Select(x => new FsEntry(x, FsPath.Local(Path.Combine(path.Value, x)), FsKind.Folder, 0, null, default, default, FileAttributes.Directory, null))];
        }
    }

    private sealed class FakeProvider : IFileSystemProvider
    {
        public List<FsPath> Requests { get; } = [];

        public ProviderId Id => ProviderId.Local;

        public async IAsyncEnumerable<IReadOnlyList<FsEntry>> ListBatchedAsync(FsPath path, [EnumeratorCancellation] CancellationToken ct)
        {
            Requests.Add(path);
            await Task.Yield();
            FsEntry Dir(string n) => new(n, new FsPath(path.Provider, path.Value + n), FsKind.Folder, 0, null, default, default, FileAttributes.Directory, null);
            yield return [Dir("home"), Dir("etc"), new FsEntry("a.txt", path, FsKind.File, 1, null, default, default, FileAttributes.Normal, null)];
        }
    }
}

public class SftpDeleteConfirmTests
{
    [Fact]
    public void Message_says_there_is_no_recycle_bin_and_lists_count_and_names()
    {
        var paths = Enumerable.Range(1, 7).Select(i => $"sftp://me@example.test:22/data/f{i}.txt").ToList();
        var m = Foldy.Presentation.Shell.ShellViewModel.SftpDeleteConfirmMessage(paths);
        m.Should().Contain("휴지통이 없어요").And.Contain("7개").And.Contain("f1.txt").And.Contain("f5.txt").And.Contain("외 2개");
        m.Should().NotContain("f6.txt");
    }
}
