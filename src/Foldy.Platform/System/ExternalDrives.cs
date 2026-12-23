using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Foldy.Platform.SystemInfo;

public sealed record ExternalDrive(string Root, string? Label, ulong Free, ulong Total);

/// <summary>
/// 선을 뽑을 수 있는 드라이브(USB 외장하드·USB 메모리·SD 카드). 외장하드는 Windows가 "고정 디스크"라고 하므로 이어진 방식(버스)을 물어본다.
/// 드라이브를 열어 보므로 화면 스레드에서 부르지 않는다. 관리자 권한은 필요 없다 (읽기·쓰기 권한 없이 연다).
/// </summary>
public static class ExternalDrives
{
    private const uint QueryProperty = 0x002D1400; // IOCTL_STORAGE_QUERY_PROPERTY
    private const int BusTypeOffset = 28; // STORAGE_DEVICE_DESCRIPTOR.BusType

    public static IReadOnlyList<ExternalDrive> List()
    {
        var system = Path.GetPathRoot(Environment.SystemDirectory);
        var list = new List<ExternalDrive>();
        foreach (var (root, type) in Drives.List())
        {
            if (string.Equals(root, system, StringComparison.OrdinalIgnoreCase)
                || !(type == NativeDriveType.Removable || (type == NativeDriveType.Fixed && IsPluggable(BusOf(root)))))
            {
                continue;
            }

            // 카드가 없는 카드 읽기 장치, 암호를 풀지 않은 드라이브는 크기를 알 수 없다
            var d = Drives.Details(root);
            if (d is { Free: { } free, Total: { } total } && total > 0)
            {
                list.Add(new ExternalDrive(root, d.Label, free, total));
            }
        }

        return list;
    }

    // STORAGE_BUS_TYPE: 1394 = 4, USB = 7, SD = 12, MMC = 13
    internal static bool IsPluggable(int? bus) => bus is 4 or 7 or 12 or 13;

    internal static int? BusOf(string root)
    {
        using var h = CreateFileW(@"\\.\" + root.TrimEnd('\\'), 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid)
        {
            return null;
        }

        var query = new byte[12]; // StorageDeviceProperty = 0, PropertyStandardQuery = 0
        var output = new byte[1024];
        return DeviceIoControl(h, QueryProperty, query, query.Length, output, output.Length, out var got, 0) && got >= BusTypeOffset + 4
            ? BitConverter.ToInt32(output, BusTypeOffset)
            : null;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, nint overlapped);
}
