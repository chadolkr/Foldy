namespace Foldy.Presentation.Navigation;

/// <summary>
/// 같은 폴더에 복사본을 만들 때의 새 이름 (1.22.0, 사용자 요청 2026-12-10).
/// "보고서.docx" → "보고서 (1).docx", 이미 있으면 "(2)", "(3)"…. 폴더와 확장자 없는 파일은 이름 끝에 붙인다.
/// 탐색기는 "보고서 - 복사본.docx"로 짓지만, 사용자가 고른 "(1)" 방식을 따른다 (docs/DECISIONS.md).
/// 디스크는 <c>exists</c>로만 본다 (시험에서 가짜를 넣을 수 있게).
/// </summary>
public static class CopyNames
{
    /// <summary>
    /// <paramref name="name"/>에 n번째 번호를 붙인 이름. 파일은 마지막 점 앞에 넣고(a.tar.gz → a.tar (1).gz, 탐색기와 같음),
    /// 점으로 시작하는 이름(.gitignore)과 폴더는 끝에 붙인다.
    /// </summary>
    public static string Numbered(string name, int n, bool isFolder)
    {
        var dot = isFolder ? -1 : name.LastIndexOf('.');
        return dot > 0
            ? $"{name[..dot]} ({n}){name[dot..]}"
            : $"{name} ({n})";
    }

    /// <summary>
    /// <paramref name="folder"/> 안에 만들 복사본 이름들 (<paramref name="sources"/>와 같은 순서).
    /// 이미 있는 이름과, 같이 고른 다른 항목에 먼저 준 이름은 건너뛴다. 대소문자는 구분하지 않는다 (Windows와 같음).
    /// </summary>
    public static IReadOnlyList<string> ForDuplicates(IReadOnlyList<string> sources, string folder, Func<string, bool> exists, Func<string, bool> isFolder)
    {
        var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>(sources.Count);
        foreach (var s in sources)
        {
            var name = PathUtil.DisplayName(s);
            var dir = isFolder(s);
            for (var n = 1; ; n++)
            {
                var candidate = Numbered(name, n, dir);
                if (!given.Contains(candidate) && !exists(System.IO.Path.Combine(folder, candidate)))
                {
                    given.Add(candidate);
                    names.Add(candidate);
                    break;
                }
            }
        }

        return names;
    }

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
