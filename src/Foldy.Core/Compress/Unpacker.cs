using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Foldy.Core.Compress;

/// <summary>
/// rar, alz, egg 풀기 (사용자 2026-12-25 "Rar alz egg 압축 세개 파일 압축 풀게 해줄 수 없어?"): 함께 넣은 <c>foldy-unpack.exe</c>(engine/foldy-unpack)가 푼다.
/// 따로 도는 프로그램이라 망가진 압축 파일이 멈추게 해도 Foldy는 그대로다. 암호는 표준 입력으로만 건넨다.
/// </summary>
internal static class Unpacker
{
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "foldy-unpack.exe");

    /// <summary>무엇이 들었는지 본다. 이름까지 가린 rar는 암호를 알기 전에는 <see cref="ArchiveInfo.Encrypted"/>만 알린다.</summary>
    public static ArchiveInfo List(string exe, string archive, string? password, CancellationToken ct)
    {
        var (files, bytes, encrypted) = (0, 0L, false);
        var runnable = new List<string>();
        var (code, why) = Run(exe, ["l", archive], password, line =>
        {
            var p = line.Split('\t', 3);
            if (p is ["F", var size, var name])
            {
                files++;
                bytes = checked(bytes + long.Parse(size, CultureInfo.InvariantCulture)); // 넘치면 망가진 파일로 본다 (Extractor.Explain)
                if (CompressScan.IsMailBlocked(name))
                {
                    runnable.Add(name[(name.LastIndexOfAny(['/', '\\']) + 1)..]);
                }
            }
            else if (line == "E")
            {
                encrypted = true;
            }
        }, ct);
        return code switch
        {
            0 => new ArchiveInfo(archive, encrypted, files, bytes, runnable),
            2 when password is null => new ArchiveInfo(archive, true, 0, 0, []),
            _ => throw Problem(code, why),
        };
    }

    /// <summary>빈 폴더 안에 푼다. 폴더 밖을 가리키는 이름과 링크는 도우미가 뺀다.</summary>
    public static void Extract(string exe, string archive, string to, string? password, int threads, Action<CompressProgress>? progress, CancellationToken ct)
    {
        var (code, why) = Run(exe, ["x", archive, to, threads.ToString(CultureInfo.InvariantCulture)], password, line =>
        {
            if (line.Split('\t', 4) is ["P", var files, var bytes, var name])
            {
                progress?.Invoke(new CompressProgress(int.Parse(files, CultureInfo.InvariantCulture), long.Parse(bytes, CultureInfo.InvariantCulture), name));
            }
        }, ct);
        if (code != 0)
        {
            throw Problem(code, why);
        }
    }

    private static Exception Problem(int code, string why) => code switch
    {
        2 => new ArchiveException(ExtractEnd.Password, why),
        3 => new ArchiveException(ExtractEnd.Broken, why),
        4 => new ArchiveException(ExtractEnd.Unsupported, why),
        5 => new ArchiveException(ExtractEnd.Full, why),
        1 => new IOException(why),
        _ => new ArchiveException(ExtractEnd.Broken, string.Create(CultureInfo.InvariantCulture, $"foldy-unpack: {code}")), // 푸는 코드가 멈췄다
    };

    private static (int Code, string Why) Run(string exe, string[] args, string? password, Action<string> line, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        Array.ForEach(args, psi.ArgumentList.Add);
        using var p = Process.Start(psi) ?? throw new IOException(exe);
        using var stop = ct.Register(() =>
        {
            try
            {
                p.Kill();
            }
            catch (InvalidOperationException)
            {
                // 그새 끝났다
            }
        });
        try
        {
            p.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // 낮추지 못해도 풀 수 있다
        }

        var why = p.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            p.StandardInput.Write(password + "\n");
            p.StandardInput.Close();
        }
        catch (IOException)
        {
            // 시작하자마자 끝났다: 아래 종료 코드로 안다
        }

        while (p.StandardOutput.ReadLine() is { } l)
        {
            line(l);
        }

        p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        return (p.ExitCode, why.GetAwaiter().GetResult().Trim());
    }
}
