using System.Net;
using System.Text;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>
/// 맹글어줘(의견 보내기, 사용자 2026-12-25): 메인 화면 단추나 ? 메뉴에서 열어 적고 보내면 받았다고 나오고, 반영되면 한 줄로 알린다.
/// 진짜 서버로는 보내지 않는다: 이 PC 안의 가짜 서버(FOLDY_TEST_IDEAS_URL)를 쓴다.
/// </summary>
[Collection("ui")]
public sealed class IdeaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_idea_is_sent_from_the_main_window_or_the_help_menu(bool fromMenu)
    {
        using var relay = new FakeRelay("reviewing");
        using var app = FoldyApp.Start(env: relay.Env);
        if (fromMenu)
        {
            app.Find("도움말").AsButton().Invoke();
            Retry.WhileNull(
                () => app.Automation.GetDesktop().FindFirstDescendant(app.By.ByName("맹글어줘…").And(app.By.ByControlType(ControlType.MenuItem))),
                TimeSpan.FromSeconds(10), ignoreException: true).Result!.AsMenuItem().Invoke();
        }
        else
        {
            app.Find("맹글어줘").AsButton().Invoke();
        }

        var win = app.FindWindow("맹글어줘");
        var send = app.Find("보내기", win).AsButton();
        send.IsEnabled.Should().BeFalse("빈 글은 보낼 수 없다");
        ById(app, win, "IdeaInput").AsTextBox().Text = "사진을 날짜별로 보고 싶어요";
        send.Invoke();
        Retry.WhileFalse(() => ById(app, win, "IdeaResult").Name.StartsWith('✓'), TimeSpan.FromSeconds(15), ignoreException: true)
            .Result.Should().BeTrue("받았다고 나와야 한다");
        app.Find("👀 검토 중이에요", win);
        relay.Sent.Should().Contain("사진을 날짜별로 보고 싶어요").And.NotContain(Environment.UserName);
        win.Close();
    }

    [Fact]
    public void Without_a_server_the_mail_address_is_shown_before_writing()
    {
        Dictionary<string, string> env;
        using (var gone = new FakeRelay("reviewing"))
        {
            env = gone.Env; // 닫힌 주소: 아무도 답하지 않는다
        }

        using var app = FoldyApp.Start(env: env);
        app.Find("맹글어줘").AsButton().Invoke();
        var win = app.FindWindow("맹글어줘");
        ById(app, win, "IdeaMail").Name.Should().Contain("foldyfilemanager@gmail.com");

        // 그래도 적어서 누르면 이 PC에 남고, 오류라고 하지 않는다
        ById(app, win, "IdeaInput").AsTextBox().Text = "오프라인에서 쓴 의견";
        app.Find("휴대폰으로 보내기", win).AsButton().Invoke();
        var phone = app.FindWindow("휴대폰으로 보내기");
        ById(app, phone, "IdeaQr").BoundingRectangle.Width.Should().BeGreaterThan(300, "휴대폰 카메라로 읽을 만큼 커야 한다");
        phone.Close();
        app.Find("보내기", win).AsButton().Invoke();
        Retry.WhileFalse(() => ById(app, win, "IdeaResult").Name.StartsWith('✓'), TimeSpan.FromSeconds(30), ignoreException: true)
            .Result.Should().BeTrue("적어 뒀다고 나와야 한다");
        app.Find("내용 복사", win);
        win.Close();
    }

    [Fact]
    public void An_added_idea_is_announced_once()
    {
        const string id = "0123456789abcdef0123456789abcdef";
        using var relay = new FakeRelay("done");
        using var app = FoldyApp.Start(env: relay.Env, prepare: a => File.WriteAllText(Path.Combine(a.DataDir, "ideas.json"),
            $$"""{"ideas":[{"id":"{{id}}","kind":"new","text":"날짜별 보기","appVersion":"1.0.0","language":"ko","writtenAt":"2026-12-01T00:00:00+00:00","state":"reviewing"}]}"""));
        app.Find("🎉 보내 주신 의견이 반영됐어요: “날짜별 보기”", seconds: 30);
        app.Find("보러 가기").AsButton().Invoke();
        app.Find("✓ 반영됐어요", app.FindWindow("맹글어줘"));
        File.ReadAllText(Path.Combine(app.DataDir, "ideas.json")).Should().Contain("\"announced\":true");
        app.FindWindow("맹글어줘").Close();
    }

    private static AutomationElement ById(FoldyApp app, AutomationElement root, string id) =>
        Retry.WhileNull(() => root.FindFirstDescendant(app.By.ByAutomationId(id)), TimeSpan.FromSeconds(10), ignoreException: true).Result
        ?? throw new InvalidOperationException($"'{id}'을(를) 찾지 못함");

    private sealed class FakeRelay : IDisposable
    {
        private readonly HttpListener _http = new();
        private readonly string _url;

        public FakeRelay(string state)
        {
            using (var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0))
            {
                probe.Start();
                _url = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/v1/ideas";
            }

            _http.Prefixes.Add(new Uri(_url).GetLeftPart(UriPartial.Authority) + "/");
            _http.Start();
            _ = Task.Run(async () =>
            {
                while (_http.IsListening)
                {
                    var c = await _http.GetContextAsync();
                    using var r = new StreamReader(c.Request.InputStream, Encoding.UTF8);
                    var body = await r.ReadToEndAsync();
                    var answer = "{\"received\":true}";
                    if (c.Request.Url!.AbsolutePath == "/health")
                    {
                        answer = "{\"ok\":true}";
                    }
                    else if (c.Request.Url.AbsolutePath.TrimEnd('/').EndsWith("/status", StringComparison.Ordinal))
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(body);
                        var ids = doc.RootElement.GetProperty("ids").EnumerateArray().Select(i => $"{{\"id\":\"{i.GetString()}\",\"state\":\"{state}\"}}");
                        answer = "{\"ideas\":[" + string.Join(',', ids) + "]}";
                    }
                    else
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(body);
                        Sent += doc.RootElement.GetProperty("text").GetString() + "|" + body;
                    }

                    c.Response.ContentType = "application/json";
                    c.Response.Close(Encoding.UTF8.GetBytes(answer), willBlock: true);
                }
            });
        }

        public string Sent { get; private set; } = "";

        public Dictionary<string, string> Env => new() { ["FOLDY_TEST_IDEAS_URL"] = _url };

        public void Dispose() => _http.Close();
    }
}
