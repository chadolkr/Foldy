using Foldy.Core.Diagnostics;

namespace Foldy.Core.Tests;

/// <summary>관리자로 시작된 Foldy가 일반 권한으로 다시 뜰 때 인자를 잃지 않는다 (2026-12-16 "갑자기 화면에 뜬다").</summary>
public sealed class RelaunchArgsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "foldy-relaunch-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public RelaunchArgsTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "Foldy.deelevate");
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Gather_argument_survives_the_relaunch_once()
    {
        RelaunchArgs.Save(_path, ["--gather"]);

        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().Equal("--gather");
        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().BeNull("한 번 꺼내면 다음 실행은 보통 실행이다");
        File.Exists(_path).Should().BeTrue("방금 다시 띄웠다는 표시는 남아 되풀이를 막는다");
    }

    [Fact]
    public void Paths_with_spaces_and_quotes_come_back_as_they_were()
    {
        RelaunchArgs.Save(_path, [@"D:\내 폴더\a ""b""", "--quick-search"]);

        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().Equal(@"D:\내 폴더\a ""b""", "--quick-search");
    }

    [Fact]
    public void Old_marker_is_not_used()
    {
        RelaunchArgs.Save(_path, ["--gather"]);

        RelaunchArgs.Take(_path, DateTime.UtcNow + RelaunchArgs.Fresh + TimeSpan.FromSeconds(1)).Should().BeNull();
    }

    [Fact]
    public void Empty_missing_or_broken_marker_gives_nothing()
    {
        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().BeNull();
        File.WriteAllText(_path, "");
        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().BeNull();
        File.WriteAllText(_path, "{not json");
        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().BeNull();
        RelaunchArgs.Save(_path, []);
        RelaunchArgs.Take(_path, DateTime.UtcNow).Should().BeNull();
    }
}
