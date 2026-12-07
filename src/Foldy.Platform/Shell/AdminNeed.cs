using System.Runtime.InteropServices;
using Foldy.Platform.SystemInfo;
using Microsoft.Win32.SafeHandles;

namespace Foldy.Platform.Shell;

/// <summary>
/// 파일 작업을 시작하기 전에 관리자 권한이 필요한지 본다 (1.21.4, 사용자 제보 2026-12-08:
/// "관리자 권한이 필요하면 묻지 않고 바로 오류가 난다"). 탐색기처럼 먼저 묻고, 필요하면 관리자 도우미가 한다.
/// 파일을 만들거나 바꾸지 않고, 그 권한으로 열 수 있는지만 Windows에 묻는다 (CreateFile, 열자마자 닫음).
/// 이 PC의 드라이브(고정·이동식)만 본다: 네트워크 드라이브는 관리자 권한으로도 풀리지 않고,
/// 연결한 드라이브 글자는 관리자 쪽에서 보이지 않을 수도 있다.
/// </summary>
public static class AdminNeed
{
    private const uint Delete = 0x0001_0000;
    private const uint ReadData = 0x0001; // 파일은 FILE_READ_DATA, 폴더는 FILE_LIST_DIRECTORY
    private const uint AddFile = 0x0002;
    private const uint AddSubdirectory = 0x0004;
    private const uint ShareAll = 0x7;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x0200_0000; // 폴더도 열 수 있게 (백업 권한을 쓰지는 않는다)
    private const uint OpenReparsePoint = 0x0020_0000; // 바로 가기 폴더(정션)는 그 자체만
    private const int ErrorAccessDenied = 5;
    private const int MaxChecked = 200; // 아주 많이 골랐어도 시작이 늦지 않게: 앞의 것만 본다

    /// <summary>Foldy가 이미 관리자 권한으로 돌고 있나 (그러면 물을 것이 없다).</summary>
    public static bool IsElevated => Environment.IsPrivilegedProcess;

    /// <summary>
    /// 이 작업에 관리자 권한이 필요해 보이면 true. 지우기·휴지통·옮기기는 원본을 지울 수 있는지,
    /// 복사·옮기기는 원본을 읽을 수 있는지와 대상 폴더에 넣을 수 있는지 본다.
    /// 쓰고 있는 파일(공유 위반)·없는 파일은 권한 문제가 아니므로 false.
    /// </summary>
    public static bool Check(FileOpKind kind, IReadOnlyList<string> sources, string? destination = null)
    {
        if (kind is not (FileOpKind.Delete or FileOpKind.Recycle or FileOpKind.Move or FileOpKind.Copy))
        {
            return false;
        }

        var anyFile = false;
        var anyDir = false;
        foreach (var s in sources.Take(MaxChecked))
        {
            if (!IsLocal(s))
            {
                continue;
            }

            var isDir = Directory.Exists(s);
            anyDir |= isDir;
            anyFile |= !isDir;
            if (kind is not FileOpKind.Copy && Denied(s, Delete))
            {
                return true;
            }

            if (kind is FileOpKind.Copy or FileOpKind.Move && Denied(s, ReadData))
            {
                return true;
            }
        }

        if (kind is FileOpKind.Copy or FileOpKind.Move && destination is not null && IsLocal(destination) && (anyFile || anyDir))
        {
            return Denied(destination, (anyFile ? AddFile : 0) | (anyDir ? AddSubdirectory : 0));
        }

        return false;
    }

    /// <summary>이 PC의 고정·이동식 드라이브 위의 경로인가 (C:\…).</summary>
    internal static bool IsLocal(string path) =>
        path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\'
        && Drives.TypeOf(path[..3]) is NativeDriveType.Fixed or NativeDriveType.Removable;

    /// <summary>그 권한으로 열면 "액세스가 거부됨"인가.</summary>
    internal static bool Denied(string path, uint access)
    {
        var p = path.Length >= 248 && !path.StartsWith(@"\\?\", StringComparison.Ordinal) ? @"\\?\" + path : path;
        using var h = CreateFileW(p, access, ShareAll, 0, OpenExisting, BackupSemantics | OpenReparsePoint, 0);
        return h.IsInvalid && Marshal.GetLastPInvokeError() == ErrorAccessDenied;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);
}
