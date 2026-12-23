using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Foldy.Tests.Cloud;

/// <summary>
/// 진짜 Windows 클라우드 파일(OneDrive와 같은 Cloud Files API)로 만든 시험 폴더.
/// 내려받아 줄 프로그램이 없으므로, 온라인 전용 파일의 내용을 읽으면 실패한다. OneDrive가 없는 CI에서도 돈다.
/// </summary>
public sealed unsafe class CloudPlaceholders : IDisposable
{
    /// <summary>
    /// Windows는 프로그램에 따라 클라우드 파일의 재분석 지점을 숨기거나(1) 그대로 보인다(2).
    /// Foldy는 어느 쪽에서나 맞아야 하므로, 링크로 잘못 보기 쉬운 "그대로 보임"으로 시험한다.
    /// </summary>
    static CloudPlaceholders() => _ = RtlSetProcessPlaceholderCompatibilityMode(2);

    public CloudPlaceholders()
    {
        Root = Path.Combine(Path.GetTempPath(), "foldy-cloud-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        fixed (char* name = "FoldyTest")
        fixed (char* version = "1.0")
        {
            var reg = new SyncRegistration
            {
                StructSize = (uint)sizeof(SyncRegistration),
                ProviderName = name,
                ProviderVersion = version,
                ProviderId = new Guid("5c1d6f1e-0a2b-4a67-9a53-3f0c1b7a9d21"),
            };
            // 내려받기는 파일 전체, 폴더 목록은 늘 다 있음 (OneDrive와 같다)
            var pol = new SyncPolicies { StructSize = (uint)sizeof(SyncPolicies), HydrationPrimary = 2, PopulationPrimary = 3 };
            Check(CfRegisterSyncRoot(Root, &reg, &pol, 0));
        }
    }

    public string Root { get; }

    /// <summary>온라인에만 있는 파일.</summary>
    public string OnlineOnly(string relative, long size, DateTime? modifiedUtc = null) => Create(relative, size, modifiedUtc);

    /// <summary>클라우드 폴더. 보통 폴더를 만든 뒤 클라우드 폴더로 바꾼다.</summary>
    public string Folder(string relative)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(path);
        const uint readWrite = 0xC000_0000, shareAll = 7, openExisting = 3, backupSemantics = 0x0200_0000;
        using var h = CreateFileW(path, readWrite, shareAll, 0, openExisting, backupSemantics, 0);
        if (h.IsInvalid)
        {
            throw new Win32Exception();
        }

        Convert(h);
        return path;
    }

    /// <summary>내려받아 둔 파일 (OneDrive "이 장치에서 사용 가능").</summary>
    public string Downloaded(string relative, string text, DateTime? modifiedUtc = null)
    {
        var path = Path.Combine(Root, relative);
        File.WriteAllText(path, text);
        if (modifiedUtc is { } t)
        {
            File.SetCreationTimeUtc(path, t);
            File.SetLastWriteTimeUtc(path, t);
        }

        using var h = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        Convert(h);
        return path;
    }

    public void Dispose()
    {
        _ = CfUnregisterSyncRoot(Root);
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    private string Create(string relative, long size, DateTime? modifiedUtc)
    {
        var path = Path.Combine(Root, relative);
        var time = (modifiedUtc ?? DateTime.UtcNow).ToFileTimeUtc();
        byte id = 1;
        fixed (char* name = Path.GetFileName(relative))
        {
            var info = new PlaceholderInfo
            {
                Name = name,
                Created = time,
                Accessed = time,
                Written = time,
                Changed = time,
                Attributes = (uint)FileAttributes.Normal,
                Size = size,
                Identity = &id,
                IdentityLength = 1,
                Flags = 2, // MARK_IN_SYNC
            };
            Check(CfCreatePlaceholders(Path.GetDirectoryName(path)!, &info, 1, 0, out _));
            Check(info.Result);
        }

        return path;
    }

    private static void Convert(SafeFileHandle handle)
    {
        byte id = 1;
        Check(CfConvertToPlaceholder(handle, &id, 1, 1, null, 0)); // 1: MARK_IN_SYNC
    }

    private static void Check(int hr)
    {
        if (hr < 0)
        {
            throw new Win32Exception(hr);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SyncRegistration
    {
        public uint StructSize;
        public char* ProviderName;
        public char* ProviderVersion;
        public void* RootIdentity;
        public uint RootIdentityLength;
        public void* FileIdentity;
        public uint FileIdentityLength;
        public Guid ProviderId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SyncPolicies
    {
        public uint StructSize;
        public ushort HydrationPrimary;
        public ushort HydrationModifier;
        public ushort PopulationPrimary;
        public ushort PopulationModifier;
        public uint InSync;
        public uint HardLink;
        public uint PlaceholderManagement;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PlaceholderInfo
    {
        public char* Name;
        public long Created;
        public long Accessed;
        public long Written;
        public long Changed;
        public uint Attributes;
        public long Size;
        public void* Identity;
        public uint IdentityLength;
        public uint Flags;
        public int Result;
        public long Usn;
    }

    [DllImport("cldapi.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CfRegisterSyncRoot(string path, SyncRegistration* registration, SyncPolicies* policies, uint flags);

    [DllImport("cldapi.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CfUnregisterSyncRoot(string path);

    [DllImport("cldapi.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CfCreatePlaceholders(string folder, PlaceholderInfo* items, uint count, uint flags, out uint processed);

    [DllImport("cldapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CfConvertToPlaceholder(SafeFileHandle file, void* identity, uint identityLength, uint flags, long* usn, nint overlapped);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern sbyte RtlSetProcessPlaceholderCompatibilityMode(sbyte mode);
}
