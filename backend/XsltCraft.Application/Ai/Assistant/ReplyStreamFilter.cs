using System.Text;
using System.Text.RegularExpressions;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>
/// Akan cevaptan düzenleme bloklarını ve "NEED:" satırlarını ayıklar; kullanıcı yalnız açıklamayı görür. Satırın türü
/// belli olana kadar bekletilir, normal metin sözcük sözcük akar. Kesin metin cevap bitince ayrıştırıcıdan gelir.
/// </summary>
internal sealed partial class ReplyStreamFilter
{
    private readonly StringBuilder _line = new();
    private bool _inBlock;
    private bool _flowing;
    private string _fence = string.Empty;
    private bool _fenceAroundBlock;

    /// <returns>Şimdi gösterilebilecek metin (boş olabilir).</returns>
    public string Push(string chunk)
    {
        var visible = new StringBuilder();
        foreach (var c in chunk)
        {
            if (c == '\r') continue;
            _line.Append(c);
            if (c == '\n') EndLine(visible);
            else if (_flowing) { visible.Append(c); _line.Clear(); }
            else if (!_inBlock && !MayBeMarker(_line)) StartFlowing(visible);
        }
        return visible.ToString();
    }

    private void StartFlowing(StringBuilder visible)
    {
        visible.Append(_fence).Append(_line);
        _fence = string.Empty;
        _line.Clear();
        _flowing = true;
    }

    private void EndLine(StringBuilder visible)
    {
        var line = _line.ToString();
        _line.Clear();
        if (_flowing) { _flowing = false; visible.Append('\n'); return; }
        if (_inBlock) { _inBlock = !BlockEndRe().IsMatch(line); return; }
        if (BlockStartRe().IsMatch(line))
        {
            _inBlock = true;
            _fenceAroundBlock |= _fence.Length > 0;
            _fence = string.Empty;
            return;
        }
        if (NeedRe().IsMatch(line)) return;
        // Bloğu saran kod çiti gösterilmez; ardından blok gelmezse normal kod örneğidir.
        if (FenceRe().IsMatch(line) && _fenceAroundBlock) { _fenceAroundBlock = false; return; }
        if (FenceRe().IsMatch(line) && _fence.Length == 0) { _fence = line; return; }
        if (string.IsNullOrWhiteSpace(line) && _fence.Length > 0) { _fence += line; return; }
        visible.Append(_fence).Append(line);
        _fence = string.Empty;
    }

    private static bool MayBeMarker(StringBuilder line)
    {
        var text = line.ToString().TrimStart();
        return text.Length == 0 || text[0] is '<' or '`' or '>' || "NEED".StartsWith(text[..Math.Min(4, text.Length)], StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^\s*<{5,9}")]
    private static partial Regex BlockStartRe();

    [GeneratedRegex(@"^\s*>{5,9}")]
    private static partial Regex BlockEndRe();

    [GeneratedRegex(@"^\s*NEED:?\s*\d")]
    private static partial Regex NeedRe();

    [GeneratedRegex(@"^\s*```")]
    private static partial Regex FenceRe();
}
