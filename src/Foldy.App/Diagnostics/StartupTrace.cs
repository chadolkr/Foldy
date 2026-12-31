using System.Diagnostics;
using System.IO;
using System.Runtime;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Serilog;

namespace Foldy.App.Diagnostics;

/// <summary>
/// 켜지는 시간 재기: 프로세스가 시작된 때부터 단계마다 걸린 시간(ms)과 그때까지 실행 중에 새로 번역(JIT)한 메서드 수.
/// 켤 때마다 로그에 한 줄 남긴다. 환경 변수 FOLDY_STARTUP_TRACE에 파일 이름을 주면 JSON으로 적고 끝낸다 (build/startup-check.ps1).
/// </summary>
internal static class StartupTrace
{
    private sealed record Step(string Name, double Ms, long Jitted, double JitMs);

    private static readonly List<Step> Steps = [];
    private static readonly DateTime Started = Process.GetCurrentProcess().StartTime;
    private static bool _done;

    /// <summary>한 단계가 끝났다. UI 스레드에서만 부른다.</summary>
    public static void Mark(string name)
    {
        if (!_done)
        {
            Steps.Add(new Step(name, Math.Round((DateTime.Now - Started).TotalMilliseconds, 1),
                JitInfo.GetCompiledMethodCount(), Math.Round(JitInfo.GetCompilationTime().TotalMilliseconds, 1)));
        }
    }

    /// <summary>창이 처음 그려진 때와 손댈 수 있게 된 때(할 일이 없어진 때)를 재고 남긴다.</summary>
    public static void Watch(Window w)
    {
        w.SourceInitialized += (_, _) => Mark("handle");
        w.Loaded += (_, _) => Mark("loaded");
        w.ContentRendered += (_, _) =>
        {
            Mark("firstPaint");
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                Mark("idle");
                Finish();
            });
        };
    }

    private static void Finish()
    {
        if (_done)
        {
            return;
        }

        _done = true;
        Log.Information("켜지는 시간(ms): {Steps}", string.Join(", ", Steps.Select(s => FormattableString.Invariant($"{s.Name} {s.Ms:F0}"))));
        if (Environment.GetEnvironmentVariable("FOLDY_STARTUP_TRACE") is { Length: > 0 } path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(Steps));
            JitList.Write(path + ".jit.txt");
            Application.Current.Shutdown(0);
        }
    }
}
