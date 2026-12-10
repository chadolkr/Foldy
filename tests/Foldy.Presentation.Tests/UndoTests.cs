using Foldy.Core.Threading;
using Foldy.Presentation.Services;
using Foldy.Presentation.Shell;
using Foldy.Presentation.Tabs;
using Foldy.Providers.Local;

namespace Foldy.Presentation.Tests;

/// <summary>1.25.0 Ctrl+Z 되돌리기: 계획 규칙(순수)과 진짜 파일로 한 번씩.</summary>
public sealed class UndoHistoryTests
{
    [Fact]
    public void Transfer_plan_skips_places_that_were_already_taken()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\to\b.txt" };
        var plan = UndoHistory.PlanTransfer([@"C:\a\a.txt", @"C:\a\b.txt", @"C:\a\sub\"], @"D:\to", taken.Contains);
        plan.Should().Equal((@"C:\a\a.txt", @"D:\to\a.txt"), (@"C:\a\sub\", @"D:\to\sub"));
        UndoHistory.PlanTransfer([@"C:\a\a.txt"], "sftp://host/x", _ => false).Should().BeEmpty("SFTP는 되살릴 수 없어서 기록하지 않는다");
    }

    [Fact]
    public void Done_keeps_only_what_really_happened()
    {
        (string, string)[] plan = [(@"C:\a\1", @"D:\1"), (@"C:\a\2", @"D:\2"), (@"C:\a\3", @"D:\3")];
        var exists = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\1", @"D:\2", @"C:\a\2" };
        UndoHistory.Done(plan, move: false, exists.Contains).Select(p => p.To).Should().Equal(@"D:\1", @"D:\2");
        UndoHistory.Done(plan, move: true, exists.Contains).Select(p => p.To).Should().Equal([@"D:\1"], "옮기기는 원본이 없어진 것만");
    }

    [Fact]
    public void Move_back_is_grouped_by_original_folder_and_skips_changed_ones()
    {
        (string, string)[] moves = [(@"C:\a\1", @"D:\1"), (@"C:\b\2", @"D:\2"), (@"C:\a\3", @"D:\3"), (@"C:\a\4", @"D:\4")];
        var exists = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\1", @"D:\2", @"D:\3", @"C:\a\3" };
        var plan = UndoHistory.PlanMoveBack(moves, exists.Contains);
        plan.Select(p => p.Folder).Should().Equal(@"C:\a", @"C:\b");
        plan[0].Items.Should().Equal([@"D:\1"], "원래 자리에 같은 이름이 생긴 3, 사라진 4는 건드리지 않는다");
        plan[1].Items.Should().Equal(@"D:\2");
    }

    [Fact]
    public void History_forgets_the_oldest_beyond_the_limit()
    {
        var h = new UndoHistory();
        for (var i = 0; i < UndoHistory.Max + 5; i++)
        {
            h.Push(new UndoStep(UndoKind.Create, i.ToString(System.Globalization.CultureInfo.InvariantCulture), [@"C:\x" + i], [], DateTime.UtcNow));
        }

        h.Push(new UndoStep(UndoKind.Create, "empty", [], [], DateTime.UtcNow));
        h.Count.Should().Be(UndoHistory.Max, "빈 작업은 넣지 않는다");
        h.Pop()!.Description.Should().Be((UndoHistory.Max + 4).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}

public sealed class UndoShellTests : IAsyncDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-undo-" + Guid.NewGuid().ToString("N"));
    private readonly string _bin;
    private readonly DriveQueueRegistry _queues = new();
    private readonly ShellViewModel _shell;
    private readonly List<string> _hints = [];

    public UndoShellTests()
    {
        _bin = Path.Combine(_root, "_bin");
        Directory.CreateDirectory(Path.Combine(_root, "a"));
        Directory.CreateDirectory(Path.Combine(_root, "b"));
        Directory.CreateDirectory(_bin);
        File.WriteAllText(Path.Combine(_root, "a", "x.txt"), "x");
        var env = new TabEnvironment(new LocalProvider(_queues), new InlineDispatcher());
        _shell = new ShellViewModel(env, new ShellServices(new DiskOps(_bin), null!, null!))
        {
            ShowHint = t =>
            {
                _hints.Add(t);
                return true;
            },
            RestoreFromRecycleBinAsync = (paths, _) => Task.FromResult<IReadOnlyList<string>>(DiskOps.Restore(_bin, paths)),
        };
    }

    public async ValueTask DisposeAsync()
    {
        await _queues.DisposeAsync();
        Directory.Delete(_root, true);
    }

    private string A(string name) => Path.Combine(_root, "a", name);

    private string B(string name) => Path.Combine(_root, "b", name);

    [Fact]
    public async Task Nothing_to_undo_says_so()
    {
        await _shell.UndoAsync();
        _hints.Should().Equal(Foldy.Core.Localization.Loc.T("undo.nothing"));
    }

    [Fact]
    public async Task Rename_is_undone()
    {
        var tab = _shell.Left.NewFolderTab(Path.Combine(_root, "a"));
        await tab.NavigateAsync(Path.Combine(_root, "a"));
        (await _shell.RenameAsync(tab, tab.Items.Single(i => i.Name == "x.txt"), "y.txt")).Should().BeTrue();
        File.Exists(A("y.txt")).Should().BeTrue();

        await _shell.UndoAsync();
        File.Exists(A("x.txt")).Should().BeTrue();
        File.Exists(A("y.txt")).Should().BeFalse();
        _hints.Last().Should().StartWith(Foldy.Core.Localization.Loc.F("undo.done", "").TrimEnd());
    }

    [Fact]
    public async Task Move_is_moved_back_and_copy_is_sent_to_the_bin()
    {
        await _shell.TransferAsync([A("x.txt")], Path.Combine(_root, "b"), move: true);
        File.Exists(B("x.txt")).Should().BeTrue();
        await _shell.UndoAsync();
        File.Exists(A("x.txt")).Should().BeTrue("옮긴 것은 원래 폴더로");
        File.Exists(B("x.txt")).Should().BeFalse();

        await _shell.TransferAsync([A("x.txt")], Path.Combine(_root, "b"), move: false);
        File.Exists(B("x.txt")).Should().BeTrue();
        await _shell.UndoAsync();
        File.Exists(B("x.txt")).Should().BeFalse("복사한 것은 휴지통으로");
        File.Exists(A("x.txt")).Should().BeTrue("원본은 그대로");
    }

    [Fact]
    public async Task Copy_over_an_existing_file_does_not_bin_the_existing_one()
    {
        File.WriteAllText(B("x.txt"), "old");
        await _shell.TransferAsync([A("x.txt")], Path.Combine(_root, "b"), move: false);
        await _shell.UndoAsync();
        File.Exists(B("x.txt")).Should().BeTrue("원래 있던 자리는 기록하지 않아 남의 파일을 지우지 않는다");
        _hints.Last().Should().Be(Foldy.Core.Localization.Loc.T("undo.nothing"));
    }

    [Fact]
    public async Task Recycled_file_comes_back()
    {
        (await _shell.RecycleAsync([A("x.txt")])).Should().BeTrue();
        File.Exists(A("x.txt")).Should().BeFalse();
        await _shell.UndoAsync();
        File.Exists(A("x.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task Things_changed_in_the_meantime_are_left_alone()
    {
        await _shell.TransferAsync([A("x.txt")], Path.Combine(_root, "b"), move: true);
        File.Move(B("x.txt"), B("z.txt")); // 그사이 다른 프로그램이 이름을 바꿈
        await _shell.UndoAsync();
        File.Exists(B("z.txt")).Should().BeTrue();
        File.Exists(A("x.txt")).Should().BeFalse();
        _hints.Last().Should().Be(Foldy.Core.Localization.Loc.F("undo.gone", Foldy.Core.Localization.Loc.F("undo.move", Foldy.Presentation.Jobs.JobViewModel.Describe([A("x.txt")]))));
    }

    /// <summary>진짜 디스크에 하는 파일 작업 (휴지통은 시험 폴더 안의 _bin).</summary>
    private sealed class DiskOps(string bin) : IFileOperationService
    {
        private static void MoveOne(string from, string to)
        {
            if (Directory.Exists(from))
            {
                Directory.Move(from, to);
            }
            else
            {
                File.Move(from, to);
            }
        }

        public Task<FileOpResult> CopyAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            foreach (var s in sources)
            {
                File.Copy(s, Path.Combine(destinationFolder, Path.GetFileName(s)), overwrite: true);
            }

            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> MoveAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            foreach (var s in sources)
            {
                MoveOne(s, Path.Combine(destinationFolder, Path.GetFileName(s.TrimEnd('\\'))));
            }

            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> DeleteAsync(IReadOnlyList<string> paths, bool recycle, IProgress<FileOpProgress>? progress, CancellationToken ct)
        {
            foreach (var p in paths)
            {
                // 휴지통: 원래 위치를 이름에 담아 _bin으로
                MoveOne(p, Path.Combine(bin, Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(p))));
            }

            return Task.FromResult(FileOpResult.Ok());
        }

        public static List<string> Restore(string bin, IReadOnlyList<string> originals)
        {
            var back = new List<string>();
            foreach (var p in originals)
            {
                var stored = Path.Combine(bin, Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(p)));
                if (File.Exists(stored) || Directory.Exists(stored))
                {
                    MoveOne(stored, p);
                    back.Add(p);
                }
            }

            return back;
        }

        public Task<FileOpResult> RenameAsync(string path, string newName, CancellationToken ct)
        {
            MoveOne(path, Path.Combine(Path.GetDirectoryName(path)!, newName));
            return Task.FromResult(FileOpResult.Ok());
        }

        public Task<FileOpResult> NewFolderAsync(string parent, string name, CancellationToken ct)
        {
            var p = Path.Combine(parent, name);
            Directory.CreateDirectory(p);
            return Task.FromResult(FileOpResult.Ok(p));
        }
    }
}
