using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Gams.CsGame.Content;

/// <summary>
/// 游戏内百科文本 → Godot RichTextLabel BBCode 的轻量渲染器：
/// 支持标题、引用、列表（含嵌套/续行）、表格、代码块、提示块、粗体、行内代码、站内/站外链接。
/// 输入来自 GuideWidgets 现场生成的文本，不依赖任何外部 Markdown 文件。纯字符串变换。
/// </summary>
public static class GuideMarkdown
{
    public static string ToBbcode(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sb = new StringBuilder();
        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) { i++; continue; }
            var trimmed = line.Trim();

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                i++;
                var code = new List<string>();
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    code.Add(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++;
                sb.Append("[code]").Append(Escape(string.Join("\n", code))).Append("[/code]\n\n");
                continue;
            }

            if (trimmed.StartsWith(":::", StringComparison.Ordinal))
            {
                var title = trimmed.Length > 3 ? trimmed[3..].Trim() : "提示";
                i++;
                var inner = new List<string>();
                while (i < lines.Length && !lines[i].Trim().StartsWith(":::", StringComparison.Ordinal))
                {
                    if (!string.IsNullOrWhiteSpace(lines[i])) inner.Add(lines[i].Trim());
                    i++;
                }
                if (i < lines.Length) i++;
                sb.Append("[color=#e6c07b][b]▎").Append(Escape(title)).Append("[/b][/color]\n");
                sb.Append("[color=#c8d0dc][i]").Append(Inline(JoinSoftLines(inner))).Append("[/i][/color]\n\n");
                continue;
            }

            if (TryHeading(trimmed, out var level, out var headingText))
            {
                var size = level switch { 1 => 26, 2 => 22, 3 => 19, 4 => 17, _ => 16 };
                var color = level <= 2 ? "#e8c67a" : "#d9b36c";
                sb.Append("[font_size=").Append(size).Append("][color=").Append(color).Append("][b]")
                    .Append(Inline(headingText)).Append("[/b][/color][/font_size]\n\n");
                i++;
                continue;
            }

