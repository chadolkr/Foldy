using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security;
using System.Text;

namespace Foldy.Core.Descriptions;

public enum OutlineFormat
{
    Hwpx,
    Docx,
    Xlsx,
    Text,
    Markdown,
}

/// <summary>
/// 폴더 목차를 문서로 만든다. 한글·오피스가 없는 PC에서도 되게 파일을 직접 쓴다: hwpx·docx·xlsx는 모두 XML을 담은 zip이다.
/// 매크로·수식·바깥 연결은 넣지 않는다. 엑셀 칸은 늘 글자라 "="로 시작해도 수식이 되지 않는다.
/// </summary>
public static class FolderOutlineFile
{
    public static string Extension(OutlineFormat f) => f switch
    {
        OutlineFormat.Hwpx => ".hwpx",
        OutlineFormat.Docx => ".docx",
        OutlineFormat.Xlsx => ".xlsx",
        OutlineFormat.Text => ".txt",
        _ => ".md",
    };

    public static byte[] Create(FolderOutline o, OutlineFormat format)
    {
        ArgumentNullException.ThrowIfNull(o);
        return format switch
        {
            OutlineFormat.Hwpx => OutlineHwpx.Create(o),
            OutlineFormat.Docx => OutlineDocx.Create(o),
            OutlineFormat.Xlsx => OutlineXlsx.Create(o),
            OutlineFormat.Text => [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(ToText(o))], // 메모장·한글이 한글을 바로 알아보게
            _ => Encoding.UTF8.GetBytes(ToMarkdown(o)),
        };
    }

    /// <summary>글만: 번호와 이름 아래에 설명을 들여 쓴다.</summary>
    public static string ToText(FolderOutline o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var sb = new StringBuilder(o.Title).Append("\r\n");
        foreach (var l in o.Intro)
        {
            sb.Append(l).Append("\r\n");
        }

        foreach (var r in o.Rows)
        {
            var pad = new string(' ', (r.Depth - 1) * 4);
            sb.Append("\r\n").Append(pad).Append(r.Number).Append(r.Depth == 1 ? ". " : " ").Append(r.Name).Append("\r\n");
            foreach (var l in FolderOutline.Cells(r)[2].Split('\n'))
            {
                sb.Append(pad).Append("    ").Append(l).Append("\r\n");
            }

            var facts = o.Fields.Zip(r.Values).Where(f => f.Second.Length > 0).Select(f => $"{f.First.Label}: {f.Second}").ToList();
            if (facts.Count > 0)
            {
                sb.Append(pad).Append("    ").AppendJoin(", ", facts).Append("\r\n");
            }
        }

        return sb.ToString();
    }

    public static string ToMarkdown(FolderOutline o)
    {
        ArgumentNullException.ThrowIfNull(o);
        static string E(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s)
            {
                sb.Append(c is '\\' or '|' or '*' or '_' or '`' or '[' or ']' or '#' or '~' ? "\\" + c : c switch { '<' => "&lt;", '&' => "&amp;", '\n' => "<br>", _ => c.ToString() });
            }

            return sb.ToString();
        }

        var sb = new StringBuilder("# ").Append(E(o.Title)).Append("\n\n");
        foreach (var l in o.Intro)
        {
            sb.Append("- ").Append(E(l)).Append('\n');
        }

        void Row(IEnumerable<string> cells) => sb.Append("| ").AppendJoin(" | ", cells).Append(" |\n");
        sb.Append('\n');
        Row(o.Header.Select(E));
        Row(o.Header.Select(_ => "---"));
        foreach (var r in o.Rows)
        {
            Row(FolderOutline.Cells(r).Select(E));
        }

        return sb.ToString();
    }

    /// <summary>한글·워드·메일에 붙이면 표가 되는 모양 (클립보드 HTML의 본문).</summary>
    public static string ToHtml(FolderOutline o)
    {
        ArgumentNullException.ThrowIfNull(o);
        static string E(string s) => WebUtility.HtmlEncode(s).Replace("\n", "<br>", StringComparison.Ordinal);
        const string cell = "border:1px solid #000000;padding:3px 6px;vertical-align:middle;";
        var sb = new StringBuilder("<p><b>").Append(E(o.Title)).Append("</b></p><p>").Append(E(string.Join('\n', o.Intro)))
            .Append("</p><table border=\"1\" cellspacing=\"0\" cellpadding=\"4\" style=\"border-collapse:collapse\"><tr>");
        foreach (var h in o.Header)
        {
            sb.Append("<td bgcolor=\"#E7ECF3\" style=\"").Append(cell).Append("background:#E7ECF3\"><b>").Append(E(h)).Append("</b></td>");
        }

        sb.Append("</tr>");
        foreach (var r in o.Rows)
        {
            sb.Append("<tr>");
            foreach (var c in FolderOutline.Cells(r))
            {
                // mso-number-format: 엑셀에 붙일 때 1.10이 1.1이나 날짜로 바뀌지 않게 글자로
                sb.Append("<td style=\"").Append(cell).Append("mso-number-format:'\\@'\">").Append(c.Length > 0 ? E(c) : "&nbsp;").Append("</td>");
            }

            sb.Append("</tr>");
        }

        return sb.Append("</table>").ToString();
    }

    /// <summary>Windows 클립보드의 "HTML Format": 앞머리에 UTF-8 바이트 자리를 적는다.</summary>
    public static string ToClipboardHtml(FolderOutline o)
    {
        const string head = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string open = "<html><body>\r\n<!--StartFragment-->";
        const string close = "<!--EndFragment-->\r\n</body></html>";
        var body = ToHtml(o);
        var start = string.Format(CultureInfo.InvariantCulture, head, 0, 0, 0, 0).Length;
        var from = start + open.Length;
        var to = from + Encoding.UTF8.GetByteCount(body);
        return string.Format(CultureInfo.InvariantCulture, head, start, to + close.Length, from, to) + open + body + close;
    }

    internal static string Xml(string s) => SecurityElement.Escape(s) ?? "";

    internal static byte[] Zip(params ReadOnlySpan<(string Name, string Text)> parts)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in parts)
            {
                // hwpx는 mimetype이 맨 앞에, 줄이지 않은 채로 있어야 한다
                var e = zip.CreateEntry(name, name == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                using var s = e.Open();
                s.Write(Encoding.UTF8.GetBytes(text));
            }
        }

        return ms.ToArray();
    }

    /// <summary>칸 너비를 나눈다: 번호는 좁게, 설명은 넓게.</summary>
    internal static int[] Widths(FolderOutline o, int total)
    {
        int[] weight = [8, 22, 38, .. o.Fields.Select(f => f.Kind switch { FieldKind.Date => 17, FieldKind.Status => 11, _ => 14 })]; // 날짜가 한 줄에 들어가게
        var w = weight.Select(x => total * x / weight.Sum()).ToArray();
        w[2] += total - w.Sum();
        return w;
    }
}
