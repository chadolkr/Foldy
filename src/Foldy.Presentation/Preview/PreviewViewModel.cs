using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Foldy.Core.FileSystem;
using Foldy.Presentation.Files;

namespace Foldy.Presentation.Preview;

/// <summary>
/// 미리보기 창 하나의 상태 (패널마다 하나, F3로 켜고 끈다). 호스트가 포커스된 파일이 바뀔 때마다
/// <see cref="ShowAsync"/>를 부른다. 빠르게 지나가는 선택은 <see cref="Debounce"/> 동안 기다렸다가 마지막 것만 읽고,
/// 이전 읽기는 취소한다. UI 스레드 전용 (SynchronizationContext로 돌아온다).
/// </summary>
public sealed partial class PreviewViewModel : ObservableObject
{
    private readonly PreviewProviderRegistry _registry;
    private CancellationTokenSource? _cts;
    private int _generation;

    [ObservableProperty]
    private PreviewRequest? _current;

    [ObservableProperty]
    private PreviewKind _kind;

    [ObservableProperty]
    private PreviewStatus _status = PreviewStatus.Empty;

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private bool _canForce;

    [ObservableProperty]
    private PreviewContent? _content;

    [ObservableProperty]
    private string _fileName = "";

    [ObservableProperty]
    private string _sizeText = "";

    [ObservableProperty]
    private string _modifiedText = "";

    public PreviewViewModel(PreviewProviderRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        ForceCommand = new RelayCommand(() => _ = ForceAsync(), () => CanForce);
    }

    /// <summary>[미리보기] 버튼 (네트워크 드라이브).</summary>
    public IRelayCommand ForceCommand { get; }

    /// <summary>미리보기 전에 DRM·암호 보호를 살펴볼지 (기본 켬).</summary>
    public bool CheckProtection { get; set; } = true;

    /// <summary>선택이 바뀐 뒤 이 시간 동안 더 바뀌지 않으면 읽기 시작.</summary>
    public TimeSpan Debounce { get; set; } = TimeSpan.FromMilliseconds(120);

    /// <summary>비어 있거나 읽는 중이 아닌, 마지막 읽기가 끝난 상태에서 true.</summary>
    public bool IsIdle => Status is not (PreviewStatus.Loading);

    partial void OnCanForceChanged(bool value) => ForceCommand.NotifyCanExecuteChanged();

    /// <summary>호스트가 쓰는 짧은 진입점: 목록 항목에서.</summary>
    public Task ShowAsync(FileItem? item, Func<string, bool>? isRemote = null) =>
        ShowAsync(item is null ? null : PreviewRequest.From(item, isRemote));

    /// <summary>파일을 보여 준다. null이면 비운다. 읽기가 끝나(또는 취소돼) 반환한다.</summary>
    public async Task ShowAsync(PreviewRequest? request)
    {
        var gen = Interlocked.Increment(ref _generation);
        CancelPending();

        if (request is null)
        {
            Reset();
            return;
        }

        SetHeader(request);
        var decision = PreviewPolicy.Evaluate(request, _registry);
        if (!decision.IsReady)
        {
            Apply(request, decision.Status, decision.StatusText, decision.CanForce, null);
            return;
        }

        var cts = _cts = new CancellationTokenSource();
        var ct = cts.Token;
        Apply(request, PreviewStatus.Loading, PreviewMessages.Loading, false, null);
        try
        {
            if (Debounce > TimeSpan.Zero)
            {
                await Task.Delay(Debounce, ct).ConfigureAwait(true);
            }

            var provider = decision.Provider!;
            // 공급자는 디스크를 읽으므로 UI 스레드를 비킨다.
            // 그 전에 DRM·암호로 보호된 파일인지 본다: 처리기 오류 대신 "DRM으로 보호된 파일"이라고 알린다 (내용을 읽어도 되는 파일만)
            var content = await Task.Run(
                async () =>
                {
                    // 찾기 결과에는 진짜 속성이 없고, 목록을 읽은 뒤 온라인 전용으로 바뀌었을 수도 있다: 열기 직전에 다시 본다
                    if (!request.IsRemote && !PreviewGuards.IsCloudOnly(request.Attributes) && CloudFiles.IsOnlineOnly(request.Path))
                    {
                        return new OnlineOnlyContent();
                    }

                    var protection = CheckProtection && !PreviewGuards.IsCloudOnly(request.Attributes)
                        ? FileProtectionCheck.Detect(request.Path, request.Extension)
                        : FileProtection.None;
                    return protection != FileProtection.None
                        ? new ProtectedContent(protection)
                        : await provider.LoadAsync(request, ct).ConfigureAwait(false);
                },
                ct).ConfigureAwait(true);
            if (gen != Volatile.Read(ref _generation))
            {
                return;
            }

            if (content is OnlineOnlyContent)
            {
                await ShowAsync(request with { Attributes = request.Attributes | FileAttributes.Offline }).ConfigureAwait(true);
            }
            else if (content is ProtectedContent pc)
            {
                Apply(request, PreviewStatus.Protected, PreviewMessages.For(pc.Protection), false, null);
            }
            else if (content is UnavailableContent u)
            {
                Apply(request, PreviewStatus.NotPreviewable, u.Reason, false, null);
            }
            else
            {
                Apply(request, PreviewStatus.Ready, "", false, content);
            }
        }
        catch (OperationCanceledException)
        {
            // 더 새로운 선택이 이 읽기를 대체했다.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            if (gen == Volatile.Read(ref _generation))
            {
                Apply(request, PreviewStatus.Failed, PreviewMessages.NotPreviewable, false, null);
            }
        }
    }

    /// <summary>[미리보기]: 현재 파일의 네트워크 보호를 이번 한 번 푼다.</summary>
    public Task ForceAsync() =>
        Current is { } cur && CanForce ? ShowAsync(cur with { UserForced = true }) : Task.CompletedTask;

    /// <summary>뷰(셸 처리기 호스트 등)가 표시에 실패했음을 알린다 → 상태 줄로 바꾼다.</summary>
    public void ReportFailure(string? statusText = null)
    {
        if (Current is { } cur)
        {
            Apply(cur, PreviewStatus.Failed, statusText ?? PreviewMessages.Failed, false, null);
        }
    }

    private void CancelPending()
    {
        var old = Interlocked.Exchange(ref _cts, null);
        if (old is not null)
        {
            old.Cancel();
            old.Dispose();
        }
    }

    private void Reset()
    {
        Current = null;
        FileName = SizeText = ModifiedText = "";
        Apply(null, PreviewStatus.Empty, "", false, null);
    }

    private void SetHeader(PreviewRequest r)
    {
        FileName = r.Name;
        SizeText = r.IsFolder ? "" : FileItem.FormatBytes(r.Length);
        ModifiedText = r.ModifiedUtc == default
            ? ""
            : r.ModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
    }

    private void Apply(PreviewRequest? request, PreviewStatus status, string text, bool canForce, PreviewContent? content)
    {
        Current = request;
        Status = status;
        StatusText = text;
        CanForce = canForce;
        Content = content;
        Kind = content?.Kind ?? PreviewKind.None;
        OnPropertyChanged(nameof(IsIdle));
    }
}
