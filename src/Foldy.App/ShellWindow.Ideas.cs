using System.IO;
using System.Windows;
using System.Windows.Threading;
using Foldy.App.Services;
using Foldy.Core.Localization;
using Serilog;

namespace Foldy.App;

/// <summary>
/// 의견 뒤에서 하는 일: 인터넷이 안 돼서 못 보낸 의견을 이어 보내고, 보낸 의견의 상태를 가끔 확인하고,
/// 반영된 버전을 쓰게 되면 한 줄로 한 번 알린다. 쓴 의견이 없으면 서버에 아무것도 묻지 않는다.
/// </summary>
public partial class ShellWindow
{
    private static readonly TimeSpan IdeasRetry = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan IdeasCheck = TimeSpan.FromHours(12);
    private const string AskHintKey = "once|ideas";

    private DispatcherTimer? _ideasTimer;

    private void StartIdeas()
    {
        if (_ideasTimer is not null || App.Options.IsBench || App.Options.IsCapture || App.Options.DocShots is not null)
        {
            return;
        }

        // 시험(FOLDY_TEST_IDEAS_URL)은 기다리지 않게 바로
        var first = Environment.GetEnvironmentVariable("FOLDY_TEST_IDEAS_URL") is { Length: > 0 } ? TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);
        _ideasTimer = new DispatcherTimer(first, DispatcherPriority.Background, (_, _) => _ = CheckIdeasAsync(), Dispatcher);
        _ideasTimer.Start();
    }

    private async Task CheckIdeasAsync()
    {
        _ideasTimer!.Stop();
        try
        {
            await Task.Run(async () =>
            {
                await App.Ideas.FlushAsync();
                await App.Ideas.RefreshAsync(all: false);
            });
            ShowIdeaNotice();
            _ideasTimer.Interval = App.Ideas.HasWaiting ? IdeasRetry : IdeasCheck;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Checking ideas failed");
            _ideasTimer.Interval = IdeasCheck;
        }

        _ideasTimer.Start();
    }

    /// <summary>"보내 주신 의견이 반영됐어요". 없으면, Foldy를 일주일 넘게 쓴 사람에게 의견을 보낼 수 있다고 평생 한 번만 알린다.</summary>
    private void ShowIdeaNotice()
    {
        if (CleanupNotice.Visibility == Visibility.Visible)
        {
            return; // 한 줄 제안은 한 번에 하나만. 다음 확인 때 알린다
        }

        var done = App.Ideas.TakeAnnouncements();
        string text, button;
        if (done.Count > 0)
        {
            (text, button) = (Loc.F("idea.done", IdeaWindow.Shorten(done[0].Text)), Loc.T("idea.done.btn"));
        }
        else if (_settings.CleanupNotices && App.Ideas.Ideas.Count == 0 && !ContextHints.IsDismissed(AskHintKey)
                 && DateTime.UtcNow - Directory.GetCreationTimeUtc(App.DataDir) > TimeSpan.FromDays(7))
        {
            ContextHints.Dismiss(AskHintKey);
            (text, button) = (Loc.T("idea.ask"), Loc.T("idea.command"));
        }
        else
        {
            return;
        }

        _hintKey = null;
        _cleanupFinding = new CleanupFinding(text, "ideas", "");
        CleanupNoticeText.Text = text;
        CleanupNoticeButton.Content = button;
        CleanupNoticeClose.Content = Loc.T("common.close");
        CleanupNoticeNever.Visibility = Visibility.Collapsed;
        CleanupNotice.Visibility = Visibility.Visible;
        AutoHideNotice("ideas");
    }
}
