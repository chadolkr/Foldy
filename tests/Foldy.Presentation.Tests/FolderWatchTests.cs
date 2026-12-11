using Foldy.Core.FileSystem;
using Foldy.Presentation.Services;
using Foldy.Presentation.Tabs;

namespace Foldy.Presentation.Tests;

/// <summary>
/// 다른 프로그램이 폴더를 바꾸면 F5 없이 목록에 보인다 (사용자 2026-12-11 "새로고침하면 보인다").
/// 읽는 중에 온 바뀜 알림을 버리던 것, 숨어 있던 탭이 다시 보일 때 옛 목록이던 것, 알림이 끊이지 않으면 끝없이 미루던 것.
/// </summary>
public class FolderWatchTests
{
    private const string Dir = @"C:\작업";

    private static FsEntry E(string name) => new(
        name, FsPath.Local(Path.Combine(Dir, name)), FsKind.File, 10, null,
        new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc), default, FileAttributes.Normal, null);

    /// <summary>읽기를 시작할 때의 목록을 돌려준다. Gate를 걸면 그 목록을 쥔 채 멈춘다 (읽는 사이 바뀌는 상황).</summary>
    private sealed class SnapshotProvider : IFileSystemProvider
    {
        private int _reads;

        public FsEntry[] Listing { get; set; } = [];

        public TaskCompletionSource? Gate { get; set; }

        public int Reads => Volatile.Read(ref _reads);

        public ProviderId Id => ProviderId.Local;

        public async IAsyncEnumerable<IReadOnlyList<FsEntry>> ListBatchedAsync(FsPath path, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            Interlocked.Increment(ref _reads);
            var snap = Listing;
            if (Gate is { } g)
            {
                await g.Task.WaitAsync(ct);
            }

            await Task.Yield();
            yield return snap;
        }
    }

    private sealed class FakeWatcher : IFolderWatchService
    {
        private Action? _changed;

        public int Started { get; private set; }

        public IDisposable? Watch(string folder, Action changed)
        {
            Started++;
            _changed = changed;
            return new Off(this);
        }

        public void Fire() => _changed?.Invoke();

        private sealed class Off(FakeWatcher w) : IDisposable
        {
            public void Dispose() => w._changed = null;
        }
    }

    private static async Task<FolderTabViewModel> OpenAsync(SnapshotProvider p, FakeWatcher w)
    {
        var tab = new FolderTabViewModel(new TabEnvironment(p, new InlineDispatcher()) { Watcher = w });
        tab.OnActivated();
        await tab.NavigateAsync(Dir);
        return tab;
    }

    private static string[] Names(FolderTabViewModel t) => [.. t.Items.Select(i => i.Name)];

    private static async Task Until(Func<bool> ok, int ms = 5000)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (!ok() && DateTime.UtcNow < end)
        {
            await Task.Delay(50);
        }
    }

    [Fact]
    public async Task Change_arriving_while_reading_is_shown_after_the_read()
    {
        var p = new SnapshotProvider { Listing = [E("a.txt")] };
        var w = new FakeWatcher();
        var tab = await OpenAsync(p, w);
        Names(tab).Should().Equal("a.txt");

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        p.Gate = gate;
        var reading = tab.RefreshAsync(); // 옛 목록을 쥔 채 멈춘 읽기
        p.Listing = [E("a.txt"), E("b.txt")];
        w.Fire();
        await Task.Delay(600); // 알림 모으기가 끝나 새로 고치려 할 때 아직 읽는 중
        p.Gate = null;
        gate.SetResult();
        await reading;

        await Until(() => Names(tab).Contains("b.txt"));
        Names(tab).Should().BeEquivalentTo(new[] { "a.txt", "b.txt" }, "읽는 중에 온 알림을 버리지 않는다");
    }

    [Fact]
    public async Task Tab_shown_again_shows_what_changed_while_hidden()
    {
        var p = new SnapshotProvider { Listing = [E("a.txt")] };
        var w = new FakeWatcher();
        var tab = await OpenAsync(p, w);

        tab.OnDeactivated(); // 다른 탭을 보는 중 (감시 꺼짐)
        p.Listing = [E("a.txt"), E("b.txt")];
        w.Fire(); // 꺼져 있으니 아무 일도 없다
        tab.OnActivated();

        await Until(() => Names(tab).Contains("b.txt"));
        Names(tab).Should().Contain("b.txt");
    }

    [Fact]
    public async Task Endless_changes_still_refresh_within_about_a_second()
    {
        var p = new SnapshotProvider { Listing = [E("a.txt")] };
        var w = new FakeWatcher();
        var tab = await OpenAsync(p, w);
        var before = p.Reads;
        p.Listing = [E("a.txt"), E("big.iso")];

        // 큰 파일을 쓰는 중처럼 0.1초마다 알림 (조용해지기만 기다리면 끝날 때까지 안 보인다)
        var end = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < end && !Names(tab).Contains("big.iso"))
        {
            w.Fire();
            await Task.Delay(100);
        }

        Names(tab).Should().Contain("big.iso");
        p.Reads.Should().BeGreaterThan(before);
    }
}
