using System.Text.Json.Serialization;

namespace Foldy.Reporting;

/// <summary>의견의 처리 상태. 서버(tools/crash-relay/src/ideas.ts IdeaState)와 이름이 같아야 한다. Waiting만 이 PC에 있는 상태다.</summary>
public enum IdeaState
{
    /// <summary>아직 보내지 못함 (인터넷이 안 됨). 연결되면 저절로 보낸다.</summary>
    Waiting,
    Reviewing,
    Planned,
    Done,
    Declined,
}

public enum IdeaKind { New, Improve }

/// <summary>이 PC에서 쓴 의견 하나. <see cref="Id"/>는 이 PC만 아는 임의의 번호라 가입 없이도 내 의견의 상태를 물을 수 있다.</summary>
public sealed record Idea(string Id, IdeaKind Kind, string Text, string AppVersion, string Language, DateTimeOffset WrittenAt)
{
    public IdeaState State { get; init; } = IdeaState.Waiting;
    /// <summary>반영된 버전. 모르면 null.</summary>
    public string? Version { get; init; }
    /// <summary>개발자의 짧은 답.</summary>
    public string? Reply { get; init; }
    /// <summary>"반영됐어요"를 이미 알렸는지.</summary>
    public bool Announced { get; init; }
}

/// <summary>디스크에 두는 모양 (%LOCALAPPDATA%\Foldy\ideas.json).</summary>
public sealed record IdeaFile(IReadOnlyList<Idea> Ideas, string? Draft);

internal sealed record IdeaRequest(int Schema, string Id, string Kind, string Text, string AppVersion, string Language);

internal sealed record IdeaStatusRequest(IReadOnlyList<string> Ids);

internal sealed record IdeaStatus(string Id, string State, string? Version, string? Reply);

internal sealed record IdeaStatusResponse(IReadOnlyList<IdeaStatus>? Ideas);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(IdeaFile))]
[JsonSerializable(typeof(IdeaRequest))]
[JsonSerializable(typeof(IdeaStatusRequest))]
[JsonSerializable(typeof(IdeaStatusResponse))]
internal sealed partial class IdeaJson : JsonSerializerContext;
