using AwesomeAssertions;
using Foldy.Platform.SystemInfo;

namespace Foldy.Platform.Tests;

/// <summary>외장하드 찾기 (2026-12-23). 진짜 USB는 CI에 없으므로, 이어진 방식을 읽을 수 있고 Windows 드라이브가 끼지 않는지만 본다.</summary>
public sealed class ExternalDrivesTests
{
    private static string SystemDrive => Path.GetPathRoot(Environment.SystemDirectory)!;

    [Fact]
    public void Never_offers_the_windows_drive() =>
        ExternalDrives.List().Should().NotContain(d => string.Equals(d.Root, SystemDrive, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Reads_how_the_drive_is_connected() => ExternalDrives.BusOf(SystemDrive).Should().BePositive();

    [Theory]
    [InlineData(7, true)]
    [InlineData(12, true)]
    [InlineData(17, false)]
    [InlineData(11, false)]
    [InlineData(null, false)]
    public void Only_drives_that_can_be_unplugged(int? bus, bool expected) => ExternalDrives.IsPluggable(bus).Should().Be(expected);
}
