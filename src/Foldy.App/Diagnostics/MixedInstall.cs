using System.IO;

namespace Foldy.App.Diagnostics;

/// <summary>
/// 업데이트가 파일을 바꾸는 동안 Foldy를 열면 옛 파일과 새 파일이 섞여, 켜다가 Foldy의 dll을 읽지 못한다 (자동 신고 #209).
/// Foldy의 다른 dll도 섞였을 수 있으므로 여기서는 .NET에 있는 것만 쓴다.
/// </summary>
internal static class MixedInstall
{
    /// <summary>Foldy 자신의 파일이 없거나 서로 버전이 안 맞아서 난 오류인가.</summary>
    public static bool IsCause(Exception? ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            var hit = e switch
            {
                FileNotFoundException f => IsFoldyAssembly(f.FileName),
                FileLoadException f => IsFoldyAssembly(f.FileName),
                BadImageFormatException f => IsFoldyAssembly(f.FileName),
                // dll은 읽혔지만 안의 것이 서로 다르다
                TypeLoadException or MissingMemberException => e.Message.Contains("Foldy.", StringComparison.Ordinal),
                _ => false,
            };
            if (hit)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>"Foldy.UI, Version=…" 같은 어셈블리 이름인가. 사용자가 연 파일 경로는 아니다.</summary>
    private static bool IsFoldyAssembly(string? name) =>
        name is not null
        && name.StartsWith("Foldy.", StringComparison.Ordinal)
        && name.Contains(", Version=", StringComparison.Ordinal);

    /// <summary>사람이 연 실행인가. 도우미가 뒤에서 띄운 실행(--gather, --mcp …)은 안내 창 없이 끝낸다.</summary>
    public static bool ShouldTell(IEnumerable<string> args) =>
        args.All(a => !a.StartsWith("--", StringComparison.Ordinal) || string.Equals(a, "--quick-search", StringComparison.OrdinalIgnoreCase));
}
