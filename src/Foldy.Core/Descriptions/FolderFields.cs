using System.Globalization;
using System.Text.RegularExpressions;
using Foldy.Core.Localization;

namespace Foldy.Core.Descriptions;

public enum FieldKind
{
    Text,

    /// <summary>진행 상태: 정해진 값에서 고른다 (<see cref="FolderFields.Statuses"/>).</summary>
    Status,

    /// <summary>날짜 (yyyy-MM-dd로 저장).</summary>
    Date,
}

/// <summary>폴더 설명에 적는 칸 하나. <see cref="Key"/>는 머리말에 그대로 쓰는 이름이라 바꾸지 않는다.</summary>
public sealed record FieldDef(string Key, FieldKind Kind = FieldKind.Text)
{
    public string Label => Loc.T("note.f." + Key);

    /// <summary>무엇을 적는지 보여 주는 예.</summary>
    public string Hint => Loc.T("note.h." + Key);
}

/// <summary>하는 일: 어떤 칸과 태그를 먼저 보여 줄지만 정한다. 저장되는 모양은 모두 같다.</summary>
public sealed record FolderRole(string Id, IReadOnlyList<string> Fields)
{
    public string Name => Loc.T("note.r." + Id);

    /// <summary>눌러서 넣는 태그 예.</summary>
    public IReadOnlyList<string> Tags => Loc.T("note.t." + Id).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>메모 칸 위에 보이는 예문.</summary>
    public string MemoHint => Loc.T("note.m." + Id);
}

/// <summary>
/// 폴더 설명의 칸과 직업군 (1.34.0). 칸은 아홉 가지로 묶어 두고, 직업마다 그중 필요한 것만 먼저 보여 준다.
/// 직업별로 화면이나 파일 모양을 따로 만들지 않는다 (docs/DECISIONS.md 2026-12-26).
/// </summary>
public static partial class FolderFields
{
    public const string Status = "status";
    public const string Due = "due";
    public const string Done = "done";

    public static readonly IReadOnlyList<FieldDef> All =
    [
        new(Status, FieldKind.Status),
        new(Due, FieldKind.Date), // 한 줄이 잘려도 마감은 보이게 앞에
        new("client"),
        new("number"),
        new("owner"),
        new("final"),
        new("rights"),
        new("access"),
        new("keep"),
    ];

    /// <summary>저장하는 상태 값. 화면에는 <see cref="StatusName"/>으로 보인다.</summary>
    public static readonly IReadOnlyList<string> Statuses = ["active", "review", "hold", Done];

    public static readonly IReadOnlyList<FolderRole> Roles =
    [
        new("all", [Status, Due, "owner"]),
        new("office", [Status, "owner", Due, "keep"]),
        new("designer", ["client", Status, Due, "final", "rights"]),
        new("public", ["number", "owner", Status, "keep", "access"]),
        new("consultant", ["client", Status, "owner", Due, "access"]),
        new("legal", ["client", "number", Status, Due, "keep"]),
        new("research", ["number", "owner", Status, "access", "keep"]),
    ];

    public static FieldDef? Find(string key) => All.FirstOrDefault(f => f.Key == key);

    public static FolderRole Role(string? id) => Roles.FirstOrDefault(r => r.Id == id) ?? Roles[0];

    /// <summary>상태 값의 화면 이름. 모르는 값(직접 쓴 파일)은 그대로.</summary>
    public static string StatusName(string value) => Statuses.Contains(value) ? Loc.T("note.s." + value) : value;

    /// <summary>화면에 보일 값: 상태는 이름으로, 나머지는 적은 그대로.</summary>
    public static string Display(string key, string value) => key == Status ? StatusName(value) : value;

    /// <summary>
    /// 사람이 적은 날짜를 읽는다: 2026-12-31, 2026.12.31, 20261231, 12/31, "12월 31일". 해를 안 쓰면 가까운 앞날로 본다.
    /// </summary>
    public static DateOnly? ParseDate(string? text, DateOnly today, CultureInfo? culture = null)
    {
        var t = text?.Trim().TrimEnd('.') ?? "";
        if (t.Length == 0)
        {
            return null;
        }

        string[] exact = ["yyyy-M-d", "yyyy.M.d", "yyyy. M. d", "yyyy/M/d", "yyyyMMdd"];
        if (DateOnly.TryParseExact(t, exact, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            return d;
        }

        var c = culture ?? CultureInfo.CurrentCulture;
        var m = MonthDay().Match(t);
        if (m.Success)
        {
            var a = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var b = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            // 날짜를 앞에 쓰는 언어(스페인어 등)만 순서가 다르다
            var dayFirst = c.DateTimeFormat.ShortDatePattern.TrimStart().StartsWith('d') && !t.Contains('월', StringComparison.Ordinal) && !t.Contains('月', StringComparison.Ordinal);
            var (month, day) = dayFirst ? (b, a) : (a, b);
            for (var year = today.Year; year <= today.Year + 1; year++)
            {
                if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
                {
                    var guess = new DateOnly(year, month, day);
                    if (year > today.Year || guess >= today.AddDays(-60))
                    {
                        return guess; // 두 달 넘게 지난 날이면 내년을 뜻한 것으로 본다
                    }
                }
            }

            return null;
        }

        return FullYear().IsMatch(t) && DateOnly.TryParse(t, c, DateTimeStyles.None, out d) ? d : null;
    }

    public static string FormatDate(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>"5일 남음", "오늘까지", "3일 지남".</summary>
    public static string DaysText(int days) => days switch
    {
        0 => Loc.T("note.due.today"),
        > 0 => Loc.F("note.due.left", days),
        _ => Loc.F("note.due.over", -days),
    };

    [GeneratedRegex(@"^(\d{1,2})\s*[./\-월月]\s*(\d{1,2})\s*[일日]?$", RegexOptions.CultureInvariant)]
    private static partial Regex MonthDay();

    [GeneratedRegex(@"\d{4}", RegexOptions.CultureInvariant)]
    private static partial Regex FullYear();
}
