using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Foldy.Core.Descriptions;
using Foldy.Core.Localization;

namespace Foldy.Templates.Tests;

/// <summary>인수인계용 폴더 목차 (1.36.0): 번호와 설명을 모으고, 다섯 가지 파일과 붙여 넣을 표로 만든다.</summary>
public sealed class FolderOutlineTests
{
    private static readonly DateOnly Today = new(2027, 1, 1);

    private static FolderOutline Sample(TempDir tmp, int depth = 2, int max = FolderOutline.MaxRows)
    {
        void Make(string name, string? note = null)
        {
            var d = Directory.CreateDirectory(Path.Combine(tmp["업무"], name)).FullName;
            if (note is not null)
            {
                File.WriteAllText(Path.Combine(d, FolderDescription.FileName), note);
            }
        }

        Make("2_자료", "---\ntitle: =1+1 <b>&\nowner: 박서준\n---\n");
        Make("10_공통");
        Make("1_사업/계획/더 아래", null);
        Make("1_사업", "---\ntitle: 청년지원\nstatus: active\nfinal: 계획_v3.hwpx\ntags: [인계]\n---\n매달 10일\u0001에 모아요.");
        Make(".git");
        if (OperatingSystem.IsWindows())
        {
            Make("숨김");
            File.SetAttributes(Path.Combine(tmp["업무"], "숨김"), FileAttributes.Hidden | FileAttributes.Directory);
        }

        var book = new FolderNoteBook(tmp["known.json"], new JsonFolderNoteStore(tmp["notes.json"]));
        return FolderOutline.Build(tmp["업무"], depth, Today, book.Read, max);
    }

    [Fact]
    public void Folders_are_numbered_in_order_with_their_descriptions()
    {
        using var tmp = new TempDir();
        var o = Sample(tmp);
        o.Rows.Select(r => r.Number + " " + r.Name).Should().Equal("1 1_사업", "1.1 계획", "2 2_자료", "3 10_공통");
        o.Fields.Select(f => f.Key).Should().Equal("owner", "status"); // 아무도 안 쓴 칸은 만들지 않는다
        o.Rows[0].Text.Split('\n').Should().Equal("청년지원", "매달 10일 에 모아요.", Loc.T("note.f.final") + ": 계획_v3.hwpx", "#인계");
        FolderOutline.Cells(o.Rows[1])[2].Should().Be(Loc.T("outline.none"), "빠진 설명이 보여야 한다");
        Sample(tmp, depth: 3).Rows.Select(r => r.Number).Should().Contain("1.1.1");
        Sample(tmp, depth: 1).Rows.Should().HaveCount(3);
        var cut = Sample(tmp, max: 2);
        cut.Rows.Should().HaveCount(2);
        cut.Intro.Should().Contain(Loc.F("outline.cut", 2), "다 담지 못했으면 문서에도 적는다");
    }

