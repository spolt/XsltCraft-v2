using System.Text;
using System.Text.RegularExpressions;

namespace XsltCraft.Application.Ai.Edits;

/// <summary>
/// Model cevabını açıklama ve düzenleme bloklarına ayırır. Zayıf modellerin sık yaptığı biçim hatalarına toleranslıdır:
/// kod çiti, kopyalanmış "1065| " önekleri (uydurma "1065.1|" dahil), başlıkla aynı satırda başlayan içerik, eksik kapanış.
/// </summary>
internal static partial class EditBlockParser
{
    private enum State { Text, Search, Replace }

    /// <param name="cutOff">Cevap çıktı sınırına takılıp kesildi; kapanmamış son blok güvenilmez.</param>
    public static ParsedReply Parse(string reply, bool cutOff = false)
    {
        var text = new StringBuilder();
        var edits = new List<EditBlock>();
        var state = State.Text;
        var kind = EditKind.Replace;
        var search = new List<string>();
        var replace = new List<string>();
        int? hint = null, target = null;
        var after = false;

        foreach (var line in reply.Replace("\r\n", "\n").Split('\n'))
        {
            if (OpenRe().Match(line) is { Success: true } open)
            {
                if (state != State.Text) Close(closed: false); // kapanışı unutulmuş önceki blok
                kind = open.Groups["op"].Value.ToUpperInvariant() switch
                {
                    "DELETE" => EditKind.Delete,
                    "INSERT" => EditKind.Insert,
                    "MOVE" => EditKind.Move,
                    _ => open.Groups["all"].Success ? EditKind.ReplaceAll : EditKind.Replace,
                };
                hint = open.Groups["n"].Success ? int.Parse(open.Groups["n"].Value) : null;
                target = open.Groups["to"].Success ? int.Parse(open.Groups["to"].Value) : null;
                after = open.Groups["where"].Value.StartsWith("A", StringComparison.OrdinalIgnoreCase);
                // "INSERT BEFORE 1080" örneklerde yok ama anlamı açık.
                if (kind == EditKind.Insert && hint is null && target > 0) hint = after ? target : target - 1;
                state = kind == EditKind.Insert ? State.Replace : State.Search;
                if (open.Groups["rest"].Value.Trim().Length > 0)
                    (state == State.Search ? search : replace).Add(open.Groups["rest"].Value);
                continue;
            }
            if (state != State.Text && CloseRe().IsMatch(line)) { Close(closed: true); continue; }
            if (state == State.Search && DividerRe().IsMatch(line)) { state = State.Replace; continue; }
            switch (state)
            {
                case State.Search: search.Add(line); break;
                case State.Replace: replace.Add(line); break;
                default: text.Append(line).Append('\n'); break;
            }
        }
        var truncated = state != State.Text && cutOff;
        if (state != State.Text && !cutOff) Close(closed: false); // model kapanış satırını unuttu

        var needs = new List<(int, int)>();
        var clean = NeedRe().Replace(EmptyFenceRe().Replace(text.ToString(), string.Empty), m =>
        {
            foreach (Match r in RangeRe().Matches(m.Groups["r"].Value))
            {
                var from = int.Parse(r.Groups[1].Value);
                needs.Add((from, r.Groups[2].Success ? Math.Max(from, int.Parse(r.Groups[2].Value)) : from + 40));
            }
            return string.Empty;
        });
        return new ParsedReply(clean.Trim(), edits, needs, truncated);

        void Close(bool closed)
        {
            var unclosed = !closed && EndIsUnclear(replace);
            var (s, firstPrefix) = StripPrefixes(search);
            var (r, _) = StripPrefixes(replace);
            var noDivider = state == State.Search && kind is EditKind.Replace or EditKind.ReplaceAll;
            // Bazı modeller DELETE bloğuna da "=======" yazar; altında yeni metin varsa istenen silme değil değiştirmedir.
            if (kind == EditKind.Delete && !string.IsNullOrWhiteSpace(r)) kind = EditKind.Replace;
            if (s.Length > 0 || r.Length > 0 || hint is not null) edits.Add(new EditBlock(kind, s, r, hint ?? firstPrefix, noDivider, target, after, unclosed));
            search = []; replace = []; hint = null; state = State.Text;
        }
    }

    /// <summary>Kapanmamış blokta kod çiti içeriği bitirir; çit yoksa sondaki etiketsiz satır büyük olasılıkla açıklamadır.</summary>
    private static bool EndIsUnclear(List<string> content)
    {
        var first = content.FindIndex(l => !string.IsNullOrWhiteSpace(l) && !FenceRe().IsMatch(l));
        if (first < 0) return false;
        if (content.FindIndex(first, FenceRe().IsMatch) is >= 0 and var fence)
        {
            content.RemoveRange(fence, content.Count - fence);
            return false;
        }
        var last = content.FindLastIndex(l => !string.IsNullOrWhiteSpace(l));
        return last > first && !content[last].TrimEnd().EndsWith('>');
    }

    private static (string Text, int? FirstLine) StripPrefixes(List<string> lines)
    {
        while (lines.Count > 0 && FenceRe().IsMatch(lines[0])) lines.RemoveAt(0);
        while (lines.Count > 0 && FenceRe().IsMatch(lines[^1])) lines.RemoveAt(lines.Count - 1);
        int? first = null;
        for (var i = 0; i < lines.Count; i++)
        {
            var m = PrefixRe().Match(lines[i]);
            if (!m.Success) continue;
            first ??= int.Parse(m.Groups[1].Value);
            lines[i] = lines[i][m.Length..];
        }
        return (string.Join('\n', lines), first);
    }

    // "<<<<<<< SEARCH 3494|   <xsl:if …>": bazı modeller içeriği başlık satırına yazar.
    [GeneratedRegex(@"^\s*<{5,9}\s*(?<op>SEARCH|DELETE|INSERT|REPLACE|MOVE)\b(?:\s*AFTER)?(?<all>\s*ALL\b)?\s*(?:L|satır|line)?\s*(?<n>[0-9]{1,6})?(?:\s*[-–]\s*[0-9]{1,6})?(?:\s*(?<where>BEFORE|AFTER)\s*(?:L|satır|line)?\s*(?<to>[0-9]{1,6})(?:\s*[-–]\s*[0-9]{1,6})?)?\s*\|?(?<rest>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OpenRe();

    [GeneratedRegex(@"^\s*={5,9}\s*$")]
    private static partial Regex DividerRe();

    [GeneratedRegex(@"^\s*>{5,9}(?!>)")]
    private static partial Regex CloseRe();

    [GeneratedRegex(@"^\s*([0-9]{1,6})(?:[.+][0-9]+)?\s?\| ?")]
    private static partial Regex PrefixRe();

    [GeneratedRegex(@"^\s*```[\w-]*\s*$")]
    private static partial Regex FenceRe();

    [GeneratedRegex(@"```[\w-]*\s*\n\s*```[ \t]*\n?")]
    private static partial Regex EmptyFenceRe();

    [GeneratedRegex(@"^\W*NEED:?\W*(?<r>[0-9][0-9\s,;–\-LlSsatır]*)[`*]*\s*$", RegexOptions.Multiline)]
    private static partial Regex NeedRe();

    [GeneratedRegex(@"([0-9]{1,6})(?:\s*[-–]\s*L?([0-9]{1,6}))?")]
    private static partial Regex RangeRe();
}
