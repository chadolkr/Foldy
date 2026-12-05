namespace Foldy.Presentation.Navigation;

/// <summary>
/// "위치 복사(전체 경로)": 클립보드에 넣을 글을 만든다 (사용자 2026-12-05 "파일의 full path를 복사하는 기능").
/// 따옴표 없이 한 줄에 하나씩 — 주소창·대화 상자·메모에 그대로 붙여 넣기 좋게 (docs/DECISIONS.md).
/// </summary>
public static class PathCopy
{
    /// <summary>복사할 글. 빈 칸·중복은 빼고, 고른 순서대로 줄바꿈(\r\n)으로 잇는다. 아무것도 없으면 "".</summary>
    public static string Text(IEnumerable<string?> paths)
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            var t = p?.Trim();
            if (!string.IsNullOrEmpty(t) && seen.Add(t))
            {
                list.Add(t);
            }
        }

        return string.Join("\r\n", list);
    }

    /// <summary>고른 것이 있으면 그것, 없으면 지금 폴더 (Ctrl+Shift+C·오른쪽 클릭 빈 곳).</summary>
    public static IReadOnlyList<string> Targets(IReadOnlyList<string> selected, string? currentFolder) =>
        selected.Count > 0 ? selected : string.IsNullOrWhiteSpace(currentFolder) ? [] : [currentFolder];
}
