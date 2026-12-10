namespace Foldy.Presentation.Navigation;

/// <summary>
/// 같은 폴더에 복사본을 만들 때 쓰는 나누기 (1.22.0). 복사본 이름은 Windows가 탐색기와 똑같이 짓는다
/// ("보고서 - 복사본.docx", 1.22.1 사용자 결정 "윈도우 탐색기와 동일하게", docs/DECISIONS.md).
/// </summary>
public static class CopyNames
{
    /// <summary>
    /// 복사·옮기기할 것을 나눈다: <c>Same</c>은 이미 <paramref name="dest"/>에 들어 있는 것(같은 폴더에 놓기·붙여넣기),
    /// <c>Other</c>는 다른 폴더에서 온 것. SFTP는 나누지 않는다 (모두 Other).
    /// </summary>
    public static (IReadOnlyList<string> Same, IReadOnlyList<string> Other) SplitByFolder(IReadOnlyList<string> sources, string dest)
    {
        if (PathUtil.IsSftp(dest))
        {
            return ([], sources);
        }

        var d = Trim(dest);
        var same = new List<string>();
        var other = new List<string>();
        foreach (var s in sources)
        {
            var parent = PathUtil.IsSftp(s) ? null : PathUtil.Parent(s);
            (parent is not null && string.Equals(Trim(parent), d, StringComparison.OrdinalIgnoreCase) ? same : other).Add(s);
        }

        return (same, other);
    }

    private static string Trim(string p) => (PathUtil.Normalize(p) ?? p).TrimEnd('\\', '/');
}
