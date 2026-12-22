using System.IO.Enumeration;
using Foldy.Core.Localization;

namespace Foldy.Core.Cleanup;

/// <summary>지워도 되는 폴더 한 종류: 이름, 그 폴더가 맞는지 확인하는 방법, 왜 지워도 되는지.</summary>
/// <param name="Name">폴더 이름 (대소문자 무시).</param>
/// <param name="Why">사용자에게 보여 줄 한 줄 (다시 만드는 방법).</param>
/// <param name="Markers">옆(같은 부모 폴더)에 이 중 하나가 있어야 맞다고 본다 (파일 또는 폴더 이름, 예: Unity의 ProjectSettings 폴더). 비면 이름만으로.</param>
/// <param name="Inside">그 폴더 안에 이 파일(또는 폴더)이 있어야 맞다고 본다 (예: .venv의 pyvenv.cfg, Unity Library의 ArtifactDB). null이면 보지 않는다.</param>
/// <param name="CanRebuild">다시 만들 수 있나. 아니면(.git) 기본으로 고르지 않고 경고한다.</param>
public sealed record RebuildableKind(string Name, string Why, IReadOnlyList<string> Markers, string? Inside = null, bool CanRebuild = true);

/// <summary>찾은 폴더 하나.</summary>
/// <param name="Path">폴더 전체 경로.</param>
/// <param name="Kind">종류.</param>
/// <param name="Size">크기 (바이트, 모르면 -1).</param>
/// <param name="LastWriteUtc">마지막으로 바뀐 때 (.git은 그 안의 index·HEAD 기준).</param>
/// <param name="Selected">기본으로 고르나.</param>
/// <param name="Warning">빨간 글씨로 보여 줄 경고 (없으면 null).</param>
public sealed record RebuildableFolder(string Path, RebuildableKind Kind, long Size, DateTime LastWriteUtc, bool Selected, string? Warning);

/// <summary>
/// 개발 찌꺼기 폴더 찾기 (npkill·kondo처럼, 2026-11-21 사용자 피드백 "백업 폴더의 .git·__history를 정리하고 싶다").
/// <list type="bullet">
/// <item>사용자가 고른 폴더 안에서만 찾는다. 찾은 폴더 안으로는 더 들어가지 않는다(node_modules 안의 node_modules).</item>
/// <item>프로젝트 파일이 옆에 있을 때만 그 이름을 찌꺼기로 본다(예: package.json 옆의 node_modules, .csproj 옆의 bin·obj). 그냥 "build"라는 이름의 폴더는 건드리지 않는다.</item>
/// <item>.git은 다시 만들 수 없으니 기본으로 고르지 않고, 최근에 바뀐 .git은 빨간 경고를 붙인다.</item>
/// <item>지우기는 이 클래스가 하지 않는다: 앱이 휴지통으로 보낸다(되살릴 수 있음).</item>
/// </list>
/// </summary>
public static class RebuildableFolders
{
    private static readonly string[] DotNet = ["*.csproj", "*.vbproj", "*.fsproj", "*.sln", "*.slnx"];
    private static readonly string[] Js = ["package.json"];
    private static readonly string[] Gradle = ["build.gradle", "build.gradle.kts", "settings.gradle", "settings.gradle.kts"];
    private static readonly string[] Unreal = ["*.uproject"];

    private static RebuildableKind K(string name, string why, IReadOnlyList<string> markers, string? inside = null) => new(name, why, markers, inside);

