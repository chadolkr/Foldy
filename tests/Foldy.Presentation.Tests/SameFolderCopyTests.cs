using Foldy.Core.FileSystem;
using Foldy.Presentation.Navigation;
using Foldy.Presentation.Services;
using Foldy.Presentation.Shell;
using Foldy.Presentation.Tabs;

namespace Foldy.Presentation.Tests;

/// <summary>
/// 같은 폴더에 끌어 놓기·붙여넣기 → "이름 (1).확장자" 복사본 (1.22.0, 사용자 요청 2026-12-10:
/// "같은 폴더에 땡겨놓을 때 파일명(1).확장명 이렇게 윈도우 탐색기에서처럼").
/// </summary>
public class SameFolderCopyTests
{
    private static readonly Func<string, bool> NoFolders = _ => false;

    private static Func<string, bool> Taken(params string[] paths)
    {
        var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        return set.Contains;
    }

    [Fact]
    public void A_file_gets_name_1_before_the_extension()
    {
        CopyNames.ForDuplicates([@"C:\work\보고서.docx"], @"C:\work", Taken(@"C:\work\보고서.docx"), NoFolders)
            .Should().Equal("보고서 (1).docx");
    }

    [Fact]
    public void Next_free_number_is_used_when_1_is_taken()
    {
        var taken = Taken(@"C:\work\a.txt", @"C:\work\a (1).txt", @"c:\work\A (2).TXT");
        CopyNames.ForDuplicates([@"C:\work\a.txt"], @"C:\work", taken, NoFolders).Should().Equal("a (3).txt");
    }

    [Fact]
    public void Folders_and_names_without_extension_get_the_number_at_the_end()
    {
        Func<string, bool> isFolder = p => p.EndsWith("v1.2", StringComparison.Ordinal) || p.EndsWith("사진", StringComparison.Ordinal);
        CopyNames.ForDuplicates([@"C:\w\사진", @"C:\w\v1.2", @"C:\w\README", @"C:\w\.gitignore"], @"C:\w", Taken(), isFolder)
            .Should().Equal("사진 (1)", "v1.2 (1)", "README (1)", ".gitignore (1)");
    }

    [Fact]
    public void Only_the_last_dot_splits_the_extension()
    {
        CopyNames.Numbered("a.tar.gz", 1, isFolder: false).Should().Be("a.tar (1).gz");
        CopyNames.Numbered("보고서 (1).docx", 1, isFolder: false).Should().Be("보고서 (1) (1).docx", "이름 안의 (1)도 이름의 일부로 둔다");
    }

    [Fact]
    public void Several_items_at_once_never_get_the_same_name()
    {
        // "a.txt"의 복사본이 "a (1).txt"를 가져가면, 같이 고른 "a (1).txt"는 그 이름을 다시 쓰지 않는다
        var names = CopyNames.ForDuplicates([@"C:\w\a.txt", @"C:\w\a (1).txt", @"C:\w\b.txt"], @"C:\w", Taken(@"C:\w\a.txt", @"C:\w\a (1).txt", @"C:\w\b.txt"), NoFolders);
        names.Should().Equal("a (2).txt", "a (1) (1).txt", "b (1).txt");
    }

