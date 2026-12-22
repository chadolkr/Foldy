using System.Text.RegularExpressions;

namespace Foldy.Core.Safety;

/// <summary>
/// 정리 기능이 절대 만지면 안 되는 파일을 가려낸다 (사용자 2026-12-22: "Oracle은 .log 파일이 아주 중요하다. 절대 압축하거나 지우거나
/// 옮기면 안된다", "텍스트 파일이 아니면 절대 지우지 말자"). 데이터베이스의 리두·트랜잭션 로그는 이름이 .log여도 기록이 아니라 데이터다.
/// 세 겹으로 본다: (1) 데이터베이스 폴더·파일 이름, (2) 옆에 있는 데이터베이스 파일, (3) 내용이 글인가.
/// 확실하지 않으면(열 수 없음, 내려받지 않은 클라우드 파일) 만지지 않는 쪽으로 답한다.
/// </summary>
public static partial class DataFileGuard
{
    private const int SampleBytes = 64 * 1024;
    private const int MaxInside = 50_000;

    // 내려받지 않은 클라우드 파일: Offline, RecallOnOpen, RecallOnDataAccess. 읽으면 내려받기가 시작되므로 열지 않는다
    private const FileAttributes CloudOnly = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    /// <summary>데이터베이스가 데이터를 두는 폴더 이름. 사용자가 만든 폴더와 겹칠 일이 거의 없는 것만.</summary>
    private static readonly HashSet<string> DataFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "oradata", "oraclexe", "oradiag", "orainventory", "fast_recovery_area", "flash_recovery_area", "onlinelog", "archivelog", "tbdata",
        "adump", "bdump", "cdump", "udump",
    };

    /// <summary>제품 이름 폴더 (뒤에 버전이 붙어도 됨: "PostgreSQL 17", "oracle19c"). 로그 정리에서만 본다.</summary>
    [GeneratedRegex(@"^(oracle|tibero|altibase|cubrid|mysql|mariadb|postgres|postgresql|pgsql|mongodb|cassandra|kafka|zookeeper|activemq|rabbitmq|redis|db2|sqllib|sybase|sql anywhere|informix|firebird|interbase|derby|hsqldb|neo4j|influxdb|couchbase|couchdb|clickhouse|elasticsearch|opensearch|hbase|hadoop|sap|hana|ntds|exchange server|microsoft sql server|dbhome|mssql)([\s._-]*v?\d.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProductFolder();

    /// <summary>
    /// 데이터베이스가 쓰는 .log 이름: Oracle 리두(redo01.log, o1_mf_…)·보관 로그·경고 로그, Tibero(log001.log), ESE(edb.log, E00….log, res1.log),
    /// Db2(S0000000.LOG), Kafka(숫자 20자리), Cassandra(CommitLog-…), ActiveMQ(db-1.log). 이름에 안 걸려도 내용이 글이 아니면 따로 막는다.
    /// </summary>
    [GeneratedRegex(@"^(o1_mf_.*|(.*[_.\-])?redo[_\-]?\d*[a-z]?([_.\-].*)?|(stdby|standby|srl|arch|archive)[_\-]?\d.*|alert_.*|listener(_.*)?|sqlnet|log\d{3}|edb[0-9a-f]*|edbtmp|e\d\d([0-9a-f]{5,8}|tmp)?|res[12]|s\d{7}|\d{20}|commitlog-.*|db-\d+|ib_logfile\d*)\.log$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DatabaseLogName();

    private static readonly HashSet<string> DataExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".dbf", ".mdf", ".ndf", ".ldf", ".ibd", ".myd", ".myi", ".edb", ".fdb", ".jdb", ".dtf",
    };

    /// <summary>켜면 바로 쓰는 데이터베이스가 이 폴더에 산다는 확실한 표시.</summary>
    [GeneratedRegex(@"^(ibdata\d+|ib_logfile\d+|pg_version|wiredtiger|mongod\.lock|log\.ctrl|sqlogctl\.lfh.*|__db\.\d{3}|edb\.chk|control\d+\.ctl|o1_mf_.*|(system|sysaux|undotbs|undo)\d*\.dbf|redo\d+[a-z]?\.log|commitlog-.*\.log|kahadb|db\.redo)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LiveMarker();

    /// <summary>데이터베이스 데이터 폴더이거나 그 안인가 (이름만 본다).</summary>
    public static bool InDataFolder(string path) => Segments(path).Any(DataFolders.Contains) || EnvironmentRoots.Value.Any(r => IsUnder(path, r));

    /// <summary>데이터베이스 제품 폴더 안인가 (로그 정리용: 글로 된 경고·수신 로그까지 통째로 둔다).</summary>
    public static bool InDatabaseFolder(string path) => InDataFolder(path) || ProductSegments(path).Any(s => ProductFolder().IsMatch(s));

    /// <summary>이름으로 아는 데이터베이스 파일 (redo01.log, users01.dbf, control01.ctl …).</summary>
    public static bool IsDatabaseFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && DatabaseLogName().IsMatch(name)) || DataExtensions.Contains(Path.GetExtension(name)) || LiveMarker().IsMatch(name);
    }

    /// <summary>폴더 목록에 살아 있는 데이터베이스의 표시가 있는가.</summary>
    public static bool HasLiveDatabase(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        bool current = false, manifest = false, index = false, timeIndex = false;
        foreach (var n in names)
        {
            if (LiveMarker().IsMatch(n))
            {
                return true;
            }

            current |= n.Equals("CURRENT", StringComparison.OrdinalIgnoreCase);
            manifest |= n.StartsWith("MANIFEST-", StringComparison.OrdinalIgnoreCase);
            index |= n.EndsWith(".index", StringComparison.OrdinalIgnoreCase);
            timeIndex |= n.EndsWith(".timeindex", StringComparison.OrdinalIgnoreCase);
        }

        return (current && manifest) || (index && timeIndex); // LevelDB·RocksDB, Kafka
    }

    /// <summary>통째로 정리하면 안 되는 데이터베이스 폴더인가 (이름 또는 바로 안의 표시).</summary>
    public static bool IsDatabaseRoot(string folder) => InDataFolder(folder) || (Names(folder) is { } names && HasLiveDatabase(names));

    /// <summary>
    /// 이 폴더의 로그를 통째로 둬야 하는가: 데이터베이스 폴더 안이거나, 같은 폴더에 데이터베이스 파일이 있거나, 위 두 단계 폴더가 데이터베이스 폴더.
    /// 목록을 읽을 수 없으면 둔다.
    /// </summary>
    public static bool KeepsLogsOf(string folder)
    {
        if (InDatabaseFolder(folder) || Names(folder) is not { } names)
        {
            return true;
        }

        if (HasLiveDatabase(names) || names.Any(n => IsDatabaseFileName(n) || n.EndsWith(".ora", StringComparison.OrdinalIgnoreCase)) || HasHsqldb(names))
        {
            return true;
        }

        var up = Directory.GetParent(Path.TrimEndingDirectorySeparator(folder));
        for (var i = 0; i < 2 && up?.Parent is not null; i++, up = up.Parent)
        {
            if (Names(up.FullName) is { } above && HasLiveDatabase(above))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 정리 기능이 이 파일을 옮기거나 지우면 안 되는가: 데이터베이스 파일 이름이거나, .log인데 데이터베이스 폴더 안이거나 글이 아니다.
    /// .log일 때만 내용을 조금 읽는다.
    /// </summary>
    public static bool MustNotTouch(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (InDataFolder(path) || IsDatabaseFileName(NameOf(path)))
        {
            return true;
        }

        return path.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && (InDatabaseFolder(path) || !IsTextFile(path));
    }

    /// <summary>
    /// 폴더 안(하위 폴더까지)에 데이터베이스 파일이 있는가. 폴더를 통째로 옮기거나 휴지통으로 보내기 전에 본다.
    /// 다 볼 수 없을 만큼 많으면 확실하지 않으므로 있다고 답한다.
    /// </summary>
    public static bool DatabaseInside(string folder, CancellationToken ct = default)
    {
        if (IsDatabaseRoot(folder))
        {
            return true;
        }

        try
        {
            var n = 0;
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var f in Directory.EnumerateFiles(folder, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                if (++n > MaxInside || IsDatabaseFileName(Path.GetFileName(f))
                    || (f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && MustNotTouch(f))
                    || (f.EndsWith(".dmp", StringComparison.OrdinalIgnoreCase) && !IsWindowsCrashDump(f)))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Windows 충돌 덤프인가 (머리글 MDMP, PAGEDUMP, PAGEDU64). Oracle 백업(exp·expdp)도 .dmp라서 이름만 보고 지우자고 하면 안 된다.
    /// 읽을 수 없으면 아니라고 답한다.
    /// </summary>
    public static bool IsWindowsCrashDump(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & CloudOnly) != 0)
            {
                return false;
            }

            using var s = Open(path);
            Span<byte> head = stackalloc byte[8];
            var n = s.ReadAtLeast(head, 8, throwOnEndOfStream: false);
            return n == 8 && (head.StartsWith("MDMP"u8) || head.SequenceEqual("PAGEDUMP"u8) || head.SequenceEqual("PAGEDU64"u8));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>내용이 글인가 (앞·가운데·끝을 조금씩 읽는다). 열 수 없거나 내려받지 않은 클라우드 파일이면 아니라고 답한다.</summary>
    public static bool IsTextFile(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & CloudOnly) != 0)
            {
                return false;
            }

            using var s = Open(path);
            return IsText(s, whole: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 글인가: 글에 나올 수 없는 제어 문자(특히 0)가 하나도 없어야 한다. UTF-8·CP949 같은 글자는 그대로 글이고,
    /// 두 바이트 글(UTF-16)은 맨 앞에 표시(BOM)가 있을 때만 글로 본다.
    /// </summary>
    /// <param name="whole">처음부터 끝까지 읽는다 (압축하기 직전).</param>
    public static bool IsText(Stream s, bool whole)
    {
        ArgumentNullException.ThrowIfNull(s);
        s.Position = 0;
        var buf = new byte[SampleBytes + 2]; // 짝을 맞추느라 한 칸 앞에서 읽어도 맨 끝까지 닿게
        var n = s.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false);
        if (n >= 4 && buf[0] == 0xFF && buf[1] == 0xFE && buf[2] == 0 && buf[3] == 0)
        {
            return false; // UTF-32: 로그에 쓰는 일이 없다
        }

        var wide = n >= 2 && ((buf[0] == 0xFF && buf[1] == 0xFE) || (buf[0] == 0xFE && buf[1] == 0xFF));
        var bigEndian = wide && buf[0] == 0xFE;
        if (wide && s.Length % 2 != 0)
        {
            return false;
        }

        if (!Clean(buf.AsSpan(0, n), wide, bigEndian))
        {
            return false;
        }

        if (whole)
        {
            while ((n = s.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false)) > 0)
            {
                if (!Clean(buf.AsSpan(0, n), wide, bigEndian))
                {
                    return false;
                }
            }

            return true;
        }

        foreach (var at in new[] { s.Length / 2, s.Length - SampleBytes })
        {
            if (at < SampleBytes)
            {
                continue;
            }

            s.Position = at & ~1L; // 두 바이트 글의 짝을 맞춘다
            n = s.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false);
            if (!Clean(buf.AsSpan(0, n), wide, bigEndian))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Clean(ReadOnlySpan<byte> b, bool wide, bool bigEndian)
    {
        if (!wide)
        {
            foreach (var c in b)
            {
                if (!Allowed(c))
                {
                    return false;
                }
            }

            return true;
        }

        for (var i = 0; i + 1 < b.Length; i += 2)
        {
            if (!Allowed(bigEndian ? (b[i] << 8) | b[i + 1] : b[i] | (b[i + 1] << 8)))
            {
                return false;
            }
        }

        return true;
    }

    // 탭·줄 바꿈·쪽 넘김·색 표시(ESC)·옛 파일 끝 표시(0x1A)·지움(0x08)은 글 로그에도 나온다
    private static bool Allowed(int c) => c is >= 0x20 and not 0x7F or (>= 0x08 and <= 0x0D) or 0x1A or 0x1B;

    private static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    // HSQLDB의 .log는 글(SQL)이지만 아직 저장하지 않은 데이터다: 같은 이름의 .script가 옆에 있다
    private static bool HasHsqldb(IReadOnlyCollection<string> names) =>
        names.Any(n => n.EndsWith(".script", StringComparison.OrdinalIgnoreCase)
            && names.Contains(Path.ChangeExtension(n, ".properties"), StringComparer.OrdinalIgnoreCase));

    private static List<string>? Names(string folder)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(folder).Select(e => Path.GetFileName(e)).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>환경 변수가 가리키는 데이터베이스 폴더 (드라이브 맨 위를 가리키면 쓰지 않는다).</summary>
    private static readonly Lazy<IReadOnlyList<string>> EnvironmentRoots = new(() =>
        new[] { "ORACLE_HOME", "ORACLE_BASE", "TB_HOME", "ALTIBASE_HOME", "CUBRID_DATABASES", "PGDATA" }
            .Select(Environment.GetEnvironmentVariable)
            .Where(v => !string.IsNullOrWhiteSpace(v) && Segments(v).Any())
            .Select(v => Flat(v!))
            .ToList());

    private static bool IsUnder(string path, string root)
    {
        var p = Flat(path);
        return p.StartsWith(root, StringComparison.OrdinalIgnoreCase) && (p.Length == root.Length || p[root.Length] == '\\');
    }

    private static string Flat(string p) => p.Trim().Replace('/', '\\').TrimEnd('\\');

    private static string NameOf(string p) => p[(p.LastIndexOfAny(['\\', '/']) + 1)..];

    // C:\Users\hana 처럼 사용자 이름이 제품 이름과 같을 수 있다: 사용자 이름은 보지 않는다
    private static IEnumerable<string> ProductSegments(string path)
    {
        var s = Segments(path).ToList();
        return s.Count > 1 && s[0].Equals("Users", StringComparison.OrdinalIgnoreCase) ? s.Skip(2) : s;
    }

    private static IEnumerable<string> Segments(string path) =>
        path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).Where(s => !(s.Length == 2 && s[1] == ':'));
}
