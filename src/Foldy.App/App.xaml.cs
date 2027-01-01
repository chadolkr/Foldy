using System.IO;
using System.Windows;
using System.Windows.Threading;
using Foldy.App.Diagnostics;
using Foldy.Reporting;
using Serilog;

namespace Foldy.App;

public partial class App : Application
{
    private UiStallDetector? _stallDetector;
    private Foldy.Platform.SystemInfo.SingleInstance? _instance;
    private Foldy.Core.Diagnostics.RunMarker? _runMarker;

    /// <summary>화면 크기 배율 (설정 UiScale). 대화 창·메모 창도 같은 배율로 그린다.</summary>
    public static double UiScale { get; set; } = 1.0;

    /// <summary>창 내용에 화면 크기 배율을 적용한다 (글씨가 큰 쪽을 좋아하는 분을 위해).</summary>
    public static void ApplyScale(System.Windows.Window w)
    {
        if (w.Content is System.Windows.FrameworkElement root)
        {
            root.LayoutTransform = UiScale > 1.001 ? new System.Windows.Media.ScaleTransform(UiScale, UiScale) : null;
        }
    }

    public static string DataDir { get; } =
        Environment.GetEnvironmentVariable("FOLDY_DATA_DIR") is { Length: > 0 } over // 성능 측정이 사용자 설정·세션을 건드리지 않게 (build/perf-check.ps1)
            ? over
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Foldy");

    /// <summary>단일 인스턴스를 세는 이름. 데이터 폴더를 따로 쓰는 실행(UI 자동 테스트 등)은 평소 쓰는 Foldy와 섞이지 않게 따로 하나로 센다.</summary>
    private static string InstanceKey =>
        Environment.GetEnvironmentVariable("FOLDY_DATA_DIR") is { Length: > 0 } dd
            ? "Foldy-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(dd.ToUpperInvariant())))[..12]
            : "Foldy";

    /// <summary>창을 만들기 전, 가장 먼저: 켜는 동안 할 일의 일부를 뒤에서 미리 시작한다.</summary>
    static App() => Diagnostics.StartupWarm.Begin(DataDir, InstanceKey);

    public static AppOptions Options { get; private set; } = new();

    /// <summary>
    /// 모든 화면 글을 언어 파일로 옮겼나 (다국어 작업 중, 2026-11-21~). 거짓이면 "Windows 언어 따르기"도 한국어로 시작한다.
    /// 다 옮기고 번역을 검수하면 참으로 바꾼다 (DECISIONS 다국어).
    /// </summary>
    public const bool TranslationComplete = true; // 0.9.43: 화면·설명서·템플릿·문서 그림까지 옮김 → 기본은 Windows 언어를 따른다