    [Fact]
    public void Items_already_in_the_folder_are_split_from_the_rest()
    {
        var (same, other) = CopyNames.SplitByFolder([@"C:\w\a.txt", @"c:\W\b", @"D:\x\c.txt"], @"C:\w\");
        same.Should().Equal(@"C:\w\a.txt", @"c:\W\b");
        other.Should().Equal(@"D:\x\c.txt");

        CopyNames.SplitByFolder(["sftp://me@host/a.txt"], "sftp://me@host/").Same.Should().BeEmpty("서버 폴더는 나누지 않는다");
    }

    [Fact]
    public void Dropping_back_on_the_dragged_item_or_with_shift_does_nothing()
    {
        DropRules.SameFolderCopy(overDragged: false, shift: false, [@"C:\w\a.txt"], @"C:\w").Should().BeTrue();
        DropRules.SameFolderCopy(overDragged: true, shift: false, [@"C:\w\a.txt"], @"C:\w").Should().BeFalse("끌기를 시작한 자리에 도로 놓으면 그만둔 것");
        DropRules.SameFolderCopy(overDragged: false, shift: true, [@"C:\w\a.txt"], @"C:\w").Should().BeFalse("제자리로 옮길 수는 없다");
        DropRules.SameFolderCopy(overDragged: false, shift: false, [], @"C:\w").Should().BeFalse();
        DropRules.SameFolderCopy(overDragged: false, shift: false, ["sftp://me@host/a.txt"], "sftp://me@host/").Should().BeFalse();
    }

    [Fact]
    public async Task Copy_into_the_same_folder_makes_numbered_copies_and_copies_the_rest_normally()
    {
        var dir = Directory.CreateTempSubdirectory("foldy-dup-");
        try
        {
            var a = Path.Combine(dir.FullName, "보고서.docx");
            var b = Path.Combine(dir.FullName, "사진");
            File.WriteAllText(a, "x");
            File.WriteAllText(Path.Combine(dir.FullName, "보고서 (1).docx"), "x");
            Directory.CreateDirectory(b);
            var ops = new RecordingOps();
            var shell = new ShellViewModel(new TabEnvironment(new EmptyProvider(), new InlineDispatcher()), new ShellServices(ops, null!, null!));

            await shell.TransferAsync([a, b, @"Z:\other\c.txt"], dir.FullName, move: false);

            ops.Duplicated.Should().ContainSingle();
            ops.Duplicated[0].Sources.Should().Equal(a, b);
            ops.Duplicated[0].Names.Should().Equal("보고서 (2).docx", "사진 (1)");
            ops.Duplicated[0].Folder.Should().Be(dir.FullName);
            ops.Copied.Should().ContainSingle().Which.Should().Equal(@"Z:\other\c.txt");
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Moving_into_the_same_folder_does_nothing()
    {
        var ops = new RecordingOps();
        var shell = new ShellViewModel(new TabEnvironment(new EmptyProvider(), new InlineDispatcher()), new ShellServices(ops, null!, null!));

        await shell.TransferAsync([@"C:\w\a.txt"], @"C:\w", move: true);

        ops.Duplicated.Should().BeEmpty();
        ops.Moved.Should().BeEmpty();
        shell.Jobs.Should().BeEmpty();
    }

    private sealed class RecordingOps : IFileOperationService
    {
        public List<(IReadOnlyList<string> Sources, IReadOnlyList<string> Names, string Folder)> Duplicated { get; } = [];

        public List<IReadOnlyList<string>> Copied { get; } = [];

        public List<IReadOnlyList<string>> Moved { get; } = [];

        public Task<FileOpResult> CopyAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Copied.Add(sources);
            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> MoveAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Moved.Add(sources);
            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> DeleteAsync(IReadOnlyList<string> paths, bool recycle, IProgress<FileOpProgress>? progress, CancellationToken ct) => Task.FromResult(FileOpResult.Ok());

        public Task<FileOpResult> RenameAsync(string path, string newName, CancellationToken ct) => Task.FromResult(FileOpResult.Ok());

        public Task<FileOpResult> NewFolderAsync(string parent, string name, CancellationToken ct) => Task.FromResult(FileOpResult.Ok());

        public Task<FileOpResult> DuplicateAsync(IReadOnlyList<string> sources, IReadOnlyList<string> newNames, string folder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Duplicated.Add((sources, newNames, folder));
            return Task.FromResult(FileOpResult.Ok());
        }
    }

    private sealed class EmptyProvider : IFileSystemProvider
    {
        public ProviderId Id => ProviderId.Local;

        public async IAsyncEnumerable<IReadOnlyList<FsEntry>> ListBatchedAsync(FsPath path, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return [];
        }
    }
}
