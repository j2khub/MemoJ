using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MemoJ.Views;

/// <summary>
/// v1.1 마크다운 보기 모드용 경량 렌더러 — 메모에 실제로 쓰는 문법만 TextBlock 인라인으로 그린다.
/// 지원: 제목(# ~ ###) · 목록(-,*,+ / 1.) · 체크(☐/☑, [ ]/[x]) · **굵게** · ~~취소선~~ · `코드` · http(s) 링크.
/// 외부 라이브러리·FlowDocument 없이 TextBlock 하나라 메모리 부담이 작다.
/// 각 줄은 원문 위치(LineTag)를, 체크 기호는 토글할 원문 구간(CheckTag)을 Tag로 달아 클릭 처리에 쓴다.
/// </summary>
internal static class MarkdownLite
{
    /// <summary>한 줄의 원문 범위 [Start, End). 클릭한 줄 끝에 편집 커서를 두는 데 사용.</summary>
    public sealed record LineTag(int Start, int End);

    /// <summary>체크 기호 토글: 원문 [Index, Index+Length)를 Replacement로 교체.</summary>
    public sealed record CheckTag(int Index, int Length, string Replacement);

    private static readonly Regex Heading = new(@"^(#{1,3})\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex Task = new(@"^(\s*)(?:[-*+]\s+)?(\[[ xX]\]|[☐☑])\s?(.*)$", RegexOptions.Compiled);
    private static readonly Regex Bullet = new(@"^(\s*)[-*+]\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex Ordered = new(@"^(\s*)(\d+)\.\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex InlineTok = new(
        @"\*\*(?<b>.+?)\*\*|~~(?<s>.+?)~~|`(?<c>[^`]+)`|(?<u>https?://[^\s]+)|(?<k>[☐☑])",
        RegexOptions.Compiled);

    private static readonly string[] Bullets = { "•", "◦", "▪" };

    public static void Render(TextBlock tb, string text, double fontSize, bool dark, Action<string> openUrl)
    {
        tb.Inlines.Clear();
        var dim = new SolidColorBrush(dark ? Color.FromRgb(0x99, 0x99, 0x99) : Color.FromRgb(0x8A, 0x8A, 0x8A));
        var link = new SolidColorBrush(dark ? Color.FromRgb(0x9C, 0xC8, 0xFF) : Color.FromRgb(0x1A, 0x5B, 0xB5));
        var codeBg = new SolidColorBrush(dark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x16, 0, 0, 0));
        var ctx = new Ctx(fontSize, dim, link, codeBg, openUrl);

        int pos = 0, n = text.Length;
        bool first = true;
        while (pos <= n)
        {
            int nl = text.IndexOf('\n', pos);
            int end = nl < 0 ? n : nl;
            int contentEnd = end > pos && text[end - 1] == '\r' ? end - 1 : end;
            string line = text.Substring(pos, contentEnd - pos);

            if (!first) tb.Inlines.Add(new LineBreak());
            first = false;
            tb.Inlines.Add(RenderLine(line, pos, contentEnd, ctx));

            if (nl < 0) break;
            pos = nl + 1;
        }
    }

    private sealed record Ctx(double FontSize, Brush Dim, Brush Link, Brush CodeBg, Action<string> OpenUrl);

    private static Span RenderLine(string line, int start, int end, Ctx ctx)
    {
        var span = new Span { Tag = new LineTag(start, end) };
        Match m;

        if ((m = Heading.Match(line)).Success)
        {
            int level = m.Groups[1].Length;
            span.FontWeight = FontWeights.SemiBold;
            span.FontSize = ctx.FontSize * (level switch { 1 => 1.3, 2 => 1.15, _ => 1.05 });
            AddInlines(span.Inlines, m.Groups[2].Value, start + m.Groups[2].Index, ctx);
            return span;
        }

        if ((m = Task.Match(line)).Success)
        {
            AddIndent(span, m.Groups[1].Value);
            var box = m.Groups[2];
            bool done = box.Value is "☑" or "[x]" or "[X]";
            // [ ]/[x] 표기는 기호 하나로 바꾸며 토글(본문 자동 변환과 같은 규칙)
            span.Inlines.Add(CheckGlyph(done, new CheckTag(start + box.Index, box.Length, done ? "☐" : "☑"), ctx));
            span.Inlines.Add(new Run(" "));
            var body = new Span();
            if (done) { body.TextDecorations = TextDecorations.Strikethrough; body.Foreground = ctx.Dim; }
            AddInlines(body.Inlines, m.Groups[3].Value, start + m.Groups[3].Index, ctx);
            span.Inlines.Add(body);
            return span;
        }

        if ((m = Bullet.Match(line)).Success)
        {
            int level = AddIndent(span, m.Groups[1].Value);
            span.Inlines.Add(new Run(Bullets[level % Bullets.Length] + " ") { Foreground = ctx.Dim });
            AddInlines(span.Inlines, m.Groups[2].Value, start + m.Groups[2].Index, ctx);
            return span;
        }

        if ((m = Ordered.Match(line)).Success)
        {
            AddIndent(span, m.Groups[1].Value);
            span.Inlines.Add(new Run(m.Groups[2].Value + ". ") { Foreground = ctx.Dim });
            AddInlines(span.Inlines, m.Groups[3].Value, start + m.Groups[3].Index, ctx);
            return span;
        }

        AddInlines(span.Inlines, line, start, ctx);
        return span;
    }

    /// <summary>들여쓰기(공백 2칸 = 1단계)를 전각 공백으로 표시. 단계 수를 돌려준다.</summary>
    private static int AddIndent(Span span, string indent)
    {
        int width = indent.Sum(c => c == '\t' ? 2 : 1);
        int level = width / 2;
        if (level > 0) span.Inlines.Add(new Run(new string(' ', level)));
        return level;
    }

    private static void AddInlines(InlineCollection into, string s, int offset, Ctx ctx)
    {
        int last = 0;
        foreach (Match m in InlineTok.Matches(s))
        {
            if (m.Index > last) into.Add(new Run(s.Substring(last, m.Index - last)));

            if (m.Groups["b"].Success)
                into.Add(new Bold(new Run(m.Groups["b"].Value)));
            else if (m.Groups["s"].Success)
                into.Add(new Run(m.Groups["s"].Value) { TextDecorations = TextDecorations.Strikethrough, Foreground = ctx.Dim });
            else if (m.Groups["c"].Success)
                into.Add(new Run(m.Groups["c"].Value) { FontFamily = new FontFamily("Consolas, Malgun Gothic"), Background = ctx.CodeBg });
            else if (m.Groups["u"].Success)
                into.Add(MakeLink(m.Groups["u"].Value, ctx));
            else if (m.Groups["k"].Success)
            {
                bool done = m.Value == "☑";
                into.Add(CheckGlyph(done, new CheckTag(offset + m.Index, 1, done ? "☐" : "☑"), ctx));
            }
            last = m.Index + m.Length;
        }
        if (last < s.Length) into.Add(new Run(s.Substring(last)));
    }

    private static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>체크 기호: ☑가 컬러 이모지로, ☐는 글자로 섞여 보이던 것을 아이콘 글꼴(□/☑ 모양)로 통일.</summary>
    private static Run CheckGlyph(bool done, CheckTag tag, Ctx ctx)
    {
        var run = new Run(done ? "" : "")
        {
            FontFamily = IconFont,
            FontSize = ctx.FontSize * 0.95,
            BaselineAlignment = BaselineAlignment.Center,
            Tag = tag,
            Cursor = Cursors.Hand
        };
        if (done) run.Foreground = ctx.Dim;   // 미완료는 본문색 상속(null을 넣으면 투명해져 안 보임)
        return run;
    }

    private static Inline MakeLink(string raw, Ctx ctx)
    {
        // 표시는 원문 그대로, 실행은 검증된 http/https URL만(StickyNoteWindow.ExtractUrl과 같은 규칙)
        string word = raw.TrimEnd('.', ',', ';', '!', '?', '"', '\'', '>', '」', '』');
        if (word.EndsWith(')') && !word.Contains('(')) word = word.TrimEnd(')');
        if (!Uri.TryCreate(word, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host))
            return new Run(raw);

        var link = new Hyperlink(new Run(word)) { Foreground = ctx.Link, Cursor = Cursors.Hand, ToolTip = uri.AbsoluteUri };
        string target = uri.AbsoluteUri;
        link.Click += (_, _) => ctx.OpenUrl(target);
        var tail = raw.Substring(word.Length);
        if (tail.Length == 0) return link;
        var span = new Span();
        span.Inlines.Add(link);
        span.Inlines.Add(new Run(tail));
        return span;
    }
}
