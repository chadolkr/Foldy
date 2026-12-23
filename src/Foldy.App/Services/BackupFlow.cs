using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Foldy.Core.Backup;
using Foldy.Core.Compare;
using Foldy.Core.FileSystem;
using Foldy.Core.Localization;
using Foldy.Platform.SystemInfo;
using Foldy.Presentation.Files;
using Foldy.Presentation.Shell;
using Foldy.Presentation.Sidebar;

namespace Foldy.App.Services;

/// <summary>
/// 지키기 → 외장하드에 백업하기 (대화 창, 사용자 2026-12-23 "추천대로 진행해줘"). 꽂고, 폴더를 확인하고, [백업하기] 한 번이면
/// 새로 바뀐 것만 복사하고 "이제 빼 두세요"까지 안내한다. PC의 파일은 읽기만 하고, 백업에서도 아무것도 지우지 않는다.
/// </summary>
public static class BackupFlow
{
    private static (string, string) C(string id, string label) => (id, label);

    public static async Task RunAsync(Window owner, ShellViewModel shell)
    {
        var w = new GuideWindow(Loc.T("bk.title")) { Owner = owner };
        w.Show();
        w.Say(Loc.T("bk.hello"));
        if (await PickDriveAsync(w) is { } drive)
        {
            await BackupToAsync(w, shell, drive);
        }

        if (!w.IsClosed)
        {
            w.Close();
        }
    }

    private static async Task<ExternalDrive?> PickDriveAsync(GuideWindow w)
    {
        while (!w.IsClosed)
        {
            w.Busy();
            var drives = await Task.Run(ExternalDrives.List);
            if (w.IsClosed)
            {
                return null;
            }

            if (drives.Count == 0)
            {
                if (await w.AskAsync(Loc.T("bk.plugIn"), C("again", Loc.T("bk.btn.plugged")), C("close", Loc.T("dlg.cancel"))) != "again")
                {
                    return null;
                }

                continue;
            }

            if (drives.Count == 1)
            {
                return drives[0];
            }

            // 여러 개면 저절로 고르지 않는다
            var id = await w.AskAsync(Loc.T("bk.which"), [.. drives.Select(d => C(d.Root, DriveName(d))), C("close", Loc.T("dlg.cancel"))]);
            return drives.FirstOrDefault(d => d.Root == id);
        }

        return null;
    }

