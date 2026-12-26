using Foldy.Core.Search;

namespace Foldy.Core.Tests;

/// <summary>
/// 모아 둔 목록 + Windows 변경 알림이 폴더 분석에 바르게 보이는지 (사용자 2026-12-08:
/// "D 드라이브를 분석한 뒤 폴더를 복사하고 다시 분석했는데 새로 복사한 폴더가 안 보인다").
/// </summary>
[Collection("SlowCrawler")]
public sealed class CrawlStoreChangeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-crawlchg-" + Guid.NewGuid().ToString("N"));
    private readonly string _store = Path.Combine(Path.GetTempPath(), "foldy-crawlchgstore-" + Guid.NewGuid().ToString("N"));

    public CrawlStoreChangeTests()
    {
        Directory.CreateDirectory(_root);
        SlowCrawler.MinPause = TimeSpan.Zero;
    }

    public void Dispose()
    {
        SlowCrawler.MinPause = TimeSpan.FromMilliseconds(1);
        foreach (var d in new[] { _root, _store })
        {
            try
            {
                Directory.Delete(d, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private string Make(string rel, int bytes = 1)
    {
        var p = Path.Combine(_root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[bytes]);
        return p;
    }

    private CrawlStore Crawled(SlowCrawler c)
    {
        c.CrawlOnce(_root, TestContext.Current.CancellationToken);
        return c.StoreFor(_root);
    }

    [Fact]
    public void ReadAll_uses_current_size_of_files_added_while_copying()
    {
        // 복사를 시작하면 "생겼다" 알림이 먼저 와서 크기 0으로 적힌다. 분석할 때는 지금 크기를 쓴다
        Make(@"a\old.txt");
        using var c = new SlowCrawler(_store, () => [_root]);
        var store = Crawled(c);
        var folder = Path.Combine(_root, "새폴더");
        var copied = Path.Combine(folder, "big.bin");
        Directory.CreateDirectory(folder);
        store.NoteAdded(new CrawlEntry(folder, true, 0, DateTime.UtcNow));
        store.NoteAdded(new CrawlEntry(copied, false, 0, DateTime.UtcNow));
        File.WriteAllBytes(copied, new byte[5000]);
        var gone = Path.Combine(_root, "사라진.txt");
        store.NoteAdded(new CrawlEntry(gone, false, 1, DateTime.UtcNow)); // 알림만 오고 이미 없어진 것

        var all = store.ReadAll().ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(5000, all[copied].Size);
        Assert.True(all[folder].IsFolder);
        Assert.False(all.ContainsKey(gone));
    }

    [Fact]
    public void Overwritten_file_shows_its_new_size_and_deleted_folder_is_gone()
    {
        // 덮어쓰기 복사·저장으로 크기만 바뀐 파일, 그리고 통째로 지운 폴더 (사용자 2026-12-08: "삭제하거나 파일이 변경된 경우도?")
        var doc = Make(@"a\doc.bin", 10);
        Make(@"del\x\y.txt");
        using var c = new SlowCrawler(_store, () => [_root]);
        var store = Crawled(c);
        File.WriteAllBytes(doc, new byte[7000]);
        store.NoteChanged(doc);
        Directory.Delete(Path.Combine(_root, "del"), recursive: true);
        store.NoteRemoved(Path.Combine(_root, "del"));

        var all = store.ReadAll().ToList();
        Assert.Equal(7000, all.Single(e => e.Path == doc).Size);
        Assert.DoesNotContain(all, e => e.Path.StartsWith(Path.Combine(_root, "del"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Moved_folder_keeps_what_was_inside_it()
    {
        // 같은 드라이브 안에서 폴더를 옮기면 Windows는 그 폴더 하나의 이름 바뀜만 알려 준다
        Make(@"a\sub\one.txt");
        Make(@"a\two.txt");
        using var c = new SlowCrawler(_store, () => [_root]);
        var store = Crawled(c);
        var b = Path.Combine(_root, "b");
        var moved = Path.Combine(b, "a2");
        Directory.CreateDirectory(b);
        Directory.Move(Path.Combine(_root, "a"), moved);
        store.NoteAdded(new CrawlEntry(b, true, 0, DateTime.UtcNow));
        store.NoteRenamed(Path.Combine(_root, "a"), new CrawlEntry(moved, true, 0, DateTime.UtcNow));

        var paths = store.ReadAll().Select(e => Path.GetRelativePath(_root, e.Path)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(["b", @"b\a2", @"b\a2\sub", @"b\a2\sub\one.txt", @"b\a2\two.txt"], paths);
        Assert.Contains(store.Search("one.txt", 10), e => e.Path == Path.Combine(moved, "sub", "one.txt"));
        Assert.DoesNotContain(store.Search("a", 50), e => e.Path == Path.Combine(_root, "a"));
    }

    [Fact]
    public void Changes_noted_while_crawling_survive_the_new_list()
    {
        // 다 모은 목록으로 바꿔 넣을 때, 모으기 시작한 뒤에 알려 온 변화는 버리지 않는다
        Make(@"a\x.txt");
        using var c = new SlowCrawler(_store, () => [_root]);
        var store = Crawled(c);
        var before = Make(@"a\before.txt");
        store.NoteAdded(new CrawlEntry(before, false, 1, DateTime.UtcNow));
        var mark = store.DeltaMark();
        var after = Make(@"a\after.txt");
        store.NoteAdded(new CrawlEntry(after, false, 1, DateTime.UtcNow));
        store.NoteOverflow();
        Assert.True(store.MissedChanges);

        // 모으기가 after.txt를 담지 못한 목록을 만들었다고 치고 바꿔 넣는다
        var temp = store.FilePath + ".test";
        File.Copy(store.FilePath, temp, overwrite: true);
        store.Replace(temp, 2, mark);
        Assert.Contains(store.ReadAll(), e => e.Path == after);
        Assert.DoesNotContain(store.ReadAll(), e => e.Path == before); // 모으기 전 알림은 버렸다 (새 목록에 들어 있어야 할 것)
        Assert.True(store.MissedChanges, "모으기 시작한 뒤에 알림이 넘쳤으면 아직 빠진 것이 있을 수 있다");

        File.Copy(store.FilePath, temp, overwrite: true);
        store.Replace(temp, 2, store.DeltaMark());
        Assert.False(store.MissedChanges);
    }
}
