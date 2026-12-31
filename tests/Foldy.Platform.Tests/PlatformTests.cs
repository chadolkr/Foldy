using Foldy.Platform.Shell;
using Foldy.Platform.SystemInfo;

namespace Foldy.Platform.Tests;

/// <summary>IFileOperation 실제 동작 (충돌이 없는 경우라 확인 창이 뜨지 않는다).</summary>
public sealed class FileOperationsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "foldy-fo-" + Guid.NewGuid().ToString("N"));

    public FileOperationsTests()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "src"));
        Directory.CreateDirectory(Path.Combine(_dir, "dst"));
        File.WriteAllText(Path.Combine(_dir, "src", "한글.txt"), "내용");
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    private static Task<FileOpOutcome> Run(FileOpRequest r) =>
        FileOperations.RunAsync(r, IntPtr.Zero, null, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Copy_move_rename_newfolder_delete()
    {
        var src = Path.Combine(_dir, "src", "한글.txt");
        var dst = Path.Combine(_dir, "dst");

        var copy = await Run(new FileOpRequest(FileOpKind.Copy, [src], dst));
        copy.Succeeded.Should().BeTrue(copy.Error);
        File.ReadAllText(Path.Combine(dst, "한글.txt")).Should().Be("내용");

        var rename = await Run(new FileOpRequest(FileOpKind.Rename, [Path.Combine(dst, "한글.txt")], NewName: "바뀜.txt"));
        rename.Succeeded.Should().BeTrue(rename.Error);
        File.Exists(Path.Combine(dst, "바뀜.txt")).Should().BeTrue();

        var nf1 = await Run(new FileOpRequest(FileOpKind.NewFolder, [dst], dst, "새 폴더"));
        var nf2 = await Run(new FileOpRequest(FileOpKind.NewFolder, [dst], dst, "새 폴더"));
        nf1.Succeeded.Should().BeTrue(nf1.Error);
        nf2.Succeeded.Should().BeTrue(nf2.Error);
        nf2.CreatedPath.Should().NotBe(nf1.CreatedPath, "같은 이름이면 자동으로 다른 이름 (새 폴더 (2))");
        Directory.GetDirectories(dst).Should().HaveCount(2);

        var move = await Run(new FileOpRequest(FileOpKind.Move, [Path.Combine(dst, "바뀜.txt")], Path.Combine(_dir, "src")));
        move.Succeeded.Should().BeTrue(move.Error);
        File.Exists(Path.Combine(_dir, "src", "바뀜.txt")).Should().BeTrue();

        var del = await Run(new FileOpRequest(FileOpKind.Delete, [Path.Combine(_dir, "src", "바뀜.txt")], NoConfirm: true));
        del.Succeeded.Should().BeTrue(del.Error);
        File.Exists(Path.Combine(_dir, "src", "바뀜.txt")).Should().BeFalse();
    }

    /// <summary>
    /// 같은 폴더에 복사본 만들기 (1.22.1): 제 폴더로 복사하면 Windows가 탐색기와 똑같이 "이름 - 복사본"(Windows 언어)을 붙인다.
    /// 묻는 창 없이, 두 번 하면 두 개. 폴더는 안의 것까지.
    /// </summary>
    [Fact]
    public async Task Copy_into_its_own_folder_gets_explorer_copy_name()
    {
        var folder = Path.Combine(_dir, "src");
        var file = Path.Combine(folder, "한글.txt");
        var sub = Path.Combine(folder, "사진");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "a.jpg"), "그림");

        // 묻는 창이 뜨면 시험이 멈추므로 시간 제한을 둔다 (창이 뜨면 실패)
        var limit = TimeSpan.FromSeconds(60);
        var r = await Run(new FileOpRequest(FileOpKind.Copy, [file, sub], folder, RenameOnCollision: true)).WaitAsync(limit, TestContext.Current.CancellationToken);
        r.Succeeded.Should().BeTrue(r.Error);
        var r2 = await Run(new FileOpRequest(FileOpKind.Copy, [file], folder, RenameOnCollision: true)).WaitAsync(limit, TestContext.Current.CancellationToken);
        r2.Succeeded.Should().BeTrue(r2.Error);

        var files = Directory.GetFiles(folder).Select(Path.GetFileName).ToArray();
        files.Should().HaveCount(3).And.Contain("한글.txt");
        files.Where(n => n != "한글.txt").Should().OnlyContain(n => n!.StartsWith("한글 - ", StringComparison.Ordinal) && n.EndsWith(".txt", StringComparison.Ordinal),
            "탐색기와 같은 \"이름 - 복사본.확장자\" (영어 Windows는 \"- Copy\")");
        var dirs = Directory.GetDirectories(folder).Select(Path.GetFileName).ToArray();
        dirs.Should().HaveCount(2);
        var copied = Path.Combine(folder, dirs.Single(n => n != "사진")!);
        copied.Should().StartWith(Path.Combine(folder, "사진 - "));
        File.ReadAllText(Path.Combine(copied, "a.jpg")).Should().Be("그림");
        File.ReadAllText(file).Should().Be("내용", "원본은 그대로");
        r2.CreatedPath.Should().NotBeNull().And.NotBe(file, "새로 생긴 복사본을 알려 줘야 골라 둘 수 있다");
    }

    [Fact]
    public async Task Missing_source_reports_error_without_throwing()
    {
        var r = await Run(new FileOpRequest(FileOpKind.Copy, [Path.Combine(_dir, "없음.txt")], _dir, NoConfirm: true));
        r.Succeeded.Should().BeFalse();
        r.Error.Should().NotBeNullOrEmpty();
    }
}

