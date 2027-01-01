using System.Globalization;
using System.Text;
using static Foldy.Core.Descriptions.FolderOutlineFile;

namespace Foldy.Core.Descriptions;

/// <summary>
/// 한글 문서 (HWPX, 국가표준 KS X 6101 OWPML). 한글이 여는 데 필요한 것만 담는다: 글꼴, 글자 모양 셋, 문단 모양 둘, 테두리 셋, 표 하나.
/// 길이는 HWPUNIT(1/7200인치). 줄 배치(linesegarray)는 적지 않아 한글이 열 때 스스로 계산한다.
/// </summary>
internal static class OutlineHwpx
{
    private const string Decl = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\" ?>";
    private const string Ns = "xmlns:ha=\"http://www.hancom.co.kr/hwpml/2011/app\" xmlns:hp=\"http://www.hancom.co.kr/hwpml/2011/paragraph\" xmlns:hp10=\"http://www.hancom.co.kr/hwpml/2016/paragraph\" xmlns:hs=\"http://www.hancom.co.kr/hwpml/2011/section\" xmlns:hc=\"http://www.hancom.co.kr/hwpml/2011/core\" xmlns:hh=\"http://www.hancom.co.kr/hwpml/2011/head\" xmlns:hpf=\"http://www.hancom.co.kr/schema/2011/hpf\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:opf=\"http://www.idpf.org/2007/opf/\" xmlns:hhs=\"http://www.hancom.co.kr/hwpml/2011/history\" xmlns:hm=\"http://www.hancom.co.kr/hwpml/2011/master-page\" xmlns:ooxmlchart=\"http://www.hancom.co.kr/hwpml/2016/ooxmlchart\" xmlns:hwpunitchar=\"http://www.hancom.co.kr/hwpml/2016/HwpUnitChar\" xmlns:epub=\"http://www.idpf.org/2007/ops\" xmlns:config=\"urn:oasis:names:tc:opendocument:xmlns:config:1.0\"";
    private const int Width = 48188; // A4 59528에서 양쪽 20mm(5670)를 뺀 너비

    private static readonly string[] Margins = ["intent", "left", "right", "prev", "next"];

    private const int Body = 0;
    private const int Title = 1;
    private const int Small = 2;
    private const int SmallBold = 3;

    public static byte[] Create(FolderOutline o) => Zip(
        ("mimetype", "application/hwp+zip"),
        ("version.xml", Decl + "<hv:HCFVersion xmlns:hv=\"http://www.hancom.co.kr/hwpml/2011/version\" tagetApplication=\"WORDPROCESSOR\" major=\"5\" minor=\"1\" micro=\"1\" buildNumber=\"0\" os=\"1\" xmlVersion=\"1.5\" application=\"Hancom Office Hangul\" appVersion=\"13, 0, 0, 1408 WIN32LEWindows_10\"/>"),
        ("Contents/header.xml", Header()),
        ("Contents/section0.xml", Section(o)),
        ("Preview/PrvText.txt", o.Title),
        ("settings.xml", Decl + "<ha:HWPApplicationSetting xmlns:ha=\"http://www.hancom.co.kr/hwpml/2011/app\"><ha:CaretPosition listIDRef=\"0\" paraIDRef=\"0\" pos=\"0\"/></ha:HWPApplicationSetting>"),
        ("META-INF/container.rdf", Decl + Rdf()),
        ("Contents/content.hpf", Decl + $"<opf:package {Ns} version=\"\" unique-identifier=\"\" id=\"\"><opf:metadata><opf:title>{Xml(o.Title)}</opf:title><opf:language>ko</opf:language></opf:metadata><opf:manifest><opf:item id=\"header\" href=\"Contents/header.xml\" media-type=\"application/xml\"/><opf:item id=\"section0\" href=\"Contents/section0.xml\" media-type=\"application/xml\"/><opf:item id=\"settings\" href=\"settings.xml\" media-type=\"application/xml\"/></opf:manifest><opf:spine><opf:itemref idref=\"header\" linear=\"yes\"/><opf:itemref idref=\"section0\" linear=\"yes\"/></opf:spine></opf:package>"),
        ("META-INF/container.xml", Decl + "<ocf:container xmlns:ocf=\"urn:oasis:names:tc:opendocument:xmlns:container\" xmlns:hpf=\"http://www.hancom.co.kr/schema/2011/hpf\"><ocf:rootfiles><ocf:rootfile full-path=\"Contents/content.hpf\" media-type=\"application/hwpml-package+xml\"/><ocf:rootfile full-path=\"Preview/PrvText.txt\" media-type=\"text/plain\"/><ocf:rootfile full-path=\"META-INF/container.rdf\" media-type=\"application/rdf+xml\"/></ocf:rootfiles></ocf:container>"),
        ("META-INF/manifest.xml", Decl + "<odf:manifest xmlns:odf=\"urn:oasis:names:tc:opendocument:xmlns:manifest:1.0\"/>"));

