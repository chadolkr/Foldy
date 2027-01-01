using System.IO;
using System.Windows;
using Foldy.Core.Descriptions;
using Foldy.Core.Localization;
using Foldy.Presentation.Navigation;
using Foldy.UI.Theming;
using Serilog;

namespace Foldy.App;

/// <summary>폴더 설명 (1.34.0): 적기, 모아 보기, 무엇이든 찾기에서 태그·고객·담당자로 찾기.</summary>
public partial class ShellWindow
{
    /// <summary>모은 지 이만큼 지나면 무엇이든 찾기를 열 때 다시 모은다.</summary>
    private static readonly TimeSpan NotesFresh = TimeSpan.FromMinutes(1);

    private DateTime _notesAt;
    private bool _notesBusy;

    public FolderNoteBook Notes { get; } = new(
        Path.Combine(App.DataDir, "folder-notes-known.json"),
        new JsonFolderNoteStore(Path.Combine(App.DataDir, "folder_notes.json")));

    public void DescribeFolder(string folder) => DescribeFolder(this, folder);

    private void DescribeFolder(Window owner, string? folder)
    {
        if (string.IsNullOrEmpty(folder) || PathUtil.IsSftp(folder) || !Path.IsPathFullyQualified(folder))
        {
            Shell.Hint(Loc.T("note.need"));
            return;
        }

        var ed = new Foldy.Presentation.Templates.DescriptionEditorViewModel(Notes.Service, folder, _settings.NoteRole);
        ed.Load();
        if (Foldy.UI.Templates.TemplateDialogs.ShowDescriptionEditor(owner, ed) != true)
        {
            return;
        }

        if (ed.Role.Id != _settings.NoteRole)
        {
            _settings = _settings with { NoteRole = ed.Role.Id }; // 다음 폴더에서도 같은 칸으로
            SaveSettings();
        }

        Notes.Touch(folder);
        ShowStatus(Loc.T("note.saved"));
    }

    /// <summary>지금 연 폴더 가운데 설명을 적을 수 있는 것.</summary>
    private string? DescribableHere =>
        Shell.ActivePane.ActiveFolder?.Path is { Length: > 0 } p && !PathUtil.IsSftp(p) && Path.IsPathFullyQualified(p) ? p : null;

    /// <summary>왼쪽 메뉴 맨 위 [New]: 새 기능의 쓰는 법과 쓸 데.</summary>
    private void OpenNew()
    {
        var here = DescribableHere;
        var w = new NewWindow(here is not null) { Owner = this };
        ThemeManager.Attach(w);
        SetNew(New with { Opened = true });
        w.ShowDialog();
        if (w.Choice == NewChoice.Try && here is not null)
        {
            OpenFolderOutline();
        }
        else if (w.Choice == NewChoice.All)
        {
            OpenFolderNotes();
        }
    }

    private Foldy.Core.Tour.NewFeature New =>
        Foldy.Core.Tour.NewFeature.Read(_settings.NewFeature, NewWindow.Feature, DateOnly.FromDateTime(DateTime.Today));

    private void SetNew(Foldy.Core.Tour.NewFeature now)
    {
        if (_settings.NewFeature != now.Save())
        {
            _settings = _settings with { NewFeature = now.Save() };
            SaveSettings();
        }

        ShowNew();
    }

