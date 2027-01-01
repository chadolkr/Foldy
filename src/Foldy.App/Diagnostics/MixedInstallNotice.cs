using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Foldy.App.Diagnostics;

/// <summary>
/// "업데이트 중이에요" 안내. 떠 있는 동안 Foldy 파일을 붙잡아 설치를 막을 수 있으므로 잠시 뒤 스스로 닫힌다.
/// Foldy.UI의 테마·창은 섞인 파일일 수 있어 쓰지 않는다.
/// </summary>
internal static class MixedInstallNotice
{
    private static readonly TimeSpan StaysFor = TimeSpan.FromSeconds(12);

    /// <summary>App이 설정에 맞는 언어를 이미 골랐나. 그 전에 실패하면 Windows 언어로 알린다.</summary>
    public static bool LanguageChosen { get; set; }

    public static void Show()
    {
        var korean = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ko";
        var close = new Button
        {
            Content = Text("up.mixed.close", korean ? "닫기" : "Close"),
            IsDefault = true,
            IsCancel = true,
            MinWidth = 96,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 20, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        var panel = new StackPanel { Margin = new Thickness(24), Width = 400 };
        panel.Children.Add(new TextBlock
        {
            Text = Text("up.mixed.title", korean ? "업데이트 중이에요" : "Foldy is updating"),
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = SystemColors.WindowTextBrush,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = Text("up.mixed.body", korean
                ? "잠시 뒤 Foldy를 다시 열어 주세요. 몇 분 뒤에도 이 안내가 나오면 Foldy를 다시 설치해 주세요."
                : "Please open Foldy again in a moment. If you still see this after a few minutes, please reinstall Foldy."),
            FontSize = 15,
            Foreground = SystemColors.WindowTextBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0),
        });
        panel.Children.Add(close);
        var window = new Window
        {
            Title = "Foldy",
            Content = panel,
            Background = SystemColors.WindowBrush,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Topmost = true,
        };
        close.Click += (_, _) => window.Close();
        var timer = new DispatcherTimer { Interval = StaysFor };
        timer.Tick += (_, _) => window.Close();
        timer.Start();
        window.ShowDialog();
        timer.Stop();
    }

    /// <summary>언어 파일의 글. Foldy.Core도 섞여 못 읽으면 <paramref name="fallback"/>.</summary>
    private static string Text(string key, string fallback)
    {
        try
        {
            var t = FromTable(key);
            return t == key ? fallback : t;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // Foldy.Core를 못 읽는 오류가 위의 try 안에서 나게
    private static string FromTable(string key)
    {
        if (!LanguageChosen)
        {
            Foldy.Core.Localization.Loc.Use(Environment.GetEnvironmentVariable("FOLDY_LANGUAGE") is { Length: > 0 } forced ? forced : null);
            LanguageChosen = true;
        }

        return Foldy.Core.Localization.Loc.T(key);
    }
}
