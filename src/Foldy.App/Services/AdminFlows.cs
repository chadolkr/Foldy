using System.Windows;
using Foldy.Platform.Shell;
using Foldy.Presentation.Services;
using Serilog;

namespace Foldy.App.Services;

/// <summary>
/// 관리자 권한이 필요한 파일 작업을 Windows에 잇는다 (1.21.4, <see cref="AdminFileOperationService"/>).
/// 묻기는 Foldy 확인 창 하나(쉬운 말, [계속]이 기본), 그다음 Windows가 UAC로 한 번 더 묻는다.
/// </summary>
internal static class AdminFlows
{
    public static AdminHooks Hooks(Window owner, Func<IntPtr> ownerHandle) => new()
    {
        IsElevated = () => AdminNeed.IsElevated,
        Needs = r => !AdminNeed.IsElevated && AdminNeed.Check(Kind(r.Job), r.Sources, r.Destination),
        Ask = r => owner.Dispatcher.InvokeAsync(() => Foldy.UI.Dialogs.FoldyDialog.Confirm(
            owner,
            Foldy.Core.Localization.Loc.T("admin.title"),
            AdminFileOperationService.AskMessage(r),
            Foldy.Core.Localization.Loc.T("admin.continue"))).Task,
        Run = (r, progress, ct) => RunAsync(r, ownerHandle(), progress, ct),
    };

    private static FileOpKind Kind(AdminJob job) => job switch
    {
        AdminJob.Copy => FileOpKind.Copy,
        AdminJob.Move => FileOpKind.Move,
        AdminJob.Delete => FileOpKind.Delete,
        _ => FileOpKind.Recycle,
    };

    private static async Task<FileOpResult> RunAsync(AdminRequest r, IntPtr owner, IProgress<FileOpProgress>? progress, CancellationToken ct)
    {
        FileOpProgressCallback? cb = progress is null ? null : (done, total, cur) => progress.Report(new FileOpProgress(done, total, cur));
        var (run, outcome) = await FileOpWorker.RunAsAdminAsync(new FileOpRequest(Kind(r.Job), r.Sources, r.Destination), owner, cb, ct);
        Log.Information("관리자 권한으로 {Job}: {Run}", r.Job, run);
        return run switch
        {
            AdminRun.Ran => ShellFileOperationService.Map(outcome),
            AdminRun.Denied => FileOpResult.Fail(Foldy.Core.Localization.Loc.T("admin.denied")),
            _ => FileOpResult.Fail(Foldy.Core.Localization.Loc.T("admin.notStarted")),
        };
    }
}
