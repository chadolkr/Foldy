using Microsoft.Win32;

namespace Foldy.Core.FileSystem;

/// <summary>이 PC의 OneDrive 폴더 (개인용, 회사·학교용). OneDrive가 레지스트리와 환경 변수에 적어 둔 위치를 읽는다.</summary>
public static class OneDriveFolders
{
    private static readonly Lazy<IReadOnlyList<string>> Found = new(() => Find(Candidates(), Directory.Exists));

    /// <summary>실제로 있는 OneDrive 폴더. 앱이 켜져 있는 동안 한 번만 찾는다.</summary>
    public static IReadOnlyList<string> All => Found.Value;

    /// <summary>경로가 OneDrive 폴더 자체인가.</summary>
    public static bool IsRoot(string path) => All.Any(r => Same(r, path));

    /// <summary>경로가 OneDrive 폴더이거나 그 안인가.</summary>
    public static bool Contains(string path) => Contains(All, path);

    internal static bool Contains(IEnumerable<string> roots, string path) =>
        roots.Any(r => Same(r, path) || path.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase));

    internal static IReadOnlyList<string> Find(IEnumerable<string?> candidates, Func<string, bool> exists)
    {
        var list = new List<string>();
        foreach (var c in candidates)
        {
            if (c?.TrimEnd('\\') is { Length: > 2 } p && !list.Any(x => Same(x, p)) && exists(p))
            {
                list.Add(p);
            }
        }

        return list;
    }

    private static bool Same(string a, string b) => string.Equals(a, b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string?> Candidates()
    {
        if (!OperatingSystem.IsWindows())
        {
            yield break;
        }

        foreach (var f in FromRegistry())
        {
            yield return f;
        }

        foreach (var v in new[] { "OneDriveConsumer", "OneDriveCommercial", "OneDrive" })
        {
            yield return Environment.GetEnvironmentVariable(v);
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static List<string?> FromRegistry()
    {
        var list = new List<string?>();
        try
        {
            using var accounts = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
            foreach (var name in (accounts?.GetSubKeyNames() ?? []).OrderByDescending(n => n == "Personal").ThenBy(n => n, StringComparer.Ordinal))
            {
                using var account = accounts!.OpenSubKey(name);
                list.Add(account?.GetValue("UserFolder") as string);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // 환경 변수로 찾는다
        }

        return list;
    }
}
