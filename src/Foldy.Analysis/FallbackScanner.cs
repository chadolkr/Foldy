using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;

namespace Foldy.Analysis;

/// <summary>분석 진행률. Fraction은 0~1.</summary>
public sealed record AnalysisProgress(double Fraction, string Message);

/// <summary>번들 SQLite(SQLitePCLRaw e_sqlite3) 초기화.</summary>
public static class AnalysisSqlite
{
    private static int _init;

    public static void EnsureInitialized()
    {
        if (Interlocked.Exchange(ref _init, 1) == 0)
        {
            SQLitePCL.Batteries_V2.Init();
        }
    }

    /// <summary>스냅샷을 읽기 전용(mode=ro)으로 연다. 스냅샷은 만든 뒤 바뀌지 않으므로 풀링하지 않는다.</summary>
    public static SqliteConnection OpenReadOnly(string path)
    {
        EnsureInitialized();
        var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        var c = new SqliteConnection(cs);
        c.Open();
        return c;
    }
}

/// <summary>
/// 서비스(MFT 색인)가 없는 드라이브(USB, 네트워크, FAT/exFAT)나 서비스가 꺼져 있을 때 C#이 직접 열거해
/// 같은 스키마의 DB를 %LOCALAPPDATA%\Foldy\Analysis\에 만든다 (설계서 7.3).
/// 드라이브 종류에 맞춰 여러 폴더를 같이 읽는다(<see cref="WidthFor"/>). 일꾼 스레드는 낮은 우선순위에 디스크 순서 맨 뒤(백그라운드 모드)라
/// 사용자 작업을 방해하지 않는다. 심볼릭 링크·정션은 따라가지 않는다.
/// </summary>
public static partial class FallbackScanner
{
    /// <summary>할당 단위를 모를 때 쓰는 클러스터 크기.</summary>
    public const long DefaultCluster = 4096;