            if (trimmed.StartsWith("|", StringComparison.Ordinal) && i + 1 < lines.Length && IsTableSeparator(lines[i + 1]))
            {
                var tableLines = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith("|", StringComparison.Ordinal))
                {
                    tableLines.Add(lines[i].Trim());
                    i++;
                }
                RenderTable(tableLines, sb);
                continue;
            }

            if (trimmed.StartsWith(">", StringComparison.Ordinal))
            {
                var quote = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith(">", StringComparison.Ordinal))
                {
                    var q = lines[i].TrimStart()[1..];
                    if (q.StartsWith(" ", StringComparison.Ordinal)) q = q[1..];
                    quote.Add(q.Trim());
                    i++;
                }
                var paragraphs = new List<List<string>>();
                var current = new List<string>();
                foreach (var q in quote)
                {
                    if (q.Length == 0)
                    {
                        if (current.Count > 0) { paragraphs.Add(current); current = new List<string>(); }
                    }
                    else current.Add(q);
                }
                if (current.Count > 0) paragraphs.Add(current);
                foreach (var para in paragraphs)
                {
                    sb.Append("[color=#9aa7b8]▎").Append(Inline(JoinSoftLines(para))).Append("[/color]\n");
                }
                sb.Append('\n');
                continue;
            }

            if (IsListLine(line))
            {
                while (i < lines.Length)
                {
                    var cur = lines[i];
                    if (string.IsNullOrWhiteSpace(cur) || !IsListLine(cur)) break;
                    var indentSpaces = LeadingSpaces(cur);
                    var t = cur.TrimStart();
                    string marker;
                    string rest;
                    if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal))
                    {
                        marker = "•";
                        rest = t[2..];
                    }
                    else
                    {
                        var dot = t.IndexOf(". ", StringComparison.Ordinal);
                        marker = dot > 0 ? t[..(dot + 1)] : "•";
                        rest = dot > 0 ? t[(dot + 2)..] : t;
                    }
                    i++;
                    while (i < lines.Length)
                    {
                        var nx = lines[i];
                        if (string.IsNullOrWhiteSpace(nx) || IsListLine(nx)) break;
                        var nt = nx.TrimStart();
                        if (LeadingSpaces(nx) >= 2
                            && !nt.StartsWith("|", StringComparison.Ordinal)
                            && !nt.StartsWith(">", StringComparison.Ordinal)
                            && !nt.StartsWith("#", StringComparison.Ordinal)
                            && !nt.StartsWith("```", StringComparison.Ordinal))
                        {
                            rest = JoinSoft(rest, nt.Trim());
                            i++;
                        }
                        else break;
                    }
                    var indent = new string(' ', Math.Max(0, indentSpaces / 2) * 2);
                    sb.Append(indent).Append("[color=#c9a45c]").Append(Escape(marker)).Append("[/color] ")
                        .Append(Inline(rest)).Append('\n');
                }
                sb.Append('\n');
                continue;
            }

            if (trimmed == "---" || trimmed == "***")
            {
                sb.Append("[color=#3a4655]────────────────────────[/color]\n\n");
                i++;
                continue;
            }

            var paragraph = new List<string> { trimmed };
            i++;
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
            {
                var nextTrim = lines[i].Trim();
                if (nextTrim.StartsWith("```", StringComparison.Ordinal)
                    || nextTrim.StartsWith(":::", StringComparison.Ordinal)
                    || TryHeading(nextTrim, out _, out _)
                    || nextTrim.StartsWith("|", StringComparison.Ordinal)
                    || nextTrim.StartsWith(">", StringComparison.Ordinal)
                    || IsListLine(lines[i])
                    || nextTrim == "---" || nextTrim == "***")
                    break;
                paragraph.Add(nextTrim);
                i++;
            }
            sb.Append(Inline(JoinSoftLines(paragraph))).Append("\n\n");
        }
        return sb.ToString().TrimEnd() + "\n";
    }

    private static void RenderTable(IReadOnlyList<string> lines, StringBuilder sb)
    {
        if (lines.Count == 0) return;
        var header = SplitTableRow(lines[0]);
        sb.Append("[color=#e0b45c][b]").Append(string.Join(" ｜ ", header.Select(Inline))).Append("[/b][/color]\n");
        sb.Append("[color=#3a4655]────────────────────────[/color]\n");
        for (var r = 2; r < lines.Count; r++)
        {
            if (IsTableSeparator(lines[r])) continue;
            var cells = SplitTableRow(lines[r]);
            sb.Append("[color=#d8dee9]").Append(string.Join(" ｜ ", cells.Select(Inline))).Append("[/color]\n");
        }
        sb.Append('\n');
    }

    private static string[] SplitTableRow(string line)
    {
        var t = line.Trim();
        if (t.StartsWith("|", StringComparison.Ordinal)) t = t[1..];
        if (t.EndsWith("|", StringComparison.Ordinal)) t = t[..^1];
        return t.Split('|').Select(c => c.Trim()).ToArray();
    }

    private static bool IsTableSeparator(string line)
    {
        var t = line.Trim();
        if (!t.StartsWith("|", StringComparison.Ordinal)) return false;
        foreach (var ch in t)
            if (ch != '|' && ch != '-' && ch != ':' && ch != ' ') return false;
        return t.Contains('-');
    }

    private static bool TryHeading(string trimmed, out int level, out string text)
    {
        level = 0;
        while (level < trimmed.Length && trimmed[level] == '#') level++;
        if (level >= 1 && level <= 6 && level < trimmed.Length && trimmed[level] == ' ')
        {
            text = trimmed[(level + 1)..].Trim();
            return true;
        }
        level = 0;
        text = "";
        return false;
    }

    private static bool IsListLine(string line)
    {
        var t = line.TrimStart();
        if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal)) return true;
        var i = 0;
        while (i < t.Length && char.IsDigit(t[i])) i++;
        return i > 0 && i + 1 < t.Length && t[i] == '.' && t[i + 1] == ' ';
    }

    private static int LeadingSpaces(string line)
    {
        var n = 0;
        foreach (var ch in line)
        {
            if (ch == ' ') n++;
            else if (ch == '\t') n += 2;
            else break;
        }
        return n;
    }

    private static string JoinSoftLines(IReadOnlyList<string> lines)
    {
        var s = "";
        foreach (var line in lines) s = JoinSoft(s, line.Trim());
        return s;
    }

    private static string JoinSoft(string a, string b)
    {
        if (a.Length == 0) return b;
        if (b.Length == 0) return a;
        var x = a[^1];
        var y = b[0];
        return IsAsciiWord(x) && IsAsciiWord(y) ? a + " " + b : a + b;
    }

    private static bool IsAsciiWord(char c)
        => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');

    /// <summary>行内排版：**粗体**、`代码`、[文字](链接)。</summary>
    public static string Inline(string text)
    {
        var sb = new StringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length && IsMdPunctuation(text[i + 1]))
            {
                sb.Append(Escape(text[i + 1].ToString()));
                i += 2;
                continue;
            }
            if (c == '`')
            {
                var end = text.IndexOf('`', i + 1);
                if (end > i)
                {
                    sb.Append("[code]").Append(Escape(text[(i + 1)..end])).Append("[/code]");
                    i = end + 1;
                    continue;
                }
            }
            if (c == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                var end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (end > i + 2)
                {
                    sb.Append("[b]").Append(Inline(text[(i + 2)..end])).Append("[/b]");
                    i = end + 2;
                    continue;
                }
            }
            if (c == '[')
            {
                var close = text.IndexOf(']', i + 1);
                if (close > i && close + 1 < text.Length && text[close + 1] == '(')
                {
                    var endParen = text.IndexOf(')', close + 2);
                    if (endParen > close + 1)
                    {
                        var label = text[(i + 1)..close];
                        var url = text[(close + 2)..endParen].Trim();
                        if (url.StartsWith("http://", StringComparison.Ordinal) || url.StartsWith("https://", StringComparison.Ordinal))
                        {
                            sb.Append("[url=").Append(EscapeAttr(url)).Append("]").Append(Inline(label)).Append("[/url]");
                        }
                        else
                        {
                            var route = GuideContent.NormalizeRoute(url);
                            sb.Append("[url=").Append(EscapeAttr(route)).Append("][color=#7fb3ff]")
                                .Append(Inline(label)).Append("[/color][/url]");
                        }
                        i = endParen + 1;
                        continue;
                    }
                }
            }

            var next = i;
            while (next < text.Length)
            {
                var ch = text[next];
                if (ch == '\\' || ch == '`' || ch == '[') break;
                if (ch == '*' && next + 1 < text.Length && text[next + 1] == '*') break;
                next++;
            }
            if (next == i) next++;
            sb.Append(Escape(text[i..next]));
            i = next;
        }
        return sb.ToString();
    }

    private static bool IsMdPunctuation(char c)
        => c == '\\' || c == '`' || c == '*' || c == '_' || c == '{' || c == '}' || c == '[' || c == ']'
           || c == '(' || c == ')' || c == '#' || c == '+' || c == '-' || c == '.' || c == '!' || c == '|' || c == '>';

    private static string Escape(string s)
        => s.Replace("[", "[lb]").Replace("]", "[rb]");

    private static string EscapeAttr(string s)
        => s.Replace("[", "%5B").Replace("]", "%5D").Replace("\"", "%22");
}
