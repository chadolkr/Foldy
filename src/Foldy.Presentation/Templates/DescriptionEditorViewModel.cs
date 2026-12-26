using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Foldy.Core.Descriptions;

namespace Foldy.Presentation.Templates;

/// <summary>고를 것 하나 (하는 일, 상태).</summary>
public sealed partial class NoteChoice(string value, string name) : ObservableObject
{
    public string Value { get; } = value;

    public string Name { get; } = name;

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>적는 칸 하나 (상태는 따로 단추로 고른다).</summary>
public sealed partial class NoteField(FieldDef def) : ObservableObject
{
    public string Key => def.Key;

    public string Label => def.Label;

    public string Hint => def.Hint;

    public bool IsDate => def.Kind == FieldKind.Date;

    [ObservableProperty]
    private string _value = "";

    /// <summary>날짜를 어떻게 읽었는지 바로 아래에 보인다 ("2026-12-31 · 5일 남음").</summary>
    [ObservableProperty]
    private string _echo = "";

    /// <summary>빈칸이거나 날짜로 읽혔으면 true.</summary>
    public bool IsValid => !IsDate || string.IsNullOrWhiteSpace(Value) || Date is not null;

    private DateOnly? Date => FolderFields.ParseDate(Value, DateOnly.FromDateTime(DateTime.Today));

    /// <summary>저장할 값: 날짜는 yyyy-MM-dd로 맞춘다.</summary>
    public string Stored => IsDate && Date is { } d ? FolderFields.FormatDate(d) : Value.Trim();

    partial void OnValueChanged(string value)
    {
        if (IsDate)
        {
            Echo = Date is { } d
                ? d.ToString("d", CultureInfo.CurrentCulture) + " · " + FolderFields.DaysText(d.DayNumber - DateOnly.FromDateTime(DateTime.Today).DayNumber)
                : "";
        }
    }
}

/// <summary>
/// 폴더 설명 편집기 (설계서 5.13 DescriptionEditorViewModel): 위쪽 제목·태그 입력칸, 왼쪽 본문, 오른쪽 미리보기.
/// 처음에는 세 가지(무엇인지, 어디까지 했는지, 언제까지인지)만 묻고, [더 적기]를 누르면 나머지가 나온다 (1.35.0).
/// 하는 일을 고르면 그 일에 알맞은 칸과 태그 예가 나온다 (1.34.0). 이미 적은 칸은 다른 일을 골라도 늘 보인다.
/// 머리말은 직접 치지 않아도 된다. 저장은 원자적 쓰기, 쓸 수 없는 폴더는 "이 PC에만 저장됨".
/// </summary>
public sealed partial class DescriptionEditorViewModel : ObservableObject
{
    private readonly FolderDescriptionService _service;
    private FolderDescription _original = new();

    public DescriptionEditorViewModel(FolderDescriptionService service, string folder, string? role = null)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
        Folder = folder;
        Roles = [.. FolderFields.Roles.Select(r => new NoteChoice(r.Id, r.Name))];
        _role = FolderFields.Role(role);
        Roles.First(r => r.Value == _role.Id).IsSelected = true;
        foreach (var r in Roles)
        {
            r.PropertyChanged += (_, _) =>
            {
                if (r.IsSelected && r.Value != Role.Id)
                {
                    Role = FolderFields.Role(r.Value);
                }
            };
        }

        Statuses = [.. FolderFields.Statuses.Select(s => new NoteChoice(s, FolderFields.StatusName(s)))];
        foreach (var s in Statuses)
        {
            s.PropertyChanged += (_, _) => OnStatusPicked(s);
        }