public class ShellInfoTests
{
    [Fact]
    public void Type_names_and_icons_without_disk_access()
    {
        ShellInfo.TypeName("a.txt", false).Should().NotBeNullOrWhiteSpace();
        ShellInfo.TypeName("폴더", true).Should().Be("파일 폴더");
        var icon = ShellInfo.GenericIcon(".txt", isFolder: false);
        icon.Should().NotBe(IntPtr.Zero);
        ShellInfo.DestroyIcon(icon);
    }

    [Fact]
    public void Drives_list_contains_system_drive()
    {
        var sys = Path.GetPathRoot(Environment.SystemDirectory)!;
        Drives.List().Should().Contain(d => string.Equals(d.Root, sys, StringComparison.OrdinalIgnoreCase) && d.Type == NativeDriveType.Fixed);
        Drives.Details(sys).Total.Should().BeGreaterThan(0UL);
    }
}

public class TerminalTests
{
    [Fact]
    public void Admin_cmd_on_unc_uses_pushd()
    {
        var psi = Terminals.Build(@"\\server\share\dir", ShellKind.Cmd, elevated: true, useWindowsTerminal: false);
        psi.Arguments.Should().Contain("pushd \"\\\\server\\share\\dir\"");
        psi.Verb.Should().Be("runas");
        psi.WorkingDirectory.Should().BeEmpty("UNC는 작업 폴더로 못 쓴다");
    }

    [Fact]
    public void Admin_powershell_passes_path_as_command_with_quotes_escaped()
    {
        var psi = Terminals.Build(@"C:\it's here", ShellKind.WindowsPowerShell, elevated: true, useWindowsTerminal: false);
        psi.Arguments.Should().Contain("Set-Location -LiteralPath 'C:\\it''s here'");
    }

