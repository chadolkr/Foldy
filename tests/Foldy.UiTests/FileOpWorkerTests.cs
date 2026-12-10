using System.Diagnostics;
using System.Text;
using Foldy.Core.FileSystem;

namespace Foldy.UiTests;

/// <summary>
/// 휴지통·삭제 도우미 (Foldy.exe --file-op, 사용자 제보 2026-11-23). 창 없이 뜨고, 결과 한 줄을 돌려주고 끝나야 한다.
/// Windows 파일 작업이 도우미 안에서 넘어져도 Foldy 창은 남는다.
/// </summary>
[Collection("ui")]
public sealed class FileOpWorkerTests
{
    private static (int Code, List<string> Lines) Run(string? request)
    {
        Assert.SkipWhen(FoldyApp.Exe is null, "Foldy.exe가 없습니다 (dotnet build Foldy.slnx -c Release 먼저)");
        var data = Path.Combine(Path.GetTempPath(), "foldy-worker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        var psi = new ProcessStartInfo(FoldyApp.Exe!, FileOpWorkerProtocol.Argument)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
        };
        psi.Environment["FOLDY_DATA_DIR"] = data;
        using var p = Process.Start(psi)!;
        try
        {
            if (request is not null)
            {
                p.StandardInput.WriteLine(request);
            }

            var lines = new List<string>();
            var reader = Task.Run(() =>
            {
                while (p.StandardOutput.ReadLine() is { } l)
                {
                    lines.Add(l);
                }
            });
            Assert.True(p.WaitForExit(60_000), "도우미가 60초 안에 끝나지 않음");
            reader.Wait(5_000);
            return (p.ExitCode, lines);
        }
        finally
        {
            if (!p.HasExited)
            {
                p.Kill();
            }

            try
            {
                Directory.Delete(data, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static FileOpWorkerResult? LastResult(List<string> lines)
    {
        FileOpWorkerResult? result = null;
        foreach (var l in lines)
        {
            FileOpWorkerProtocol.ReadLine(l, out _, out var r);
            result = r ?? result;
        }

        return result;
    }

    [Fact]
    public void Bad_request_gets_a_failure_line_and_no_window()
    {
        var (code, lines) = Run("not a request");
        Assert.Equal(2, code);
        var r = LastResult(lines);
        Assert.NotNull(r);
        Assert.False(r.Succeeded);
    }

    [Fact]
    public void Recycling_a_missing_folder_fails_softly()
    {
        var missing = Path.Combine(Path.GetTempPath(), "foldy-no-such-" + Guid.NewGuid().ToString("N"), "node_modules");
        var (code, lines) = Run(FileOpWorkerProtocol.WriteRequest(new FileOpWorkerRequest("Recycle", [missing], 0)));
        Assert.Equal(1, code);
        var r = LastResult(lines);
        Assert.NotNull(r);
        Assert.False(r.Succeeded);
        Assert.False(string.IsNullOrEmpty(r.Error));
    }

    /// <summary>
    /// 관리자 도우미 (Foldy.exe --file-op-admin, 1.21.4): Foldy가 만든 파이프에 붙어 옮기기 하나를 하고 결과를 돌려준다.
    /// 시험에서는 UAC 없이 바로 띄운다 (Foldy는 runas로 띄운다).
    /// </summary>
    [Fact]
    public async Task Admin_helper_moves_through_the_pipe_foldy_made()
    {
        Assert.SkipWhen(FoldyApp.Exe is null, "Foldy.exe가 없습니다 (dotnet build Foldy.slnx -c Release 먼저)");
        var dir = Path.Combine(Path.GetTempPath(), "foldy-admin-ui-" + Guid.NewGuid().ToString("N"));
        var dest = Directory.CreateDirectory(Path.Combine(dir, "대상")).FullName;
        var file = Path.Combine(dir, "옮길 파일.txt");
        File.WriteAllText(file, "x");
        var name = FileOpWorkerProtocol.NewAdminPipeName();
        try
        {
            using var server = new System.IO.Pipes.NamedPipeServerStream(name, System.IO.Pipes.PipeDirection.InOut, 1,
                System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous);
            var psi = new ProcessStartInfo(FoldyApp.Exe!, $"{FileOpWorkerProtocol.AdminArgument} {name}") { UseShellExecute = false };
            psi.Environment["FOLDY_DATA_DIR"] = dir;
            using var p = Process.Start(psi)!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await server.WaitForConnectionAsync(timeout.Token);
            var utf8 = new UTF8Encoding(false);
            using var reader = new StreamReader(server, utf8, false, 4096, leaveOpen: true);
            // StreamWriter를 쓰지 않는다: 도우미가 끝나 파이프가 닫힌 뒤 StreamWriter.Dispose가 Flush하다 "Pipe is broken"으로
            // 시험이 가끔 실패했다 (v1.22.0 릴리스 빌드). 요청 한 줄만 바로 써 보낸다.
            await server.WriteAsync(utf8.GetBytes(FileOpWorkerProtocol.WriteRequest(new FileOpWorkerRequest("Move", [file], 0, dest)) + "\n"), timeout.Token);
            await server.FlushAsync(timeout.Token);
            FileOpWorkerResult? result = null;
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                FileOpWorkerProtocol.ReadLine(line, out _, out var r);
                result = r ?? result;
            }

            await p.WaitForExitAsync(timeout.Token);
            Assert.NotNull(result);
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(0, p.ExitCode);
            Assert.False(File.Exists(file));
            Assert.True(File.Exists(Path.Combine(dest, "옮길 파일.txt")));
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-foldy-pipe")]
    public void Admin_helper_refuses_pipes_foldy_did_not_name(string pipe)
    {
        Assert.SkipWhen(FoldyApp.Exe is null, "Foldy.exe가 없습니다 (dotnet build Foldy.slnx -c Release 먼저)");
        var psi = new ProcessStartInfo(FoldyApp.Exe!, $"{FileOpWorkerProtocol.AdminArgument} {pipe}".TrimEnd()) { UseShellExecute = false };
        psi.Environment["FOLDY_DATA_DIR"] = Path.GetTempPath();
        using var p = Process.Start(psi)!;
        Assert.True(p.WaitForExit(30_000), "도우미가 30초 안에 끝나지 않음");
        Assert.Equal(2, p.ExitCode);
    }
}
