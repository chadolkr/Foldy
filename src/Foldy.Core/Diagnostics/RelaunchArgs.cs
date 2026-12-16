using System.Text.Json;

namespace Foldy.Core.Diagnostics;

/// <summary>
/// 관리자 권한으로 시작된 Foldy가 탐색기를 거쳐 일반 권한으로 다시 뜰 때 인자를 넘기는 파일.
/// 탐색기(explorer.exe "Foldy.exe")로는 인자를 줄 수 없어, 전에는 다시 뜬 Foldy가 인자 없이 떴다:
/// 단축키 도우미가 주기마다 띄운 "창 없이 모으기"(--gather)가 보통 실행이 되어 주 창이 저절로 떴다
/// (사용자 제보 2026-12-16 "Foldy를 내려놓고 작업하는데 갑자기 화면에 뜬다", UAC가 꺼진 PC에서는 모든 실행이 관리자다).
/// 다시 뜬 Foldy는 <see cref="Fresh"/> 안에 적힌 인자를 한 번만 꺼내 쓴다.
/// </summary>
public static class RelaunchArgs
{
    /// <summary>이 시간 안에 적힌 것만 다시 뜬 실행의 인자로 본다.</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromSeconds(30);

    /// <summary>다시 띄우기 직전에 인자를 적는다 (파일의 수정 시각이 "방금 다시 띄움" 표시도 된다).</summary>
    public static void Save(string path, IReadOnlyList<string> args) =>
        File.WriteAllText(path, JsonSerializer.Serialize(args));

    /// <summary>
    /// 방금 적힌 인자를 꺼내고 파일은 비운다 (한 번만 쓰도록). 오래됐거나, 없거나, 읽을 수 없거나, 비었으면 null.
    /// 파일을 비워도 수정 시각은 새로 바뀌므로 "방금 다시 띄움" 표시는 남는다 (관리자가 또 뜨면 되풀이하지 않게).
    /// </summary>
    public static string[]? Take(string path, DateTime nowUtc)
    {
        try
        {
            if (!File.Exists(path) || nowUtc - File.GetLastWriteTimeUtc(path) > Fresh)
            {
                return null;
            }

            var text = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            File.WriteAllText(path, "");
            var args = JsonSerializer.Deserialize<string[]>(text);
            return args is { Length: > 0 } ? args : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