        _allFields = [.. FolderFields.All.Where(f => f.Kind != FieldKind.Status).Select(f => new NoteField(f))];
        foreach (var f in _allFields)
        {
            f.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(NoteField.Value))
                {
                    Error = null;
                    Touch();
                }
            };
        }

        ShowFields();
    }

    private readonly IReadOnlyList<NoteField> _allFields;

    /// <summary>파일에 직접 쓴, 고를 것에 없는 상태. 다른 것을 고르기 전에는 그대로 둔다.</summary>
    private string? _otherStatus;

    /// <summary>하는 일 (단추 하나씩). 마지막에 고른 것을 다음 폴더에서도 쓴다 (앱이 기억한다).</summary>
    public IReadOnlyList<NoteChoice> Roles { get; }

    /// <summary>상태 단추. 고른 것을 다시 누르면 비운다.</summary>
    public IReadOnlyList<NoteChoice> Statuses { get; }

    [ObservableProperty]
    private FolderRole _role;

    /// <summary>지금 보이는 칸: 하는 일의 칸 + 이미 적은 칸.</summary>
    [ObservableProperty]
    private IReadOnlyList<NoteField> _fields = [];

    /// <summary>아직 안 넣은 태그 예.</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _tagIdeas = [];

    public string MemoHint => Role.MemoHint;

    /// <summary>마감일은 누구에게나 묻는 세 가지에 들어 있어 [더 적기]의 칸에는 넣지 않는다.</summary>
    public NoteField Due => _allFields.First(f => f.Key == FolderFields.Due);

    /// <summary>[더 적기]를 펼쳤나. 이미 적어 둔 것이 그 안에 있으면 펼친 채로 연다.</summary>
    [ObservableProperty]
    private bool _showMore;

    /// <summary>적는 대로 폴더 위쪽에 어떻게 보일지. 적은 것이 없으면 빈 글.</summary>
    public string Looks => new FolderNote(Folder, Build()).Summary(DateOnly.FromDateTime(DateTime.Today));

    partial void OnRoleChanged(FolderRole value)
    {
        foreach (var r in Roles)
        {
            r.IsSelected = r.Value == value.Id;
        }

        ShowFields();
        OnPropertyChanged(nameof(MemoHint));
    }

    private void ShowFields()
    {
        Fields = [.. Role.Fields.Select(k => _allFields.FirstOrDefault(f => f.Key == k)).OfType<NoteField>()
            .Concat(_allFields.Where(f => f.Value.Length > 0)).Where(f => f != Due).Distinct()];
        ShowTagIdeas();
    }

    private void ShowTagIdeas() =>
        TagIdeas = [.. Role.Tags.Except(FolderDescriptionParser.ParseTags(TagsText), StringComparer.OrdinalIgnoreCase)];

    private bool _picking;

    private void OnStatusPicked(NoteChoice picked)
    {
        if (_picking)
        {
            return;
        }

        _picking = true;
        foreach (var s in Statuses.Where(s => s != picked))
        {
            s.IsSelected = false;
        }

        _picking = false;
        _otherStatus = null;
        Touch();
    }

    /// <summary>태그 예를 눌러 넣는다.</summary>
    [RelayCommand]
    private void AddTag(string tag) =>
        TagsText = string.Join(", ", FolderDescriptionParser.ParseTags(TagsText).Append(tag));

    public string Folder { get; }

    public string FolderName => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder)) is { Length: > 0 } n ? n : Folder;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _tagsText = "";

    [ObservableProperty]
    private string _body = "";

    [ObservableProperty]
    private string? _template;

    [ObservableProperty]
    private DescriptionLocation _location;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool? _dialogResult;

    public bool IsLocalOnly => Location == DescriptionLocation.LocalStore || FolderDescriptionService.MustUseLocalStore(Folder);

    /// <summary>미리보기 (머리말 포함 원문).</summary>
    public string PreviewMarkdown => FolderDescriptionParser.Serialize(Build());

    public string Headline => Build().Headline;

    /// <summary>드라이브 큐에서 호출해도 된다 (속성 변경만 일어남).</summary>
    public void Load()
    {
        var r = _service.Read(Folder);
        _original = r.Description ?? new FolderDescription();
        Location = r.Location;
        Title = _original.Title ?? "";
        TagsText = string.Join(", ", _original.Tags);
        Body = _original.Body;
        Template = _original.Template;
        var status = _original.Fields.TryGetValue(FolderFields.Status, out var st) ? st : null;
        _picking = true;
        foreach (var s in Statuses)
        {
            s.IsSelected = s.Value == status;
        }

        _picking = false;
        _otherStatus = Statuses.Any(s => s.IsSelected) ? null : status;
        foreach (var f in _allFields)
        {
            f.Value = _original.Fields.TryGetValue(f.Key, out var v) ? v : "";
        }

        ShowFields();
        ShowMore = _original.Tags.Count > 0 || !string.IsNullOrWhiteSpace(Body) || _allFields.Any(f => f != Due && f.Value.Length > 0);
        IsDirty = false;
        OnPropertyChanged(nameof(IsLocalOnly));
    }

    partial void OnTitleChanged(string value) => Touch();

    partial void OnTagsTextChanged(string value)
    {
        ShowTagIdeas();
        Touch();
    }

    partial void OnBodyChanged(string value) => Touch();

    private void Touch()
    {
        IsDirty = true;
        OnPropertyChanged(nameof(PreviewMarkdown));
        OnPropertyChanged(nameof(Headline));
        OnPropertyChanged(nameof(Looks));
        SaveCommand.NotifyCanExecuteChanged();
    }

    public FolderDescription Build() => new()
    {
        Title = string.IsNullOrWhiteSpace(Title) ? null : Title.Trim(),
        Tags = FolderDescriptionParser.ParseTags(TagsText),
        Template = Template,
        Body = Body,
        Fields = BuildFields(),
        ExtraFrontMatter = _original.ExtraFrontMatter,
    };

    private Dictionary<string, string> BuildFields()
    {
        var d = _allFields.Where(f => f.Stored.Length > 0).ToDictionary(f => f.Key, f => f.Stored, StringComparer.Ordinal);
        if ((Statuses.FirstOrDefault(s => s.IsSelected)?.Value ?? _otherStatus) is { Length: > 0 } status)
        {
            d[FolderFields.Status] = status;
        }

        return d;
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Save()
    {
        if (_allFields.Any(f => !f.IsValid))
        {
            Error = Foldy.Core.Localization.Loc.T("note.due.bad");
            return;
        }

        try
        {
            var d = Build();
            var empty = d.Title is null && d.Tags.Count == 0 && d.Template is null && d.Fields.Count == 0 && string.IsNullOrWhiteSpace(d.Body) && d.ExtraFrontMatter.Count == 0;
            Location = _service.Write(Folder, empty ? null : d);
            IsDirty = false;
            OnPropertyChanged(nameof(IsLocalOnly));
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel() => DialogResult = false;
}

/// <summary>파일 목록 위의 접힌 설명 띠 (제목 + 첫 문단 두 줄, 템플릿 배지).</summary>
public sealed partial class DescriptionBannerViewModel : ObservableObject
{
    [ObservableProperty]
    private string _headline = "";

    [ObservableProperty]
    private string _firstParagraph = "";

    [ObservableProperty]
    private string? _templateBadge;

    [ObservableProperty]
    private bool _isLocalOnly;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _hasDescription;

    public string FullMarkdown { get; private set; } = "";

    /// <param name="badgeOf">템플릿 id → 배지 문자열 (TemplateLibrary.Find(id)?.DisplayBadge).</param>
    public void Show(FolderDescriptionRead read, Func<string, string?>? badgeOf = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        var d = read.Description;
        HasDescription = d is not null;
        Headline = d?.Headline ?? "";
        FirstParagraph = d?.FirstParagraph() ?? "";
        TemplateBadge = d?.Template is { } t ? badgeOf?.Invoke(t) ?? t : null;
        IsLocalOnly = read.Location == DescriptionLocation.LocalStore;
        FullMarkdown = d?.Body ?? "";
        OnPropertyChanged(nameof(FullMarkdown));
    }
}
