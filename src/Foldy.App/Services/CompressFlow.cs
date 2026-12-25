using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Foldy.Core.Compress;
using Foldy.Core.Localization;
using Foldy.Core.Space;
using Foldy.Presentation.Files;
using Foldy.Presentation.Navigation;
using Foldy.Presentation.Shell;

namespace Foldy.App.Services;

/// <summary>
/// 압축하기 (사용자 2026-12-25): 암호 → 나누기 → 저장할 곳을 차례로 묻고 만든다. 처음 한 번은 이 컴퓨터에 맞는
/// 병렬 처리 수를 재도 되는지 묻고, 재면서 그 과정을 보여 준다. 원래 파일은 읽기만 한다.
/// </summary>
public static class CompressFlow
{
    /// <summary>메일용 조각. 25MB 한도인 메일은 붙이면서 3분의 1쯤 커지므로 그 안에 들어가게 한다.</summary>
    private const int MailPartMb = 18;

    private const int MaxParts = 999;

    internal static string TuningFile => Path.Combine(App.DataDir, "compress-tuning.json");

    private static (string, string) C(string id, string label) => (id, label);

    public static async Task RunAsync(Window owner, ShellViewModel shell, IReadOnlyList<string> paths, string? here)
    {
        var w = new GuideWindow(Loc.T("cz.title")) { Owner = owner, EchoChoices = true };
        w.Show();
        try
        {
            if (paths.Count == 0)
            {
                paths = await PickAsync(w, here);
            }

            if (!w.IsClosed && paths.Count > 0)
            {
                await CompressAsync(w, shell, paths);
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

    /// <summary>
    /// 고르지 않고 [압축하기]를 눌렀을 때 (사용자 2026-12-25 "압축할 폴더나 파일을 지정하고 압축을 하도록 가이드해줘"):
    /// 무엇을 넣을지 고르게 하고, 고른 것을 보여 준 뒤 더 넣을 수 있게 한다. 고르는 창을 그냥 닫으면 다시 묻는다.
    /// </summary>
    private static async Task<IReadOnlyList<string>> PickAsync(GuideWindow w, string? here)
    {
        var picked = new List<string>();
        while (!w.IsClosed)
        {
            switch (await (picked.Count == 0 ? w.AskAsync(Loc.T("cz.need"), NeedChoices(here)) : w.AskAsync(Loc.F("cz.picked", picked.Count), PickedChoices())))
            {
                case "files":
                    var f = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("cz.pickFiles"), Multiselect = true, InitialDirectory = here ?? "" };
                    Add(f.ShowDialog(w) == true ? f.FileNames : []);
                    break;
                case "folder":
                    var d = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("cz.pickFolder"), Multiselect = true, InitialDirectory = here ?? "" };
                    Add(d.ShowDialog(w) == true ? d.FolderNames : []);
                    break;
                case "here":
                    return [here!];
                case "go":
                    return picked;
                default:
                    return [];
            }
        }

        return [];

        void Add(string[] more)
        {
            picked.AddRange(more.Except(picked, StringComparer.OrdinalIgnoreCase).ToList());
            if (picked.Count > 0)
            {
                w.ShowList(picked.Select(p => Path.GetFileName(p) is { Length: > 0 } n ? n : p));
            }
        }
    }

    /// <summary>드라이브 맨 위를 보고 있으면 통째로 넣기는 권하지 않는다.</summary>
    internal static (string, string)[] NeedChoices(string? here)
    {
        var name = here is null ? "" : Path.GetFileName(Path.TrimEndingDirectorySeparator(here));
        return
        [
            C("files", Loc.T("cz.pickFiles")),
            C("folder", Loc.T("cz.pickFolder")),
            .. name.Length == 0 ? Array.Empty<(string, string)>() : [C("here", Loc.F("cz.pickHere", name.Length > 24 ? name[..23] + "…" : name))],
            C("close", Loc.T("dlg.cancel")),
        ];
    }

    internal static (string, string)[] PickedChoices() =>
        [C("go", Loc.T("cz.go")), C("files", Loc.T("cz.moreFiles")), C("folder", Loc.T("cz.moreFolder")), C("close", Loc.T("dlg.cancel"))];

    private static async Task CompressAsync(GuideWindow w, ShellViewModel shell, IReadOnlyList<string> paths)
    {
        if (paths.Any(PathUtil.IsSftp))
        {
            await w.AskAsync(Loc.T("cz.remote"), C("close", Loc.T("cf.close")));
            return;
        }

        w.Busy();
        var status = w.Say(Loc.T("cz.looking"));
        using var closed = new CancellationTokenSource();
        w.Closed += (_, _) => Cancel(closed);
        CompressSelection? s;
        try
        {
            s = await Task.Run(() => CompressScan.Scan(paths, closed.Token), closed.Token);
        }
        catch (OperationCanceledException)
        {
            return; // 살펴보는 중에 창을 닫았다
        }

        w.Remove(status);
        if (w.IsClosed)
        {
            return;
        }

        if (s is null || s.Entries.Count == 0)
        {
            await w.AskAsync(Loc.T(s is null ? "cz.drives" : "cz.nothing"), C("close", Loc.T("cf.close")));
            return;
        }

        Describe(w, s);
        var tuning = await AskTuneAsync(w);
        if (w.IsClosed || await AskPasswordAsync(w, s) is not { } pw || await AskPartAsync(w, s) is not { } part)
        {
            return;
        }

        var password = pw.Length == 0 ? null : pw;
        var name = DefaultName(paths, s);
        var output = await AskWhereAsync(w, s, name, Compressor.ExtensionFor(password is not null));
        while (output is not null && !w.IsClosed)
        {
            var target = output;
            if (!await SpaceFlows.EnsureAsync(w, shell, () => Compressor.CheckSpace(s, Path.GetDirectoryName(target)!, part)))
            {
                return;
            }

            var r = await WorkAsync(w, s, target, password, part, tuning.ThreadsFor(s));
            if (w.IsClosed)
            {
                return;
            }

            if (r.End == CompressEnd.Done)
            {
                await shell.RefreshFoldersAsync([Path.GetDirectoryName(r.Files[0])!], Path.GetFileName(r.Files[0]));
                DescribeDone(w, s, r, password is not null);
                await AskAfterAsync(w, r.Files[0]);
                return;
            }

            if (r.End == CompressEnd.Stopped)
            {
                await w.AskAsync(Loc.T("cz.stopped"), C("close", Loc.T("cf.close")));
                return;
            }

            w.Say(r.End == CompressEnd.Full ? Loc.T("cz.full") : Loc.F("cz.failed", r.Error ?? ""));
            output = await w.AskAsync(null, C("pick", Loc.T("cz.elsewhere")), C("close", Loc.T("dlg.cancel"))) == "pick" ? PickOutput(w, target) : null;
        }
    }

    /// <summary>무엇을 압축하는지, 무엇이 빠지는지 (화면 자동 점검도 같은 것을 쓴다).</summary>
    internal static void Describe(GuideWindow w, CompressSelection s)
    {
        w.Say(Loc.F("cz.what", s.Files, FileItem.FormatBytes(s.Bytes)));
        if (s.OnlineOnly > 0)
        {
            w.Say(Loc.F("cz.online", s.OnlineOnly));
        }

        if (s.Unreadable.Count > 0)
        {
            w.Say(Loc.F("cz.unreadable", s.Unreadable.Count));
            w.ShowList(s.Unreadable);
        }
    }

    // ───────────── 처음 한 번: 이 컴퓨터에 맞추기 ─────────────

    /// <summary>바쁠 때 갑자기 재지 않도록 지금 할지 다음에 할지 먼저 묻는다 (사용자 2026-12-25). 미루면 알맞은 기본값으로 압축한다.</summary>
    private static async Task<CompressTuning> AskTuneAsync(GuideWindow w)
    {
        var cores = Environment.ProcessorCount;
        if (CompressTuning.Load(TuningFile, cores) is { } known)
        {
            return known;
        }

        if (CompressTuning.IsPostponed(TuningFile, DateTime.UtcNow) || !CanTune())
        {
            return CompressTuning.Default(cores);
        }

        switch (await w.AskAsync(TuneQuestion(cores), TuneChoices()))
        {
            case "now":
                return await TuneAsync(w);
            case "later":
                CompressTuning.Postpone(TuningFile, DateTime.UtcNow);
                w.Say(Loc.T("cz.tune.postponed"));
                return CompressTuning.Default(cores);
            default:
                return CompressTuning.Default(cores); // 창을 닫았다
        }
    }

    internal static string TuneQuestion(int cores) => Loc.F("cz.tune.ask", cores);

    internal static (string, string)[] TuneChoices() => [C("now", Loc.T("cz.tune.now")), C("later", Loc.T("cz.tune.later"))];

    private static bool CanTune() => DiskSpace.Check(Path.GetTempPath(), CompressTuning.TempSpace).Ok;

    /// <summary>다 만든 뒤: 위치 보기. 아직 재지 않았으면 기다릴 일이 없는 지금 최적화할 수 있게 단추를 함께 둔다.</summary>
    private static async Task AskAfterAsync(GuideWindow w, string file)
    {
        var tune = CompressTuning.Load(TuningFile, Environment.ProcessorCount) is null && CanTune();
        while (!w.IsClosed)
        {
            var choices = new List<(string, string)> { C("look", Loc.T("cz.look")) };
            if (tune)
            {
                choices.Add(C("tune", Loc.T("cz.tune.offer")));
            }

            choices.Add(C("close", Loc.T("cf.close")));
            switch (await w.AskAsync(null, [.. choices]))
            {
                case "tune":
                    tune = false;
                    await TuneAsync(w);
                    break;
                case "look" when w.Owner is ShellWindow main:
                    main.RevealInFoldy(file);
                    return;
                default:
                    return;
            }
        }
    }

    private static async Task<CompressTuning> TuneAsync(GuideWindow w)
    {
        var cores = Environment.ProcessorCount;
        w.Say(Loc.T("cz.tune.start"));
        var board = new TuningBoard(w);
        using var cts = new CancellationTokenSource();
        var stop = w.AskAsync(null, C("stop", Loc.T("cz.tune.skip")));
        var measure = Task.Run(() => CompressTuning.Measure(Path.GetTempPath(), cores, s => w.Dispatcher.BeginInvoke(() => board.Add(s)), cts.Token));
        if (await Task.WhenAny(measure, stop) == stop)
        {
            await cts.CancelAsync(); // 그만두거나 창을 닫았다
        }

        try
        {
            var t = await measure;
            t.Save(TuningFile);
            w.Busy();
            w.Say(DoneText(t));
            return t;
        }
        catch (OperationCanceledException)
        {
            CompressTuning.Postpone(TuningFile, DateTime.UtcNow);
            if (!w.IsClosed)
            {
                w.Say(Loc.T("cz.tune.postponed"));
            }

            return CompressTuning.Default(cores);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CompressTuning.Postpone(TuningFile, DateTime.UtcNow);
            w.Busy();
            w.Say(Loc.T("cz.tune.failed"));
            return CompressTuning.Default(cores);
        }
    }

    internal static string DoneText(CompressTuning t) => Loc.F("cz.tune.done", t.SmallThreads, t.BigThreads, t.SmallGain, t.BigGain);

    /// <summary>재는 과정: 몇 개씩 할 때 1초에 얼마나 처리했는지 막대로 보여 준다.</summary>
    internal sealed class TuningBoard
    {
        private readonly GuideWindow _w;
        private readonly StackPanel _panel = new();
        private readonly List<(TuningStep Step, ProgressBar Bar)> _rows = [];

        public TuningBoard(GuideWindow w)
        {
            _w = w;
            w.ShowContent(_panel);
            Head(big: false);
        }

        public void Add(TuningStep s)
        {
            if (s.Big && !_rows.Exists(r => r.Step.Big))
            {
                Head(big: true);
            }

            var at = Loc.F("cz.tune.at", s.Threads);
            var speed = Loc.F("cz.tune.speed", FileItem.FormatBytes((long)s.Speed));
            var bar = new ProgressBar { Height = 10, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(bar, $"{at}: {speed}");
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2), MinWidth = 440 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 130 });
            var end = new TextBlock { Text = speed, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(bar, 1);
            Grid.SetColumn(end, 2);
            row.Children.Add(new TextBlock { Text = at, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(bar);
            row.Children.Add(end);
            _panel.Children.Add(row);
            _rows.Add((s, bar));
            var same = _rows.Where(r => r.Step.Big == s.Big).ToList();
            var top = same.Max(r => r.Step.Speed);
            foreach (var (step, b) in same)
            {
                b.Maximum = top;
                b.Value = step.Speed;
            }

            _w.ScrollToEnd();
        }

        private void Head(bool big) =>
            _panel.Children.Add(new TextBlock { Text = Loc.T(big ? "cz.tune.big" : "cz.tune.small"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, big ? 8 : 0, 0, 2) });
    }

    // ───────────── 1. 암호 → 2. 나누기 → 3. 저장할 곳 ─────────────

    /// <summary>메일이 막는 파일이 들어 있으면 [암호 걸기]를 먼저 권한다.</summary>
    internal static (string, string)[] PasswordChoices(CompressSelection s)
    {
        var (none, set, close) = (C("none", Loc.T("cz.pw.none")), C("set", Loc.T("cz.pw.set")), C("close", Loc.T("dlg.cancel")));
        return s.Runnable.Count > 0 ? [set, none, close] : [none, set, close];
    }

    internal static string PasswordQuestion(CompressSelection s) =>
        Loc.T("cz.pw.ask") + "\n\n" + (s.Runnable.Count > 0 ? Loc.F("cz.pw.found", s.Runnable.Count, s.Runnable[0]) : Loc.T("cz.pw.mailTip"));

    /// <returns>암호. 걸지 않으면 빈 글, 그만두면 null.</returns>
    private static async Task<string?> AskPasswordAsync(GuideWindow w, CompressSelection s)
    {
        while (!w.IsClosed)
        {
            switch (await w.AskAsync(PasswordQuestion(s), PasswordChoices(s)))
            {
                case "none":
                    return "";
                case "set":
                    if (await w.AskPasswordAsync(Loc.T("cz.pw.enter"), confirm: true, okLabel: Loc.T("cz.next")) is { } pw)
                    {
                        return pw;
                    }

                    break; // 암호 칸에서 취소하면 다시 고른다
                default:
                    return null;
            }
        }

        return null;
    }

    internal static (string, string)[] SplitChoices() =>
        [C("none", Loc.T("cz.split.none")), C("mail", Loc.T("cz.split.mail")), C("custom", Loc.T("cz.split.custom")), C("close", Loc.T("dlg.cancel"))];

    /// <returns>조각 크기. 나누지 않으면 0, 그만두면 null.</returns>
    private static async Task<long?> AskPartAsync(GuideWindow w, CompressSelection s)
    {
        switch (await w.AskAsync(Loc.T("cz.split.ask"), SplitChoices()))
        {
            case "none":
                return 0;
            case "mail" when Fits(MailPartMb):
                return (long)MailPartMb << 20;
            case "mail":
                w.Say(Loc.T("cz.split.bad"));
                return await AskSizeAsync();
            case "custom":
                return await AskSizeAsync();
            default:
                return null;
        }

        bool Fits(long mb) => s.Bytes / (mb << 20) < MaxParts;

        async Task<long?> AskSizeAsync()
        {
            w.Say(Loc.T("cz.split.size"));
            var box = new TextBox { Text = "100", MinWidth = 120, MaxLength = 7 };
            AutomationProperties.SetName(box, Loc.T("cz.split.size"));
            AutomationProperties.SetAutomationId(box, "CompressPartSize");
            var error = new TextBlock { Text = Loc.T("cz.split.bad"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            error.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Error");
            w.ShowContent(new StackPanel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { box, new TextBlock { Text = " MB", VerticalAlignment = VerticalAlignment.Center } } }, error } });
            box.Focus();
            box.SelectAll();
            while (true)
            {
                if (await w.AskAsync(null, C("ok", Loc.T("cz.next")), C("close", Loc.T("dlg.cancel"))) != "ok")
                {
                    return null;
                }

                if (int.TryParse(box.Text, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var mb) && mb >= 1 && Fits(mb))
                {
                    box.IsEnabled = false;
                    return (long)mb << 20;
                }

                error.Visibility = Visibility.Visible;
            }
        }
    }

    private static string DefaultName(IReadOnlyList<string> paths, CompressSelection s)
    {
        var p = Path.TrimEndingDirectorySeparator(paths.Count == 1 ? paths[0] : s.BaseFolder);
        var name = paths.Count == 1 && File.Exists(p) ? Path.GetFileNameWithoutExtension(p) : Path.GetFileName(p);
        return name.Length > 0 ? name : Loc.T("cz.defaultName");
    }

    private static async Task<string?> AskWhereAsync(GuideWindow w, CompressSelection s, string name, string extension)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var (inPlace, onDesktop) = await Task.Run(() => (Compressor.FreeName(s.BaseFolder, name, extension), Compressor.FreeName(desktop, name, extension)));
        var choices = new List<(string, string)> { C("here", Loc.T("cz.where.here")) };
        if (!string.Equals(Path.TrimEndingDirectorySeparator(s.BaseFolder), desktop, StringComparison.OrdinalIgnoreCase))
        {
            choices.Add(C("desktop", Loc.T("cz.where.desktop")));
        }

        choices.Add(C("pick", Loc.T("cz.where.pick")));
        choices.Add(C("close", Loc.T("dlg.cancel")));
        while (!w.IsClosed)
        {
            switch (await w.AskAsync(Loc.F("cz.where.ask", Path.GetFileName(inPlace)), [.. choices]))
            {
                case "here":
                    return inPlace;
                case "desktop":
                    return onDesktop;
                case "pick":
                    if (PickOutput(w, inPlace) is { } p)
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

    private static string? PickOutput(GuideWindow w, string suggested)
    {
        var ext = Path.GetExtension(suggested);
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = Loc.T("cz.title"),
            InitialDirectory = Path.GetDirectoryName(suggested) ?? "",
            FileName = Path.GetFileName(suggested),
            DefaultExt = ext,
            Filter = $"{ext[1..].ToUpperInvariant()} (*{ext})|*{ext}",
            AddExtension = true,
        };
        return dlg.ShowDialog(w) == true ? dlg.FileName : null;
    }

    // ───────────── 만들기 ─────────────

    private static Task<CompressResult> WorkAsync(GuideWindow w, CompressSelection s, string output, string? password, long part, int threads) =>
        WithProgressAsync(w, "cz.title", "cz.working", Loc.F("cz.workTip", threads), s.Bytes, (report, ct) => Compressor.Run(s, output, password, part, threads, report, ct));

    /// <summary>진행 막대와 [그만두기]를 보여 주며 일한다 (압축하기와 압축 풀기가 같이 쓴다). 끝나면 진행 안내는 사라진다.</summary>
    internal static async Task<T> WithProgressAsync<T>(GuideWindow w, string titleKey, string workingKey, string tip, long total, Func<Action<CompressProgress>, CancellationToken, T> run)
    {
        w.ClearMessages();
        var head = new TextBlock { Text = Loc.F(workingKey, 0), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        var bar = new ProgressBar { Maximum = 100, Height = 6, Margin = new Thickness(0, 6, 0, 4), MinWidth = 420 };
        AutomationProperties.SetName(bar, Loc.T(titleKey));
        var now = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 14 };
        now.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
        var panel = new StackPanel { Children = { head, bar, now, new TextBlock { Text = tip, TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new Thickness(0, 6, 0, 0) } } };
        w.ShowContent(panel);

        var gate = new Lock();
        var at = default(CompressProgress);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => Refresh(), w.Dispatcher);
        timer.Start();
        using var cts = new CancellationTokenSource();
        var stop = w.AskAsync(null, C("stop", Loc.T("dlg.cancel")));
        var work = Task.Run(() => run(p =>
        {
            lock (gate)
            {
                at = p;
            }
        }, cts.Token));
        try
        {
            if (await Task.WhenAny(work, stop) == stop)
            {
                await cts.CancelAsync(); // [취소] 또는 창 닫기
            }

            return await work;
        }
        finally
        {
            timer.Stop();
            w.Remove(panel); // 진행 안내는 끝나면 사라진다
            w.Busy();
        }

        void Refresh()
        {
            CompressProgress p;
            lock (gate)
            {
                p = at;
            }

            var percent = (int)Math.Min(99, 100.0 * p.Bytes / Math.Max(1, total));
            head.Text = Loc.F(workingKey, percent);
            bar.Value = percent;
            now.Text = p.Current ?? "";
        }
    }

    /// <summary>끝난 뒤의 말 (화면 자동 점검도 같은 것을 쓴다).</summary>
    internal static void DescribeDone(GuideWindow w, CompressSelection s, CompressResult r, bool password)
    {
        var first = Path.GetFileName(r.Files[0]);
        w.Say(Loc.F("cz.done", r.Files.Count > 1 ? Path.GetFileNameWithoutExtension(first) : first, FileItem.FormatBytes(r.Packed), (int)Math.Round(100.0 * r.Packed / Math.Max(1, s.Bytes))));
        if (r.Files.Count > 1)
        {
            w.Say(Loc.F("cz.doneSplit", r.Files.Count, first));
        }

        if (password)
        {
            w.Say(Loc.T("cz.donePw"));
        }

        if (s.Runnable.Count > 0)
        {
            w.Say(Loc.T("cz.doneMail"));
        }

        if (r.Skipped.Count > 0)
        {
            w.Say(Loc.F("cz.skipped", r.Skipped.Count));
            w.ShowList(r.Skipped);
        }
    }

    internal static void Cancel(CancellationTokenSource cts)
    {
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 다 끝난 뒤에 창을 닫았다
        }
    }
}
