using System.Net;
using Foldy.Reporting;

namespace Foldy.Reporting.Tests;

public sealed class IdeaBoxTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "foldy-ideas-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRelay _relay = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string File_ => Path.Combine(_dir, "ideas.json");

    private IdeaBox Box(string version = "1.33.0") => new(File_, new Uri("https://relay.test/v1/ideas"), version, _relay);

    [Fact]
    public async Task Offline_idea_waits_on_disk_and_goes_out_later_with_the_same_id()
    {
        _relay.Offline = true;
        var box = Box();
        var idea = box.Add(IdeaKind.New, "  사진을 날짜별로 보고 싶어요 ", "ko");
        await box.FlushAsync(Ct);
        box.Ideas.Should().ContainSingle().Which.State.Should().Be(IdeaState.Waiting);

        var next = Box(); // Foldy를 다시 켬
        _relay.Offline = false;
        await next.FlushAsync(Ct);
        next.Ideas.Should().ContainSingle().Which.State.Should().Be(IdeaState.Reviewing);
        _relay.Sent.Should().ContainSingle().Which.Should().Contain(idea.Id).And.Contain("\"kind\":\"new\"").And.Contain("\"appVersion\":\"1.33.0\"");

        await next.FlushAsync(Ct);
        _relay.Sent.Should().HaveCount(1, "보낸 것은 다시 보내지 않는다");
    }

    [Fact]
    public async Task Server_error_keeps_the_idea()
    {
        _relay.Status = HttpStatusCode.BadGateway;
        var box = Box();
        box.Add(IdeaKind.Improve, "글자", "ko");
        await box.FlushAsync(Ct);
        box.HasWaiting.Should().BeTrue();
    }

    [Fact]
    public async Task Nothing_is_asked_when_nothing_was_sent()
    {
        var box = Box();
        box.Draft = "쓰다 만 글";
        await box.FlushAsync(Ct);
        (await box.RefreshAsync(all: true, Ct)).Should().BeTrue();
        _relay.Requests.Should().Be(0);
        Box().Draft.Should().Be("쓰다 만 글");
    }

    [Fact]
    public async Task Status_reply_and_version_are_shown_and_announced_once_when_installed()
    {
        var box = Box();
        var idea = box.Add(IdeaKind.New, "날짜별 보기", "ko");
        await box.FlushAsync(Ct);
        _relay.StatusBody = $$"""{"ideas":[{"id":"{{idea.Id}}","state":"done","version":"1.34.0","reply":"고맙습니다"}]}""";
        (await box.RefreshAsync(all: false, Ct)).Should().BeTrue();

        var done = box.Ideas.Single();
        (done.State, done.Version, done.Reply).Should().Be((IdeaState.Done, "1.34.0", "고맙습니다"));
        box.IsInThisVersion(done).Should().BeFalse();
        box.TakeAnnouncements().Should().BeEmpty("아직 그 버전을 쓰지 않는다");

        var updated = Box("1.34.0");
        updated.TakeAnnouncements().Should().ContainSingle();
        updated.TakeAnnouncements().Should().BeEmpty();
        Box("1.34.0").TakeAnnouncements().Should().BeEmpty("다시 켜도 한 번만");

        var before = _relay.Requests;
        await updated.RefreshAsync(all: false, Ct);
        _relay.Requests.Should().Be(before, "끝난 의견은 더 묻지 않는다");
    }

    [Theory]
    [InlineData("""{"ideas":[{"id":"ID","state":"나중에 생긴 상태"}]}""")]
    [InlineData("""{"ideas":[]}""")]
    [InlineData("""{}""")]
    [InlineData("<html>회사 프록시 안내</html>")]
    public async Task Unknown_answers_keep_what_was_known(string body)
    {
        var box = Box();
        var idea = box.Add(IdeaKind.New, "x", "ko");
        await box.FlushAsync(Ct);
        _relay.StatusBody = body.Replace("ID", idea.Id, StringComparison.Ordinal);
        await box.RefreshAsync(all: true, Ct);
        box.Ideas.Single().State.Should().Be(IdeaState.Reviewing);
    }

    [Theory]
    [InlineData(false, 200, "{\"ok\":true}", true)]
    [InlineData(true, 200, "", false)] // 인터넷이 안 됨
    [InlineData(false, 503, "{\"ok\":true}", false)]
    [InlineData(false, 200, "<html>로그인해 주세요</html>", false)] // 와이파이 로그인 쪽지가 대신 답함
    public async Task Knows_before_writing_whether_the_server_answers(bool offline, int status, string body, bool expected)
    {
        _relay.Offline = offline;
        _relay.Status = (HttpStatusCode)status;
        _relay.HealthBody = body;
        (await Box().CanReachAsync(Ct)).Should().Be(expected);
        _relay.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Only_waiting_ideas_can_be_removed()
    {
        var box = Box();
        var sent = box.Add(IdeaKind.New, "보낸 것", "ko");
        await box.FlushAsync(Ct);
        var waiting = box.Add(IdeaKind.New, "기다리는 것", "ko");
        box.RemoveWaiting(sent.Id);
        box.RemoveWaiting(waiting.Id);
        box.Ideas.Should().ContainSingle().Which.Id.Should().Be(sent.Id);
    }

    [Fact]
    public void Broken_file_is_kept_aside()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "{깨짐");
        Box().Ideas.Should().BeEmpty();
        File.ReadAllText(File_ + ".broken").Should().Be("{깨짐");
    }

    public void Dispose()
    {
        _relay.Dispose();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private sealed class FakeRelay : HttpMessageHandler
    {
        public bool Offline { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string StatusBody { get; set; } = """{"ideas":[]}""";
        public string HealthBody { get; set; } = "";
        public List<string> Sent { get; } = [];
        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (Offline) throw new HttpRequestException("offline");
            if (request.RequestUri!.AbsolutePath == "/health") return new HttpResponseMessage(Status) { Content = new StringContent(HealthBody) };
            var asking = request.RequestUri!.AbsolutePath == "/v1/ideas/status";
            if (!asking) Sent.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(Status) { Content = new StringContent(asking ? StatusBody : """{"received":true}""", System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
