using Foldy.Core.FileSystem;
using Foldy.Presentation.Navigation;
using Foldy.Presentation.Services;
using Foldy.Presentation.Shell;
using Foldy.Presentation.Tabs;

namespace Foldy.Presentation.Tests;

/// <summary>
/// 같은 폴더에 Ctrl+끌어 놓기·붙여넣기 → 탐색기와 같은 복사본 (1.22.0, 1.22.1 사용자 "윈도우 탐색기와 동일하게").
/// 이름("보고서 - 복사본.docx")은 Windows가 짓는다 (Platform 시험).
/// </summary>
public class SameFolderCopyTests
{
    [Fact]
    public void Items_already_in_the_folder_are_split_from_the_rest()
    {
        var (same, other) = CopyNames.SplitByFolder([@"C:\w\a.txt", @"c:\W\b", @"D:\x\c.txt"], @"C:\w\");
        same.Should().Equal(@"C:\w\a.txt", @"c:\W\b");
        other.Should().Equal(@"D:\x\c.txt");

        CopyNames.SplitByFolder(["sftp://me@host/a.txt"], "sftp://me@host/").Same.Should().BeEmpty("서버 폴더는 나누지 않는다");
    }

    [Fact]
    public void Like_explorer_only_ctrl_drop_makes_a_copy()
    {
        DropRules.SameFolderCopy(ctrl: true, shift: false, [@"C:\w\a.txt"], @"C:\w").Should().BeTrue();
        DropRules.SameFolderCopy(ctrl: false, shift: false, [@"C:\w\a.txt"], @"C:\w").Should().BeFalse("그냥 놓으면 탐색기처럼 아무것도 하지 않는다");
        DropRules.SameFolderCopy(ctrl: true, shift: true, [@"C:\w\a.txt"], @"C:\w").Should().BeFalse("Ctrl+Shift는 바로 가기 만들기, Shift는 제자리 옮기기");
        DropRules.SameFolderCopy(ctrl: true, shift: false, [], @"C:\w").Should().BeFalse();
        DropRules.SameFolderCopy(ctrl: true, shift: false, ["sftp://me@host/a.txt"], "sftp://me@host/").Should().BeFalse();
    }

    [Fact]
    public async Task Copy_into_the_same_folder_makes_copies_and_copies_the_rest_normally()
    {
        var ops = new RecordingOps();
        var shell = new ShellViewModel(new TabEnvironment(new EmptyProvider(), new InlineDispatcher()), new ShellServices(ops, null!, null!));

        await shell.TransferAsync([@"C:\w\보고서.docx", @"C:\w\사진", @"Z:\other\c.txt"], @"C:\w", move: false);

        ops.Duplicated.Should().ContainSingle();
        ops.Duplicated[0].Sources.Should().Equal(@"C:\w\보고서.docx", @"C:\w\사진");
        ops.Duplicated[0].Folder.Should().Be(@"C:\w");
        ops.Copied.Should().ContainSingle().Which.Should().Equal(@"Z:\other\c.txt");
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
        public List<(IReadOnlyList<string> Sources, string Folder)> Duplicated { get; } = [];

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

        public Task<FileOpResult> DuplicateAsync(IReadOnlyList<string> sources, string folder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            Duplicated.Add((sources, folder));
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
