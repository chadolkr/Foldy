using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Foldy.Core.Localization;
using Foldy.Reporting;

namespace Foldy.App;

/// <summary>
/// 의견 보내기 (사용자 2026-12-25 "기능 개선이나 기능 추가 의견을 받는 기능", "자기 의견이 반영되었는지 알 수 있으면 좋을텐데").
/// 가입이나 메일 주소 없이 적어서 보내고, 같은 창 아래에서 어떻게 됐는지 본다. 인터넷이 안 되면 이 PC에 두었다가 연결되면 보낸다.
/// </summary>
public partial class IdeaWindow : Window
{
    private readonly IdeaBox _box;

    /// <param name="box">문서용 화면을 찍을 때만 다른 의견함을 준다.</param>
    public IdeaWindow(IdeaBox? box = null)
    {
        InitializeComponent();
        _box = box ?? App.Ideas;
        if (App.UiScale > 1.001)
        {
            Width *= App.UiScale;
            Height *= App.UiScale;
            App.ApplyScale(this);
        }

        Input.MaxLength = IdeaBox.MaxTextLength;
        Input.Text = _box.Draft;
        Input.CaretIndex = Input.Text.Length;
        ShowCount();
        ShowSent();
        Loaded += async (_, _) =>
        {
            Input.Focus();
            if (!await Task.Run(() => _box.CanReachAsync()))
            {
                ShowMail(true); // 쓰기 전에 알 수 있게. 오류라고 하지 않고 보낼 곳을 알려 준다 (사용자 2026-12-25)
                return;
            }

            await Task.Run(async () =>
            {
                await _box.FlushAsync();
                await _box.RefreshAsync(all: true);
            });
            ShowSent();
        };
        Closing += (_, _) => _box.Draft = Input.Text; // 쓰다가 닫아도 글은 남는다
    }

    public static void Open(Window owner) => new IdeaWindow { Owner = owner }.ShowDialog();

    /// <summary>한 줄 알림에 넣을 만큼만.</summary>
    public static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        var info = new System.Globalization.StringInfo(line);
        return info.LengthInTextElements > 40 ? info.SubstringByTextElements(0, 39) + "…" : line;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close(); // 창을 ShowDialog 없이 띄웠을 때도 닫히게

    private void OnTextChanged(object sender, TextChangedEventArgs e) => ShowCount();

    private void ShowCount()
    {
        Counter.Text = Loc.F("idea.count", Input.Text.Length, IdeaBox.MaxTextLength);
        SendButton.IsEnabled = PhoneButton.IsEnabled = !string.IsNullOrWhiteSpace(Input.Text);
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        var idea = _box.Add(KindNew.IsChecked == true ? IdeaKind.New : IdeaKind.Improve, Input.Text, Loc.Current);
        Input.Clear();
        Say(Loc.T("idea.sending"));
        ShowSent();
        await Task.Run(() => _box.FlushAsync());

        var waiting = _box.Ideas.Any(i => i.Id == idea.Id && i.State == IdeaState.Waiting);
        Say(Loc.T(waiting ? "idea.kept" : "idea.thanks"));
        ShowMail(waiting);
        ShowSent();
        Input.Focus();
    }

    internal void ShowMail(bool show)
    {
        if (ReportingConfig.ContactEmail is not { } mail)
        {
            return;
        }

        MailText.Text = Loc.F("idea.mail", mail);
        MailHelp.Visibility = PhoneButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPhone(object sender, RoutedEventArgs e) => ShowPhone(Input.Text);

    private void ShowPhone(string text) => new IdeaPhoneWindow(ReportingConfig.ContactEmail!, text, _box.AppVersion) { Owner = this }.ShowDialog();

    private void OnCopyMail(object sender, RoutedEventArgs e) =>
        MailCopy.Content = Loc.T(Copy(ReportingConfig.ContactEmail!) ? "idea.copied" : "idea.copyFailed");

    private void Say(string text)
    {
        Result.Text = text;
        Result.Visibility = Visibility.Visible;
    }

    private void ShowSent()
    {
        var ideas = _box.Ideas;
        SentPanel.Visibility = ideas.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SentList.Children.Clear();
        foreach (var idea in ideas)
        {
            SentList.Children.Add(Card(idea));
        }
    }

    private Border Card(Idea idea)
    {
        var panel = new StackPanel();
        var state = new TextBlock { Text = Describe(idea), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        if (idea.State == IdeaState.Done)
        {
            state.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        }

        panel.Children.Add(state);
        panel.Children.Add(new TextBlock { Text = idea.Text, ToolTip = idea.Text, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 88, Margin = new Thickness(0, 4, 0, 0) });
        if (idea.Reply is { Length: > 0 } reply)
        {
            panel.Children.Add(new TextBlock { Text = Loc.F("idea.reply", reply), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        }

        var foot = new TextBlock { FontSize = 14, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        foot.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
        foot.Inlines.Add(new Run(Loc.F("idea.written", idea.WrittenAt.LocalDateTime)));
        if (idea.State == IdeaState.Waiting)
        {
            // 인터넷이 아예 안 되는 PC: 글을 옮겨 다른 기기에서 보낼 수 있게
            if (ReportingConfig.ContactEmail is not null)
            {
                AddLink(foot, Loc.T("idea.phone"), () => ShowPhone(idea.Text));
            }

            AddLink(foot, Loc.T("idea.copy"), () =>
            {
                Say(Loc.T(Copy(idea.Text) ? "idea.copied" : "idea.copyFailed"));
            });
            AddLink(foot, Loc.T("idea.remove"), () =>
            {
                _box.RemoveWaiting(idea.Id);
                ShowSent();
            });
        }

        panel.Children.Add(foot);
        var card = new Border { Child = panel, Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 8, 0, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        return card;
    }

    private string Describe(Idea idea) => idea.State switch
    {
        IdeaState.Waiting => Loc.T("idea.state.waiting"),
        IdeaState.Planned => Loc.T("idea.state.planned"),
        IdeaState.Declined => Loc.T("idea.state.declined"),
        IdeaState.Done when !_box.IsInThisVersion(idea) => Loc.F("idea.state.update", idea.Version),
        IdeaState.Done when idea.Version is { } v => Loc.F("idea.state.doneIn", v),
        IdeaState.Done => Loc.T("idea.state.done"),
        _ => Loc.T("idea.state.reviewing"),
    };

    private static void AddLink(TextBlock to, string text, Action go)
    {
        to.Inlines.Add(new Run("   ·   "));
        var link = new Hyperlink(new Run(text));
        link.Click += (_, _) => go();
        to.Inlines.Add(link);
    }

    private static bool Copy(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return false; // 다른 프로그램이 잠깐 잡고 있다
        }
    }
}
