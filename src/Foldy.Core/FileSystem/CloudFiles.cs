using System.Runtime.InteropServices;

namespace Foldy.Core.FileSystem;

/// <summary>
/// OneDrive 같은 Windows 클라우드 파일(Files On-Demand)과 진짜 링크를 구분한다.
/// OneDrive 폴더의 파일과 폴더는 내려받은 것까지 모두 "재분석 지점"이다. Windows가 보통은 이 표시를 숨겨 주지만
/// 프로그램에 따라 그대로 보이고, 그때 속성만 보면 링크(정션·심볼릭 링크)로 잘못 안다.
/// 재분석 지점의 종류(태그)를 목록에서 읽어 가른다. 파일을 열지 않으므로 내려받기가 생기지 않는다.
/// </summary>
public static partial class CloudFiles
{
    // FILE_ATTRIBUTE_RECALL_ON_OPEN, FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS
    private const FileAttributes OnlineOnlyMask = FileAttributes.Offline | (FileAttributes)0x0004_0000 | (FileAttributes)0x0040_0000;

    /// <summary>다른 이름을 가리키는 태그 표시 (IsReparseTagNameSurrogate). 정션·심볼릭 링크에는 있고 클라우드 파일에는 없다.</summary>
    private const uint NameSurrogate = 0x2000_0000;

    private const int FindExInfoBasic = 1;
    private const int FindFirstExLargeFetch = 2;

    /// <summary>온라인에만 있어서 내용을 읽으면 내려받기가 시작되는 파일인가.</summary>
    public static bool IsOnlineOnly(FileAttributes attributes) => (attributes & OnlineOnlyMask) != 0;

    /// <summary>디스크에서 속성을 읽어 본다. 속성 읽기는 내려받기를 일으키지 않는다. 읽지 못하면 false.</summary>
    public static bool IsOnlineOnly(string path)
    {
        try
        {
            return IsOnlineOnly(File.GetAttributes(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// 따라가면 안 되는 진짜 링크인가. 보통 파일·폴더와 클라우드 파일은 false.
    /// 종류를 알 수 없으면 true: 지우기가 링크 너머의 파일까지 지우지 않게 안전한 쪽으로.
    /// </summary>
    public static bool IsLink(string path, FileAttributes attributes)
    {
        if ((attributes & FileAttributes.ReparsePoint) == 0)
        {
            return false;
        }

        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        var h = FindFirstFileExW(Search.WinDirList.Extended(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))), FindExInfoBasic, out var d, 0, 0, 0);
        if (h == -1)
        {
            return true;
        }

        FindClose(h);
        return IsLink(d);
    }

    /// <summary>폴더 안에서 진짜 링크인 것의 이름을 목록 한 번으로 모은다. 목록을 읽지 못하면 null.</summary>
    public static IReadOnlySet<string>? LinkNames(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var h = FindFirstFileExW(Path.Join(Search.WinDirList.Extended(Path.GetFullPath(folder)), "*"), FindExInfoBasic, out var d, 0, 0, FindFirstExLargeFetch);
        if (h == -1)
        {
            return null;
        }

        try
        {
            var links = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            do
            {
                if (IsLink(d))
                {
                    links.Add(NameOf(d));
                }
            }
            while (FindNextFileW(h, out d));
            return links;
        }
        finally
        {
            FindClose(h);
        }
    }

    internal static bool IsLinkTag(uint tag) => (tag & NameSurrogate) != 0;

    private static bool IsLink(in FindData d) => ((FileAttributes)d.Attributes & FileAttributes.ReparsePoint) != 0 && IsLinkTag(d.ReparseTag);

    private static unsafe string NameOf(in FindData d)
    {
        fixed (char* p = d.FileName)
        {
            return new string(p);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private unsafe struct FindData
    {
        public uint Attributes;
        public long Created;
        public long Accessed;
        public long Written;
        public uint SizeHigh;
        public uint SizeLow;
        public uint ReparseTag;
        public uint Reserved1;
        public fixed char FileName[260];
        public fixed char ShortName[14];
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint FindFirstFileExW(string path, int level, out FindData data, int searchOp, nint filter, int flags);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FindNextFileW(nint handle, out FindData data);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FindClose(nint handle);
}