    private static string Rdf()
    {
        const string pkg = "http://www.hancom.co.kr/hwpml/2016/meta/pkg#";
        static string Part(string file, string kind) =>
            $"<rdf:Description rdf:about=\"\"><ns0:hasPart xmlns:ns0=\"{pkg}\" rdf:resource=\"{file}\"/></rdf:Description><rdf:Description rdf:about=\"{file}\"><rdf:type rdf:resource=\"{pkg}{kind}\"/></rdf:Description>";
        return "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" + Part("Contents/header.xml", "HeaderFile") + Part("Contents/section0.xml", "SectionFile")
            + $"<rdf:Description rdf:about=\"\"><rdf:type rdf:resource=\"{pkg}Document\"/></rdf:Description></rdf:RDF>";
    }

    private static string Header()
    {
        string[] langs = ["HANGUL", "LATIN", "HANJA", "JAPANESE", "OTHER", "SYMBOL", "USER"];
        string Each(string value) => string.Join(' ', langs.Select(l => $"{l.ToLowerInvariant()}=\"{value}\""));
        var sb = new StringBuilder(Decl).Append("<hh:head ").Append(Ns).Append(" version=\"1.5\" secCnt=\"1\"><hh:beginNum page=\"1\" footnote=\"1\" endnote=\"1\" pic=\"1\" tbl=\"1\" equation=\"1\"/><hh:refList><hh:fontfaces itemCnt=\"7\">");
        foreach (var l in langs)
        {
            sb.Append("<hh:fontface lang=\"").Append(l).Append("\" fontCnt=\"1\"><hh:font id=\"0\" face=\"맑은 고딕\" type=\"TTF\" isEmbedded=\"0\"><hh:typeInfo familyType=\"FCAT_GOTHIC\" weight=\"6\" proportion=\"4\" contrast=\"0\" strokeVariation=\"1\" armStyle=\"1\" letterform=\"1\" midline=\"1\" xHeight=\"1\"/></hh:font></hh:fontface>");
        }

        // 테두리: 1 없음(쪽), 2 없음(글자·문단), 3 표 칸, 4 표 머리 칸
        sb.Append("</hh:fontfaces><hh:borderFills itemCnt=\"4\">");
        for (var id = 1; id <= 4; id++)
        {
            var kind = id >= 3 ? "SOLID" : "NONE";
            sb.Append("<hh:borderFill id=\"").Append(id).Append("\" threeD=\"0\" shadow=\"0\" centerLine=\"NONE\" breakCellSeparateLine=\"0\"><hh:slash type=\"NONE\" Crooked=\"0\" isCounter=\"0\"/><hh:backSlash type=\"NONE\" Crooked=\"0\" isCounter=\"0\"/>");
            foreach (var side in new[] { "left", "right", "top", "bottom" })
            {
                sb.Append("<hh:").Append(side).Append("Border type=\"").Append(kind).Append("\" width=\"0.12 mm\" color=\"#000000\"/>");
            }

            sb.Append("<hh:diagonal type=\"SOLID\" width=\"0.1 mm\" color=\"#000000\"/>");
            if (id is 2 or 4)
            {
                sb.Append("<hc:fillBrush><hc:winBrush faceColor=\"").Append(id == 4 ? "#E7ECF3" : "none").Append("\" hatchColor=\"#999999\" alpha=\"0\"/></hc:fillBrush>");
            }

            sb.Append("</hh:borderFill>");
        }

        sb.Append("</hh:borderFills><hh:charProperties itemCnt=\"4\">");
        foreach (var (id, height, bold) in new[] { (Body, 1000, false), (Title, 1600, true), (Small, 900, false), (SmallBold, 900, true) })
        {
            sb.Append(CultureInfo.InvariantCulture, $"<hh:charPr id=\"{id}\" height=\"{height}\" textColor=\"#000000\" shadeColor=\"none\" useFontSpace=\"0\" useKerning=\"0\" symMark=\"NONE\" borderFillIDRef=\"2\"><hh:fontRef {Each("0")}/><hh:ratio {Each("100")}/><hh:spacing {Each("0")}/><hh:relSz {Each("100")}/><hh:offset {Each("0")}/>{(bold ? "<hh:bold/>" : "")}<hh:underline type=\"NONE\" shape=\"SOLID\" color=\"#000000\"/><hh:strikeout shape=\"NONE\" color=\"#000000\"/><hh:outline type=\"NONE\"/><hh:shadow type=\"NONE\" color=\"#C0C0C0\" offsetX=\"10\" offsetY=\"10\"/></hh:charPr>");
        }

        sb.Append("</hh:charProperties><hh:tabProperties itemCnt=\"1\"><hh:tabPr id=\"0\" autoTabLeft=\"0\" autoTabRight=\"0\"/></hh:tabProperties><hh:numberings itemCnt=\"1\"><hh:numbering id=\"1\" start=\"0\">");
        for (var level = 1; level <= 7; level++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<hh:paraHead start=\"1\" level=\"{level}\" align=\"LEFT\" useInstWidth=\"1\" autoIndent=\"1\" widthAdjust=\"0\" textOffsetType=\"PERCENT\" textOffset=\"50\" numFormat=\"DIGIT\" charPrIDRef=\"4294967295\" checkable=\"0\">^{level}.</hh:paraHead>");
        }

