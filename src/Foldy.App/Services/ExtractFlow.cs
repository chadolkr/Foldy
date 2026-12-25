using System.IO;
using System.Windows;
using Foldy.Core.Compress;
using Foldy.Core.Localization;
using Foldy.Presentation.Files;
using Foldy.Presentation.Navigation;
using Foldy.Presentation.Shell;

namespace Foldy.App.Services;

/// <summary>
/// 압축 풀기 (사용자 2026-12-25): 암호가 걸렸으면 암호를, 그다음 어디에 풀지만 묻는다. 있던 파일은 덮어쓰지 않고 압축 파일은 그대로 둔다.
/// </summary>
public static class ExtractFlow
{
    private static readonly string[] Unsupported = [".cab", ".lzh", ".arj", ".ace", ".zipx", ".zst"];

    private static (string, string) C(string id, string label) => (id, label);

    /// <summary>오른쪽 클릭 메뉴에 [압축 풀기]를 보일지.</summary>
    public static bool CanExtract(IReadOnlyList<string> paths) => paths.Count > 0 && paths.All(Extractor.IsArchive);

    public static async Task RunAsync(Window owner, ShellViewModel shell, IReadOnlyList<string> paths, string? here)
    {
        var w = new GuideWindow(Loc.T("ex.title")) { Owner = owner, EchoChoices = true };
        w.Show();
        try
        {
            if (!paths.Any(p => Extractor.IsArchive(p) || IsUnsupported(p)))
            {
                paths = await PickAsync(w, here);
            }

            if (!w.IsClosed && paths.Count > 0)
            {
                await ExtractAsync(w, shell, paths);
            }
        }
        finally
        {
            if (!w.IsClosed)
            {
                w.Close();
            }
        }
    }

    private static bool IsUnsupported(string path) => Unsupported.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static async Task<IReadOnlyList<string>> PickAsync(GuideWindow w, string? here)
    {
        while (await w.AskAsync(Loc.T("ex.need"), C("files", Loc.T("cz.pickFiles")), C("close", Loc.T("dlg.cancel"))) == "files")
        {
            var f = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc.T("ex.title"),
                Multiselect = true,
                InitialDirectory = here ?? "",
                Filter = Loc.T("ex.filter") + "|*.zip;*.7z;*.001;*.tar;*.gz;*.tgz;*.bz2;*.tbz2;*.xz;*.txz;*.rar;*.alz;*.egg",
            };
            if (f.ShowDialog(w) == true)
            {
                return f.FileNames;
            }
        }

