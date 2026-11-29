using System.Net;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using WpfBlock = System.Windows.Documents.Block;

namespace Foldy.UI.Markdown;

/// <summary>
/// 문서 맨 위 단계의 <c>&lt;details&gt;&lt;summary&gt;자세히 보기&lt;/summary&gt;</c> … <c>&lt;/details&gt;</c>를
/// 눌러서 펼치는 칸으로 그린다 (설명서: 짧게 보이고, 궁금한 것만 펼쳐 보기). GitHub도 같은 모양으로 보여 준다.
/// 원문 HTML은 여전히 실행하지 않는다: 이 두 태그만 알아보고, summary 안의 글자는 태그를 지운 글자로만 쓴다.
/// FlowDocument 블록에는 보이기·숨기기가 없어서, 펼칠 때 내용 블록을 넣고 접을 때 뺀다.
/// </summary>
public sealed partial class MarkdownDetails
{
    private readonly Section _section;
    private readonly Section _body;
    private readonly Run _arrow;

    internal MarkdownDetails(string summary)
    {
        _section = new Section { Margin = new Thickness(0, 0, 0, 10), Tag = this };
        var head = new Paragraph { Margin = new Thickness(0, 2, 0, 4), FontWeight = FontWeights.SemiBold };
        _arrow = new Run("▸ ");
        var link = new Hyperlink { ToolTip = summary, TextDecorations = null };
        link.Inlines.Add(_arrow);
        link.Inlines.Add(new Run(summary));
        link.SetResourceReference(TextElement.ForegroundProperty, "Brush.Accent");
        link.Click += (_, e) =>
        {
            e.Handled = true;
            IsExpanded = !IsExpanded;
        };
        head.Inlines.Add(link);
        _section.Blocks.Add(head);

        // 펼친 내용은 왼쪽에 얇은 선을 두어 어디까지가 "자세히"인지 보이게 한다.
        _body = new Section { Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 2, 0, 2), BorderThickness = new Thickness(2, 0, 0, 0) };
        _body.SetResourceReference(WpfBlock.BorderBrushProperty, "Brush.Border");
    }

    /// <summary>summary 글자 (태그를 지우고 HTML 기호를 푼 것).</summary>
    public string Summary => ((Run)((Hyperlink)((Paragraph)_section.Blocks.FirstBlock).Inlines.FirstInline).Inlines.LastInline).Text;

    /// <summary>문서에 넣을 블록 (펼치는 줄 + 펼쳤을 때의 내용).</summary>
    public Section Block => _section;

    /// <summary>펼치거나 접을 때 (찾기 목록을 다시 만들게).</summary>
    public event EventHandler? Toggled;

    public bool IsExpanded
    {
        get => _body.Parent is not null;
        set
        {
            if (value == IsExpanded)
            {
                return;
            }

            if (value)
            {
                _section.Blocks.Add(_body);
            }
            else
            {
                _section.Blocks.Remove(_body);
            }

            _arrow.Text = value ? "▾ " : "▸ ";
            Toggled?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void Add(WpfBlock block) => _body.Blocks.Add(block);

    /// <summary>문서의 펼치는 칸을 모두 펼치거나 접는다. 하나라도 바뀌었으면 true (찾기 전에 모두 펼친다).</summary>
    public static bool SetAll(FlowDocument? document, bool expanded)
    {
        if (document is null)
        {
            return false;
        }

        var changed = false;
        foreach (var d in All(document))
        {
            if (d.IsExpanded != expanded)
            {
                d.IsExpanded = expanded;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>문서 맨 위 단계에 있는 펼치는 칸들.</summary>
    public static IEnumerable<MarkdownDetails> All(FlowDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Blocks.OfType<Section>().Select(s => s.Tag).OfType<MarkdownDetails>().ToList();
    }

    /// <summary>
    /// HTML 블록이 &lt;details&gt;로 시작하면 summary 글자를 돌려준다 (없으면 빈 글자).
    /// 같은 블록 안에 &lt;/details&gt;까지 있으면 그 사이 글자를 <paramref name="inner"/>로.
    /// </summary>
    internal static bool TryOpen(string html, out string summary, out string? inner)
    {
        summary = "";
        inner = null;
        var open = OpenTag().Match(html);
        if (!open.Success)
        {
            return false;
        }

        var rest = html[(open.Index + open.Length)..];
        var s = SummaryTag().Match(rest);
        if (s.Success)
        {
            summary = PlainText(s.Groups[1].Value);
            rest = rest[(s.Index + s.Length)..];
        }

        var close = CloseTag().Match(rest);
        if (close.Success)
        {
            inner = rest[..close.Index].Trim();
        }

        return true;
    }

    /// <summary>HTML 블록이 &lt;/details&gt; 하나뿐인지.</summary>
    internal static bool IsClose(string html) => CloseOnly().IsMatch(html);

    private static string PlainText(string html) => WebUtility.HtmlDecode(AnyTag().Replace(html, "")).Trim();

    [GeneratedRegex(@"^\s*<details(?:\s[^>]*)?>", RegexOptions.IgnoreCase)]
    private static partial Regex OpenTag();

    [GeneratedRegex(@"<summary(?:\s[^>]*)?>(.*?)</summary\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex SummaryTag();

    [GeneratedRegex(@"</details\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex CloseTag();

    [GeneratedRegex(@"^\s*</details\s*>\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CloseOnly();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex AnyTag();
}
