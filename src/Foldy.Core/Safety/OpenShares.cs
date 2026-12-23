namespace Foldy.Core.Safety;

/// <summary>암호 없이 들어온 사람(손님 계정)이 할 수 있는 일.</summary>
public enum GuestCan : byte
{
    Nothing,
    Read,
    Write,
}

/// <summary>권한 한 줄 (Windows ACE에서 필요한 것만).</summary>
public readonly record struct ShareRule(bool Allow, string Sid, uint Mask);

/// <summary>다른 PC에 공유한 폴더 하나. <paramref name="Guest"/>는 공유 권한과 폴더 권한을 함께 본 것.</summary>
public sealed record SharedFolder(string Name, string Path, GuestCan Guest);

/// <param name="Known">공유 목록을 읽었나.</param>
/// <param name="GuestOn">암호 없이 들어올 수 있게 되어 있나 ("암호로 보호된 공유"를 끄면 손님 계정이 켜진다). 모르면 null.</param>
public sealed record ShareReport(bool Known, bool? GuestOn, IReadOnlyList<SharedFolder> Folders)
{
    public static ShareReport Unknown { get; } = new(false, null, []);

    /// <summary>암호 없이 열리는 폴더. 확실할 때만 (손님 계정이 켜져 있고 권한도 있을 때).</summary>
    public IReadOnlyList<SharedFolder> Open => GuestOn == true ? [.. Folders.Where(f => f.Guest != GuestCan.Nothing)] : [];
}

/// <summary>
/// 암호 없이 들어온 사람이 폴더에서 무엇을 할 수 있는지 권한으로 셈한다 (사용자 아이디어 2026-12-23 "암호없이 공유하는 폴더가 있는지").
/// 손님은 Everyone·Guests·네트워크에 들지만 Authenticated Users·Users에는 들지 않는다.
/// </summary>
public static class GuestAccess
{
    private const uint ReadData = 0x1;
    private const uint AnyWrite = 0x2 | 0x4 | 0x40 | 0x10000; // 쓰기(파일 넣기), 덧붙이기(폴더 넣기), 안의 것 지우기, 지우기

    /// <summary>순서대로 본다 (Windows와 같게: 먼저 나온 허용·거부가 이긴다). null은 권한 제한이 없다는 뜻.</summary>
    public static GuestCan Of(IEnumerable<ShareRule>? rules)
    {
        if (rules is null)
        {
            return GuestCan.Write;
        }

        uint allowed = 0, denied = 0;
        foreach (var r in rules)
        {
            if (!IsGuest(r.Sid))
            {
                continue;
            }

            var mask = Expand(r.Mask);
            if (r.Allow)
            {
                allowed |= mask & ~denied;
            }
            else
            {
                denied |= mask & ~allowed;
            }
        }

        return (allowed & AnyWrite) != 0 ? GuestCan.Write : (allowed & ReadData) != 0 ? GuestCan.Read : GuestCan.Nothing;
    }

    /// <summary>공유 권한과 폴더 권한 중 더 좁은 쪽이 실제로 할 수 있는 일이다.</summary>
    public static GuestCan Both(GuestCan share, GuestCan folder) => share < folder ? share : folder;

    private static bool IsGuest(string sid) =>
        sid is "S-1-1-0" or "S-1-5-2" or "S-1-5-32-546"
        || (sid.StartsWith("S-1-5-21-", StringComparison.Ordinal) && sid.EndsWith("-501", StringComparison.Ordinal));

    /// <summary>묶음 권한(GENERIC_*)을 파일 권한으로 푼다.</summary>
    private static uint Expand(uint m)
    {
        if ((m & 0x1000_0000) != 0)
        {
            m |= 0x1F_01FF;
        }

        if ((m & 0x8000_0000) != 0)
        {
            m |= 0x12_0089;
        }

        if ((m & 0x4000_0000) != 0)
        {
            m |= 0x12_0116;
        }

        return m;
    }
}