    private static async Task BackupToAsync(GuideWindow w, ShellViewModel shell, ExternalDrive drive)
    {
        w.Busy();
        var backup = await Task.Run(() => DriveBackup.Open(drive.Root, $"{Environment.MachineName}\\{Environment.UserName}", Loc.F("bk.folder", Environment.MachineName), Loc.T("bk.old")));
        if (w.IsClosed || await PickFoldersAsync(w, drive, backup) is not { } picked)
        {
            return;
        }

        w.Busy();
        var status = w.Say(Loc.T("bk.looking"));
        BackupPlan plan;
        DamageReport damage;
        try
        {
            (plan, damage) = await Task.Run(() =>
            {
                var p = backup.Plan(backup.Prepare(picked));
                return (p, DamageSigns.Check(p.Diff, p.Steps));
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await w.AskAsync(Loc.T("bk.cantWrite"), C("close", Loc.T("cf.close")));
            return;
        }

        w.Remove(status);
        if (w.IsClosed || !await PassDamageAsync(w, damage) || !await SpaceFlows.EnsureAsync(w, shell, () => backup.CheckSpace(plan)))
        {
            return;
        }

        var result = await CopyAsync(w, backup, plan);
        if (!w.IsClosed)
        {
            await FinishAsync(w, drive, backup, plan, result);
        }
    }

    /// <summary>백업할 폴더 고르기. 처음이면 바탕 화면·문서·사진·동영상, 다음부터는 지난번에 고른 것.</summary>
    private static async Task<IReadOnlyList<BackupSource>?> PickFoldersAsync(GuideWindow w, ExternalDrive drive, DriveBackup backup)
    {
        var items = Candidates(drive.Root, backup.Chosen);
        while (true)
        {
            var (choice, picked) = await w.PickAsync(PickText(drive, backup.LastUtc), items.Select(i => (i.Source, i.Source.Name, i.On)),
                C("go", Loc.T("bk.btn.go")), C("add", Loc.T("bk.btn.add")), C("close", Loc.T("dlg.cancel")));
            if (choice == "add")
            {
                items = [.. items.Select(i => (i.Source, picked.Contains(i.Source)))];
                w.ClearMessages();
                Add(w, drive, items);
            }
            else if (choice != "go")
            {
                return null;
            }
            else if (picked.Count > 0)
            {
                return picked;
            }
            else
            {
                w.ClearMessages();
                w.Say(Loc.T("bk.pickOne"));
            }
        }
    }

    internal static string PickText(ExternalDrive drive, DateTime? last) =>
        (last is { } t ? Loc.F("bk.last", t.ToLocalTime()) : Loc.T("bk.first")) + "\n\n" + Loc.F("bk.pick", DriveName(drive));

    internal static string DriveName(ExternalDrive d) => d.Label is null ? d.Root.TrimEnd('\\') : $"{d.Label} ({d.Root.TrimEnd('\\')})";

    private static List<(BackupSource Source, bool On)> Candidates(string target, IReadOnlyList<string> chosen)
    {
        var list = new List<(BackupSource Source, bool On)>();
        foreach (var k in KnownFolders.Shown)
        {
            if (KnownFolders.PathOf(k) is { } p && Directory.Exists(p) && Usable(p, target, list))
            {
                var key = k.ToString();
                list.Add((new BackupSource(key, StandardFolders.Name(k), p), chosen.Count == 0 ? k != KnownFolder.Downloads : chosen.Contains(key)));
            }
        }

        // 지난번에 직접 더한 폴더 (이름표가 곧 위치)
        foreach (var p in chosen.Where(c => Path.IsPathFullyQualified(c) && Directory.Exists(c)))
        {
            if (Usable(p, target, list))
            {
                list.Add((new BackupSource(p, LeafName(p), p), true));
            }
        }

        return list;
    }

    private static bool Usable(string path, string target, List<(BackupSource Source, bool On)> list) =>
        !DriveBackup.Overlaps(path, target) && !list.Exists(i => DriveBackup.Overlaps(i.Source.Folder, path));

    private static void Add(GuideWindow w, ExternalDrive drive, List<(BackupSource Source, bool On)> items)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("bk.btn.add") };
        if (dlg.ShowDialog(w) != true)
        {
            return;
        }

        var p = dlg.FolderName;
        if (DriveBackup.Overlaps(p, drive.Root) || DriveBackup.Overlaps(p, Environment.GetFolderPath(Environment.SpecialFolder.Windows)))
        {
            w.Say(Loc.T("bk.cantAdd"));
        }
        else if (!Usable(p, drive.Root, items))
        {
            w.Say(Loc.T("bk.already"));
        }
        else
        {
            items.Add((new BackupSource(p, LeafName(p), p), true));
        }
    }

