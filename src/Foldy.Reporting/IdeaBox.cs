using System.Net.Http.Json;
using System.Text.Json;

namespace Foldy.Reporting;

/// <summary>
/// 의견함: 쓴 의견을 먼저 이 PC에 저장하고 보낸다. 못 보낸 것은 남아 있다가 <see cref="FlushAsync"/> 때 다시 간다.
/// 보내는 것은 적은 글, 종류, Foldy 버전, 화면 언어뿐이다. 쓴 의견이 없으면 서버에 아무것도 묻지 않는다.
/// </summary>
public sealed class IdeaBox : IDisposable
{
    /// <summary>서버 제한과 같다 (IDEA_LIMITS.text).</summary>
    public const int MaxTextLength = 4000;

    /// <summary>한 번에 상태를 묻는 수 (IDEA_LIMITS.statusIds).</summary>
    private const int MaxStatusIds = 50;

    private readonly string _path;
    private readonly Uri? _endpoint;
    private readonly HttpClient _http;
    private readonly string _appVersion;
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _sending = new(1, 1);
    private List<Idea> _ideas;
    private string? _draft;

    /// <param name="endpoint">…/v1/ideas. null이면 보내지 않고 보관만 한다.</param>
    public IdeaBox(string path, Uri? endpoint, string appVersion, HttpMessageHandler? handler = null)
    {
        _path = path;
        _endpoint = endpoint;
        _appVersion = appVersion;
        _http = new HttpClient(handler ?? CrashSender.CreateSystemProxyHandler(), disposeHandler: true) { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Foldy-Ideas/1");
        var file = Load(path);
        _ideas = [.. file.Ideas];
        _draft = file.Draft;
    }

    public string AppVersion => _appVersion;

    /// <summary>최근에 쓴 것부터.</summary>
    public IReadOnlyList<Idea> Ideas
    {
        get
        {
            lock (_gate) return [.. _ideas.OrderByDescending(i => i.WrittenAt)];
        }
    }

    public bool HasWaiting => Ideas.Any(i => i.State == IdeaState.Waiting);

    /// <summary>쓰다가 닫은 글. 다음에 창을 열면 그대로 있다.</summary>
    public string Draft
    {
        get
        {
            lock (_gate) return _draft ?? "";
        }

        set => Change(() => _draft = string.IsNullOrWhiteSpace(value) ? null : value);
    }

    public Idea Add(IdeaKind kind, string text, string language, DateTimeOffset? now = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        text = text.Trim();
        var idea = new Idea(Guid.NewGuid().ToString("N"), kind, text.Length > MaxTextLength ? text[..MaxTextLength] : text,
            _appVersion, language, now ?? DateTimeOffset.UtcNow);
        Change(() =>
        {
            _ideas.Add(idea);
            _draft = null;
        });
        return idea;
    }

    /// <summary>아직 보내지 않은 의견을 지운다. 이미 보낸 것은 지우지 않는다.</summary>
    public void RemoveWaiting(string id) => Change(() => _ideas.RemoveAll(i => i.Id == id && i.State == IdeaState.Waiting));

    /// <summary>서버에 연결되는지 (쓰기 전에 메일 주소를 보여 줄지 정한다). 보낼 곳이 없는 의견함은 묻지 않고 true.</summary>
    public async Task<bool> CanReachAsync(CancellationToken ct = default)
    {
        if (_endpoint is null) return true;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(5)); // 오래 기다리면 이미 쓰기 시작한다
        try
        {
            using var res = await _http.GetAsync(new Uri(_endpoint, "/health"), limit.Token).ConfigureAwait(false);
            // 회사 프록시나 와이파이 로그인 쪽지가 200으로 대신 답하기도 해서 내용까지 본다
            return res.IsSuccessStatusCode && (await res.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false)).Contains("\"ok\"", StringComparison.Ordinal);
        }
        catch (Exception e) when (IsNetwork(e, ct))
        {
            return false;
        }
    }

    /// <summary>기다리는 의견을 모두 보낸다. 하나라도 못 보내면 거기서 멈추고 다음에 이어서 한다.</summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        if (_endpoint is null || !HasWaiting) return;
        await _sending.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            foreach (var idea in Ideas.Where(i => i.State == IdeaState.Waiting).Reverse())
            {
                var body = new IdeaRequest(1, idea.Id, idea.Kind == IdeaKind.New ? "new" : "improve", idea.Text, idea.AppVersion, idea.Language);
                using var res = await _http.PostAsJsonAsync(_endpoint, body, IdeaJson.Default.IdeaRequest, ct).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode) return;
                Update(idea.Id, i => i with { State = IdeaState.Reviewing });
            }
        }
        catch (Exception e) when (IsNetwork(e, ct))
        {
            // 인터넷이 안 됨: 그대로 두고 다음에 다시 보낸다
        }
        finally
        {
            _sending.Release();
        }
    }

    /// <summary>보낸 의견의 상태를 새로 읽는다. <paramref name="all"/>이 아니면 아직 끝나지 않은 것만 묻는다.</summary>
    /// <returns>서버가 답했으면 true.</returns>
    public async Task<bool> RefreshAsync(bool all, CancellationToken ct = default)
    {
        var ids = Ideas.Where(i => i.State != IdeaState.Waiting && (all || (i.State != IdeaState.Declined && !i.Announced)))
            .Take(MaxStatusIds).Select(i => i.Id).ToList();
        if (_endpoint is null || ids.Count == 0) return true;
        try
        {
            using var res = await _http.PostAsJsonAsync(new Uri(_endpoint.AbsoluteUri + "/status"), new IdeaStatusRequest(ids),
                IdeaJson.Default.IdeaStatusRequest, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return false;
            var answer = await res.Content.ReadFromJsonAsync(IdeaJson.Default.IdeaStatusResponse, ct).ConfigureAwait(false);
            foreach (var s in answer?.Ideas ?? [])
            {
                IdeaState? state = s.State switch
                {
                    "reviewing" => IdeaState.Reviewing,
                    "planned" => IdeaState.Planned,
                    "done" => IdeaState.Done,
                    "declined" => IdeaState.Declined,
                    _ => null, // 나중에 생긴 상태: 알던 대로 둔다
                };
                if (state is { } known) Update(s.Id, i => i with { State = known, Version = s.Version, Reply = s.Reply });
            }
            return true;
        }
        catch (Exception e) when (IsNetwork(e, ct) || e is JsonException)
        {
            return false;
        }
    }

    /// <summary>반영됐고 지금 버전에 들어 있는데 아직 알리지 않은 의견을 꺼내고, 알린 것으로 적는다.</summary>
    public IReadOnlyList<Idea> TakeAnnouncements()
    {
        var ready = Ideas.Where(i => i.State == IdeaState.Done && !i.Announced && IsInThisVersion(i)).ToList();
        foreach (var idea in ready) Update(idea.Id, i => i with { Announced = true });
        return ready;
    }

    /// <summary>반영된 버전을 지금 쓰고 있는지. 버전을 모르면 들어 있다고 본다.</summary>
    public bool IsInThisVersion(Idea idea)
    {
        ArgumentNullException.ThrowIfNull(idea);
        return !Version.TryParse(idea.Version, out var v) || (Version.TryParse(_appVersion, out var mine) && mine >= v);
    }

    private static bool IsNetwork(Exception e, CancellationToken ct) =>
        e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested);

    private void Update(string id, Func<Idea, Idea> change)
    {
        lock (_gate)
        {
            var at = _ideas.FindIndex(i => i.Id == id);
            if (at < 0) return;
            var next = change(_ideas[at]);
            if (next == _ideas[at]) return;
            _ideas[at] = next;
            Save();
        }
    }

    private void Change(Action change)
    {
        lock (_gate)
        {
            change();
            Save();
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(new IdeaFile(_ideas, _draft), IdeaJson.Default.IdeaFile));
        File.Move(tmp, _path, overwrite: true);
    }

    private static IdeaFile Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize(File.ReadAllText(path), IdeaJson.Default.IdeaFile) is { Ideas: not null } file) return file;
        }
        catch (JsonException)
        {
            // 깨진 파일은 버리지 않고 옆에 둔다 (사용자가 쓴 글일 수 있다)
            File.Move(path, path + ".broken", overwrite: true);
        }
        return new IdeaFile([], null);
    }

    public void Dispose()
    {
        _http.Dispose();
        _sending.Dispose();
    }
}
