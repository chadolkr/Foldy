using System.IO;
using System.Runtime;
using Foldy.Presentation.Persistence;
using Foldy.Presentation.Sidebar;

namespace Foldy.App.Diagnostics;

/// <summary>
/// 켜는 시간을 줄이려고 뒤에서 미리 하는 일. 화면을 그리는 스레드가 혼자 차례로 하던 일을 나눈다.
/// <list type="bullet">
/// <item>지난번에 켤 때 실행 중에 번역(JIT)한 메서드를 적어 두었다가 이번에는 다른 코어가 미리 번역한다 (Windows .NET의 ProfileOptimization).</item>
/// <item>설정·세션 파일을 읽을 준비를 한다.</item>
/// </list>
/// 실패해도 켜지는 데는 문제가 없다: 필요할 때 예전처럼 그 자리에서 한다.
/// </summary>
internal static class StartupWarm
{
    /// <summary>설정을 읽을 준비. 화면 언어를 정할 때 기다린다 (따로 또 하지 않게).</summary>
    public static Task Settings { get; private set; } = Task.CompletedTask;

    public static void Begin(string dataDir, string instanceKey)
    {
        // 창 없이 일하는 실행(--mcp, --file-op, --gather …)은 켜는 모습이 달라 기록을 섞지 않는다
        if (Environment.GetCommandLineArgs().Skip(1).Any(a => a.StartsWith("--", StringComparison.Ordinal)))
        {
            return;
        }

        try
        {
            // 이미 떠 있는 Foldy에 넘기고 바로 끝날 실행이 기록을 시작하면, 끝날 때 반쪽짜리 기록으로 덮어쓴다 (재 보니 177KB → 67KB)
            if (Foldy.Platform.SystemInfo.SingleInstance.IsRunning(instanceKey))
            {
                return;
            }

            var dir = Path.Combine(dataDir, "startup");
            Directory.CreateDirectory(dir);
            ProfileOptimization.SetProfileRoot(dir);
            // 관리자로 시작되면 일반 권한으로 다시 띄우고 바로 끝난다(Deelevate): 그 기록도 섞이지 않게 따로
            ProfileOptimization.StartProfile(Environment.IsPrivilegedProcess ? "startup-admin.profile" : "startup.profile");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 적어 둘 곳이 없으면 그냥 켠다
        }

        Settings = Task.Run(() =>
        {
            JsonFileStore.Warm(new AppSettings { DiagnosticUntil = DateTime.UnixEpoch });
            _ = Task.Run(() =>
            {
                JsonFileStore.Warm(new SessionState
                {
                    Left = new PaneState { Tabs = [new TabState { Path = "C:\\", Back = ["C:\\"] }] },
                    Window = new WindowPlacement(0, 0, 1, 1, false),
                });
                JsonFileStore.Warm(new QuickAccessState { Recent = ["C:\\"] });
            });
        });
    }
}
