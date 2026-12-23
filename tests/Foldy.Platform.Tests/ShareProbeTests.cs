using System.Diagnostics;
using AwesomeAssertions;
using Foldy.Core.Safety;
using Foldy.Platform.SystemInfo;

namespace Foldy.Platform.Tests;

/// <summary>공유 폴더 읽기 (사용자 아이디어 2026-12-23). 관리자 권한이 있는 CI에서는 진짜 공유를 잠깐 만들어 본다.</summary>
public sealed class ShareProbeTests
{
    [Fact]
    public void Reads_without_failing_and_leaves_out_hidden_admin_shares()
    {
        var r = ShareProbe.Read();
        r.Known.Should().BeTrue();
        r.Folders.Should().NotContain(f => f.Name.EndsWith('$') && f.Name.Length <= 6 && (f.Name == "C$" || f.Name == "ADMIN$" || f.Name == "IPC$"));
    }

    [Fact]
    public void Finds_a_share_and_what_guests_could_do()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            Assert.Skip("공유를 만들려면 관리자 권한이 필요하다");
        }

        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "foldy-share-" + Guid.NewGuid().ToString("N"))).FullName;
        var name = "foldytest" + Environment.ProcessId;
        try
        {
            Run("icacls.exe", dir, "/grant", "*S-1-1-0:(OI)(CI)M").Should().Be(0);
            // 그룹 이름은 Windows 언어마다 다르므로 번호에서 얻는다
            var everyone = new System.Security.Principal.SecurityIdentifier("S-1-1-0").Translate(typeof(System.Security.Principal.NTAccount)).Value;
            Run("net.exe", "share", $"{name}={dir}", $"/grant:{everyone},READ").Should().Be(0);
            var r = ShareProbe.Read();
            r.GuestOn.Should().NotBeNull("손님 계정은 늘 있고 켜짐/꺼짐을 알 수 있어야 한다");
            var f = r.Folders.Should().ContainSingle(x => x.Name == name).Subject;
            f.Path.Should().BeEquivalentTo(dir);
            f.Guest.Should().Be(GuestCan.Read, "폴더는 고칠 수 있어도 공유가 읽기만이면 읽기만");
        }
        finally
        {
            Run("net.exe", "share", name, "/delete", "/y");
            Directory.Delete(dir, recursive: true);
        }
    }

    private static int Run(string exe, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true })!;
        p.WaitForExit(30_000).Should().BeTrue();
        return p.ExitCode;
    }
}
