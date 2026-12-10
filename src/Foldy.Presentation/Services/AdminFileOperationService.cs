namespace Foldy.Presentation.Services;

/// <summary>관리자 권한이 필요할 수 있는 파일 작업.</summary>
public enum AdminJob { Recycle, Delete, Move, Copy }

/// <summary>관리자 권한으로 할 작업 하나 (<see cref="Destination"/>은 복사·옮기기만).</summary>
public sealed record AdminRequest(AdminJob Job, IReadOnlyList<string> Sources, string? Destination = null);

/// <summary>관리자 권한을 쓰는 데 필요한 것들 (Windows 쪽은 App이 잇는다).</summary>
public sealed class AdminHooks
{
    /// <summary>시작 전에 봤을 때 관리자 권한이 필요해 보이나. Foldy가 이미 관리자 권한이면 false여야 한다.</summary>
    public required Func<AdminRequest, bool> Needs { get; init; }

    /// <summary>Foldy가 이미 관리자 권한으로 도나 (그러면 다시 묻지 않는다).</summary>
    public required Func<bool> IsElevated { get; init; }

    /// <summary>사용자에게 묻는다: true면 [계속].</summary>
    public required Func<AdminRequest, Task<bool>> Ask { get; init; }

    /// <summary>관리자 권한으로 한다 (Windows가 UAC로 한 번 더 묻는다).</summary>
    public required Func<AdminRequest, IProgress<FileOpProgress>?, CancellationToken, Task<FileOpResult>> Run { get; init; }

    /// <summary>경로가 아직 있나 (지우다 막혔을 때 남은 것만 다시 하려고).</summary>
    public Func<string, bool> Exists { get; init; } = p => File.Exists(p) || Directory.Exists(p);
}

/// <summary>
/// 관리자 권한이 필요한 지우기·옮기기·복사를 탐색기처럼 먼저 묻고, [계속]을 누르면 관리자 권한으로 한다
/// (1.21.4, 사용자 제보 2026-12-08: "관리자 권한이 필요하면 묻지 않고 바로 오류가 난다").
/// 전에는 지우기가 Windows 오류 창을 숨긴 채(FOF_NOERRORUI) "막힌 파일" 실패로 끝났고, 복사·옮기기는 Rust 엔진이
/// 파일마다 "액세스가 거부됨"으로 실패했다. 이제 시작 전에 권한을 보고, 지우기는 끝난 뒤에도 "액세스가 거부됨"이면
/// 남은 것만 다시 묻는다. 묻는 것은 한 작업에 한 번뿐이다.
/// </summary>
public sealed class AdminFileOperationService(IFileOperationService inner, AdminHooks hooks) : IFileOperationService
{
    public Task<FileOpResult> CopyAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct) =>
        TransferAsync(new AdminRequest(AdminJob.Copy, sources, destinationFolder), progress, ct);

    public Task<FileOpResult> MoveAsync(IReadOnlyList<string> sources, string destinationFolder, IProgress<FileOpProgress>? progress, CancellationToken ct) =>
        TransferAsync(new AdminRequest(AdminJob.Move, sources, destinationFolder), progress, ct);

    private async Task<FileOpResult> TransferAsync(AdminRequest req, IProgress<FileOpProgress>? progress, CancellationToken ct)
    {
        if (req.Sources.Count > 0 && await Task.Run(() => hooks.Needs(req), CancellationToken.None))
        {
            return await AskAndRunAsync(req, progress, ct);
        }

        return req.Job == AdminJob.Copy
            ? await inner.CopyAsync(req.Sources, req.Destination!, progress, ct)
            : await inner.MoveAsync(req.Sources, req.Destination!, progress, ct);
    }

    public async Task<FileOpResult> DeleteAsync(IReadOnlyList<string> paths, bool recycle, IProgress<FileOpProgress>? progress, CancellationToken ct)
    {
        var req = new AdminRequest(recycle ? AdminJob.Recycle : AdminJob.Delete, paths);
        if (paths.Count > 0 && await Task.Run(() => hooks.Needs(req), CancellationToken.None))
        {
            return await AskAndRunAsync(req, progress, ct);
        }

        var r = await inner.DeleteAsync(paths, recycle, progress, ct);
        if (!r.NeedsAdmin || ct.IsCancellationRequested || hooks.IsElevated())
        {
            return r;
        }

        // 미리 보지 못한 안쪽 파일이 막았다: 아직 남은 것만 관리자 권한으로 다시 (이미 지운 것은 빼고)
        var left = await Task.Run(() => paths.Where(hooks.Exists).ToList(), CancellationToken.None);
        return left.Count == 0 ? r : await AskAndRunAsync(req with { Sources = left }, progress, ct, r);
    }

    public Task<FileOpResult> RenameAsync(string path, string newName, CancellationToken ct) => inner.RenameAsync(path, newName, ct);

    public Task<FileOpResult> NewFolderAsync(string parent, string name, CancellationToken ct) => inner.NewFolderAsync(parent, name, ct);

    /// <summary>복사본 만들기는 Windows 파일 작업(IFileOperation)이 하므로 권한이 모자라면 Windows가 직접 UAC로 묻는다.</summary>
    public Task<FileOpResult> DuplicateAsync(IReadOnlyList<string> sources, IReadOnlyList<string> newNames, string folder, IProgress<FileOpProgress>? progress, CancellationToken ct) =>
        inner.DuplicateAsync(sources, newNames, folder, progress, ct);

    /// <summary>묻고, [계속]이면 관리자 권한으로. [그만두기]면 그만둔 것으로 (앞서 실패했으면 그 실패를 그대로 알린다).</summary>
    private async Task<FileOpResult> AskAndRunAsync(AdminRequest req, IProgress<FileOpProgress>? progress, CancellationToken ct, FileOpResult? earlier = null)
    {
        if (!await hooks.Ask(req))
        {
            return earlier is null ? FileOpResult.Canceled : earlier with { NeedsAdmin = false };
        }

        var r = await hooks.Run(req, progress, ct);
        return r with { NeedsAdmin = false };
    }

    /// <summary>묻는 창의 글: 무엇을 하려는지 한 줄, 이름(최대 3개), Windows가 한 번 더 묻는다는 안내.</summary>
    public static string AskMessage(AdminRequest req)
    {
        const int Shown = 3;
        var key = req.Job switch
        {
            AdminJob.Copy => "admin.ask.copy",
            AdminJob.Move => "admin.ask.move",
            _ => "admin.ask.delete",
        };
        var names = string.Join("\n", req.Sources.Take(Shown).Select(p => "  · " + Navigation.PathUtil.DisplayName(p)));
        var more = req.Sources.Count > Shown ? Foldy.Core.Localization.Loc.F("ops.more", req.Sources.Count - Shown) : "";
        return Foldy.Core.Localization.Loc.T(key) + "\n\n" + names + more + "\n\n" + Foldy.Core.Localization.Loc.T("admin.ask.how");
    }
}
