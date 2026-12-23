using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using Foldy.Core.Safety;

namespace Foldy.Platform.SystemInfo;

/// <summary>
/// 이 PC가 다른 PC에 공유한 폴더와, 암호 없이 들어올 수 있는지를 읽는다 (사용자 아이디어 2026-12-23).
/// 읽기만 한다: 공유·계정·권한을 바꾸지 않고, 네트워크의 다른 PC를 훑지 않는다. 관리자 권한도 필요 없다.
/// </summary>
public static partial class ShareProbe
{
    private const uint StypeMask = 0xFF;
    private const uint StypeSpecial = 0x8000_0000; // C$, ADMIN$, IPC$: 관리자만
    private const uint StypeTemporary = 0x4000_0000;
    private const int ServerNotStarted = 2114; // NERR_ServerNotStarted: 공유 기능이 꺼져 있다
    private const uint GuestRid = 501;
    private const uint AccountDisabled = 0x2;
    private const uint NormalAccounts = 0x2; // FILTER_NORMAL_ACCOUNT
    private const uint MaxLength = 0xFFFF_FFFF;

    public static ShareReport Read()
    {
        try
        {
            return Shares() is { } list ? new ShareReport(true, GuestOn(), list) : ShareReport.Unknown;
        }
        catch (Exception ex) when (ex is Win32Exception or ArgumentException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return ShareReport.Unknown;
        }
    }

    private static List<SharedFolder>? Shares()
    {
        var r = NetShareEnum(null, 502, out var buffer, MaxLength, out var read, out _, IntPtr.Zero);
        try
        {
            if (r == ServerNotStarted)
            {
                return [];
            }

            if (r != 0)
            {
                return null;
            }

            var list = new List<SharedFolder>();
            var size = Marshal.SizeOf<ShareInfo502>();
            for (var i = 0; i < read; i++)
            {
                var s = Marshal.PtrToStructure<ShareInfo502>(buffer + (i * size));
                var name = Marshal.PtrToStringUni(s.Name) ?? "";
                var path = Marshal.PtrToStringUni(s.Path) ?? "";
                if ((s.Type & StypeSpecial) != 0 || (s.Type & ~StypeTemporary & StypeMask) != 0 || path.Length == 0
                    || string.Equals(name, "print$", StringComparison.OrdinalIgnoreCase)) // 프린터 드라이버 폴더 (Windows가 만든다)
                {
                    continue;
                }

                list.Add(new SharedFolder(name, path, GuestAccess.Both(GuestAccess.Of(RulesAt(s.SecurityDescriptor)), GuestAccess.Of(FolderRules(path)))));
            }

            return list;
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                _ = NetApiBufferFree(buffer);
            }
        }
    }

    /// <summary>손님 계정이 켜져 있나. 이름은 언어마다 달라 번호(501)로 찾는다. 모르면 null.</summary>
    private static bool? GuestOn()
    {
        var r = NetUserEnum(null, 20, NormalAccounts, out var buffer, MaxLength, out var read, out _, IntPtr.Zero);
        try
        {
            if (r != 0)
            {
                return null;
            }

            var size = Marshal.SizeOf<UserInfo20>();
            for (var i = 0; i < read; i++)
            {
                var u = Marshal.PtrToStructure<UserInfo20>(buffer + (i * size));
                if (u.UserId == GuestRid)
                {
                    return (u.Flags & AccountDisabled) == 0;
                }
            }

            return null;
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                _ = NetApiBufferFree(buffer);
            }
        }
    }

    private static List<ShareRule>? RulesAt(IntPtr descriptor)
    {
        if (descriptor == IntPtr.Zero)
        {
            return null;
        }

        var bytes = new byte[GetSecurityDescriptorLength(descriptor)];
        Marshal.Copy(descriptor, bytes, 0, bytes.Length);
        return Rules(bytes);
    }

    /// <summary>폴더 권한. 읽을 수 없으면(없어진 폴더, FAT 드라이브) 제한이 없다고 보고 공유 권한만 따른다.</summary>
    private static List<ShareRule>? FolderRules(string path)
    {
        try
        {
            return Rules(new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access).GetSecurityDescriptorBinaryForm());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or PrivilegeNotHeldException)
        {
            return null;
        }
    }

    private static List<ShareRule>? Rules(byte[] descriptor)
    {
        if (new RawSecurityDescriptor(descriptor, 0).DiscretionaryAcl is not { } acl)
        {
            return null;
        }

        var list = new List<ShareRule>();
        foreach (var ace in acl)
        {
            if (ace is CommonAce { AceQualifier: AceQualifier.AccessAllowed or AceQualifier.AccessDenied } c)
            {
                list.Add(new ShareRule(c.AceQualifier == AceQualifier.AccessAllowed, c.SecurityIdentifier.Value, (uint)c.AccessMask));
            }
        }

        return list;
    }

    /// <summary>폴더의 Windows 속성 창을 연다. <paramref name="page"/>가 탭 이름과 같으면 그 탭으로.</summary>
    public static bool ShowProperties(IntPtr owner, string path, string? page) => SHObjectProperties(owner, 2 /* SHOP_FILEPATH */, path, page);

    [StructLayout(LayoutKind.Sequential)]
    private struct ShareInfo502
    {
        public IntPtr Name;
        public uint Type;
        public IntPtr Remark;
        public uint Permissions;
        public uint MaxUses;
        public uint CurrentUses;
        public IntPtr Path;
        public IntPtr Password;
        public uint Reserved;
        public IntPtr SecurityDescriptor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UserInfo20
    {
        public IntPtr Name;
        public IntPtr FullName;
        public IntPtr Comment;
        public uint Flags;
        public uint UserId;
    }

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetShareEnum(string? server, uint level, out IntPtr buffer, uint maxLength, out uint read, out uint total, IntPtr resume);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetUserEnum(string? server, uint level, uint filter, out IntPtr buffer, uint maxLength, out uint read, out uint total, IntPtr resume);

    [LibraryImport("netapi32.dll")]
    private static partial int NetApiBufferFree(IntPtr buffer);

    [LibraryImport("advapi32.dll")]
    private static partial int GetSecurityDescriptorLength(IntPtr descriptor);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SHObjectProperties(IntPtr owner, uint type, string name, string? page);
}