    /// <summary>화면 언어를 정한다 (설정 Language, auto면 Windows 언어). 창을 만들기 전에 불러야 XAML 글이 그 언어로 나온다.</summary>
    private static void ApplyLanguage()
    {
        string? setting = null;
        Task.WaitAny(Diagnostics.StartupWarm.Settings); // 실패해도 예외 없이: 아래에서 다시 읽는다
        try
        {
            var path = Path.Combine(DataDir, "settings.json");
            if (File.Exists(path))
            {
                setting = Foldy.Presentation.Persistence.JsonFileStore.Load(path, () => new Foldy.Presentation.Persistence.AppSettings()).Language;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
        }

        // 시험·문서 캡처는 언어를 고정할 수 있다 (FOLDY_LANGUAGE=ko 등). 문서 그림은 한국어판 기본
        if (Environment.GetEnvironmentVariable("FOLDY_LANGUAGE") is { Length: > 0 } forced)
        {
            setting = forced;
        }
        else if (Options.DocShots is not null)
        {
            setting = "ko";
        }
        else if (!TranslationComplete && (string.IsNullOrEmpty(setting) || setting == "auto"))
        {
            setting = "ko"; // 옮기는 중에는 Windows 언어를 따르지 않는다 (반은 영어·반은 한국어 화면을 막는다). 설정에서 고르면 그 언어로
        }

        Foldy.Core.Localization.Loc.Use(setting);
        Diagnostics.MixedInstallNotice.LanguageChosen = true;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            Start(e);
        }
        catch (Exception ex) when (Diagnostics.MixedInstall.IsCause(ex))
        {
            // 그냥 두면 전역 예외 처리기가 삼켜 창 없는 Foldy가 남고, 새 파일로 바꾸는 것도 막는다 (#209)
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                LeaveMixed(ex);
            }
            catch (Exception)
            {
                // 기록할 dll도 섞였다: 안내만 한다
            }

            EntryPoint.EndMixed(e.Args);
        }
    }

    /// <summary>고칠 버그가 아니므로 오류 신고 없이 기록만 남기고, 다음 실행이 비정상 종료로 보지 않게 한다.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void LeaveMixed(Exception ex)
    {
        Log.Warning("업데이트로 파일이 바뀌는 중에 켜져 끝냅니다: {Reason}", ex.Message);
        Log.CloseAndFlush();
        _instance?.Dispose();
        _runMarker?.Stop();
    }

    /// <summary>켜는 일. Foldy의 dll을 못 읽는 오류를 <see cref="OnStartup"/>이 잡을 수 있게 따로 둔다.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void Start(StartupEventArgs e)
    {
        Diagnostics.StartupTrace.Mark("onStartup");
        if (e.Args.Contains("--mcp", StringComparer.OrdinalIgnoreCase))
        {
            // AI 앱이 띄운 MCP 서버: 창·로그인 확인·관리자 해제 없이 stdin/stdout으로만 (docs/mcp.md)
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var code = Services.McpRunner.Run();
            Shutdown(code);
            return;
        }

        if (Array.FindIndex(e.Args, a => string.Equals(a, Foldy.Core.FileSystem.FileOpWorkerProtocol.AdminArgument, StringComparison.OrdinalIgnoreCase)) is >= 0 and var admin)
        {
            // Foldy가 관리자 권한으로 띄운 도우미 (UAC를 거침): Foldy가 만든 파이프로 작업 하나만 하고 끝난다 (Services/FileOpWorker.cs)
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(Services.FileOpWorker.ServeAdmin(admin + 1 < e.Args.Length ? e.Args[admin + 1] : null));
            return;
        }

        if (e.Args.Contains(Foldy.Core.FileSystem.FileOpWorkerProtocol.Argument, StringComparer.OrdinalIgnoreCase))
        {
            // Foldy가 띄운 휴지통·삭제 도우미: 창 없이 작업 하나만 하고 끝난다 (Services/FileOpWorker.cs)
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(Services.FileOpWorker.Serve());
            return;
        }

        // 관리자로 시작돼 탐색기를 거쳐 다시 떴으면 처음 받은 인자를 되찾는다 (--gather가 빠져 주 창이 저절로 뜨던 문제, 2026-12-16)
        var args = Environment.GetEnvironmentVariable("FOLDY_DATA_DIR") is { Length: > 0 } ? e.Args : Diagnostics.Deelevate.RestoreArgs(e.Args);
        Options = AppOptions.Parse(args);
        ApplyLanguage();
        Diagnostics.StartupTrace.Mark("language");
        if (Options.DocShots is not null || Options.IsCapture)
        {
            Foldy.UI.Views.PaneView.FollowCurrentFolderInTree = false; // 문서 그림에 이 PC의 실제 폴더 이름이 찍히지 않게
        }
        if (Options.DocShots is not null)
        {
            // 문서용 캡처는 항상 모던 라이트. 사용자 설정·세션을 건드리지 않도록 FOLDY_DATA_DIR(임시 폴더)가 꼭 필요하다.
            Options = Options with { Theme = Foldy.UI.Theming.FoldyTheme.Light, ThemeGiven = true };
            if (Environment.GetEnvironmentVariable("FOLDY_DATA_DIR") is not { Length: > 0 } || !DocShotsSandbox.Prepare(Options, DataDir))
            {
                Console.Error.WriteLine("--doc-screenshots 는 FOLDY_DATA_DIR 환경 변수(빈 임시 폴더)가 있어야 합니다.");
                Shutdown(2);
                return;
            }
        }

        // 데이터 폴더를 따로 쓰는 시험 실행(UI 자동 테스트 등)은 관리자 러너에서도 같은 프로세스로 둔다 (다시 띄우면 시험이 놓친다)
        if (!Options.IsBench && !Options.IsCapture && Environment.GetEnvironmentVariable("FOLDY_DATA_DIR") is not { Length: > 0 } && Diagnostics.Deelevate.RelaunchIfElevated(args))
        {
            Shutdown(0);
            return;
        }

        if (Environment.GetEnvironmentVariable("FOLDY_SOFTWARE_RENDER") == "1")
        {
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        }
        Foldy.UI.Controls.FileListView.LightweightAutomation = !Options.FullAutomation;
        Diagnostics.CutTextReport.StartIfAsked(Dispatcher); // 시험: 잘린 화면 글 찾기 (FOLDY_CUT_TEXT_REPORT)

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.ControlledBy(Diagnostics.DiagnosticMode.Level)
            .WriteTo.File(
                Path.Combine(DataDir, "logs", "foldy-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture)
            .WriteTo.Sink(new Diagnostics.ErrorReportSink())
            .CreateLogger();
        Log.Information("Foldy {Version} 시작, 인자: {Args}", typeof(App).Assembly.GetName().Version, args);
        Diagnostics.StartupTrace.Mark("log");

        // 단일 인스턴스: 이미 Foldy가 떠 있으면 그 창을 앞으로 가져오고(경로 인자는 새 탭), 이 프로세스는 끝낸다.
        // 벤치·스크린샷 같은 시험 실행은 따로 뜬다. 앞의 Foldy가 3초 안에 답하지 않으면 그냥 새로 띄운다.
        var normalRun = !(Options.IsBench || Options.Synthetic || Options.ListWpf || Options.IsCapture);
        if (normalRun)
        {
            _instance = Foldy.Platform.SystemInfo.SingleInstance.Acquire(InstanceKey);
            if (!_instance.IsFirst)
            {
                if (_instance.TrySendToFirst(ForwardArgs(args), TimeSpan.FromSeconds(3)))
                {
                    Log.Information("이미 실행 중인 Foldy로 넘기고 끝냅니다");
                    _instance.Dispose();
                    _instance = null;
                    Shutdown(0);
                    return;
                }

                Log.Warning("실행 중인 Foldy가 응답하지 않아 새로 띄웁니다");
            }
        }

        Diagnostics.StartupTrace.Mark("single");
        // 전역 예외: 로그를 남기고 앱은 살린다 (탭 단위 복구는 M1).
        // 크래시 리포트는 디스크에만 남기고, 다음 실행 때 동의를 받아 보낸다 (docs/bug-reporting.md).
        CrashReporting.Initialize(DataDir, typeof(App).Assembly);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            Log.ForContext(Diagnostics.ErrorReportSink.ReportedProperty, true).Error(ev.Exception, "관찰되지 않은 작업 예외");
            CrashReporting.Record(ev.Exception, fatal: false);
            ev.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
        {
            Log.ForContext(Diagnostics.ErrorReportSink.ReportedProperty, true).Fatal(ev.ExceptionObject as Exception, "처리되지 않은 예외 (종료됨: {Terminating})", ev.IsTerminating);
            CrashReporting.Record(ev.ExceptionObject as Exception, fatal: ev.IsTerminating);
        };

        // 클라우드 드라이브(G: Google Drive for desktop)는 미리보기를 누를 때만 읽는다 (온라인 전용 파일 자동 다운로드 방지).
        Foldy.Presentation.Preview.PreviewGuards.IsCloudVolumePath = Foldy.Platform.SystemInfo.CloudVolumes.IsCloudPath;
        Foldy.Presentation.Shell.ShellViewModel.FindLockers = paths => Foldy.Platform.SystemInfo.FileLockers.Describe(
            Foldy.Platform.SystemInfo.FileLockers.WhoUses(paths),
            names => Foldy.Core.Localization.Loc.F("lock.inUse", names),
            (names, n) => Foldy.Core.Localization.Loc.F("lock.more", names, n));
        Foldy.Platform.SystemInfo.FileLockers.ProgramLabel = pid => Foldy.Core.Localization.Loc.F("lock.program", pid);
        Foldy.Platform.Imaging.CloudFileGuard.IsSlowDrivePath = Foldy.Presentation.Services.DriveSpeedTracker.Shared.IsSlow;
        Foldy.Presentation.Services.DriveSpeedTracker.Shared.Eligible = root =>
            root.StartsWith(@"\\", StringComparison.Ordinal)
            || (root.Length >= 2 && root[1] == ':' && Foldy.Platform.SystemInfo.Drives.TypeOf(root[..2] + "\\") == Foldy.Platform.SystemInfo.NativeDriveType.Remote);

        if (normalRun)
        {
            // 지난번에 "Foldy 종료" 없이 꺼졌으면 로그에 남긴다 (네이티브 코드가 프로세스를 끝내면 예외 처리기도 못 부른다)
            _runMarker = Foldy.Core.Diagnostics.RunMarker.Start(DataDir, out var previous);
            if (previous is not null)
            {
                Log.Warning("지난 실행이 정상 종료 없이 끝났습니다. 마지막 기록: {Last}", previous);
            }
        }

        Diagnostics.StartupTrace.Mark("hooks");
        _stallDetector = new UiStallDetector(Dispatcher, TimeSpan.FromMilliseconds(200));
        var settings = Foldy.Presentation.Persistence.AppSettings.Migrate(Foldy.Presentation.Persistence.JsonFileStore.Load(Path.Combine(DataDir, "settings.json"), () => new Foldy.Presentation.Persistence.AppSettings()));
        var theme = Options.ThemeGiven ? Options.Theme : Enum.TryParse<Foldy.UI.Theming.FoldyTheme>(settings.Theme, ignoreCase: true, out var t) ? t : Foldy.UI.Theming.FoldyTheme.System;
        Foldy.UI.Theming.ThemeManager.Initialize(this, theme);
        Diagnostics.StartupTrace.Mark("theme");
        if (!Options.IsBench && Options.Screenshot is null)
        {
            Diagnostics.IconRefresh.OnceForVersion(DataDir, typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0");
        }
        Foldy.UI.Theming.ThemeManager.SetAccent(settings.Accent);
        Services.OwnerFocus.Register(); // 대화 창·메모를 닫으면 Foldy 창이 뒤로 숨지 않게 (사용자 제보 2026-11-22)

        base.OnStartup(e);
        if (!Options.BenchShell && (Options.IsBench || Options.Synthetic || Options.ListWpf))
        {
            new BenchWindow().Show();
        }
        else
        {
            var main = new ShellWindow();
            Diagnostics.StartupTrace.Mark("shell");
            if (Options.Gather && !Options.BenchShell)
            {
                // 단축키 도우미가 주기마다 띄웠다: 창 없이 느린 드라이브 목록만 다시 모으고 끝난다
                main.StartForGather();
            }
            else if (Options.QuickSearch && !Options.BenchShell)
            {
                // 단축키 도우미가 띄웠다: 주 창과 그 위에 찾기 창 (1.14.2부터 주 창도 함께)
                main.StartForQuickSearch();
            }
            else
            {
                Diagnostics.StartupTrace.Watch(main);
                main.Show();
                Diagnostics.StartupTrace.Mark("shown");
            }

            if (Options.BenchShell)
            {
                _ = main.RunBenchAsync(Options);
            }
            _instance?.StartServer(fwd => Dispatcher.BeginInvoke(() => main.ActivateFromOtherInstance(fwd)));
            if (!(Options.QuickSearch || Options.Gather) || Options.BenchShell)
            {
                CrashConsentPrompt.ScheduleOnIdle(main, () => main.AutoSendReports, v => main.AutoSendReports = v);
            }
            else if (Options.QuickSearch)
            {
                // 찾기 창 위로 묻는 창이 뜨면 찾기 창이 닫힌다: 찾기 창을 닫은 뒤에 묻는다
                EventHandler? once = null;
                once = (_, _) =>
                {
                    main.QuickSearchClosed -= once;
                    CrashConsentPrompt.ScheduleOnIdle(main, () => main.AutoSendReports, v => main.AutoSendReports = v);
                };
                main.QuickSearchClosed += once;
            }
            else
            {
                // 보이지 않는 창은 대화 창의 주인이 될 수 없다: 주 창이 처음 보일 때 묻는다
                RoutedEventHandler? once = null;
                once = (_, _) =>
                {
                    main.Loaded -= once;
                    CrashConsentPrompt.ScheduleOnIdle(main, () => main.AutoSendReports, v => main.AutoSendReports = v);
                };
                main.Loaded += once;
            }
        }
    }

    /// <summary>다른 프로세스로 넘길 인자: 상대 경로는 이 프로세스의 현재 폴더 기준 절대 경로로 바꾼다.</summary>
    private static string[] ForwardArgs(string[] args) =>
        [.. args.Select(a =>
        {
            if (a.StartsWith("--", StringComparison.Ordinal) || a.Contains("://", StringComparison.Ordinal))
            {
                return a;
            }

            try
            {
                return Path.GetFullPath(a);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return a;
            }
        })];

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.ForContext(Diagnostics.ErrorReportSink.ReportedProperty, true).Error(e.Exception, "UI 스레드 예외");
        CrashReporting.Record(e.Exception, fatal: false);
        e.Handled = true;
    }

    /// <summary>"버그 신고" 버튼·메뉴: 앱 버전, Windows 버전, 최근 로그를 채운 GitHub 새 이슈 페이지를 연다.</summary>
    public static void OpenBugReport()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CrashReporting.BugReportUrl().AbsoluteUri)
        {
            UseShellExecute = true,
        });
    }

    private static IdeaBox? s_ideas;

    /// <summary>의견함. 처음 쓸 때 연다.</summary>
    public static IdeaBox Ideas => s_ideas ??= new IdeaBox(Path.Combine(DataDir, "ideas.json"), ReportingConfig.IdeasUrl,
        AppEnvironment.Current(typeof(App).Assembly).AppVersion);

    protected override void OnExit(ExitEventArgs e)
    {
        _stallDetector?.Dispose();
        _instance?.Dispose();
        _runMarker?.Stop();
        Log.Information("Foldy 종료 ({Code})", e.ApplicationExitCode);
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
