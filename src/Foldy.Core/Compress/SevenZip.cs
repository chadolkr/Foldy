using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Foldy.Core.Compress;

/// <summary>
/// 암호를 건 압축과 ZIP이 아닌 것 풀기: 함께 넣은 7-Zip(<c>tools\7zip\7za.exe</c>, LGPL)을 쓴다. 만드는 것은 7z, AES-256이고 안의 파일 이름까지 가린다.
/// 암호는 명령줄에 쓰지 않고(다른 프로그램이 볼 수 있다) 표준 입력으로만 건넨다.
/// </summary>
internal static partial class SevenZip
{
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "tools", "7zip", "7za.exe");

    /// <returns>7-Zip이 읽지 못해 뺀 파일.</returns>
    public static IReadOnlyList<string> Write(string exe, string output, CompressSelection selection, string password, long partSize, int threads, Action<int>? percent, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var list = Path.Combine(Path.GetTempPath(), $"foldy-{Guid.NewGuid():N}.txt");
        File.WriteAllLines(list, selection.Entries.Select(e => e.Name.Replace('/', Path.DirectorySeparatorChar)), new UTF8Encoding(false));
        try
        {
            var psi = StartInfo(exe, selection.BaseFolder);
            // -mx=1: LZMA2 빠르게 (그래도 보통 ZIP보다 작다), -mhe: 이름 가리기, -spd: 이름의 * ?를 글자 그대로, -ssw: 다른 프로그램이 연 파일도
            foreach (var a in (string[])["a", "-t7z", "-mx=1", "-mhe=on", string.Create(CultureInfo.InvariantCulture, $"-mmt={threads}"), "-p", "-spd", "-ssw", "-y", "-bsp1", "-bso0", "-sccUTF-8", "-scsUTF-8"])
            {
                psi.ArgumentList.Add(a);
            }

            if (partSize > 0)
            {
                psi.ArgumentList.Add(string.Create(CultureInfo.InvariantCulture, $"-v{partSize}b"));
            }

            psi.ArgumentList.Add(output); // 늘 전체 위치라 -로 시작하지 않는다. "--"를 쓰면 @목록도 글자 그대로 읽는다
            psi.ArgumentList.Add("@" + list);
            var (code, text) = Run(psi, password + "\n" + password + "\n", percent, null, ct); // 암호와 확인
            // 0 = 모두, 1 = 읽지 못한 파일이 있음, 그 밖은 실패
            return code switch
            {
                0 => [],
                1 => Skipped(text, selection),
                _ => throw new IOException(Reason(text) ?? string.Create(CultureInfo.InvariantCulture, $"7-Zip: {code}")),
            };
        }
        finally
        {
            File.Delete(list);
        }
    }

    private static ProcessStartInfo StartInfo(string exe, string folder) => new(exe)
    {
        WorkingDirectory = folder,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardInputEncoding = new UTF8Encoding(false),
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };

    /// <summary>무엇이 들었는지 본다. 암호가 없거나 틀려 볼 수 없으면 <see cref="ArchiveInfo.Encrypted"/>만 알린다.</summary>
    public static ArchiveInfo List(string exe, string archive, string? password, CancellationToken ct)
    {
        var psi = StartInfo(exe, Path.GetDirectoryName(archive)!);
        foreach (var a in (string[])["l", "-slt", "-ba", "-spd", "-sccUTF-8", archive])
        {
            psi.ArgumentList.Add(a);
        }

        var lines = new StringBuilder();
        var (code, errors) = Run(psi, password is null ? "" : password + "\n", null, lines, ct);
        var text = lines.ToString();
        if (code != 0)
        {
            var all = text + errors;
            if (password is null && all.Contains("Enter password", StringComparison.Ordinal))
            {
                return new ArchiveInfo(archive, true, 0, 0, []); // 이름까지 가렸다
            }

            // 덜 받은 파일, 조각이 빠진 파일은 까닭 없이 2로만 끝나기도 한다
            throw code == 2 && !all.Contains("ERROR", StringComparison.Ordinal) ? new ArchiveException(ExtractEnd.Broken, "") : Problem(code, all);
        }

        var (files, bytes, encrypted) = (0, 0L, false);
        var runnable = new List<string>();
        string? name = null;
        long size = 0;
        var folder = false;
        foreach (var line in text.Split('\n').Select(l => l.TrimEnd('\r')).Append("Path = "))
        {
            if (line.StartsWith("Path = ", StringComparison.Ordinal))
            {
                if (name is not null && !folder)
                {
                    files++;
                    bytes = checked(bytes + size); // 넘치면 망가진 파일로 본다 (Extractor.Explain)
                    if (CompressScan.IsMailBlocked(name))
                    {
                        runnable.Add(name[(name.LastIndexOfAny(['/', '\\']) + 1)..]);
                    }
                }

                (name, size, folder) = (line[7..], 0, false);
            }
            else if (line.StartsWith("Size = ", StringComparison.Ordinal))
            {
                _ = long.TryParse(line.AsSpan(7), CultureInfo.InvariantCulture, out size);
            }
            else if (line == "Folder = +" || line.StartsWith("Attributes = D", StringComparison.Ordinal))
            {
                folder = true;
            }
            else if (line == "Encrypted = +")
            {
                encrypted = true;
            }
        }

        return new ArchiveInfo(archive, encrypted, files, bytes, runnable);
    }

    /// <summary>폴더 안에 푼다. 폴더 밖을 가리키는 이름은 7-Zip이 막는다.</summary>
    public static void Extract(string exe, string archive, string to, string? password, int threads, Action<int>? percent, CancellationToken ct)
    {
        var psi = StartInfo(exe, to);
        // -aou: 대소문자만 다른 이름은 새 이름으로
        foreach (var a in (string[])["x", "-y", "-aou", "-spd", string.Create(CultureInfo.InvariantCulture, $"-mmt={threads}"), "-bsp1", "-bso0", "-sccUTF-8", "-o" + to, archive])
        {
            psi.ArgumentList.Add(a);
        }

        var (code, errors) = Run(psi, password is null ? "" : password + "\n", percent, null, ct);
        if (code != 0 && !OnlyLinks(errors))
        {
            throw Problem(code, errors);
        }
    }

    /// <summary>링크를 만들지 못한 것뿐인가 (Windows는 권한이 있어야 링크를 만든다). 링크는 어차피 풀지 않는다.</summary>
    private static bool OnlyLinks(string errors)
    {
        var lines = errors.Split('\n').Where(l => l.StartsWith("ERROR", StringComparison.Ordinal)).ToList();
        return lines.Count > 0 && lines.TrueForAll(l => l.Contains("symbolic link", StringComparison.OrdinalIgnoreCase));
    }

    private static Exception Problem(int code, string text)
    {
        var why = Reason(text) ?? string.Create(CultureInfo.InvariantCulture, $"7-Zip: {code}");
        if (text.Contains("Wrong password", StringComparison.Ordinal) || text.Contains("Enter password", StringComparison.Ordinal))
        {
            return new ArchiveException(ExtractEnd.Password, why);
        }

        string[] broken = ["Data Error", "CRC Failed", "Unexpected end", "Cannot open the file as", "Can not open the file as", "Is not archive", "Missing volume", "Headers Error", "Unavailable data", "Unsupported Method", "There are some data after"];
        return broken.Any(b => text.Contains(b, StringComparison.OrdinalIgnoreCase)) ? new ArchiveException(ExtractEnd.Broken, why) : new IOException(why);
    }

    /// <param name="input">표준 입력으로 건넬 글 (암호). 비면 곧바로 닫아 7-Zip이 기다리지 않게 한다.</param>
    /// <param name="output">표준 출력을 모을 곳.</param>
    private static (int Code, string Errors) Run(ProcessStartInfo psi, string input, Action<int>? percent, StringBuilder? output, CancellationToken ct)
    {
        using var p = Process.Start(psi) ?? throw new IOException(psi.FileName);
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
            // 낮추지 못해도 압축은 된다
        }

        var errors = p.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            p.StandardInput.Write(input);
            p.StandardInput.Close();
        }
        catch (IOException)
        {
            // 시작하자마자 끝났다: 아래 종료 코드로 안다
        }

        var buf = new char[256];
        for (int n; (n = p.StandardOutput.Read(buf, 0, buf.Length)) > 0;)
        {
            output?.Append(buf, 0, n);
            if (percent is not null && Percent().Matches(new string(buf, 0, n)) is { Count: > 0 } m && int.TryParse(m[^1].Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var v))
            {
                percent(Math.Min(v, 100));
            }
        }

        p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        return (p.ExitCode, errors.GetAwaiter().GetResult());
    }

    /// <summary>7-Zip이 읽지 못했다고 적은 줄에서 우리가 넣으려던 파일만 고른다.</summary>
    internal static List<string> Skipped(string errors, CompressSelection selection)
    {
        var names = selection.Entries.Where(e => !e.IsFolder).ToDictionary(e => e.Name, e => e.FullPath, StringComparer.OrdinalIgnoreCase);
        var found = new List<string>();
        foreach (var line in errors.Split('\n'))
        {
            var t = line.Trim().Replace('\\', '/');
            if (names.Remove(t, out var full) || (t.IndexOf(" : ", StringComparison.Ordinal) is > 0 and var i && names.Remove(t[..i], out full)))
            {
                found.Add(full);
            }
        }

        return found;
    }

    private static string? Reason(string errors) =>
        errors.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.EndsWith(':')) is { } r ? "7-Zip: " + r : null;

    [GeneratedRegex(@"(\d+)%")]
    private static partial Regex Percent();
}
