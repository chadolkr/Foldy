using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using Foldy.Core.Localization;
using Foldy.Core.Safety;
using Foldy.Platform.SystemInfo;
using Foldy.Presentation.Shell;

namespace Foldy.App.Services;

/// <summary>
/// 지키기 → 랜섬웨어 대비 살펴보기 (대화 창, 사용자 2026-12-23 "우리는 컴맹분들을 쉬운 설명으로 돕는거다").
/// 암호 없이 열리는 공유 폴더를 찾아 알려 주고, 백업 한마디와 당했을 때 할 일을 쉬운 말로 보여 준다.
/// 아무것도 바꾸지 않는다: 고치는 곳(Windows 화면)을 열어 주기만 한다.
/// </summary>
public static class RansomCheckFlow
{
    private const int MaxShown = 20;

    public static async Task RunAsync(Window owner, ShellViewModel shell)
    {
        var w = new GuideWindow(Loc.T("rc.title")) { Owner = owner };
        w.Height = Math.Min(w.Height * 1.25, SystemParameters.WorkArea.Height - 40); // 할 일이 한눈에 들어오게
        w.Show();
        w.Say(Loc.T("rc.hello"));
        while (true)
        {
            w.Busy();
            var wait = w.Say(Loc.T("rc.looking"));
            var report = await Task.Run(ShareProbe.Read);
            if (w.IsClosed)
            {
                return;
            }

            w.Remove(wait);
            Describe(w, report);
            string choice;
            do
            {
                choice = await w.AskAsync(null, Choices(report));
                if (choice == "password")
                {
                    OpenPasswordSetting();
                    w.Say(Loc.T("rc.passwordHow"));
                }
                else if (choice == "hit")
                {
                    w.ClearMessages(); // 급한 때다: 할 일만 처음부터 보이게
                    w.Say(Loc.T("rc.hit"));
                }
            }
            while (choice is "password" or "hit");

            if (choice != "again")
            {
                if (!w.IsClosed)
                {
                    w.Close();
                }

                if (choice == "backup")
                {
                    await BackupFlow.RunAsync(owner, shell);
                }

                return;
            }
        }
    }

    /// <summary>살펴본 결과를 말한다 (화면 자동 점검도 같은 것을 쓴다).</summary>
    internal static void Describe(GuideWindow w, ShareReport report)
    {
        var open = report.Open;
        if (!report.Known)
        {
            w.Say(Loc.T("rc.unknown"));
        }
        else if (report.Folders.Count == 0)
        {
            w.Say(Loc.T("rc.none"));
        }
        else if (open.Count > 0)
        {
            w.ClearMessages(); // 경고가 위로 밀려 가려지지 않게
            w.Say(Loc.F("rc.open", open.Count));
            w.ShowContent(List(w, open, guests: true));
            w.Say(Loc.T("rc.openHow"));
            return; // 한 번에 하나만: 백업 이야기는 다시 살펴볼 때
        }
        else
        {
            w.Say(Loc.F(report.GuestOn is null ? "rc.unsure" : "rc.locked", report.Folders.Count));
            w.ShowContent(List(w, report.Folders, guests: false));
            w.Say(Loc.T("rc.lockedHow"));
        }

        w.Say(Loc.T("rc.backup"));
    }

    internal static (string, string)[] Choices(ShareReport report) => report.Open.Count > 0
        ? [("password", Loc.T("rc.btn.password")), ("again", Loc.T("rc.btn.again")), ("hit", Loc.T("rc.btn.hit")), ("close", Loc.T("cf.close"))]
        : [("backup", Loc.T("bk.title")), ("close", Loc.T("cf.close")), ("hit", Loc.T("rc.btn.hit"))];

    /// <summary>폴더마다 이름, 위치, 손님이 할 수 있는 일, [공유 끄는 창 열기].</summary>
    private static StackPanel List(GuideWindow w, IReadOnlyList<SharedFolder> folders, bool guests)
    {
        var secondary = (Brush)w.FindResource("Brush.TextSecondary");
        var list = new StackPanel();
        foreach (var f in folders.Take(MaxShown))
        {
            var row = new StackPanel { Margin = new Thickness(0, 3, 0, 7) };
            row.Children.Add(new TextBlock { Text = f.Name, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
            row.Children.Add(new TextBlock { Text = f.Path, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = secondary });
            if (guests)
            {
                row.Children.Add(new TextBlock { Text = Loc.T(f.Guest == GuestCan.Write ? "rc.canWrite" : "rc.canRead"), TextWrapping = TextWrapping.Wrap, FontSize = 14 });
            }

            var link = new Hyperlink(new Run(Loc.T("rc.openShare")));
            AutomationProperties.SetName(link, $"{Loc.T("rc.openShare")}: {f.Name}");
            link.Click += (_, _) => _ = ShareProbe.ShowProperties(new WindowInteropHelper(w).Handle, f.Path, Loc.T("rc.sharingTab"));
            row.Children.Add(new TextBlock(link) { FontSize = 14 });
            list.Children.Add(row);
        }

        if (folders.Count > MaxShown)
        {
            list.Children.Add(new TextBlock { Text = Loc.F("guide.andMore", folders.Count - MaxShown).Trim(), Foreground = secondary });
        }

        return new StackPanel { Children = { new ScrollViewer { Content = list, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } } };
    }

    /// <summary>"암호로 보호된 공유"가 있는 Windows 화면 (11은 설정, 10은 제어판).</summary>
    private static void OpenPasswordSetting()
    {
        var start = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
            ? new ProcessStartInfo("ms-settings:network-advancedsettings") { UseShellExecute = true }
            : new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "control.exe"), "/name Microsoft.NetworkAndSharingCenter /page Advanced") { UseShellExecute = true };
        try
        {
            using var _ = Process.Start(start);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            // 열리지 않아도 바로 뒤에 어디로 가면 되는지 글로 알려 준다
        }
    }
}