    private static string LeafName(string path) => Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } n ? n : path.TrimEnd('\\', ':');

    /// <summary>잠긴 것 같은 파일이 보이면 백업하기 전에 묻는다 (맞추기와 같은 말).</summary>
    private static async Task<bool> PassDamageAsync(GuideWindow w, DamageReport damage)
    {
        if (!damage.Suspicious)
        {
            return true;
        }

        w.ClearMessages();
        w.Say(Loc.T("bk.damage"));
        w.ShowList(damage.Examples);
        var go = await w.AskAsync(null, C("stop", Loc.T("cmp.damage.stop")), C("hit", Loc.T("rc.btn.hit")), C("go", Loc.T("cmp.damage.go")));
        if (go == "hit")
        {
            w.ClearMessages();
            await w.AskAsync(Loc.T("rc.hit"), C("close", Loc.T("cf.close")));
        }

        return go == "go";
    }

    private static async Task<BackupResult> CopyAsync(GuideWindow w, DriveBackup backup, BackupPlan plan)
    {
        var total = Math.Max(1, plan.Bytes);
        var count = new TextBlock { Text = Loc.T("bk.copying"), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        var bar = new ProgressBar { Maximum = total, Height = 6, Margin = new Thickness(0, 6, 0, 4) };
        System.Windows.Automation.AutomationProperties.SetName(bar, Loc.T("bk.title"));
        var now = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 14 };
        now.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
        var panel = new StackPanel { Children = { count, bar, now, new TextBlock { Text = Loc.T("bk.copyTip"), TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new Thickness(0, 6, 0, 0) } } };
        w.ShowContent(panel);

        var gate = new Lock();
        var at = default(BackupProgress);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => Refresh(), w.Dispatcher);
        timer.Start();
        using var cts = new CancellationTokenSource();
        var stop = w.AskAsync(null, C("stop", Loc.T("dlg.cancel")));
        var copy = Task.Run(() => backup.Apply(plan, DateTime.Now, p =>
        {
            lock (gate)
            {
                at = p;
            }
        }, cts.Token));
        try
        {
            if (await Task.WhenAny(copy, stop) == stop)
            {
                await cts.CancelAsync(); // [그만두기] 또는 창 닫기: 복사한 것은 남고 다음에 이어서 한다
            }

            return await copy;
        }
        finally
        {
            timer.Stop();
            w.Remove(panel); // 진행 안내는 끝나면 사라진다
            w.Busy();
        }

        void Refresh()
        {
            BackupProgress p;
            lock (gate)
            {
                p = at;
            }

            count.Text = Loc.F("bk.progress", p.Files, plan.Steps.Count, FileItem.FormatBytes(p.Bytes), FileItem.FormatBytes(plan.Bytes));
            bar.Value = Math.Min(total, p.Bytes);
            now.Text = p.Current;
        }
    }

    private static async Task FinishAsync(GuideWindow w, ExternalDrive drive, DriveBackup backup, BackupPlan plan, BackupResult r)
    {
        if (r.End != BackupEnd.Done)
        {
            await w.AskAsync(Loc.F(r.End switch { BackupEnd.Full => "bk.full", BackupEnd.DriveGone => "bk.gone", _ => "bk.stopped" }, r.Copied), C("close", Loc.T("cf.close")));
            return;
        }

        w.ClearMessages();
        Describe(w, plan, r);
        var choice = await w.AskAsync(null, Choices());
        while (choice == "eject")
        {
            OpenSafeRemove();
            choice = await w.AskAsync(Loc.F("bk.ejectHow", DriveName(drive)), C("close", Loc.T("cf.close")));
        }

        if (choice == "look" && w.Owner is ShellWindow shell)
        {
            shell.RevealInFoldy(backup.Folder);
        }
    }

    /// <summary>끝난 뒤의 말 (화면 자동 점검도 같은 것을 쓴다).</summary>
    internal static void Describe(GuideWindow w, BackupPlan plan, BackupResult r)
    {
        w.Say(r.Copied == 0 && r.Skipped.Count == 0 ? Loc.T("bk.nothing") : Loc.F("bk.done", r.Copied));
        if (r.Kept > 0)
        {
            w.Say(Loc.F("bk.kept", r.Kept, Loc.T("bk.old")));
        }

        if (r.Skipped.Count > 0)
        {
            w.Say(Loc.F("bk.skipped", r.Skipped.Count));
            w.ShowList(r.Skipped);
        }

        if (plan.OnlineOnly > 0)
        {
            w.Say(Loc.F("bk.online", plan.OnlineOnly));
        }

        if (plan.Unreadable > 0)
        {
            w.Say(Loc.F("bk.unreadable", plan.Unreadable));
        }

        w.Say(Loc.T("bk.unplug"));
    }

    internal static (string, string)[] Choices() => [C("eject", Loc.T("bk.btn.eject")), C("look", Loc.T("bk.btn.look")), C("close", Loc.T("cf.close"))];

    /// <summary>Windows의 "하드웨어 안전하게 제거" 창.</summary>
    private static void OpenSafeRemove()
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "rundll32.exe"), "shell32.dll,Control_RunDLL hotplug.dll") { UseShellExecute = false });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            // 열리지 않아도 바로 뒤에 다른 방법을 글로 알려 준다
        }
    }
}
