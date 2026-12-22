using System.Text;
using Foldy.Core.Desktop;
using Foldy.Core.Downloads;
using Foldy.Core.Logs;
using Foldy.Core.Managed;
using Foldy.Core.Safety;

namespace Foldy.Core.Tests;

/// <summary>데이터베이스 로그와 글이 아닌 파일은 압축·이동·삭제하지 않는다 (사용자 2026-12-22).</summary>
public sealed class DataFileGuardTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 22, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Old = Now.AddDays(-200);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "foldy-guard-" + Guid.NewGuid().ToString("N"));

    public DataFileGuardTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Make(string rel, byte[] data)
    {
        var p = Path.Combine([_root, .. rel.Split('/')]);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        File.SetCreationTimeUtc(p, Old);
        File.SetLastWriteTimeUtc(p, Old);
        File.SetLastAccessTimeUtc(p, Old);
        return p;
    }

    private string Make(string rel, string text) => Make(rel, Encoding.UTF8.GetBytes(text));

    // Oracle 리두 로그의 머리(블록 0)와 비슷한 모양
    private static byte[] Redo()
    {
        var b = new byte[4096];
        b[1] = 0x22;
        b[21] = 0x02;
        return b;
    }

    private static LogFile Log(string path) => new(path, new FileInfo(path).Length, Old);

    [Theory]
    [InlineData(@"C:\app\me\oradata\ORCL\redo01.log")]
    [InlineData(@"D:\data\redo01.log")]
    [InlineData(@"D:\data\stby_redo04a.log")]
    [InlineData(@"D:\data\o1_mf_1_o220rtt9_.log")]
    [InlineData(@"C:\oracle\product\19.0.0\dbhome_1\install\make.log")]
    [InlineData(@"C:\app\me\diag\rdbms\orcl\orcl\trace\alert_orcl.log")]
    [InlineData(@"D:\oracle19c\anything.log")]
    [InlineData(@"C:\Tibero\tibero7\database\tibero\log001.log")]
    [InlineData(@"D:\Exchange Server\Mailbox\E0000000A1F.log")]
    [InlineData(@"D:\ese\edb00001.log")]
    [InlineData(@"D:\db2\NODE0000\S0000000.LOG")]
    [InlineData(@"D:\q\00000000000000000000.log")]
    [InlineData(@"D:\c\CommitLog-7-1700000000000.log")]
    [InlineData(@"D:\mq\db-1.log")]
    [InlineData(@"C:\Program Files\PostgreSQL\17\data\log\x.log")]
    public void Database_logs_are_never_candidates(string path) =>
        LogPlanner.IsCandidate(new LogFile(path, 100, Old), Now).Should().BeFalse();

    [Theory]
    [InlineData(@"D:\app\logs\server.log")]
    [InlineData(@"D:\app\logs\20261101.log")]
    [InlineData(@"C:\Users\hana\app\error.log")]
    [InlineData(@"D:\app\logs\catalog.log")]
    public void Ordinary_logs_are_still_candidates(string path) =>
        LogPlanner.IsCandidate(new LogFile(path, 100, Old), Now).Should().BeTrue();

    [Fact]
    public void Text_is_told_from_binary()
    {
        DataFileGuard.IsTextFile(Make("t/utf8.log", "시작했어요\r\n\terror\u001b[31m")).Should().BeTrue();
        DataFileGuard.IsTextFile(Make("t/cp949.log", [0xBD, 0xC3, 0xC0, 0xDB, 0x0D, 0x0A])).Should().BeTrue("CP949 한글");
        DataFileGuard.IsTextFile(Make("t/utf16.log", [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("설치 log\r\n")])).Should().BeTrue();
        DataFileGuard.IsTextFile(Make("t/binary.log", Redo())).Should().BeFalse();
        DataFileGuard.IsTextFile(Path.Combine(_root, "없음.log")).Should().BeFalse("확인할 수 없으면 만지지 않는다");

        // 앞은 글이고 끝만 글이 아닌 큰 파일
        DataFileGuard.IsTextFile(Make("t/tail.log", [.. Enumerable.Repeat((byte)'a', 300_000), 0])).Should().BeFalse();
    }

    [Fact]
    public void Log_cleanup_leaves_binary_logs_and_logs_beside_a_database()
    {
        var text = Make("app/server.log", "hello");
        var binary = Make("app/custom-name.log", Redo());
        var beside = Make("db/notes.log", "text beside a datafile");
        Make("db/users01.dbf", Redo());
        var below = Make("pg/log/server.log", "text");
        Make("pg/PG_VERSION", "17");
        var hsql = Make("h/app.log", "INSERT INTO T VALUES(1)");
        Make("h/app.script", "");
        Make("h/app.properties", "");

        var kept = new List<LogFile>();
        var groups = LogPlanner.Plan([Log(text), Log(binary), Log(beside), Log(below), Log(hsql)], Now, kept);
        groups.SelectMany(g => g.Files).Select(f => f.Path).Should().Equal(text);
        kept.Select(f => f.Path).Should().BeEquivalentTo([binary, beside, below, hsql]);
    }

    [Fact]
    public void Archiver_checks_the_whole_file_again_and_does_not_add_binary_logs()
    {
        // 앞·가운데·끝 표본을 비껴간 곳에만 0이 있는 파일
        var data = Enumerable.Repeat((byte)'a', 1_000_000).ToArray();
        data[200_000] = 0;
        var sneaky = Make("app/sneaky.log", data);
        var redo = Make("app/redo01.log", "even if it looks like text");
        DataFileGuard.IsTextFile(sneaky).Should().BeTrue("표본만으로는 못 찾는다");

        var g = new LogGroup(Path.GetDirectoryName(sneaky)!, "2026-06", [Log(sneaky), Log(redo)]);
        var r = LogArchiver.Archive(g, CancellationToken.None);
        r.Archived.Should().BeEmpty();
        r.Skipped.Select(s => s.Path).Should().BeEquivalentTo([sneaky, redo]);
        File.Exists(g.ZipPath).Should().BeFalse();
        File.ReadAllBytes(sneaky).Should().Equal(data);
    }

    [Fact]
    public void Desktop_downloads_and_managed_folders_leave_database_files_alone()
    {
        Make("d/a.txt", "a");
        Make("d/redo01.log", Redo());
        Make("d/mine.log", Redo());
        Make("d/users01.dbf", Redo());
        var d = Path.Combine(_root, "d");

        DesktopTidy.Plan(d, Path.Combine(_root, "archive"), Now.AddYears(1)).Select(m => Path.GetFileName(m.Src)).Should().Equal("a.txt");
        DownloadsPlanner.Plan(d, _ => null, Now.AddYears(1), findDuplicates: true).Select(i => Path.GetFileName(i.Path)).Should().Equal("a.txt");
        ManagedFolders.Suggest(d, FolderMethod.ByDate, Now).Should().BeEmpty("리두 로그가 있는 폴더는 통째로 둔다");
        File.Delete(Path.Combine(d, "redo01.log"));
        ManagedFolders.Suggest(d, FolderMethod.ByDate, Now).SelectMany(s => s.Moves).Select(m => Path.GetFileName(m.Src)).Should().Equal("a.txt");
    }

    [Fact]
    public void Folders_with_a_database_inside_are_found()
    {
        Make("temp/x/deep/system01.dbf", Redo());
        Make("plain/x/a.txt", "a");
        Make("dump/exp.dmp", "EXPORT:V19.00.00");
        DataFileGuard.DatabaseInside(Path.Combine(_root, "temp")).Should().BeTrue();
        DataFileGuard.DatabaseInside(Path.Combine(_root, "dump")).Should().BeTrue("Oracle 백업");
        DataFileGuard.DatabaseInside(Path.Combine(_root, "plain")).Should().BeFalse();
        DataFileGuard.HasLiveDatabase(["CURRENT", "MANIFEST-000001", "000003.log"]).Should().BeTrue("LevelDB·RocksDB");
        DataFileGuard.HasLiveDatabase(["a.dbf", "a.shp"]).Should().BeFalse("지도 자료 폴더 전체를 막지는 않는다");
    }

    [Fact]
    public void Only_real_windows_dumps_count_as_crash_dumps()
    {
        DataFileGuard.IsWindowsCrashDump(Make("c/app.dmp", "MDMP\u0001\u0002\u0003\u0004")).Should().BeTrue();
        DataFileGuard.IsWindowsCrashDump(Make("c/memory.dmp", "PAGEDU64....")).Should().BeTrue();
        DataFileGuard.IsWindowsCrashDump(Make("c/expdat.dmp", "\u0003\u0001EXPORT:V19.00.00")).Should().BeFalse();
        DataFileGuard.IsWindowsCrashDump(Path.Combine(_root, "none.dmp")).Should().BeFalse();
    }
}
