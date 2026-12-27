namespace Foldy.Presentation.Navigation;

/// <summary>위치를 앞(드라이브와 가운데 폴더)과 끝 폴더 이름으로 나눈 것. 끝 폴더는 굵게 보인다.</summary>
public sealed record PathText(string Before, string Last)
{
    public override string ToString() => Before + Last;
}

/// <summary>
/// 긴 위치를 자리에 맞게 줄인다 (사용자 2026-12-28 "full path가 너무 길면 여러줄로 전체가 보이게해야할까?").
/// 드라이브와 끝 폴더는 늘 남기고, 드라이브 쪽 폴더부터 하나씩 …로 바꾼다: C:\일\2026\고객\로고 → C:\…\고객\로고.
/// </summary>
public static class PathShortener
{
    private const string Gap = "…";

    /// <summary>전체부터 가장 짧은 것까지 차례로. 화면이 들어가는 첫 번째 것을 고른다.</summary>
    public static IEnumerable<PathText> Candidates(string path)
    {
        var root = Path.GetPathRoot(path) ?? "";
        var parts = path[root.Length..].Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            yield return new PathText("", path);
            yield break;
        }

        if (root.Length > 0 && root[^1] is not ('\\' or '/'))
        {
            root += "\\"; // \\서버\공유
        }

        var last = parts[^1];
        for (var skip = 0; skip < parts.Length; skip++)
        {
            var middle = parts[skip..^1].Select(p => p + "\\");
            yield return new PathText(root + (skip > 0 ? Gap + "\\" : "") + string.Concat(middle), last);
        }
    }

    /// <summary>들어가는 것 가운데 가장 많이 보이는 것. 아무것도 안 들어가면 가장 짧은 것(끝 폴더 이름은 자르지 않는다).</summary>
    public static PathText Fit(string path, Func<PathText, bool> fits)
    {
        PathText? t = null;
        foreach (var c in Candidates(path))
        {
            t = c;
            if (fits(c))
            {
                break;
            }
        }

        return t!;
    }
}
