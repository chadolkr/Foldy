using System.Globalization;

namespace Foldy.Core.Tour;

/// <summary>
/// 새 기능에 붙이는 New 표시를 언제까지 보일지 (사용자 2026-12-27 "앞으로 새로운 기능이 나오면 매뉴 맨위쪽에 배치하고 new를 표시하고 실제 매뉴위치에도 표시하자").
/// 맨 위 New는 소개를 한 번 열면, 실제 자리의 New는 그 기능을 한 번 쓰면 사라진다. 둘 다 처음 보인 날부터 2주가 지나면 사라진다.
/// 설정에는 한 줄로 적는다: 기능|처음 보인 날|봄(1/0)|씀(1/0). 기능 이름이 바뀌면 처음부터 다시 센다.
/// </summary>
public sealed record NewFeature(string Feature, DateOnly Since, bool Opened = false, bool Used = false)
{
    public const int Days = 14;

    /// <summary>저장한 기록을 읽는다. 없거나 다른 기능의 것이거나 읽을 수 없으면 오늘부터 새로 시작한다.</summary>
    public static NewFeature Read(string? saved, string feature, DateOnly today)
    {
        var p = (saved ?? "").Split('|');
        return p.Length == 4 && p[0] == feature && DateOnly.TryParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var since)
            ? new NewFeature(feature, since > today ? today : since, p[2] == "1", p[3] == "1") // PC 시계가 앞서 있었어도 2주를 넘기지 않는다
            : new NewFeature(feature, today);
    }

    public string Save() =>
        string.Join('|', Feature, Since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Opened ? "1" : "0", Used ? "1" : "0");

    /// <summary>왼쪽 메뉴 맨 위의 New.</summary>
    public bool ShowAtTop(DateOnly today) => !Opened && IsFresh(today);

    /// <summary>기능이 실제로 있는 자리의 New.</summary>
    public bool ShowInPlace(DateOnly today) => !Used && IsFresh(today);

    private bool IsFresh(DateOnly today) => today.DayNumber - Since.DayNumber < Days;
}