    /// <param name="expectedFiles">지난번 분석의 파일 수 (모르면 0). 알면 "지난번 기준 약 40%"처럼 진행률을 보인다.</param>
    public static Task<(string Path, SnapshotStats Stats)> ScanAsync(
        string root, string outDirectory, CleanupRules rules, IProgress<AnalysisProgress>? progress, CancellationToken ct, long expectedFiles = 0)
    {
        ArgumentNullException.ThrowIfNull(root);
        var tcs = new TaskCompletionSource<(string, SnapshotStats)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t = new Thread(() =>
        {
            try
            {
                var input = Enumerate(root, progress, ct, expectedFiles);
                tcs.TrySetResult(SnapshotBuilder.BuildIntoDirectory(input, outDirectory, AnalysisPaths.VolumeKey(root), rules, progress, ct));
            }
            catch (OperationCanceledException oce)
            {
                tcs.TrySetCanceled(oce.CancellationToken);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
            Name = "Foldy analysis scan",
        };
        t.Start();
        return tcs.Task;
    }

    /// <summary>
    /// 폴더를 직접 읽는 일꾼 수 (사용자 2026-12-08 "병렬로 분석하는 거지?"). 모아 두기(SlowCrawler)와 같은 기준:
    /// 이 PC의 디스크는 CPU 수까지 8개, USB·SD는 4개(2026-11-24 SD 카드 1개 9.7초 → 4개 4.5초), 네트워크는 응답을 기다리는 시간이 길어 8개.
    /// 폴더 하나만 고르면 그 아래만 읽으므로 같은 기준이다. 시험에서 바꾼다.
    /// </summary>
    internal static Func<string, int> WidthFor { get; set; } = DefaultWidth;

    private static int DefaultWidth(string root)
    {
        try
        {
            var drive = Path.GetPathRoot(Path.GetFullPath(root));
            if (string.IsNullOrEmpty(drive) || drive.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return 8; // UNC: 네트워크
            }

            return new DriveInfo(drive).DriveType switch
            {
                DriveType.Network => 8,
                DriveType.Removable => 4,
                _ => Math.Clamp(Environment.ProcessorCount, 2, 8),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return 4;
        }
    }

    /// <summary>
    /// 폴더를 여러 일꾼이 같이 열거한다(<see cref="WidthFor"/>). 권한 없는 폴더는 건너뛴다.
    /// 일꾼은 폴더 하나를 읽은 뒤 결과를 한꺼번에 붙이므로, 부모 폴더는 늘 자식보다 먼저 목록에 들어간다.
    /// </summary>
    public static SnapshotInput Enumerate(string root, IProgress<AnalysisProgress>? progress, CancellationToken ct, long expectedFiles = 0)
    {
        ArgumentNullException.ThrowIfNull(root);
        var info = new DirectoryInfo(root);
        if (!info.Exists)
        {
            throw new DirectoryNotFoundException(root);
        }

        var rootPath = info.FullName;
        var input = new SnapshotInput { RootPath = rootPath, Volume = AnalysisPaths.VolumeOf(rootPath), StartedAt = DateTime.UtcNow.ToFileTimeUtc() };
        input.Dirs.Add(new InputDir(1, -1, rootPath, SafeTime(info), (int)FileAttributes.Directory));
        var opts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = 0,
            ReturnSpecialDirectories = false,
        };
        long nextId = 2;
        var cluster = ClusterSizeOf(rootPath); // FAT/exFAT는 32KB~128KB 단위가 흔하다: 4KB로 셈하면 차지하는 공간이 작게 보인다
        var started = Environment.TickCount64;
        var lastReport = started;
        var gate = new object();
        var pending = new Stack<(DirectoryInfo Dir, int Index)>(); // 깊이 우선: 읽을 폴더가 너무 많이 쌓이지 않게
        pending.Push((info, 0));
        var active = 0;
        Exception? failure = null;

        void Work()
        {
            while (true)
            {
                (DirectoryInfo Dir, int Index) job;
                lock (gate)
                {
                    while (pending.Count == 0 && active > 0 && failure is null && !ct.IsCancellationRequested)
                    {
                        Monitor.Wait(gate, 200);
                    }

                    if (pending.Count == 0 || failure is not null || ct.IsCancellationRequested)
                    {
                        Monitor.PulseAll(gate);
                        return;
                    }

                    job = pending.Pop();
                    active++;
                }

                var dirs = new List<(DirectoryInfo Dir, InputDir Row, bool Descend)>();
                var files = new List<(string Name, long Size, long Time, int Attrs)>();
                try
                {
                    foreach (var fsi in job.Dir.EnumerateFileSystemInfos("*", opts))
                    {
                        var attrs = fsi.Attributes;
                        if ((attrs & FileAttributes.Directory) != 0)
                        {
                            var d = (DirectoryInfo)fsi;
                            // 클라우드 파일 폴더(회사 클라우드 드라이브·OneDrive)도 재분석 지점이지만 링크가 아니라 진짜 폴더라 들어간다 (2026-11-23 K: 분석이 0개였다)
                            var descend = (attrs & FileAttributes.ReparsePoint) == 0 || !IsLink(d);
                            dirs.Add((d, new InputDir(0, job.Index, fsi.Name, SafeTime(fsi), (int)attrs), descend));
                        }
                        else
                        {
                            files.Add((fsi.Name, ((FileInfo)fsi).Length, SafeTime(fsi), (int)attrs));
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    // 못 여는 폴더, 열거 중에 사라진 폴더 등: 지금까지 읽은 것만 둔다.
                }
                catch (Exception ex)
                {
                    lock (gate)
                    {
                        failure ??= ex;
                        active--;
                        Monitor.PulseAll(gate);
                    }

                    return;
                }

                lock (gate)
                {
                    foreach (var (dir, row, descend) in dirs)
                    {
                        var child = input.Dirs.Count;
                        input.Dirs.Add(row with { Id = nextId++ });
                        if (descend)
                        {
                            pending.Push((dir, child));
                        }
                    }

                    foreach (var (name, size, time, attrs) in files)
                    {
                        // 온라인에만 있는 파일(OneDrive)은 이 PC의 공간을 차지하지 않는다
                        var alloc = (attrs & OnlineOnly) != 0 ? 0 : (size + cluster - 1) / cluster * cluster;
                        input.Files.Add(new InputFile(nextId++, job.Index, name, size, alloc, time, attrs));
                    }

                    active--;
                    Monitor.PulseAll(gate);
                    var now = Environment.TickCount64;
                    if (now - lastReport > 250)
                    {
                        lastReport = now;
                        progress?.Report(ReadingProgress(input.Dirs.Count, input.Files.Count, expectedFiles, TimeSpan.FromMilliseconds(now - started)));
                    }
                }
            }
        }

        var width = Math.Clamp(WidthFor(rootPath), 1, 16);
        var helpers = new Thread[width - 1];
        for (var i = 0; i < helpers.Length; i++)
        {
            helpers[i] = new Thread(() => GiveWay(Work)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Foldy analysis scan" };
            helpers[i].Start();
        }

        GiveWay(Work);
        foreach (var t in helpers)
        {
            t.Join();
        }

        ct.ThrowIfCancellationRequested();
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }

        progress?.Report(new AnalysisProgress(0.5, $"파일 {input.Files.Count:N0}개를 읽었습니다"));
        return input;
    }

    /// <summary>
    /// 다른 프로그램에 비켜 주며 읽기 (Windows 스레드 백그라운드 모드: 디스크 순서를 맨 뒤로, CPU 순서는 원래대로).
    /// 모아 두기(Foldy.Core GiveWay)와 같다. 아무도 안 쓰면 빠르고, 누가 같은 드라이브를 쓰면 저절로 물러난다.
    /// </summary>
    private static void GiveWay(Action read)
    {
        var on = false;
        if (OperatingSystem.IsWindows())
        {
            var cpu = GetThreadPriority(GetCurrentThread());
            on = SetThreadPriority(GetCurrentThread(), ThreadModeBackgroundBegin);
            if (on)
            {
                SetThreadPriority(GetCurrentThread(), cpu);
            }
        }

        try
        {
            read();
        }
        finally
        {
            if (on)
            {
                SetThreadPriority(GetCurrentThread(), ThreadModeBackgroundEnd);
            }
        }
    }

    private const int ThreadModeBackgroundBegin = 0x10000;
    private const int ThreadModeBackgroundEnd = 0x20000;

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentThread();

    [LibraryImport("kernel32.dll")]
    private static partial int GetThreadPriority(nint thread);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetThreadPriority(nint thread, int priority);

    /// <summary>
    /// 폴더를 직접 읽는 동안의 안내. 지난번 파일 수를 알면 그 기준으로 진행률(5~50%)을, 모르면 읽은 수와 지난 시간만 보인다
    /// (느린 드라이브에서 "폴더 읽는 중"만 오래 떠 있으면 멈춘 것처럼 보인다).
    /// </summary>
    internal static AnalysisProgress ReadingProgress(int dirs, int files, long expectedFiles, TimeSpan elapsed)
    {
        var took = elapsed < TimeSpan.FromMinutes(1) ? $"{Math.Max(0, (int)elapsed.TotalSeconds)}초" : $"{(int)elapsed.TotalMinutes}분";
        if (expectedFiles > 0)
        {
            var part = Math.Clamp((double)files / expectedFiles, 0, 0.99);
            return new AnalysisProgress(0.05 + (0.45 * part), $"폴더 읽는 중… 파일 {files:N0}개 (지난번 기준 약 {(int)(part * 100)}%, {took} 지남)");
        }

        return new AnalysisProgress(0.05, $"폴더 읽는 중… 폴더 {dirs:N0}개, 파일 {files:N0}개 ({took} 지남)");
    }

    /// <summary>드라이브의 할당 단위(클러스터) 크기. 모르면 <see cref="DefaultCluster"/>. 네트워크 드라이브는 서버가 알려 준 값.</summary>
    public static long ClusterSizeOf(string path)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(path))
        {
            return DefaultCluster;
        }

        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(root))
            {
                return DefaultCluster;
            }

            if (!root.EndsWith('\\'))
            {
                root += "\\";
            }

            if (GetDiskFreeSpaceW(root, out var spc, out var bps, out _, out _) && spc > 0 && bps > 0)
            {
                var c = (long)spc * bps;
                return c is >= 512 and <= 64L * 1024 * 1024 ? c : DefaultCluster;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException)
        {
        }

        return DefaultCluster;
    }

    /// <summary>정션·심볼릭 링크인가. 알 수 없으면 링크로 보고 들어가지 않는다.</summary>
    // OFFLINE | RECALL_ON_OPEN | RECALL_ON_DATA_ACCESS (Foldy.Core CloudFiles와 같은 값. 이 프로젝트는 Core를 참조하지 않는다)
    private const int OnlineOnly = 0x1000 | 0x4_0000 | 0x40_0000;

    private static bool IsLink(DirectoryInfo d)
    {
        try
        {
            return d.LinkTarget is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return true;
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDiskFreeSpaceW(string rootPathName, out uint sectorsPerCluster, out uint bytesPerSector, out uint numberOfFreeClusters, out uint totalNumberOfClusters);

    private static long SafeTime(FileSystemInfo f)
    {
        try
        {
            var t = f.LastWriteTimeUtc;
            return t.Year < 1602 ? 0 : t.ToFileTimeUtc();
        }
        catch (ArgumentOutOfRangeException)
        {
            return 0;
        }
    }
}