    [Theory]
    [InlineData(OutlineFormat.Hwpx, "Contents/section0.xml", "tc")]
    [InlineData(OutlineFormat.Docx, "word/document.xml", "tc")]
    [InlineData(OutlineFormat.Xlsx, "xl/worksheets/sheet1.xml", "c")]
    public void Office_files_hold_every_cell_as_plain_text(OutlineFormat format, string part, string cell)
    {
        using var tmp = new TempDir();
        var o = Sample(tmp);
        using var zip = new ZipArchive(new MemoryStream(FolderOutlineFile.Create(o, format)));
        foreach (var e in zip.Entries.Where(e => Path.GetExtension(e.Name) is ".xml" or ".rels" or ".hpf" or ".rdf"))
        {
            using var s = e.Open();
            XDocument.Load(s).Root.Should().NotBeNull($"{e.FullName}은 바른 XML이어야 한다");
        }

        using var body = zip.GetEntry(part)!.Open();
        var doc = XDocument.Load(body);
        doc.Descendants().Count(x => x.Name.LocalName == cell).Should().BeGreaterThanOrEqualTo((o.Rows.Count + 1) * o.Header.Count);
        string.Concat(doc.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value)).Should().Contain("=1+1 <b>&").And.Contain("청년지원");
        doc.Descendants().Should().NotContain(x => x.Name.LocalName == "f", "수식은 만들지 않는다");
    }

    [Fact]
    public void A_hangul_file_starts_with_an_uncompressed_type()
    {
        using var tmp = new TempDir();
        var bytes = FolderOutlineFile.Create(Sample(tmp), OutlineFormat.Hwpx);
        // zip 첫 항목: 이름 mimetype, 압축 방식 0(그대로)
        BitConverter.ToUInt16(bytes, 8).Should().Be(0);
        Encoding.ASCII.GetString(bytes, 30, 8).Should().Be("mimetype");
        Encoding.ASCII.GetString(bytes).Should().Contain("application/hwp+zip");
    }

    [Fact]
    public void Text_and_markdown_keep_what_was_written()
    {
        using var tmp = new TempDir();
        var o = Sample(tmp);
        FolderOutlineFile.ToText(o).Should().Contain("    1.1 계획").And.Contain("=1+1 <b>&");
        var table = FolderOutlineFile.ToMarkdown(o).Split('\n').Where(l => l.StartsWith('|')).ToList();
        table.Should().HaveCount(o.Rows.Count + 2);
        table[2].Should().Contain("청년지원<br>");
        table.Should().Contain(l => l.Contains("&lt;b>&amp;", StringComparison.Ordinal));
    }

    [Fact]
    public void The_copied_table_points_at_the_right_bytes()
    {
        using var tmp = new TempDir();
        var o = Sample(tmp);
        var clip = FolderOutlineFile.ToClipboardHtml(o);
        var bytes = Encoding.UTF8.GetBytes(clip);
        int At(string key) => int.Parse(clip.Split("\r\n").First(l => l.StartsWith(key + ":", StringComparison.Ordinal))[(key.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        Encoding.UTF8.GetString(bytes[At("StartFragment")..At("EndFragment")]).Should().Be(FolderOutlineFile.ToHtml(o));
        Encoding.UTF8.GetString(bytes[At("StartHTML")..At("EndHTML")]).Should().StartWith("<html>").And.EndWith("</html>");
        FolderOutlineFile.ToHtml(o).Should().Contain("=1+1 &lt;b&gt;&amp;").And.NotContain("<b>&");
    }

    /// <summary>읽기만 되는 폴더에 남이 적은 설명이 있을 때 고치면 이 PC에만 남는데, 예전에는 옛 설명이 계속 보였다.</summary>
    [Fact]
    public void The_newer_of_my_note_and_the_shared_file_is_shown()
    {
        using var tmp = new TempDir();
        var folder = Directory.CreateDirectory(tmp["공용"]).FullName;
        var file = Path.Combine(folder, FolderDescription.FileName);
        File.WriteAllText(file, "---\ntitle: 옛 설명\n---\n");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-1));
        var block = Directory.CreateDirectory(file + ".tmp"); // 임시 파일을 만들 수 없다 = 쓰기가 막힌 폴더
        var svc = new FolderDescriptionService(new JsonFolderNoteStore(tmp["notes.json"]));
        svc.Write(folder, new FolderDescription { Title = "내가 고친 설명" }).Should().Be(DescriptionLocation.LocalStore);
        svc.Read(folder).Should().Match<FolderDescriptionRead>(r => r.Description!.Title == "내가 고친 설명" && r.Location == DescriptionLocation.LocalStore);

        // 그 뒤에 남이 폴더의 설명을 새로 고치면 그것이 보인다
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        svc.Read(folder).Description!.Title.Should().Be("옛 설명");

        // 쓸 수 있게 되면 폴더에 적고, 이 PC에만 있던 것은 지운다
        block.Delete();
        svc.Write(folder, new FolderDescription { Title = "셋째" }).Should().Be(DescriptionLocation.File);
        new JsonFolderNoteStore(tmp["notes.json"]).Folders.Should().BeEmpty();
    }
}