    /// <summary>
    /// 기본 종류 (이름 순서는 화면에 보이는 순서). 1.10.0(2026-11-24 사용자 "안전한 것만 적용하자")에 더한 것은
    /// 그 도구가 스스로 다시 만든다고 문서에 적힌 폴더만, 그 도구의 프로젝트 파일이 옆에 있을 때만 찾는다
    /// (kondo·npkill이 지우는 목록과 같거나 더 좁게: Unreal Saved·Binaries, Composer vendor, Godot .godot 등 애매한 것은 뺐다).
    /// </summary>
    public static readonly IReadOnlyList<RebuildableKind> Defaults =
    [
        K("node_modules", Loc.T("rb.npm"), Js),
        K("bin", Loc.T("rb.dotnet"), DotNet),
        K("obj", Loc.T("rb.dotnet"), DotNet),
        K("target", Loc.T("rb.rustJava"), ["Cargo.toml", "pom.xml", "build.sbt"]),
        K("__pycache__", Loc.T("rb.pycache"), []),
        K(".venv", Loc.T("rb.venv"), [], "pyvenv.cfg"),
        K("venv", Loc.T("rb.venv"), [], "pyvenv.cfg"),
        K("dist", Loc.T("rb.build"), ["package.json", "pyproject.toml", "setup.py"]),
        K("build", Loc.T("rb.build"), ["package.json", "build.gradle", "build.gradle.kts", "CMakeLists.txt", "pyproject.toml", "setup.py", "pubspec.yaml"]),
        K(".gradle", Loc.T("rb.gradle"), Gradle),

        // 1.10.0: 웹 프레임워크·파이썬 도구 캐시 (폴더 분석 규칙에는 있었는데 여기 없던 것). .vs는 중단점·책갈피가 들어 있어 뺐다
        K(".next", Loc.T("rb.jsCache"), Js),
        K(".nuxt", Loc.T("rb.jsCache"), Js),
        K(".svelte-kit", Loc.T("rb.jsCache"), Js),
        K(".angular", Loc.T("rb.jsCache"), Js),
        K(".parcel-cache", Loc.T("rb.jsCache"), Js),
        K(".turbo", Loc.T("rb.jsCache"), ["package.json", "turbo.json"]),
        K(".pytest_cache", Loc.T("rb.pyTool"), []),
        K(".mypy_cache", Loc.T("rb.pyTool"), []),
        K(".ruff_cache", Loc.T("rb.pyTool"), []),
        K(".tox", Loc.T("rb.pyTest"), ["tox.ini", "pyproject.toml", "setup.cfg"]),
        K(".nox", Loc.T("rb.pyTest"), ["noxfile.py"]),

        // 1.10.0: 게임 엔진 (다시 열 때 처음 한 번 오래 걸린다)
        K("Library", Loc.T("rb.unity"), ["ProjectSettings"], "ArtifactDB"),
        K("Intermediate", Loc.T("rb.unreal"), Unreal),
        K("DerivedDataCache", Loc.T("rb.unreal"), Unreal),

        // 1.10.0: 다른 언어·빌드 도구의 빌드 출력
        K(".dart_tool", Loc.T("rb.dart"), ["pubspec.yaml"]),
        K("cmake-build-debug", Loc.T("rb.build"), ["CMakeLists.txt"]),
        K("cmake-build-release", Loc.T("rb.build"), ["CMakeLists.txt"]),
        K(".cxx", Loc.T("rb.build"), Gradle),
        K(".stack-work", Loc.T("rb.build"), ["stack.yaml"]),
        K("dist-newstyle", Loc.T("rb.build"), ["cabal.project", "*.cabal"]),
        K("_build", Loc.T("rb.build"), ["mix.exs"]),
        K(".build", Loc.T("rb.build"), ["Package.swift"]),
        K(".zig-cache", Loc.T("rb.build"), ["build.zig"]),
        K("zig-cache", Loc.T("rb.build"), ["build.zig"]),
        K(".pixi", Loc.T("rb.pixi"), ["pixi.toml"]),

        K("__history", Loc.T("rb.history"), []),
        K("__recovery", Loc.T("rb.recovery"), []),
        new(".git", Foldy.Core.Localization.Loc.T("rb.git"), [], "HEAD", CanRebuild: false),
    ];

    /// <summary>"최근에 썼다"로 보는 기간.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromDays(30);