    [Fact]
    public void Drive_root_does_not_break_quotes()
    {
        var psi = Terminals.Build(@"C:\", ShellKind.WindowsPowerShell, elevated: true, useWindowsTerminal: false);
        psi.Arguments.Should().Contain(@"Set-Location -LiteralPath 'C:\.'");
        psi.Arguments.Should().NotContain(@"\'""");
    }

    [Fact]
    public void Admin_never_goes_through_windows_terminal()
    {
        var psi = Terminals.Build(@"C:\Windows", ShellKind.Cmd, elevated: true, useWindowsTerminal: true);
        Path.GetFileName(psi.FileName).Should().BeEquivalentTo("cmd.exe");
        psi.Verb.Should().Be("runas");
    }

    [Fact]
    public void Windows_terminal_gets_shell_by_name_and_safe_dir()
    {
        var psi = Terminals.Build(@"D:\", ShellKind.Cmd, elevated: false, useWindowsTerminal: true);
        if (Path.GetFileName(psi.FileName).Equals("wt.exe", StringComparison.OrdinalIgnoreCase))
        {
            psi.Arguments.Should().Be("-d \"D:\\.\" cmd.exe");
        }
    }

    [Fact]
    public void Normal_local_uses_working_directory()
    {
        var psi = Terminals.Build(@"C:\Windows", ShellKind.Cmd, elevated: false, useWindowsTerminal: false);
        psi.WorkingDirectory.Should().Be(@"C:\Windows");
        psi.Verb.Should().BeNullOrEmpty();
    }
}

public class AssociationTests
{
    [Fact]
    public void Txt_has_an_association_and_unknown_does_not()
    {
        Associations.Executable(".txt").Should().NotBeNull("메모장이 기본 연결");
        Associations.Executable(".foldy-unknown-ext-zz").Should().BeNull();
    }
}

/// <summary>단일 인스턴스: 두 번째 Foldy는 첫 Foldy에 인자를 넘기고 끝난다.</summary>
public sealed class SingleInstanceTests
{
    private static string Key() => "FoldyTest" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Only_the_first_owns_and_args_reach_it()
    {
        var key = Key();
        SingleInstance.IsRunning(key).Should().BeFalse();
        using var first = SingleInstance.Acquire(key);
        first.IsFirst.Should().BeTrue();
        SingleInstance.IsRunning(key).Should().BeTrue();
        using var got = new ManualResetEventSlim();
        string[]? received = null;
        first.StartServer(a =>
        {
            received = a;
            got.Set();
        });

        // 두 번째 Foldy (실제로는 다른 프로세스)
        var sent = await Task.Run(() =>
        {
            using var second = SingleInstance.Acquire(key);
            second.IsFirst.Should().BeFalse();
            return second.TrySendToFirst([@"C:\한글 폴더", "--x"], TimeSpan.FromSeconds(5));
        });

        sent.Should().BeTrue();
        got.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        received.Should().Equal(@"C:\한글 폴더", "--x");
    }

    [Fact]
    public async Task Serves_more_than_one_request()
    {
        var key = Key();
        using var first = SingleInstance.Acquire(key);
        var count = 0;
        first.StartServer(_ => Interlocked.Increment(ref count));
        for (var i = 0; i < 3; i++)
        {
            (await Task.Run(() =>
            {
                using var other = SingleInstance.Acquire(key);
                return other.TrySendToFirst([], TimeSpan.FromSeconds(5));
            })).Should().BeTrue();
        }

        SpinWait.SpinUntil(() => Volatile.Read(ref count) == 3, TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    [Fact]
    public async Task Send_fails_fast_when_nobody_listens()
    {
        var key = Key();
        using var first = SingleInstance.Acquire(key); // 잡기만 하고 서버는 열지 않음 (멈춘 Foldy)
        var ok = await Task.Run(() =>
        {
            using var second = SingleInstance.Acquire(key);
            return second.TrySendToFirst(["a"], TimeSpan.FromMilliseconds(500));
        });
        ok.Should().BeFalse();
    }

    /// <summary>
    /// 단축키 도우미(engine/foldy-hotkey, user_hash 시험)가 같은 파이프 이름을 만들어야 꺼진 줄 알고 Foldy를 또 띄우지 않는다.
    /// 예전 string.GetHashCode는 프로세스마다 값이 달라 두 번째 Foldy가 첫 Foldy를 못 찾았다.
    /// </summary>
    [Fact]
    public void User_hash_is_stable_and_matches_the_helper()
    {
        SingleInstance.UserHash("david").Should().Be(0x73d6ce3du);
        SingleInstance.UserHash("DAVID").Should().Be(0x73d6ce3du);
        SingleInstance.UserHash("차선생").Should().Be(0x8ffa604bu);
        using var me = SingleInstance.Acquire(Key());
        me.PipeName.Should().EndWith("." + SingleInstance.UserHash(Environment.UserName).ToString("x8", System.Globalization.CultureInfo.InvariantCulture) + ".activate");
    }

    [Fact]
    public async Task Released_after_dispose()
    {
        var key = Key();
        var first = SingleInstance.Acquire(key);
        first.IsFirst.Should().BeTrue();
        first.Dispose();
        (await Task.Run(() =>
        {
            using var next = SingleInstance.Acquire(key);
            return next.IsFirst;
        })).Should().BeTrue();
    }
}

/// <summary>단축키 도우미(foldy-hotkey.exe)에 건네는 값: 도우미 parse_config 시험과 같은 형식.</summary>
public class QuickSearchKeyAgentFormatTests
{
    [Fact]
    public void Key_line_is_modifier_bits_and_virtual_key()
    {
        QuickSearchKeyAgent.FormatKey(0x2, 0x20).Should().Be("2 32", "Ctrl+Space");
        QuickSearchKeyAgent.FormatKey(0x2 | 0x4, 0x46).Should().Be("6 70", "Ctrl+Shift+F");
        QuickSearchKeyAgent.Off.Should().Be("off");
    }

    /// <summary>주기 모으기 설정 한 줄: 도우미 parse_gather 시험과 같은 형식 (몇 시간마다, 또는 off).</summary>
    [Fact]
    public void Gather_line_is_hours_or_off()
    {
        QuickSearchKeyAgent.GatherLine(TimeSpan.FromHours(1)).Should().Be("1");
        QuickSearchKeyAgent.GatherLine(TimeSpan.FromHours(6)).Should().Be("6");
        QuickSearchKeyAgent.GatherLine(TimeSpan.FromDays(1)).Should().Be("24");
        QuickSearchKeyAgent.GatherLine(TimeSpan.FromMinutes(10)).Should().Be("1", "1시간보다 짧게는 띄우지 않는다");
        QuickSearchKeyAgent.GatherLine(null).Should().Be("off");
        QuickSearchKeyAgent.KeyWindowName.Should().Be("key", "도우미 KEY_WINDOW_NAME과 같아야 한다");
        QuickSearchKeyAgent.GatherFileName.Should().Be("gather-every.txt");
    }

    [Fact]
    public void Run_command_survives_spaces_in_the_path() =>
        QuickSearchKeyAgent.RunCommand(@"C:\Program Files\Foldy\foldy-hotkey.exe").Should().Be(@"""C:\Program Files\Foldy\foldy-hotkey.exe""");
}

public class RecycleBinTests
{
    [Fact]
    public void Query_returns_totals() =>
        Foldy.Platform.Shell.RecycleBin.Query().Should().NotBeNull("SHQueryRecycleBin은 휴지통이 비어 있어도 성공한다");
}

/// <summary>1.25.0 Ctrl+Z: 휴지통에서 되살리기 ($I 이름표 읽기, 원래 자리로 옮기기, 진짜 휴지통까지).</summary>
public sealed class RecycleRestoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "foldy-rr-" + Guid.NewGuid().ToString("N"));

    public RecycleRestoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }

        GC.SuppressFinalize(this);
    }

