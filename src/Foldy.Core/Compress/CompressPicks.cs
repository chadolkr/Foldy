namespace Foldy.Core.Compress;

/// <summary>
/// 압축할 것을 체크 상자로 고르는 동안 무엇을 골랐는지 (사용자 2026-12-25). 폴더를 오가도 고른 것이 남는다.
/// 폴더를 고르면 그 안은 모두 들어가므로, 안에서 따로 고른 것은 뺀다.
/// </summary>
public sealed class CompressPicks
{
    private readonly List<string> _paths = [];

    /// <summary>고른 차례대로. 서로 겹치지 않는다.</summary>
    public IReadOnlyList<string> Paths => _paths;

    public bool Contains(string path) => _paths.Contains(path, StringComparer.OrdinalIgnoreCase);

    /// <summary>위에 있는 폴더를 이미 골라서 저절로 들어가는가.</summary>
    public bool IsInsidePicked(string path) => _paths.Any(p => IsUnder(path, p));

    public void Set(string path, bool picked)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (!picked)
        {
            _paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        }
        else if (!Contains(path) && !IsInsidePicked(path))
        {
            _paths.RemoveAll(p => IsUnder(p, path));
            _paths.Add(path);
        }
    }

    private static bool IsUnder(string path, string folder) =>
        path.Length > folder.Length + 1 && path[folder.Length] == Path.DirectorySeparatorChar && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
}