    /// <summary>New를 붙이거나 뗀다: 왼쪽 메뉴 맨 위, [찾기] 메뉴의 폴더 목차.</summary>
    private void ShowNew()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var now = New;
        NewButton.Visibility = now.ShowAtTop(today) ? Visibility.Visible : Visibility.Collapsed;
        OutlineNew.Visibility = now.ShowInPlace(today) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// 켤 때 [New]를 세 번만 부드럽게 반짝인다 (사용자 2026-12-27 "New 가 반짝거리면 관심을 갖을까?").
    /// 한 번 눌러 본 뒤에는 하지 않고, Windows에서 움직임을 껐으면 배지만 보인다. 5초를 넘기지 않는다 (WCAG 2.2.2).
    /// </summary>
    private void TwinkleNew()
    {
        if (NewButton.Visibility != Visibility.Visible || !SystemParameters.ClientAreaAnimation || _docOut is { Length: > 0 })
        {
            return;
        }

        NewFace.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(600))
        {
            BeginTime = TimeSpan.FromSeconds(1),
            AutoReverse = true,
            RepeatBehavior = new System.Windows.Media.Animation.RepeatBehavior(3),
            EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut },
            FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop,
        });
    }

    private void OpenFolderNotes()
    {
        var here = DescribableHere;
        var w = new FolderNotesWindow(Notes.Notes, CollectNotesAsync, p => OpenInPane(Shell.ActivePane, p, newTab: false), DescribeFolder, here: here) { Owner = this };
        ThemeManager.Attach(w);
        w.ShowDialog();
    }

    /// <summary>인수인계용 폴더 목차 (1.36.0): 지금 연 폴더부터 보여 준다.</summary>
    private void OpenFolderOutline()
    {
        if (DescribableHere is not { } here)
        {
            Shell.Hint(Loc.T("outline.need"));
            return;
        }

        SetNew(New with { Used = true });
        var w = new FolderOutlineWindow(here, Notes.Read, RevealInFoldy) { Owner = this };
        ThemeManager.Attach(w);
        w.ShowDialog();
    }

    /// <summary>
    /// 설명 있는 폴더를 모은다. 찾기가 이미 갖고 있는 파일 이름 목록에서 설명 파일을 찾으므로 드라이브를 새로 훑지 않는다.
    /// </summary>
    private async Task<IReadOnlyList<FolderNote>> CollectNotesAsync(CancellationToken ct)
    {
        var found = new List<string>();
        try
        {
            await foreach (var batch in _search.SearchAsync(FolderDescription.FileName, null, ct))
            {
                found.AddRange(batch.Select(f => f.Path.Value));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log.Warning(ex, "Finding folder descriptions in the file list failed");
        }

        var notes = await Task.Run(() => Notes.Collect(found, ct), ct);
        _notesAt = DateTime.UtcNow;
        return notes;
    }

    /// <summary>무엇이든 찾기를 열 때 뒤에서 모으고, 지금 친 글자에 맞는 폴더가 새로 나오면 결과에 더한다.</summary>
    private async Task RefreshNotesForSearchAsync()
    {
        if (_notesBusy || DateTime.UtcNow - _notesAt < NotesFresh)
        {
            return;
        }

        _notesBusy = true;
        try
        {
            var before = Notes.Notes.Select(n => n.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var now = await CollectNotesAsync(CancellationToken.None);
            var added = now.Where(n => !before.Contains(n.Folder)).ToList();
            _quickSearch?.SearchAgainIf(q => added.Exists(n => n.Matches(q)));
        }
        finally
        {
            _notesBusy = false;
        }
    }

    /// <summary>설명(제목·태그·칸·메모)에 친 말이 있는 폴더. 폴더 이름에만 맞는 것은 파일 찾기가 보여 준다.</summary>
    private IEnumerable<QuickSearchWindow.Hit> NoteHits(string q)
    {
        if (q.Length < 2)
        {
            yield break;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var n in FolderNoteBook.InOrder(Notes.Notes.Where(n => n.Matches(q))))
        {
            var folder = n.Folder;
            var strong = n.Description.Tags.Concat([n.Description.Headline]).Concat(n.Description.Fields.Values).Any(t => t.StartsWith(q.TrimStart('#'), StringComparison.CurrentCultureIgnoreCase));
            yield return new QuickSearchWindow.Hit(Loc.T("sw.qs.folder"), "\uE8B7", n.Name, n.Summary(today),
                () => { BringToFront(); OpenInPane(Shell.ActivePane, folder, newTab: false); }, () => RevealInFoldy(folder), strong ? 45 : 20);
        }
    }
}
