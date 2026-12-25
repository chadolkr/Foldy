using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Foldy.Core.Compress;

/// <summary>
/// 암호를 건 압축: 함께 넣은 7-Zip(<c>tools\7zip\7za.exe</c>, LGPL)으로 7z를 만든다. AES-256이고 안의 파일 이름까지 가린다.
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
            var psi = new ProcessStartInfo(exe)
            {
                WorkingDirectory = selection.BaseFolder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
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
            return Run(psi, selection, password, percent, ct);
        }
        finally
        {
            File.Delete(list);
        }
    }

    private static List<string> Run(ProcessStartInfo psi, CompressSelection selection, string password, Action<int>? percent, CancellationToken ct)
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
            p.StandardInput.Write(password + "\n" + password + "\n"); // 암호와 확인
            p.StandardInput.Close();
        }
        catch (IOException)
        {
            // 시작하자마자 끝났다: 아래 종료 코드로 안다
        }

        var buf = new char[256];
        for (int n; (n = p.StandardOutput.Read(buf, 0, buf.Length)) > 0;)
        {
            if (Percent().Matches(new string(buf, 0, n)) is { Count: > 0 } m && int.TryParse(m[^1].Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var v))
            {
                percent?.Invoke(Math.Min(v, 100));
            }
        }

        p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        var text = errors.GetAwaiter().GetResult();
        // 0 = 모두, 1 = 읽지 못한 파일이 있음, 그 밖은 실패
        if (p.ExitCode is not (0 or 1))
        {
            throw new IOException(Reason(text) ?? string.Create(CultureInfo.InvariantCulture, $"7-Zip: {p.ExitCode}"));
        }

        return p.ExitCode == 0 ? [] : Skipped(text, selection);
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
