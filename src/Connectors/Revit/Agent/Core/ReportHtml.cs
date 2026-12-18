using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Agent;

/// <summary>Sohbeti yazdırmaya uygun tek sayfa HTML raporuna çevirir. Tarayıcıda "PDF olarak kaydet" ile PDF alınır.</summary>
public static class ReportHtml
{
    private static readonly Regex Bold = new(@"\*\*(.+?)\*\*", RegexOptions.Compiled);
    private static readonly Regex Code = new(@"`([^`]+)`", RegexOptions.Compiled);
    private static readonly Regex Heading = new(@"^(#{1,4})\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex Bullet = new(@"^\s*[-*]\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex Numbered = new(@"^\s*\d+[.)]\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex Separator = new(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$", RegexOptions.Compiled);

    public static string Build(string title, string subtitle, IEnumerable<(string Role, string Markdown)> messages, bool printOnOpen)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>").Append(WebUtility.HtmlEncode(title)).Append("</title><style>")
            .Append("body{font:14px/1.55 'Segoe UI',system-ui,sans-serif;color:#1d1d1f;max-width:820px;margin:32px auto;padding:0 24px}")
            .Append("h1{font-size:22px;margin:0 0 4px}h2{font-size:15px;margin:24px 0 6px}h3,h4{font-size:14px;margin:16px 0 4px}")
            .Append(".meta{color:#6e6e73;font-size:12px;margin-bottom:12px}.you{background:#f2f2f7;border-radius:12px;padding:8px 14px;margin:16px 0 8px}")
            .Append("table{border-collapse:collapse;margin:8px 0;font-size:12px}th,td{border:1px solid #d2d2d7;padding:4px 8px;text-align:left}th{background:#f5f5f7}")
            .Append("pre{background:#f5f5f7;border-radius:8px;padding:10px 12px;overflow:auto;font-size:12px}code{font-family:Consolas,monospace;background:#f5f5f7;padding:0 3px;border-radius:3px}")
            .Append("pre code{background:none;padding:0}.who{font-size:11px;color:#8e8e93;margin-top:20px}@media print{body{margin:0}h2,table,pre{break-inside:avoid}}")
            .Append("</style></head><body>");
        html.Append("<h1>").Append(WebUtility.HtmlEncode(title)).Append("</h1><div class=\"meta\">").Append(WebUtility.HtmlEncode(subtitle)).Append("</div>");

        foreach (var (role, markdown) in messages)
        {
            if (role == "user")
                html.Append("<div class=\"you\">").Append(Inline(markdown).Replace("\n", "<br>")).Append("</div>");
            else
            {
                html.Append("<div class=\"who\">").Append(WebUtility.HtmlEncode(role)).Append("</div>");
                Blocks(html, markdown);
            }
        }

        if (printOnOpen) html.Append("<script>window.addEventListener('load',function(){setTimeout(function(){window.print();},300);});</script>");
        html.Append("</body></html>");
        return html.ToString();
    }

    private static void Blocks(StringBuilder html, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        string? list = null;
        var paragraph = new List<string>();

        void Flush()
        {
            if (paragraph.Count > 0) html.Append("<p>").Append(Inline(string.Join(" ", paragraph))).Append("</p>");
            paragraph.Clear();
        }

        void CloseList()
        {
            if (list != null) html.Append("</").Append(list).Append('>');
            list = null;
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimStart().StartsWith("```"))
            {
                Flush(); CloseList();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```"); i++) code.Add(lines[i]);
                html.Append("<pre><code>").Append(WebUtility.HtmlEncode(string.Join("\n", code))).Append("</code></pre>");
                continue;
            }

            if (line.TrimStart().StartsWith("|") && i + 1 < lines.Length && Separator.IsMatch(lines[i + 1]))
            {
                Flush(); CloseList();
                html.Append("<table><tr>");
                foreach (var cell in Cells(line)) html.Append("<th>").Append(Inline(cell)).Append("</th>");
                html.Append("</tr>");
                for (i += 2; i < lines.Length && lines[i].TrimStart().StartsWith("|"); i++)
                {
                    html.Append("<tr>");
                    foreach (var cell in Cells(lines[i])) html.Append("<td>").Append(Inline(cell)).Append("</td>");
                    html.Append("</tr>");
                }

                i--;
                html.Append("</table>");
                continue;
            }

            if (string.IsNullOrWhiteSpace(line)) { Flush(); CloseList(); continue; }

            var heading = Heading.Match(line);
            if (heading.Success)
            {
                Flush(); CloseList();
                var level = Math.Min(4, heading.Groups[1].Length + 1);
                html.Append("<h").Append(level).Append('>').Append(Inline(heading.Groups[2].Value)).Append("</h").Append(level).Append('>');
                continue;
            }

            var item = Bullet.Match(line);
            var kind = "ul";
            if (!item.Success) { item = Numbered.Match(line); kind = "ol"; }
            if (item.Success)
            {
                Flush();
                if (list != kind) { CloseList(); html.Append('<').Append(kind).Append('>'); list = kind; }
                html.Append("<li>").Append(Inline(item.Groups[1].Value)).Append("</li>");
                continue;
            }

            CloseList();
            paragraph.Add(line.Trim());
        }

        Flush(); CloseList();
    }

    private static IEnumerable<string> Cells(string line) =>
        line.Trim().Trim('|').Split('|').Select(cell => cell.Trim());

    private static string Inline(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);
        encoded = Code.Replace(encoded, "<code>$1</code>");
        return Bold.Replace(encoded, "<strong>$1</strong>");
    }
}
