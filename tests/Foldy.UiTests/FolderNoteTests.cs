using System.Security.AccessControl;
using System.Security.Principal;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace Foldy.UiTests;

/// <summary>폴더 설명 (1.34.0): 적으면 폴더를 열었을 때 위에 한 줄로 보이고, 모아 보기에서 찾아 열 수 있다.</summary>
[Collection("ui")]
public sealed class FolderNoteTests
{
    [Fact]
    public void A_description_is_written_shown_and_found_again()
    {
        using var app = FoldyApp.Start();
        // 아직 하나도 없으면 모아 보기에서 바로 시작할 수 있다
        Menu(app, "찾기", "설명 적은 폴더 모아 보기…");
        var empty = app.FindWindow("설명 적은 폴더");
        ById(app, empty, "NotesStart").AsButton().IsEnabled.Should().BeTrue();
        app.Find("닫기", empty).AsButton().Invoke();
        Retry.WhileFalse(() => app.Main.ModalWindows.Length == 0, TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue();

        // 늘 보이는 단추: 넓으면 위치 옆, 시험 화면처럼 좁으면 아래 단추 줄에 있다
        Retry.WhileNull(() => app.Main.FindFirstDescendant(app.By.ByAutomationId("NoteButton").Or(app.By.ByAutomationId("ActDescribe"))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsButton().Invoke();
        var editor = app.FindWindow("설명 편집 - sample");
        // 어느 폴더에 적는지 창 안 맨 위에 드라이브부터 크게 보인다
        var name = ById(app, editor, "NoteFolder");
        Path.IsPathFullyQualified(name.Name).Should().BeTrue("C:\\app처럼 드라이브부터 보여야 한다");
        name.Name.Should().EndWith(@"\sample");
        name.BoundingRectangle.Bottom.Should().BeLessThan(ById(app, editor, "NoteTitle").BoundingRectangle.Top);
        ById(app, editor, "NoteTitle").AsTextBox().Text = "하늘카페 로고";
        ById(app, editor, "NoteMore").Patterns.Toggle.Pattern.Toggle();
        app.Find("디자이너·사진·영상", editor).Click();
        app.Find("고객·거래처", editor, 5).Should().NotBeNull();
        Retry.WhileNull(() => editor.FindFirstDescendant(app.By.ByName("고객·거래처").And(app.By.ByControlType(ControlType.Edit))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsTextBox().Text = "하늘카페";
        // 목록 안 단추는 같은 이름의 항목(DataItem)이 감싸고 있어 종류까지 맞춰 찾는다
        Retry.WhileNull(() => editor.FindFirstDescendant(app.By.ByName("납품").And(app.By.ByControlType(ControlType.Button))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsButton().Invoke();
        app.Find("저장", editor).AsButton().Invoke();

        // 지금 연 폴더의 위쪽 한 줄
        Retry.WhileNull(() => app.Main.FindAllDescendants(app.By.ByControlType(ControlType.Text)).FirstOrDefault(t => t.Name.Contains("하늘카페 로고", StringComparison.Ordinal) && t.Name.Contains("#납품", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(15), ignoreException: true).Result.Should().NotBeNull("설명을 적은 폴더를 열면 위에 보여야 한다");
        app.Find("설명 고치기").Should().NotBeNull();

        Menu(app, "찾기", "설명 적은 폴더 모아 보기…");
        var win = app.FindWindow("설명 적은 폴더");
        var query = ById(app, win, "NotesQuery").AsTextBox();
        query.Text = "없는 말";
        Retry.WhileFalse(() => Rows(app, win) == 0, TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue();
        query.Text = "#납품";
        Retry.WhileFalse(() => Rows(app, win) == 1, TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue("태그로 찾는다");
        app.Find("폴더 열기", win).AsButton().Invoke();
        Retry.WhileFalse(() => app.Main.ModalWindows.Length == 0, TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue();
    }

    /// <summary>
    /// 무엇이든 찾기에서 설명으로 폴더를 찾는다 (사용자 2027-01-01 "직접 테스트해봐"): 앞사람이 적어 둔 설명과,
    /// 읽기만 되는 폴더(권한이 읽기뿐인 공용 드라이브처럼)에 내가 적은 설명 모두.
    /// </summary>
    [Fact]
    public void Quick_search_finds_folders_by_what_their_descriptions_say()
    {
        using var app = FoldyApp.Start(prepare: a =>
        {
            var old = Directory.CreateDirectory(Path.Combine(a.Sample, "2026-07")).FullName;
            File.WriteAllText(Path.Combine(old, ".folder_description.md"), "---\ntitle: 청년지원 사업\nowner: 김민수\ntags: [인계]\n---\n최종 명단은 명단_v3 파일\n");
            DenyWriting(a.Sample);
        });

        // 읽기만 되는 폴더에 적기: 폴더에는 아무것도 생기지 않고 이 PC에만 남는다
        Retry.WhileNull(() => app.Main.FindFirstDescendant(app.By.ByAutomationId("NoteButton").Or(app.By.ByAutomationId("ActDescribe"))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsButton().Invoke();
        var editor = app.FindWindow("설명 편집 - sample");
        ById(app, editor, "NoteTitle").AsTextBox().Text = "공용 지침 모음";
        app.Find("저장", editor).AsButton().Invoke();
        Retry.WhileFalse(() => File.Exists(Path.Combine(app.DataDir, "folder_notes.json")), TimeSpan.FromSeconds(10)).Result.Should().BeTrue("이 PC에만 저장한다");
        Directory.GetFiles(app.Sample).Select(Path.GetFileName).Should().Equal("메모.txt");

        app.Find("무엇이든 찾기").AsButton().Invoke();
        var qs = app.FindWindow("Foldy 빠른 검색");
        void Shows(string query, string folder, bool yes = true)
        {
            qs.FindFirstDescendant(app.By.ByControlType(ControlType.Edit))!.AsTextBox().Text = query;
            // 폴더 이름 줄과 설명 줄이 함께 있어야 설명으로 찾은 것이다
            bool There() => qs.FindFirstDescendant(app.By.ByName(folder).And(app.By.ByControlType(ControlType.Text))) is not null;
            Retry.WhileFalse(() => There() == yes, TimeSpan.FromSeconds(15), ignoreException: true).Result.Should().BeTrue($"'{query}' → {folder} {(yes ? "나와야" : "안 나와야")} 한다");
        }

        Shows("김민수", "2026-07"); // 담당자
        Shows("없는낱말", "2026-07", yes: false);
        Shows("청년지원", "2026-07"); // 제목
        Shows("없는낱말", "2026-07", yes: false);
        Shows("김민수 최종", "2026-07"); // 담당자와 메모의 낱말 둘
        Shows("없는낱말", "2026-07", yes: false);
        Shows("#인계", "2026-07"); // 태그
        Shows("공용 지침", "sample"); // 읽기만 되는 폴더에 적은 것
        qs.Close();
    }

    /// <summary>이 폴더에 새 파일을 만들지 못하게 한다 (읽기는 된다). 지우는 권한은 그대로라 시험 뒤에 치울 수 있다.</summary>
    private static void DenyWriting(string folder)
    {
        var dir = new DirectoryInfo(folder);
        var acl = dir.GetAccessControl();
        using var me = WindowsIdentity.GetCurrent();
        acl.AddAccessRule(new FileSystemAccessRule(me.User!, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories, AccessControlType.Deny));
        dir.SetAccessControl(acl);
    }

    /// <summary>왼쪽 메뉴 첫 번째 New: 쓰는 법을 보고 그 자리에서 해 본다 (사용자 2026-12-27).</summary>
    [Fact]
    public void New_is_first_in_the_menu_and_leads_to_trying_it()
    {
        using var app = FoldyApp.Start();
        var item = ById(app, app.Main, "NewButton");
        item.BoundingRectangle.Top.Should().BeLessThan(app.Find("무엇이든 찾기").BoundingRectangle.Top, "메뉴의 첫 번째여야 한다");
        item.AsButton().Invoke();
        var win = app.FindWindow("New: 새로 생긴 기능");
        app.Find("이렇게 써요", win).Should().NotBeNull();
        app.Find("이럴 때 좋아요", win).Should().NotBeNull();
        ById(app, win, "NewTry").AsButton().Invoke();
        var outline = app.FindWindow("폴더 목차");
        // 소개를 열어 봤으니 맨 위 New는 사라진다
        Retry.WhileFalse(() => app.Main.FindFirstDescendant(app.By.ByAutomationId("NewButton")) is null, TimeSpan.FromSeconds(10), ignoreException: true)
            .Result.Should().BeTrue("한 번 보면 사라져야 한다");
        outline.Close();
    }

    /// <summary>폴더 목차 (1.36.0): 지금 연 폴더의 목차가 보이고, 문서용으로 복사되고, 고른 형식으로 저장된다.</summary>
    [Fact]
    public void A_folder_index_is_shown_copied_and_saved()
    {
        using var app = FoldyApp.Start(prepare: a =>
        {
            var old = Directory.CreateDirectory(Path.Combine(a.Sample, "01_사업", "계획")).Parent!.FullName;
            File.WriteAllText(Path.Combine(old, ".folder_description.md"), "---\ntitle: 청년지원 사업\nowner: 김민수\n---\n");
        });
        app.Find("찾기").AsButton().Invoke();
        Retry.WhileNull(() => app.Automation.GetDesktop().FindFirstDescendant(app.By.ByName("폴더 목차 만들기…").And(app.By.ByControlType(ControlType.MenuItem))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsMenuItem().Invoke();
        var win = app.FindWindow("폴더 목차");
        app.Find("1.1  계획", win).Should().NotBeNull();
        app.Find("청년지원 사업", win).Should().NotBeNull();

        ById(app, win, "OutlineCopy").AsButton().Invoke();
        Retry.WhileFalse(() => ById(app, win, "OutlineResult").Name.StartsWith('✓'), TimeSpan.FromSeconds(10), ignoreException: true).Result.Should().BeTrue("복사했다고 알려야 한다");
        var html = Clip("Html");
        html.Should().Contain("<table").And.Contain("청년지원 사업").And.Contain("김민수", "한글이 깨지지 않고 표로 들어가야 한다");

        ById(app, win, "OutlineSave").AsButton().Invoke();
        Retry.WhileNull(() => app.Automation.GetDesktop().FindFirstDescendant(app.By.ByName("한글 문서 (*.hwpx)").And(app.By.ByControlType(ControlType.MenuItem))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsMenuItem().Invoke();
        // 저장 창은 UIA로 넣은 글을 파일 이름으로 받지 않아, Foldy가 권한 자리와 이름 그대로 저장한다
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "sample 폴더 목차.hwpx");
        File.Delete(target);
        var box = Retry.WhileNull(() => win.FindFirstDescendant(app.By.ByAutomationId("1001").And(app.By.ByControlType(ControlType.Edit))), TimeSpan.FromSeconds(15), ignoreException: true).Result;
        box.Should().NotBeNull("저장할 곳을 묻는 창이 떠야 한다");
        // Enter는 초점이 있는 곳으로 가므로 저장 창의 [저장] 단추(번호 1)를 누른다
        Retry.WhileNull(() => win.FindFirstDescendant(app.By.ByAutomationId("1").And(app.By.ByControlType(ControlType.Button))), TimeSpan.FromSeconds(10), ignoreException: true)
            .Result!.AsButton().Invoke();
        Retry.WhileFalse(() => File.Exists(target) && new FileInfo(target).Length > 1000, TimeSpan.FromSeconds(15)).Result.Should().BeTrue($"한글 파일이 저장돼야 한다 (화면 안내: {ById(app, win, "OutlineResult").Name}, 저장 창: {win.ModalWindows.Length})\n{FoldyApp.LogTail(app.DataDir)}");
        using (var zip = System.IO.Compression.ZipFile.OpenRead(target))
        {
            zip.GetEntry("Contents/section0.xml").Should().NotBeNull("열 수 있는 한글 파일이어야 한다");
        }

        File.Delete(target);
        win.Close();
    }

    /// <summary>클립보드의 글 (STA 스레드가 필요해 PowerShell로 읽는다).</summary>
    private static string Clip(string format)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -STA -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; Add-Type -AssemblyName PresentationCore; [Windows.Clipboard]::GetText('{format}')\"")
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            UseShellExecute = false,
        };
        using var p = System.Diagnostics.Process.Start(psi)!;
        var text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return text;
    }

    private static int Rows(FoldyApp app, Window win) =>
        ById(app, win, "NotesList").FindAllDescendants(app.By.ByControlType(ControlType.ListItem)).Length;

    private static AutomationElement ById(FoldyApp app, Window win, string id) =>
        Retry.WhileNull(() => win.FindFirstDescendant(app.By.ByAutomationId(id)), TimeSpan.FromSeconds(10), ignoreException: true).Result
        ?? throw new InvalidOperationException($"'{id}'을(를) 찾지 못함");

    private static void Menu(FoldyApp app, string group, string name)
    {
        app.Find(group).AsButton().Invoke();
        var item = Retry.WhileNull(
            () => app.Automation.GetDesktop().FindFirstDescendant(app.By.ByName(name).And(app.By.ByControlType(ControlType.MenuItem))),
            TimeSpan.FromSeconds(10), ignoreException: true).Result;
        item.Should().NotBeNull($"[{group}]에 [{name}]가 있어야 한다");
        item!.AsMenuItem().Invoke();
    }
}
