using Foldy.Core.Safety;

namespace Foldy.Core.Tests;

/// <summary>암호 없이 열리는 공유 폴더 찾기 (사용자 아이디어 2026-12-23): 손님이 할 수 있는 일 셈하기.</summary>
public sealed class OpenSharesTests
{
    private const string Everyone = "S-1-1-0";
    private const string AuthenticatedUsers = "S-1-5-11";
    private const string Admins = "S-1-5-32-544";
    private const string Guest = "S-1-5-21-1-2-3-501";
    private const uint Full = 0x1F01FF;
    private const uint Read = 0x1200A9;
    private const uint GenericAll = 0x1000_0000;

    private static ShareRule Allow(string sid, uint mask) => new(true, sid, mask);

    private static ShareRule Deny(string sid, uint mask) => new(false, sid, mask);

    [Fact]
    public void Everyone_and_guest_count_but_signed_in_users_do_not()
    {
        GuestAccess.Of([Allow(Everyone, Full)]).Should().Be(GuestCan.Write);
        GuestAccess.Of([Allow(Everyone, Read)]).Should().Be(GuestCan.Read);
        GuestAccess.Of([Allow(Everyone, GenericAll)]).Should().Be(GuestCan.Write);
        GuestAccess.Of([Allow(Guest, Read)]).Should().Be(GuestCan.Read);
        GuestAccess.Of([Allow(AuthenticatedUsers, Full), Allow(Admins, Full)]).Should().Be(GuestCan.Nothing);
        GuestAccess.Of([]).Should().Be(GuestCan.Nothing, "빈 목록은 아무도 못 들어온다");
        GuestAccess.Of(null).Should().Be(GuestCan.Write, "목록이 없으면 제한도 없다");
    }

    [Fact]
    public void Deny_before_allow_wins()
    {
        GuestAccess.Of([Deny(Guest, Full), Allow(Everyone, Full)]).Should().Be(GuestCan.Nothing);
        GuestAccess.Of([Allow(Everyone, Full), Deny(Guest, Full)]).Should().Be(GuestCan.Write);
    }

    [Fact]
    public void The_narrower_of_share_and_folder_permission_applies()
    {
        GuestAccess.Both(GuestCan.Write, GuestCan.Read).Should().Be(GuestCan.Read);
        GuestAccess.Both(GuestCan.Write, GuestCan.Nothing).Should().Be(GuestCan.Nothing);
    }

    [Fact]
    public void Warns_only_when_guest_entry_is_on_and_the_folder_lets_guests_in()
    {
        SharedFolder[] folders = [new("사진", @"D:\사진", GuestCan.Write), new("일", @"D:\일", GuestCan.Nothing)];
        new ShareReport(true, true, folders).Open.Should().ContainSingle().Which.Name.Should().Be("사진");
        new ShareReport(true, false, folders).Open.Should().BeEmpty("암호로 보호된 공유가 켜져 있다");
        new ShareReport(true, null, folders).Open.Should().BeEmpty("모르면 겁주지 않고 모른다고 말한다");
    }
}
