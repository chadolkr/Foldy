using System.Globalization;
using System.Text;
using Foldy.Core.FileSystem;
using Foldy.Core.Localization;

namespace Foldy.Core.Descriptions;

/// <summary>목차 한 줄. <see cref="Values"/>는 <see cref="FolderOutline.Fields"/>와 같은 순서.</summary>
public sealed record OutlineRow(string Number, int Depth, string Name, string Text, IReadOnlyList<string> Values);

/// <summary>
/// 인수인계용 폴더 목차 (사용자 2027-01-01 "인수인계서에 포함할 폴더 목차(설명포함) 문서 파일"):
/// 고른 폴더와 그 아래 폴더에 번호를 붙이고, 폴더에 적어 둔 설명을 옆에 적는다. 파일은 읽지 않고 폴더 이름과 설명만 본다.
/// </summary>
public sealed record FolderOutline(string Folder, string Name, string Text, DateOnly Date, IReadOnlyList<FieldDef> Fields, IReadOnlyList<OutlineRow> Rows, bool Truncated)
{
    public const int MaxDepth = 3;

    /// <summary>인수인계서에 붙일 수 있는 길이. 넘으면 멈추고 다 담지 못했다고 적는다.</summary>
    public const int MaxRows = 1000;

    /// <summary>따로 칸을 주는 것. 아무 폴더에도 안 적힌 칸은 만들지 않는다. 나머지 칸은 설명 안에 "이름: 값"으로 적는다.</summary>
    private static readonly string[] OwnColumn = ["owner", FolderFields.Status, FolderFields.Due, "keep"];

    public static FolderOutline Build(string folder, int depth, DateOnly today, Func<string, FolderNote?> note, int maxRows = MaxRows, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(note);
        var byName = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        var found = new List<(string Number, int Depth, string Name, FolderDescription? D)>();
        var truncated = false;

        void Walk(string at, string prefix, int level)
        {
            var i = 0;
            foreach (var d in Children(at).OrderBy(Path.GetFileName, byName))
            {
                ct.ThrowIfCancellationRequested();
                if (found.Count >= maxRows)
                {
                    truncated = true;
                    return;
                }

                var number = prefix + (++i).ToString(CultureInfo.InvariantCulture);
                found.Add((number, level, Path.GetFileName(d), note(d)?.Description));
                if (level < depth)
                {
                    Walk(d, number + ".", level + 1);
                }
            }
        }

        Walk(folder, "", 1);
        var fields = OwnColumn.Where(k => found.Exists(f => Value(f.D, k).Length > 0)).Select(k => FolderFields.Find(k)!).ToList();
        var top = new FolderNote(folder, note(folder)?.Description ?? new FolderDescription());
        return new FolderOutline(folder, top.Name, TextOf(top.Description, all: true), today, fields,
            [.. found.Select(f => new OutlineRow(f.Number, f.Depth, f.Name, TextOf(f.D, all: false), [.. fields.Select(c => Value(f.D, c.Key))]))], truncated);
    }

    /// <summary>표의 머리 줄: 번호, 폴더, 설명, 그리고 쓰인 칸.</summary>
    public IReadOnlyList<string> Header => [Loc.T("outline.number"), Loc.T("note.col.folder"), Loc.T("outline.text"), .. Fields.Select(f => f.Label)];

    /// <summary>표의 한 줄. 설명이 없으면 빠진 것이 보이게 적는다.</summary>
    public static IReadOnlyList<string> Cells(OutlineRow r) => [r.Number, r.Name, r.Text.Length > 0 ? r.Text : Loc.T("outline.none"), .. r.Values];

    public string Title => Loc.F("outline.title", Name);

    /// <summary>제목 아래에 적는 줄들: 위치, 만든 날, 맨 위 폴더의 설명, 다 담지 못했으면 그 사실.</summary>
    public IReadOnlyList<string> Intro =>
        [Loc.F("outline.where", Folder), Loc.F("outline.date", FolderFields.FormatDate(Date)),
            .. Text.Split('\n', StringSplitOptions.RemoveEmptyEntries), .. Truncated ? new[] { Loc.F("outline.cut", Rows.Count) } : []];

    private static string Value(FolderDescription? d, string key) =>
        d is not null && d.Fields.TryGetValue(key, out var v) ? FolderFields.Display(key, v).Trim() : "";

    /// <summary>설명 칸: 제목, 메모 첫 문단, 따로 칸이 없는 값, 태그를 줄마다.</summary>
    private static string TextOf(FolderDescription? d, bool all)
    {
        if (d is null)
        {
            return "";
        }

        List<string> lines = [d.Headline];
        if (d.FirstParagraph(500) is { Length: > 0 } p && p != d.Headline)
        {
            lines.Add(p);
        }

        lines.AddRange(FolderFields.All.Where(f => (all || !OwnColumn.Contains(f.Key)) && Value(d, f.Key).Length > 0).Select(f => $"{f.Label}: {Value(d, f.Key)}"));
        lines.Add(string.Join(' ', d.Tags.Select(t => "#" + t)));
        return string.Join('\n', lines.Select(OneLine).Where(l => l.Length > 0));
    }

    /// <summary>한 줄로 만들고, 문서 파일(XML)에 넣을 수 없는 글자를 뺀다.</summary>
    private static string OneLine(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var r in s.EnumerateRunes())
        {
            if (Rune.IsControl(r))
            {
                sb.Append(' ');
            }
            else if (r.Value is not (0xFFFE or 0xFFFF))
            {
                sb.Append(r.ToString());
            }
        }

        return sb.ToString().Trim();
    }

    /// <summary>보이는 아래 폴더. 숨김·시스템 폴더와 다른 곳을 가리키는 링크는 뺀다. 열 수 없는 폴더는 이름만 남고 아래는 비어 있다.</summary>
    private static List<string> Children(string folder)
    {
        try
        {
            return [.. new DirectoryInfo(folder).EnumerateDirectories()
                .Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !d.Name.StartsWith('.') && !CloudFiles.IsLink(d.FullName, d.Attributes))
                .Select(d => d.FullName)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