        // 문단: 0 본문(줄 간격 160%), 1 표 안(130%)
        sb.Append("</hh:numbering></hh:numberings><hh:paraProperties itemCnt=\"2\">");
        for (var id = 0; id < 2; id++)
        {
            var zero = string.Concat(Margins.Select(m => $"<hc:{m} value=\"0\" unit=\"HWPUNIT\"/>"));
            sb.Append(CultureInfo.InvariantCulture, $"<hh:paraPr id=\"{id}\" tabPrIDRef=\"0\" condense=\"0\" fontLineHeight=\"0\" snapToGrid=\"1\" suppressLineNumbers=\"0\" checked=\"0\" textDir=\"LTR\"><hh:align horizontal=\"LEFT\" vertical=\"BASELINE\"/><hh:heading type=\"NONE\" idRef=\"0\" level=\"0\"/><hh:breakSetting breakLatinWord=\"BREAK_WORD\" breakNonLatinWord=\"KEEP_WORD\" widowOrphan=\"0\" keepWithNext=\"0\" keepLines=\"0\" pageBreakBefore=\"0\" lineWrap=\"BREAK\"/><hh:autoSpacing eAsianEng=\"0\" eAsianNum=\"0\"/><hh:margin>{zero}</hh:margin><hh:lineSpacing type=\"PERCENT\" value=\"{(id == 0 ? 160 : 130)}\" unit=\"HWPUNIT\"/><hh:border borderFillIDRef=\"2\" offsetLeft=\"0\" offsetRight=\"0\" offsetTop=\"0\" offsetBottom=\"0\" connect=\"0\" ignoreMargin=\"0\"/></hh:paraPr>");
        }

