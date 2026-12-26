using System.Globalization;
using Foldy.Core.Descriptions;
using Foldy.Presentation.Templates;

namespace Foldy.Templates.Tests;

/// <summary>폴더 설명의 칸·찾기·모아 보기 (1.34.0).</summary>
public class FolderNoteTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private static readonly CultureInfo Ko = new("ko-KR");

    private static FolderNote Note(string name, string? status = null, string? due = null, params string[] tags)
    {
        var d = new FolderDescription { Title = name + " 제목", Tags = [.. tags] };
        if (status is not null)
        {
            d.Fields[FolderFields.Status] = status;
        }

        if (due is not null)
        {
            d.Fields[FolderFields.Due] = due;
        }

        return new FolderNote(Path.Combine(Path.GetTempPath(), name), d);
    }

    [Fact]
    public void Fields_survive_a_round_trip_and_unknown_lines_are_kept()
    {
        var d = FolderDescriptionParser.Parse("---\ntitle: 로고\nclient: \"O'Brien: 카페 #1\"\ncolor: blue\nstatus: active\ndue: 2026-12-31\ntags: [수정 요청, 납품]\n---\n메모");
        d.Fields["client"].Should().Be("O'Brien: 카페 #1");
        d.Tags.Should().Equal("수정 요청", "납품");
        d.ExtraFrontMatter.Should().Contain("color: blue");

        var again = FolderDescriptionParser.Parse(FolderDescriptionParser.Serialize(d));
        again.Fields.Should().BeEquivalentTo(d.Fields);
        again.Tags.Should().Equal(d.Tags);
        again.ExtraFrontMatter.Should().Equal(d.ExtraFrontMatter);
        again.Body.Trim().Should().Be("메모");
    }

    [Theory]
    [InlineData("a: b # c")]
    [InlineData("\"따옴표\"")]
    [InlineData("- 목록처럼")]
    [InlineData("---")]
    [InlineData("C:\\일\\최종.ai")]
    public void Any_text_in_a_field_comes_back_as_written(string text)
    {
        var d = new FolderDescription { Title = text, Fields = { ["final"] = text } };
        var again = FolderDescriptionParser.Parse(FolderDescriptionParser.Serialize(d));
        again.Fields["final"].Should().Be(text);
        again.Title.Should().Be(text);
    }

    [Theory]
    [InlineData("2026-12-31", "2026-12-31")]
    [InlineData("2026.12.31.", "2026-12-31")]
    [InlineData("20261231", "2026-12-31")]
    [InlineData("12/31", "2026-12-31")]
    [InlineData("1월 5일", "2027-01-05")]
    [InlineData("12/1", "2026-12-01")]
    [InlineData("13/45", null)]
    [InlineData("다음 주", null)]
    [InlineData("", null)]
    public void Dates_are_read_the_way_people_write_them(string text, string? expected)
    {
        var d = FolderFields.ParseDate(text, Today, Ko);
        (d is { } v ? FolderFields.FormatDate(v) : null).Should().Be(expected);
    }

    [Fact]
    public void Spanish_dates_put_the_day_first() =>
        FolderFields.ParseDate("5/1", Today, new CultureInfo("es-ES")).Should().Be(new DateOnly(2027, 1, 5));

    [Fact]
    public void Finished_work_is_never_late()
    {
        Note("a", "active", "2026-12-20").Description.DaysLeft(Today).Should().Be(-6);
        Note("a", "done", "2026-12-20").Description.DaysLeft(Today).Should().BeNull();
    }

    [Fact]
    public void Every_role_uses_known_fields_and_has_words()
    {
        foreach (var r in FolderFields.Roles)
        {
            r.Fields.Should().OnlyContain(f => FolderFields.Find(f) != null, r.Id);
            r.Fields.Count.Should().BeLessThanOrEqualTo(5, "적을 것이 많으면 안 쓴다");
            r.Tags.Should().NotBeEmpty(r.Id);
            r.Name.Should().NotStartWith("note.");
            r.MemoHint.Should().NotStartWith("note.");
        }
    }

    [Fact]
    public void Search_looks_in_all_fields_and_hash_looks_in_tags_only()
    {
        var n = Note("하늘카페", "review", null, "납품");
        n.Description.Fields["owner"] = "김민지";
        n.Matches("김민지 카페").Should().BeTrue();
        n.Matches(FolderFields.StatusName("review")).Should().BeTrue();
        n.Matches("#납품").Should().BeTrue();
        n.Matches("#김민지").Should().BeFalse();
        n.Matches("없는말").Should().BeFalse();
    }

    [Fact]
    public void The_list_puts_late_work_first_and_finished_work_last() =>
        FolderNoteBook.InOrder([Note("d", "done", "2026-12-01"), Note("c"), Note("b", "active", "2026-12-31"), Note("a", "active", "2026-12-20")])
            .Select(n => n.Name).Should().Equal("a", "b", "c", "d");

    [Fact]
    public void A_copied_table_never_becomes_a_formula()
    {
        var n = Note("a", "active", null, "x");
        n.Description.Title = "=HYPERLINK(\"http://x\")";
        n.Description.Fields["client"] = "가\t나\n다";
        var rows = FolderNoteBook.ToTable([n]).TrimEnd().Split("\r\n");
        rows.Should().HaveCount(2);
        rows[1].Split('\t').Should().HaveCount(rows[0].Split('\t').Length).And.Contain("'=HYPERLINK(\"http://x\")").And.Contain("가 나 다");
    }

    [Fact]
    public void The_book_finds_remembers_and_forgets_folders()
    {
        using var tmp = new TempDir();
        FolderNoteBook Book() => new(tmp["known.json"], new JsonFolderNoteStore(tmp["notes.json"]));
        var a = Directory.CreateDirectory(tmp["a"]).FullName;
        var b = Directory.CreateDirectory(tmp["b"]).FullName;
        var book = Book();
        book.Service.Write(a, new FolderDescription { Title = "가" });
        book.Service.Write(b, new FolderDescription { Title = "나" });
        book.Collect([Path.Combine(a, FolderDescription.FileName), Path.Combine(tmp.Path, "다른.md")]).Select(n => n.Name).Should().Equal("a");

        book.Touch(b); // 방금 적은 폴더는 파일 목록에 아직 없어도 나온다
        book.Notes.Select(n => n.Name).Should().BeEquivalentTo("a", "b");
        Book().Collect([]).Select(n => n.Name).Should().BeEquivalentTo("a", "b");

        book.Service.Write(b, null);
        book.Touch(b);
        book.Notes.Select(n => n.Name).Should().Equal("a");
        Book().Collect([]).Select(n => n.Name).Should().Equal("a");
    }

    [Fact]
    public void Browsing_never_reads_a_huge_file_with_the_same_name()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["a"]).FullName;
        File.WriteAllText(Path.Combine(folder, FolderDescription.FileName), "# " + new string('x', 2 * 1024 * 1024));
        new FolderNoteBook(tmp["known.json"], new JsonFolderNoteStore(tmp["notes.json"])).Read(folder).Should().BeNull();
    }

    [Fact]
    public async Task Peek_reads_in_the_background_and_tells_when_it_is_ready()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["a"]).FullName;
        var book = new FolderNoteBook(tmp["known.json"], new JsonFolderNoteStore(tmp["notes.json"]));
        book.Service.Write(folder, new FolderDescription { Title = "가" });
        var ready = new TaskCompletionSource();
        book.Changed += () => ready.TrySetResult();
        book.Peek(folder).Should().BeNull("화면 스레드에서 디스크를 읽지 않는다");
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        book.Peek(folder)!.Description.Title.Should().Be("가");
    }

    [Fact]
    public void Picking_a_kind_of_work_shows_its_boxes_and_keeps_what_was_written()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["일"]).FullName;
        var svc = new FolderDescriptionService(new JsonFolderNoteStore(tmp["notes.json"]));
        var vm = new DescriptionEditorViewModel(svc, folder, "designer");
        vm.Load();
        vm.Fields.Select(f => f.Key).Should().Equal("client", "final", "rights");
        vm.ShowMore.Should().BeFalse("처음에는 세 가지만 묻는다");
        vm.Looks.Should().BeEmpty();
        vm.Fields.First(f => f.Key == "client").Value = "하늘카페";
        vm.Statuses.First(s => s.Value == "active").IsSelected = true;
        var idea = vm.TagIdeas[0];
        vm.AddTagCommand.Execute(idea);
        vm.TagIdeas.Should().NotContain(idea);

        vm.Roles.First(r => r.Value == "public").IsSelected = true;
        vm.Fields.Select(f => f.Key).Should().Contain(["number", "client"], "적은 칸은 다른 일을 골라도 보인다");

        vm.Roles.First(r => r.Value == "designer").IsSelected = true;
        var due = vm.Due;
        due.Value = "언젠가";
        vm.SaveCommand.Execute(null);
        vm.Error.Should().NotBeNullOrEmpty();
        vm.DialogResult.Should().BeNull();
        due.Value = "2026.12.31";
        due.Echo.Should().NotBeEmpty();
        vm.SaveCommand.Execute(null);
        vm.DialogResult.Should().BeTrue();

        var saved = svc.Read(folder).Description!;
        saved.Fields.Should().Contain("client", "하늘카페").And.Contain("status", "active").And.Contain("due", "2026-12-31");
        saved.Tags.Should().Equal(idea);
        var again = new DescriptionEditorViewModel(svc, folder, "designer");
        again.Load();
        again.ShowMore.Should().BeTrue("적어 둔 고객·태그가 접혀 안 보이면 없어진 줄 안다");
    }

    [Fact]
    public void One_line_is_enough_and_the_window_shows_how_it_will_look()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["일"]).FullName;
        var svc = new FolderDescriptionService(new JsonFolderNoteStore(tmp["notes.json"]));
        var vm = new DescriptionEditorViewModel(svc, folder);
        vm.Load();
        vm.Title = "하늘카페 로고";
        vm.Looks.Should().Be("하늘카페 로고");
        vm.Statuses[1].IsSelected = true;
        vm.Looks.Should().Be("하늘카페 로고 · " + vm.Statuses[1].Name);
        vm.SaveCommand.Execute(null);
        vm.DialogResult.Should().BeTrue();

        var again = new DescriptionEditorViewModel(svc, folder);
        again.Load();
        again.ShowMore.Should().BeFalse("세 가지만 적은 폴더는 다시 열어도 작은 창");
        again.Title.Should().Be("하늘카페 로고");
    }

    [Fact]
    public void Only_one_status_is_picked_and_pressing_it_again_clears_it()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["일"]).FullName;
        var vm = new DescriptionEditorViewModel(new FolderDescriptionService(new JsonFolderNoteStore(tmp["notes.json"])), folder);
        vm.Load();
        vm.Statuses[0].IsSelected = true;
        vm.Statuses[1].IsSelected = true;
        vm.Build().Fields[FolderFields.Status].Should().Be(vm.Statuses[1].Value);
        vm.Statuses.Count(s => s.IsSelected).Should().Be(1);
        vm.Statuses[1].IsSelected = false;
        vm.Build().Fields.Should().NotContainKey(FolderFields.Status);
    }
}