    /// <summary>사용자가 더한 이름까지 합친 종류 목록. 더한 이름은 옆 파일을 보지 않고 이름만으로 찾는다.</summary>
    public static IReadOnlyList<RebuildableKind> With(IEnumerable<string>? extra)
    {
        var list = Defaults.ToList();
        foreach (var raw in extra ?? [])
        {
            var name = raw.Trim().Trim('\\', '/');
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or ".."
                || list.Any(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            list.Add(new RebuildableKind(name, Foldy.Core.Localization.Loc.T("rb.custom"), []));
        }

        return list;
    }

    /// <summary>
    /// root 안을 훑어 찾는다 (비어 있는 폴더(0바이트)는 빼고, 숨김·시스템 폴더 안, 바로 가기 폴더(링크)는 들어가지 않는다. .git·.venv는 숨김이어도 찾는다).
    /// 폴더마다 목록은 한 번만 읽고(옆의 프로젝트 파일도 그 목록에서 본다), 이 PC 드라이브는 여러 폴더를 동시에 읽는다
    /// (네트워크 드라이브는 1개씩, 1.4.0 정리 계획과 같은 규칙).
    /// sizeOf: 폴더 크기를 아는 방법(색인). null을 돌려주면 직접 더한다.
    /// counter: 화면이 가끔 읽어 보여 줄 진행 수. onFound: 찾는 대로 하나씩 알린다 (여러 스레드에서 불릴 수 있다).
    /// 취소하면 OperationCanceledException. 그때까지 찾은 것은 onFound로 이미 받았다.
    /// </summary>
    public static IReadOnlyList<RebuildableFolder> Scan(
        string root,
        IReadOnlyList<RebuildableKind> kinds,
        DateTime nowUtc,
        Func<string, long?>? sizeOf = null,
        RebuildableScanCounter? counter = null,
        Action<RebuildableFolder>? onFound = null,
        int? parallelism = null,
        CancellationToken ct = default)
    {
        var walker = new Walker(kinds.ToDictionary(k => k.Name, StringComparer.OrdinalIgnoreCase), nowUtc, sizeOf, counter ?? new RebuildableScanCounter(), onFound, ct);
        walker.Run(root, parallelism ?? Foldy.Core.Organize.OrganizeScanner.DefaultParallelism(root));
        return [.. walker.Found.OrderByDescending(f => f.Size).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private static readonly EnumerationOptions ListOptions = new()
    {
        IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0, ReturnSpecialDirectories = false,
    };

    /// <summary>폴더 하나의 목록: 하위 폴더(이름·경로·속성)와 파일 이름.</summary>
    private static (List<(string Path, string Name, FileAttributes Attr)> Dirs, List<string> Files) List(string dir)
    {
        var dirs = new List<(string, string, FileAttributes)>();
        var files = new List<string>();
        foreach (var (path, name, attr, isDir) in new FileSystemEnumerable<(string, string, FileAttributes, bool)>(
            dir, (ref FileSystemEntry e) => (e.IsDirectory ? e.ToFullPath() : "", e.FileName.ToString(), e.Attributes, e.IsDirectory), ListOptions))
        {
            if (!isDir)
            {
                files.Add(name);
            }
            else if ((attr & FileAttributes.ReparsePoint) == 0)
            {
                dirs.Add((path, name, attr));
            }
        }

        return (dirs, files);
    }

    /// <summary>옆 목록(이미 읽은 파일·폴더 이름)으로 그 이름의 폴더가 정말 찌꺼기인지 본다. 안의 표시만 디스크에 묻는다.</summary>
    private static bool Matches(List<string> siblingFiles, List<(string Path, string Name, FileAttributes Attr)> siblingDirs, string path, RebuildableKind kind)
    {
        try
        {
            if (kind.Inside is { } inside && !Path.Exists(Path.Combine(path, inside)))
            {
                return false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        bool Is(string m, string n) => m.Contains('*', StringComparison.Ordinal)
            ? FileSystemName.MatchesSimpleExpression(m, n, ignoreCase: true)
            : string.Equals(n, m, StringComparison.OrdinalIgnoreCase);

        return kind.Markers.Count == 0 || kind.Markers.Any(m => siblingFiles.Exists(f => Is(m, f)) || siblingDirs.Exists(d => Is(m, d.Name)));
    }

    /// <summary>여러 스레드가 함께 쓰는 폴더 줄 (OrganizeScanner.Walker와 같은 방식).</summary>
    private sealed class Walker(
        Dictionary<string, RebuildableKind> byName,
        DateTime nowUtc,
        Func<string, long?>? sizeOf,
        RebuildableScanCounter counter,
        Action<RebuildableFolder>? onFound,
        CancellationToken ct)
    {
        private readonly System.Collections.Concurrent.ConcurrentStack<string> _work = new();
        private readonly object _gate = new();
        private int _pending;
        private Exception? _error;

        public List<RebuildableFolder> Found { get; } = [];

        public void Run(string root, int parallelism)
        {
            ct.ThrowIfCancellationRequested();
            _pending = 1;
            _work.Push(root);
            if (parallelism <= 1)
            {
                Worker();
            }
            else
            {
                var threads = Enumerable.Range(0, parallelism).Select(_ => new Thread(Worker) { IsBackground = true, Name = "Foldy rebuildable scan" }).ToList();
                threads.ForEach(t => t.Start());
                threads.ForEach(t => t.Join());
            }

            if (_error is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(_error);
            }

            ct.ThrowIfCancellationRequested();
        }

        private void Worker()
        {
            var spin = new SpinWait();
            while (Volatile.Read(ref _pending) > 0)
            {
                if (_error is not null || ct.IsCancellationRequested)
                {
                    return;
                }

                if (!_work.TryPop(out var dir))
                {
                    spin.SpinOnce(sleep1Threshold: 10);
                    continue;
                }

                spin.Reset();
                try
                {
                    Process(dir);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    Interlocked.CompareExchange(ref _error, ex, null);
                }
                finally
                {
                    Interlocked.Decrement(ref _pending);
                }
            }
        }

        private void Process(string dir)
        {
            counter.Look(dir);
            List<(string Path, string Name, FileAttributes Attr)> dirs;
            List<string> files;
            try
            {
                (dirs, files) = List(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (var (path, name, attr) in dirs)
            {
                ct.ThrowIfCancellationRequested();
                if (byName.TryGetValue(name, out var kind) && Matches(files, dirs, path, kind) && !Foldy.Core.Safety.DataFileGuard.InDataFolder(path))
                {
                    counter.Look(path);
                    var f = Describe(path, kind, nowUtc, sizeOf, ct);
                    if (f.Size == 0)
                    {
                        continue; // 빈 폴더는 지워도 늘어나는 공간이 없다: 목록에 넣지 않는다 (1.10.2)
                    }

                    lock (_gate)
                    {
                        Found.Add(f);
                    }

                    counter.AddFound(f.Size);
                    onFound?.Invoke(f);
                    continue; // 찾은 폴더 안은 더 보지 않는다
                }

                if ((attr & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                {
                    Interlocked.Increment(ref _pending);
                    _work.Push(path);
                }
            }
        }
    }

    /// <summary>그 이름의 폴더가 정말 찌꺼기인가 (옆의 프로젝트 파일, 안의 표시 파일).</summary>
    public static bool Matches(string parent, string path, RebuildableKind kind)
    {
        try
        {
            if (kind.Inside is { } inside && !Path.Exists(Path.Combine(path, inside)))
            {
                return false;
            }

            return kind.Markers.Count == 0 || kind.Markers.Any(m => m.Contains('*', StringComparison.Ordinal)
                ? Directory.EnumerateFileSystemEntries(parent, m).Any()
                : Path.Exists(Path.Combine(parent, m)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static RebuildableFolder Describe(string path, RebuildableKind kind, DateTime nowUtc, Func<string, long?>? sizeOf, CancellationToken ct)
    {
        // 색인이 0이라고 하면 직접 한 번 더 센다 (색인이 늦게 바뀌었을 수 있다. 정말 비었으면 금방 끝난다)
        var size = sizeOf?.Invoke(path) is long known and > 0 ? known : SizeOf(path, ct);
        var last = kind.CanRebuild ? SafeTime(() => Directory.GetLastWriteTimeUtc(path)) : GitLastUse(path);
        var recent = nowUtc - last < Recent;
        string? warning = null;
        if (!kind.CanRebuild)
        {
            warning = recent
                ? Foldy.Core.Localization.Loc.F("rb.gitRecent", (int)Math.Max(0, (nowUtc - last).TotalDays))
                : Foldy.Core.Localization.Loc.T("rb.gitWarn");
        }

        // 다시 만들 수 있고 최근에 안 쓴 것만 기본으로 고른다 (.git은 늘 사용자가 직접)
        return new RebuildableFolder(path, kind, size, last, kind.CanRebuild && !recent, warning);
    }

    /// <summary>.git을 마지막으로 쓴 때: 폴더 시각보다 index·HEAD·logs가 정확하다.</summary>
    private static DateTime GitLastUse(string git) =>
        new[] { "index", "HEAD", "FETCH_HEAD", Path.Combine("logs", "HEAD") }
            .Select(f => Path.Combine(git, f)).Where(File.Exists).Select(f => SafeTime(() => File.GetLastWriteTimeUtc(f)))
            .DefaultIfEmpty(SafeTime(() => Directory.GetLastWriteTimeUtc(git))).Max();

    private static DateTime SafeTime(Func<DateTime> f)
    {
        try
        {
            return f();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DateTime.MinValue;
        }
    }

    /// <summary>폴더 크기를 직접 더한다 (색인이 없을 때). 바로 가기 폴더는 따라가지 않는다.</summary>
    public static long SizeOf(string dir, CancellationToken ct = default)
    {
        try
        {
            var opts = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            long sum = 0, n = 0;
            foreach (var len in new FileSystemEnumerable<long>(dir, (ref FileSystemEntry e) => e.Length, opts) { ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory })
            {
                sum += len;
                if ((++n & 1023) == 0)
                {
                    ct.ThrowIfCancellationRequested(); // node_modules처럼 파일이 아주 많아도 [그만 찾기]가 바로 듣게
                }
            }

            return sum;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return -1;
        }
    }
}

/// <summary>
/// 지워도 되는 폴더를 찾는 동안의 진행 수 (2026-11-24 사용자 제보: 큰 폴더에서 빈 창이 멈춘 것처럼 보였다).
/// 찾는 쪽 여러 스레드가 고치고, 화면은 가끔(0.25초마다) 읽어 보여 준다.
/// </summary>
public sealed class RebuildableScanCounter
{
    private long _folders;
    private long _found;
    private long _foundBytes;
    private string? _current;

    /// <summary>지금까지 살펴본 폴더 수.</summary>
    public long Folders => Interlocked.Read(ref _folders);

    /// <summary>지금까지 찾은 지워도 되는 폴더 수.</summary>
    public long Found => Interlocked.Read(ref _found);

    /// <summary>찾은 것들의 크기 합 (모르는 것은 빼고).</summary>
    public long FoundBytes => Interlocked.Read(ref _foundBytes);

    /// <summary>지금 보는 폴더 (아직 없으면 null).</summary>
    public string? Current => Volatile.Read(ref _current);

    internal void Look(string dir)
    {
        Interlocked.Increment(ref _folders);
        Volatile.Write(ref _current, dir);
    }

    internal void AddFound(long size)
    {
        Interlocked.Increment(ref _found);
        if (size > 0)
        {
            Interlocked.Add(ref _foundBytes, size);
        }
    }
}