        return sb.Append("</hh:paraProperties><hh:styles itemCnt=\"1\"><hh:style id=\"0\" type=\"PARA\" name=\"바탕글\" engName=\"Normal\" paraPrIDRef=\"0\" charPrIDRef=\"0\" nextStyleIDRef=\"0\" langID=\"1042\" lockForm=\"0\"/></hh:styles></hh:refList><hh:compatibleDocument targetProgram=\"HWP201X\"><hh:layoutCompatibility/></hh:compatibleDocument><hh:docOption><hh:linkinfo path=\"\" pageInherit=\"0\" footnoteInherit=\"0\"/></hh:docOption></hh:head>").ToString();
    }

    private static string Section(FolderOutline o)
    {
        var id = 0;
        var sb = new StringBuilder(Decl).Append("<hs:sec ").Append(Ns).Append('>');
        void Open(int para) => sb.Append("<hp:p id=\"").Append(id++).Append("\" paraPrIDRef=\"").Append(para).Append("\" styleIDRef=\"0\" pageBreak=\"0\" columnBreak=\"0\" merged=\"0\">");
        void Run(string text, int font) => sb.Append("<hp:run charPrIDRef=\"").Append(font).Append("\"><hp:t>").Append(Xml(text)).Append("</hp:t></hp:run>");

        Open(0);
        sb.Append(Page);
        Run(o.Title, Title);
        sb.Append("</hp:p>");
        foreach (var l in o.Intro.Append(""))
        {
            Open(0);
            Run(l, Body);
            sb.Append("</hp:p>");
        }

        var w = Widths(o, Width);
        List<IReadOnlyList<string>> rows = [o.Header, .. o.Rows.Select(FolderOutline.Cells)];
        int Height(IReadOnlyList<string> cells) => 282 + cells.Max(c => c.Split('\n').Length) * 1170;
        Open(0);
        sb.Append(CultureInfo.InvariantCulture, $"<hp:run charPrIDRef=\"{Small}\"><hp:tbl id=\"1\" zOrder=\"0\" numberingType=\"TABLE\" textWrap=\"TOP_AND_BOTTOM\" textFlow=\"BOTH_SIDES\" lock=\"0\" dropcapstyle=\"None\" pageBreak=\"CELL\" repeatHeader=\"1\" rowCnt=\"{rows.Count}\" colCnt=\"{w.Length}\" cellSpacing=\"0\" borderFillIDRef=\"3\" noAdjust=\"0\"><hp:sz width=\"{Width}\" widthRelTo=\"ABSOLUTE\" height=\"{rows.Sum(Height)}\" heightRelTo=\"ABSOLUTE\" protect=\"0\"/><hp:pos treatAsChar=\"0\" affectLSpacing=\"0\" flowWithText=\"1\" allowOverlap=\"0\" holdAnchorAndSO=\"0\" vertRelTo=\"PARA\" horzRelTo=\"COLUMN\" vertAlign=\"TOP\" horzAlign=\"LEFT\" vertOffset=\"0\" horzOffset=\"0\"/><hp:outMargin left=\"0\" right=\"0\" top=\"0\" bottom=\"0\"/><hp:inMargin left=\"510\" right=\"510\" top=\"141\" bottom=\"141\"/>");
        for (var r = 0; r < rows.Count; r++)
        {
            sb.Append("<hp:tr>");
            for (var c = 0; c < w.Length; c++)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<hp:tc name=\"\" header=\"{(r == 0 ? 1 : 0)}\" hasMargin=\"0\" protect=\"0\" editable=\"0\" dirty=\"0\" borderFillIDRef=\"{(r == 0 ? 4 : 3)}\"><hp:subList id=\"\" textDirection=\"HORIZONTAL\" lineWrap=\"BREAK\" vertAlign=\"CENTER\" linkListIDRef=\"0\" linkListNextIDRef=\"0\" textWidth=\"0\" textHeight=\"0\" hasTextRef=\"0\" hasNumRef=\"0\">");
                foreach (var l in rows[r][c].Split('\n'))
                {
                    Open(1);
                    Run(l, r == 0 ? SmallBold : Small);
                    sb.Append("</hp:p>");
                }

                sb.Append(CultureInfo.InvariantCulture, $"</hp:subList><hp:cellAddr colAddr=\"{c}\" rowAddr=\"{r}\"/><hp:cellSpan colSpan=\"1\" rowSpan=\"1\"/><hp:cellSz width=\"{w[c]}\" height=\"{Height(rows[r])}\"/><hp:cellMargin left=\"510\" right=\"510\" top=\"141\" bottom=\"141\"/></hp:tc>");
            }

            sb.Append("</hp:tr>");
        }

        return sb.Append("</hp:tbl><hp:t/></hp:run></hp:p></hs:sec>").ToString();
    }

    /// <summary>쪽 설정: A4 세로, 양쪽·위아래 20mm. 첫 문단의 첫 글자 묶음에 들어간다.</summary>
    private static readonly string Page =
        "<hp:run charPrIDRef=\"0\"><hp:secPr id=\"\" textDirection=\"HORIZONTAL\" spaceColumns=\"1134\" tabStop=\"8000\" tabStopVal=\"4000\" tabStopUnit=\"HWPUNIT\" outlineShapeIDRef=\"1\" memoShapeIDRef=\"0\" textVerticalWidthHead=\"0\" masterPageCnt=\"0\"><hp:grid lineGrid=\"0\" charGrid=\"0\" wonggojiFormat=\"0\"/><hp:startNum pageStartsOn=\"BOTH\" page=\"0\" pic=\"0\" tbl=\"0\" equation=\"0\"/><hp:visibility hideFirstHeader=\"0\" hideFirstFooter=\"0\" hideFirstMasterPage=\"0\" border=\"SHOW_ALL\" fill=\"SHOW_ALL\" hideFirstPageNum=\"0\" hideFirstEmptyLine=\"0\" showLineNumber=\"0\"/><hp:lineNumberShape restartType=\"0\" countBy=\"0\" distance=\"0\" startNumber=\"0\"/><hp:pagePr landscape=\"WIDELY\" width=\"59528\" height=\"84186\" gutterType=\"LEFT_ONLY\"><hp:margin header=\"2835\" footer=\"2835\" gutter=\"0\" left=\"5670\" right=\"5670\" top=\"2835\" bottom=\"2835\"/></hp:pagePr>"
        + Notes("footNotePr", "-1", "283", "EACH_COLUMN") + Notes("endNotePr", "14692344", "0", "END_OF_DOCUMENT")
        + string.Concat(new[] { "BOTH", "EVEN", "ODD" }.Select(t => $"<hp:pageBorderFill type=\"{t}\" borderFillIDRef=\"1\" textBorder=\"PAPER\" headerInside=\"0\" footerInside=\"0\" fillArea=\"PAPER\"><hp:offset left=\"1417\" right=\"1417\" top=\"1417\" bottom=\"1417\"/></hp:pageBorderFill>"))
        + "</hp:secPr><hp:ctrl><hp:colPr id=\"\" type=\"NEWSPAPER\" layout=\"LEFT\" colCount=\"1\" sameSz=\"1\" sameGap=\"0\"/></hp:ctrl></hp:run>";

    private static string Notes(string tag, string length, string between, string place) =>
        $"<hp:{tag}><hp:autoNumFormat type=\"DIGIT\" userChar=\"\" prefixChar=\"\" suffixChar=\")\" supscript=\"0\"/><hp:noteLine length=\"{length}\" type=\"SOLID\" width=\"0.12 mm\" color=\"#000000\"/><hp:noteSpacing betweenNotes=\"{between}\" belowLine=\"567\" aboveLine=\"850\"/><hp:numbering type=\"CONTINUOUS\" newNum=\"1\"/><hp:placement place=\"{place}\" beneathText=\"0\"/></hp:{tag}>";
}