    private static byte[] InfoV2(string original, DateTime deletedUtc)
    {
        var name = System.Text.Encoding.Unicode.GetBytes(original + "\0");
        var b = new byte[28 + name.Length];
        BitConverter.GetBytes(2L).CopyTo(b, 0);
        BitConverter.GetBytes(3L).CopyTo(b, 8);
        BitConverter.GetBytes(deletedUtc.ToFileTimeUtc()).CopyTo(b, 16);
        BitConverter.GetBytes(name.Length / 2).CopyTo(b, 24);
        name.CopyTo(b, 28);
        return b;
    }

    [Fact]
    public void Info_file_is_read()
    {
        var when = new DateTime(2026, 12, 10, 1, 2, 3, DateTimeKind.Utc);
        var parsed = RecycleRestore.ParseInfo(InfoV2(@"C:\문서\보고서.docx", when));
        parsed.Should().NotBeNull();
        parsed!.Value.OriginalPath.Should().Be(@"C:\문서\보고서.docx");
        parsed.Value.DeletedUtc.Should().Be(when);
        RecycleRestore.ParseInfo(new byte[10]).Should().BeNull();
    }

    [Fact]
    public void Newest_matching_item_goes_back_and_an_existing_file_is_not_overwritten()
    {
        var bin = Path.Combine(_dir, "bin");
        Directory.CreateDirectory(bin);
        var target = Path.Combine(_dir, "home", "a.txt");
        var now = DateTime.UtcNow;
        File.WriteAllBytes(Path.Combine(bin, "$IOLD.txt"), InfoV2(target, now.AddMinutes(-10)));
        File.WriteAllText(Path.Combine(bin, "$ROLD.txt"), "old");
        File.WriteAllBytes(Path.Combine(bin, "$INEW.txt"), InfoV2(target, now));
        File.WriteAllText(Path.Combine(bin, "$RNEW.txt"), "new");

        RecycleRestore.Restore([target], now.AddMinutes(-1), _ => bin).Should().Equal(target);
        File.ReadAllText(target).Should().Be("new", "지운 시각 뒤의 가장 최근 것");
        File.Exists(Path.Combine(bin, "$INEW.txt")).Should().BeFalse();

        RecycleRestore.Restore([target], now.AddHours(-1), _ => bin).Should().BeEmpty("같은 이름이 이미 있으면 덮어쓰지 않는다");
        File.ReadAllText(target).Should().Be("new");
    }

    [Fact]
    public async Task A_file_sent_to_the_real_recycle_bin_comes_back()
    {
        var file = Path.Combine(_dir, "되살리기.txt");
        File.WriteAllText(file, "내용");
        var since = DateTime.UtcNow.AddSeconds(-5);
        var r = await FileOperations.RunAsync(new FileOpRequest(FileOpKind.Recycle, [file], NoConfirm: true), IntPtr.Zero, null, TestContext.Current.CancellationToken);
        r.Succeeded.Should().BeTrue(r.Error);
        File.Exists(file).Should().BeFalse();

        RecycleRestore.Restore([file], since).Should().Equal(file);
        File.ReadAllText(file).Should().Be("내용");
    }
}
