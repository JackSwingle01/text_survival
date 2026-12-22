using System.Text.RegularExpressions;

namespace Survival.Tests;

/// Reading C# source as code: architecture tests scan what the code says, not its prose. The comment
/// rules themselves are lint's, in .github/scripts/comment_hygiene.py.
static class CSharpSource
{
    /// The source with every comment and string or character literal blanked to spaces, line breaks kept,
    /// so a scan of what the code says matches neither prose nor player-facing words, and line numbers hold.
    internal static string CodeOnly(string src)
    {
        var code = src.ToCharArray();
        foreach (var (start, end) in Spans(src))
            for (int k = start; k < end; k++) if (code[k] != '\n') code[k] = ' ';
        return new string(code);
    }

    /// Comments and string or character literals, as [start, end) spans, the literals plain, verbatim,
    /// interpolated or raw.
    static List<(int Start, int End)> Spans(string src)
    {
        var spans = new List<(int, int)>();
        int i = 0, n = src.Length;
        while (i < n)
        {
            if (At(src, i, "//"))
            {
                int j = src.IndexOf('\n', i);
                j = j < 0 ? n : j;
                spans.Add((i, j));
                i = j;
            }
            else if (At(src, i, "/*"))
            {
                int j = src.IndexOf("*/", i + 2, StringComparison.Ordinal);
                j = j < 0 ? n : j + 2;
                spans.Add((i, j));
                i = j;
            }
            else if (src[i] is '"' or '$' or '@' or '\'')
            {
                int j = src[i] == '\'' ? SkipChar(src, i) : SkipString(src, i);
                if (j > i + 1) spans.Add((i, j));
                i = j;
            }
            else i++;
        }
        return spans;
    }

    static bool At(string s, int i, string what) => string.CompareOrdinal(s, i, what, 0, what.Length) == 0;

    static int SkipString(string src, int i)
    {
        int n = src.Length, p = i;
        bool interpolated = false, verbatim = false;
        while (p < n && src[p] is '$' or '@')
        {
            if (src[p] == '$') interpolated = true; else verbatim = true;
            p++;
        }
        if (p >= n || src[p] != '"') return i + 1;
        int quotes = 0;
        while (p + quotes < n && src[p + quotes] == '"') quotes++;
        if (quotes >= 3)
        {
            string fence = new('"', quotes);
            int j = src.IndexOf(fence, p + quotes, StringComparison.Ordinal);
            return j < 0 ? n : j + quotes;
        }
        if (quotes == 2 && !verbatim) return p + 2; // ""
        int k = p + 1, depth = 0;
        while (k < n)
        {
            char c = src[k];
            if (depth > 0)
            {
                if (c == '"' || (c is '$' or '@' && k + 1 < n && src[k + 1] == '"')) { k = SkipString(src, k); continue; }
                if (c == '{') depth++;
                else if (c == '}') depth--;
                k++;
                continue;
            }
            if (verbatim && c == '"' && k + 1 < n && src[k + 1] == '"') { k += 2; continue; }
            if (!verbatim && c == '\\') { k += 2; continue; }
            if (c == '"') return k + 1;
            if (interpolated && c == '{')
            {
                if (k + 1 < n && src[k + 1] == '{') { k += 2; continue; }
                depth = 1;
            }
            k++;
        }
        return n;
    }

    static int SkipChar(string src, int i)
    {
        var m = Regex.Match(src.Substring(i, Math.Min(12, src.Length - i)), @"^'(\\[^']*|[^'\\])'");
        return m.Success ? i + m.Length : i + 1;
    }
}