        return [];
    }

    private static async Task ExtractAsync(GuideWindow w, ShellViewModel shell, IReadOnlyList<string> paths)
    {
        if (paths.Any(PathUtil.IsSftp))
        {
            await w.AskAsync(Loc.T("ex.remote"), C("close", Loc.T("cf.close")));
            return;
        }

        // 나눈 압축은 어느 조각을 골라도 첫 조각부터 한 번만 푼다
        var archives = paths.Where(Extractor.IsArchive).Select(Extractor.FirstPart).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var problems = paths.Where(p => !Extractor.IsArchive(p)).Select(p => Loc.F("ex.unsupported", Path.GetFileName(p))).ToList();
        var made = new List<string>();
        string? folder = null;
        foreach (var a in archives)
        {
            var (end, where) = await OneAsync(w, shell, a, folder, made, problems);
            folder = where ?? folder;
            if (w.IsClosed || !end)
            {
                break; // 그만뒀다
            }
        }

        if (w.IsClosed || (made.Count == 0 && problems.Count == 0))
        {
            return;
        }

        if (made.Count > 0)
        {
            DescribeDone(w, made);
        }

        problems.ForEach(p => w.Say(p));
        var choices = made.Count > 0 ? new[] { C("look", Loc.T("cz.look")), C("close", Loc.T("cf.close")) } : [C("close", Loc.T("cf.close"))];
        if (await w.AskAsync(null, choices) == "look" && w.Owner is ShellWindow main)
        {
            main.RevealInFoldy(made[^1]);
        }
    }

    /// <returns>계속할지(그만뒀으면 false)와, 고른 자리.</returns>
    private static async Task<(bool Go, string? Folder)> OneAsync(GuideWindow w, ShellViewModel shell, string archive, string? folder, List<string> made, List<string> problems)
    {
        var name = Path.GetFileName(archive);
        if (!File.Exists(archive))
        {
            problems.Add(Loc.F("ex.noFirst", name));
            return (true, folder);
        }

        string? password = null;
        var (info, problem) = await LookAsync(w, archive, null);
        while (!w.IsClosed && info is { Encrypted: true } && password is null)
        {
            password = await w.AskPasswordAsync(Loc.F("ex.password", name), confirm: false, okLabel: Loc.T("cz.next"));
            if (password is null)
            {
                return (false, folder);
            }

            if (info.Files == 0)
            {
                // 이름까지 가린 것은 암호가 맞아야 안을 볼 수 있다
                var (seen, wrong) = await LookAsync(w, archive, password);
                if (wrong?.End == ExtractEnd.Password)
                {
                    w.Say(Loc.T("ex.wrong"));
                    password = null;
                    continue;
                }

                (info, problem) = (seen, wrong);
            }
        }

        if (w.IsClosed || problem?.End == ExtractEnd.Stopped)
        {
            return (false, folder);
        }

        if (info is null)
        {
            problems.Add(Problem(name, problem!));
            return (true, folder);
        }

        Describe(w, info);
        folder ??= await AskWhereAsync(w, archive);
        while (folder is not null && !w.IsClosed)
        {
            var target = folder;
            if (!await SpaceFlows.EnsureAsync(w, shell, () => Extractor.CheckSpace(info, target)))
            {
                return (false, folder);
            }

            var threads = (CompressTuning.Load(CompressFlow.TuningFile, Environment.ProcessorCount) ?? CompressTuning.Default(Environment.ProcessorCount)).SmallThreads;
            var pw = password;
            var r = await CompressFlow.WithProgressAsync(w, "ex.title", "ex.working", Loc.T("ex.workTip"), info.Bytes, (report, ct) => Extractor.Run(info, target, pw, threads, report, ct));
            if (w.IsClosed)
            {
                return (false, folder);
            }

            switch (r.End)
            {
                case ExtractEnd.Done:
                    made.Add(r.Output!);
                    await shell.RefreshFoldersAsync([target], Path.GetFileName(r.Output!));
                    return (true, folder);
                case ExtractEnd.Stopped:
                    await w.AskAsync(Loc.T("ex.stopped"), C("close", Loc.T("cf.close")));
                    return (false, folder);
                case ExtractEnd.Password:
                    w.Say(Loc.T("ex.wrong"));
                    password = await w.AskPasswordAsync(Loc.F("ex.password", name), confirm: false, okLabel: Loc.T("cz.next"));
                    if (password is null)
                    {
                        return (false, folder);
                    }

                    break;
                case ExtractEnd.Broken:
                case ExtractEnd.Unsupported:
                    problems.Add(Problem(name, r));
                    return (true, folder);
                default:
                    w.Say(r.End == ExtractEnd.Full ? Loc.T("ex.full") : Loc.F("ex.failed", r.Error ?? ""));
                    folder = await w.AskAsync(null, C("pick", Loc.T("ex.elsewhere")), C("close", Loc.T("dlg.cancel"))) == "pick" ? PickFolder(w, target) : null;
                    break;
            }
        }

        return (false, folder);
    }

    private static async Task<(ArchiveInfo? Info, ExtractResult? Problem)> LookAsync(GuideWindow w, string archive, string? password)
    {
        w.Busy();
        var status = w.Say(Loc.T("cz.looking"));
        using var closed = new CancellationTokenSource();
        void OnClosed(object? s, EventArgs e) => CompressFlow.Cancel(closed);
        w.Closed += OnClosed;
        try
        {
            return await Task.Run(() => Extractor.Look(archive, password, closed.Token));
        }
        finally
        {
            w.Closed -= OnClosed;
            w.Remove(status);
        }
    }

    private static string Problem(string name, ExtractResult r) =>
        r.End switch
    {
        ExtractEnd.Broken => Loc.F("ex.broken", name),
        ExtractEnd.Unsupported => Loc.F("ex.unsupported", name),
        _ => Loc.F("ex.cantOpen", name, r.Error ?? ""),
    };

    /// <summary>무엇이 들었는지, 조심할 것이 있는지 (화면 자동 점검도 같은 것을 쓴다).</summary>
    internal static void Describe(GuideWindow w, ArchiveInfo info)
    {
        var name = Path.GetFileName(info.Path);
        w.Say(info.Files > 0 ? Loc.F("ex.what", name, info.Files, FileItem.FormatBytes(info.Bytes)) : Loc.F("ex.whatUnknown", name));
        if (info.Runnable.Count > 0)
        {
            w.Say(Loc.F("ex.runnable", info.Runnable.Count, info.Runnable[0]));
        }
    }

    internal static void DescribeDone(GuideWindow w, List<string> made)
    {
        w.Say(made.Count == 1 ? Loc.F("ex.done", Path.GetFileName(made[0])) : Loc.F("ex.doneMany", made.Count));
        if (made.Count > 1)
        {
            w.ShowList([.. made.Select(p => Path.GetFileName(p)!)]);
        }
    }

    internal static (string, string)[] WhereChoices() =>
        [C("here", Loc.T("ex.where.here")), C("desktop", Loc.T("cz.where.desktop")), C("pick", Loc.T("ex.where.pick")), C("close", Loc.T("dlg.cancel"))];

    private static async Task<string?> AskWhereAsync(GuideWindow w, string archive)
    {
        var here = Path.GetDirectoryName(archive)!;
        while (!w.IsClosed)
        {
            switch (await w.AskAsync(Loc.T("ex.where.ask"), WhereChoices()))
            {
                case "here":
                    return here;
                case "desktop":
                    return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                case "pick":
                    if (PickFolder(w, here) is { } p)
                    {
                        return p;
                    }

                    break;
                default:
                    return null;
            }
        }

        return null;
    }

    private static string? PickFolder(GuideWindow w, string start)
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("ex.where.ask"), InitialDirectory = start };
        return d.ShowDialog(w) == true ? d.FolderName : null;
    }
}
