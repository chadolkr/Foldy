using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using Serilog;

namespace Foldy.App.Diagnostics;

/// <summary>
/// Foldy는 관리자 권한으로 돌면 안 된다. 관리자 토큰에서는 사용자의 매핑 드라이브·리다이렉터 드라이브
/// (예: 회사 보안 리다이렉터 드라이브)가 비어 보이고, 끌어 놓기도 막힌다.
/// 관리자로 시작됐으면 탐색기를 통해 일반 권한으로 다시 띄우고 끝낸다.
/// 탐색기까지 관리자인 PC(UAC 꺼짐)에서 무한 반복하지 않게 30초 안에 한 번만 시도한다.
/// 탐색기로는 인자를 줄 수 없어 인자는 표시 파일에 적어 넘긴다(<see cref="Foldy.Core.Diagnostics.RelaunchArgs"/>):
/// 전에는 인자가 빠져 "창 없이 모으기"(--gather)가 주 창을 띄웠다 (2026-12-16 "갑자기 화면에 뜬다").
/// </summary>
internal static class Deelevate
{
    private static string MarkerPath => Path.Combine(Path.GetTempPath(), "Foldy.deelevate");

    /// <summary>
    /// 탐색기를 거쳐 다시 뜬 실행이면(인자 없음 + 방금 적힌 표시 파일) 처음 받은 인자를 돌려준다. 아니면 받은 그대로.
    /// </summary>
    public static string[] RestoreArgs(string[] args)
    {
        if (args.Length > 0)
        {
            return args;
        }

        // 시험·캡처 실행은 다시 띄우지 않으므로 여기 적힐 일이 없다. 임시 폴더의 파일은 누구나(이 사용자의 다른 프로그램) 적을 수 있어서,
        // 관리자로 켠 Foldy가 그런 인자로 아무 곳에나 결과 파일을 쓰게 되지 않도록 받지 않는다 (2027-01-01 정기 점검)
        if (Foldy.Core.Diagnostics.RelaunchArgs.Take(MarkerPath, DateTime.UtcNow) is { } handed
            && AppOptions.Parse(handed) is { IsBench: false, IsCapture: false })
        {
            Log.Information("일반 권한으로 다시 뜸: 처음 받은 인자 {Args}로 이어서", (object)handed);
            return handed;
        }

        return args;
    }

    public static bool RelaunchIfElevated(string[] args)
    {
        if (args.Contains("--allow-admin", StringComparer.OrdinalIgnoreCase) || !IsElevated())
        {
            return false;
        }

        var marker = MarkerPath;
        try
        {
            if (File.Exists(marker) && DateTime.UtcNow - File.GetLastWriteTimeUtc(marker) < TimeSpan.FromSeconds(30))
            {
                return false; // 방금 시도했는데 또 관리자 → 탐색기도 관리자. 그대로 실행
            }

            Foldy.Core.Diagnostics.RelaunchArgs.Save(marker, args); // 탐색기로는 인자를 못 넘긴다: 다시 뜬 Foldy가 읽는다
            var exe = Environment.ProcessPath!;
            using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{exe}\"") { UseShellExecute = false });
            return true;
        }
#pragma warning disable CA1031 // 실패하면 관리자 그대로 실행
        catch (Exception ex)
        {
            Log.Warning(ex, "일반 권한으로 다시 띄우지 못함");
            return false;
        }
#pragma warning restore CA1031
    }

    private static bool IsElevated()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
