using System.Globalization;
using System.Text;
using static Foldy.Core.Descriptions.FolderOutlineFile;

namespace Foldy.Core.Descriptions;

/// <summary>워드 문서 (Office Open XML). A4, 머리 줄은 쪽마다 되풀이된다.</summary>
internal static class OutlineDocx
{
    private const string Decl = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const int Width = 9638; // A4에서 양쪽 20mm를 뺀 너비 (1/20pt)

    public static byte[] Create(FolderOutline o)
    {
        var sb = new StringBuilder(Decl).Append("<w:document xmlns:w=\"").Append(W).Append("\"><w:body>");
        Para(sb, o.Title, size: 32, bold: true, after: 120);
        foreach (var l in o.Intro)
        {
            Para(sb, l, size: 20, bold: false, after: 20);
        }

        Para(sb, "", size: 20, bold: false, after: 0);
        var w = Widths(o, Width);
        sb.Append("<w:tbl><w:tblPr><w:tblW w:w=\"").Append(Width).Append("\" w:type=\"dxa\"/><w:tblBorders>");
        foreach (var side in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
        {
            sb.Append("<w:").Append(side).Append(" w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"808080\"/>");
        }

        sb.Append("</w:tblBorders><w:tblLayout w:type=\"fixed\"/></w:tblPr><w:tblGrid>");
        foreach (var x in w)
        {
            sb.Append("<w:gridCol w:w=\"").Append(x).Append("\"/>");
        }

        sb.Append("</w:tblGrid>");
        Row(sb, o.Header, w, head: true);
        foreach (var r in o.Rows)
        {
            Row(sb, FolderOutline.Cells(r), w, head: false);
        }

        sb.Append("</w:tbl>");
        Para(sb, "", size: 20, bold: false, after: 0);
        sb.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"567\" w:footer=\"567\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");
        return Zip(
            ("[Content_Types].xml", Decl + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
            ("_rels/.rels", Decl + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
            ("word/document.xml", sb.ToString()));
    }

    private static void Row(StringBuilder sb, IReadOnlyList<string> cells, int[] w, bool head)
    {
        sb.Append("<w:tr><w:trPr><w:cantSplit/>").Append(head ? "<w:tblHeader/>" : "").Append("</w:trPr>");
        for (var i = 0; i < cells.Count; i++)
        {
            sb.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(w[i]).Append("\" w:type=\"dxa\"/>")
                .Append(head ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E7ECF3\"/>" : "").Append("<w:vAlign w:val=\"center\"/></w:tcPr>");
            foreach (var l in cells[i].Split('\n'))
            {
                Para(sb, l, size: 18, bold: head, after: 0);
            }

            sb.Append("</w:tc>");
        }

        sb.Append("</w:tr>");
    }

    private static void Para(StringBuilder sb, string text, int size, bool bold, int after) =>
        sb.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"").Append(after).Append("\"/></w:pPr><w:r><w:rPr><w:rFonts w:ascii=\"Malgun Gothic\" w:hAnsi=\"Malgun Gothic\" w:eastAsia=\"Malgun Gothic\"/>")
            .Append(bold ? "<w:b/>" : "").Append("<w:sz w:val=\"").Append(size).Append("\"/></w:rPr><w:t xml:space=\"preserve\">").Append(Xml(text)).Append("</w:t></w:r></w:p>");
}

/// <summary>엑셀 통합 문서. 첫 시트 하나, 머리 줄 고정, 모든 칸은 글자.</summary>
internal static class OutlineXlsx
{
    private const string Decl = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
    private static readonly string[] Sides = ["left", "right", "top", "bottom"];
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static byte[] Create(FolderOutline o)
    {
        var lines = new List<(IReadOnlyList<string> Cells, int Style)> { ([o.Title], 1) };
        lines.AddRange(o.Intro.Select(l => ((IReadOnlyList<string>)[l], 0)));
        lines.Add(([], 0));
        lines.Add((o.Header, 2));
        var head = lines.Count;
        lines.AddRange(o.Rows.Select(r => (FolderOutline.Cells(r), 3)));

        var sb = new StringBuilder(Decl).Append("<worksheet xmlns=\"").Append(Main).Append("\"><sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"")
            .Append(head).Append("\" topLeftCell=\"A").Append(head + 1).Append("\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
        int[] width = [8, 32, 60, .. o.Fields.Select(_ => 16)];
        for (var i = 0; i < width.Length; i++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{width[i]}\" customWidth=\"1\"/>");
        }

        sb.Append("</cols><sheetData>");
        for (var r = 0; r < lines.Count; r++)
        {
            sb.Append("<row r=\"").Append(r + 1).Append("\">");
            for (var c = 0; c < lines[r].Cells.Count; c++)
            {
                sb.Append("<c r=\"").Append((char)('A' + c)).Append(r + 1).Append("\" s=\"").Append(lines[r].Style).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(Xml(lines[r].Cells[c])).Append("</t></is></c>");
            }

            sb.Append("</row>");
        }

        sb.Append("</sheetData><pageMargins left=\"0.5\" right=\"0.5\" top=\"0.6\" bottom=\"0.6\" header=\"0.3\" footer=\"0.3\"/><pageSetup paperSize=\"9\" orientation=\"landscape\" fitToHeight=\"0\"/></worksheet>");
        const string font = "<name val=\"Malgun Gothic\"/></font>";
        const string line = "<{0} style=\"thin\"><color rgb=\"FF808080\"/></{0}>";
        var box = string.Concat(Sides.Select(s => string.Format(CultureInfo.InvariantCulture, line, s)));
        const string pkg = "http://schemas.openxmlformats.org/package/2006/";
        const string type = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        return Zip(
            ("[Content_Types].xml", Decl + $"<Types xmlns=\"{pkg}content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"{type}sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"{type}worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"{type}styles+xml\"/></Types>"),
            ("_rels/.rels", Decl + $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"),
            ("xl/workbook.xml", Decl + $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Rel}\"><sheets><sheet name=\"{Xml(Localization.Loc.T("outline.sheet"))}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
            ("xl/_rels/workbook.xml.rels", Decl + $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{Rel}/styles\" Target=\"styles.xml\"/></Relationships>"),
            ("xl/styles.xml", Decl + $"<styleSheet xmlns=\"{Main}\"><fonts count=\"3\"><font><sz val=\"10\"/>{font}<font><b/><sz val=\"16\"/>{font}<font><b/><sz val=\"10\"/>{font}</fonts><fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFE7ECF3\"/></patternFill></fill></fills><borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border>{box}<diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"4\"><xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"49\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/><xf numFmtId=\"49\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/><xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\" wrapText=\"1\"/></xf></cellXfs></styleSheet>"),
            ("xl/worksheets/sheet1.xml", sb.ToString()));
    }
}
