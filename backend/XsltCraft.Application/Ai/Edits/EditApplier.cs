using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Edits;

/// <summary>
/// Model bloklarını belgedeki kesin aralıklara çevirir. SEARCH metni boşluklardan bağımsız aranır; değişmeyen
/// satırlar özgün biçimiyle kalır, girinti ve satır sonu belgeden alınır. Bulunamayan ya da belirsiz blok
/// tahminle uygulanmaz, gerekçesiyle geri döner.
/// </summary>
internal sealed partial class EditApplier(XsltNodeIndex index, XsltModelView view)
{
    private const int MaxHits = 5_000;
    /// <summary>Aynı metin birden çok yerdeyse satır numarası en fazla bu kadar kayabilir.</summary>
    private const int NearLines = 3;
    /// <summary>Etiketsiz toplu değişimde bundan kısa metin ("TL") yalnız görünen yazılarda değişir, kodda değil.</summary>
    private const int MinPlainChars = 4;
    /// <summary>Boşluk ya da satır sonu bundan çok yerde birden değişiyorsa istek büyük olasılıkla bu değildir.</summary>
    private const int ManyBlanks = 4;
    private const int MaxTagChars = 4_000;
    /// <summary>Bundan uzun koşullu bölüm sayfanın iskeletidir; içine ekleme gizli kalma riski sayılmaz.</summary>
    private const int LocalConditionLines = 60;
    /// <summary>Yer tutucular açılınca eklenebilecek metin: şablonun iki katı ve bu kadar karakter.</summary>
    private const int ExpansionSlack = 2_000_000;

    private readonly DenseText _dense = DenseText.Of(index.Source);
    private readonly MoveResolver _moves = new(index);
    private readonly string _newline = index.Source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    /// <summary>Cevap bir elemanı bir blokta açıp başka blokta kapatıyor; bloklar tek tek tamamlanamaz.</summary>
    private bool _wrapsAcrossBlocks;
    private long _room;

    private sealed record Resolution(IReadOnlyList<ResolvedEdit> Edits, EditFailure? Failure = null, EditCaution? Caution = null);

    public EditPlan Resolve(IEnumerable<EditBlock> blocks)
    {
        var edits = new List<ResolvedEdit>();
        var failures = new List<EditFailure>();
        var cautions = new List<EditCaution>();
        var ordered = blocks.OrderBy(IsClosingTag).ToList();
        _wrapsAcrossBlocks = ordered.Any(b => XsltNodeIndex.Build(b.Replace).HasStrayClosing);
        _room = 2L * index.Source.Length + ExpansionSlack;
        foreach (var block in ordered)
        {
            // Bazı modeller silinecek elemanın kapanışını da ayrı blok yazar; eleman zaten siliniyorsa gereksizdir.
            if (IsClosingTag(block) && edits.Any(e => IsDeletion(e) && (block.LineHint is not { } l || (e.StartLine <= l && l <= e.EndLine)))) continue;
            if (block.NoDivider)
            {
                failures.Add(new(block, "it has no ======= line; write the old lines, then =======, then the new lines, or use DELETE to remove an element", block.LineHint));
                continue;
            }
            if (block.Unclosed)
            {
                failures.Add(new(block, "it has no closing >>>>>>> line, so it is not clear where the new text ends; write the block again and close it", block.LineHint));
                continue;
            }
            if ((_room -= view.ExpandedLength(block.Search) + view.ExpandedLength(block.Replace)) < 0)
            {
                failures.Add(new(block, "it repeats [[…]] placeholders too many times", block.LineHint));
                continue;
            }
            if (view.HasUnknownPlaceholder(block.Replace))
            {
                failures.Add(new(block, "it uses a [[…]] placeholder that is not in the template", null));
                continue;
            }
            var (found, failure, caution) = block.Kind switch
            {
                EditKind.ReplaceAll => ResolveAll(block, edits),
                EditKind.Delete => ResolveDelete(block),
                EditKind.Insert => ResolveInsert(block),
                EditKind.Move => ResolveMove(block),
                _ => ResolveReplace(block),
            };
            if (failure is not null) failures.Add(failure);
            if (caution is not null) cautions.Add(caution);
            foreach (var edit in found)
                if (!TryAdd(edits, edit))
                    failures.Add(new(block, edit.Moved || edits.Any(e => e.Moved && Overlaps(e, edit))
                        ? "one block moves an element that another block changes; DELETE the element and INSERT its new version instead"
                        : "two blocks change the same lines; merge them into one", edit.StartLine));
        }
        // Yan yana iki eleman yer değiştirdiğinde biri kendi yerine yazılmış olur.
        var kept = edits.Where(e => e.OldText != e.NewText).OrderBy(e => e.Start).ThenBy(e => e.End).ToList();
        if (!kept.Any(e => e.Moved) && kept.Where(IsInsertion).Select(HiddenBy).FirstOrDefault(c => c is not null) is { } hidden) cautions.Add(hidden);
        return new EditPlan(kept, failures, cautions);
    }

    private static bool IsClosingTag(EditBlock block) => block.Kind == EditKind.Delete && ClosingTagRe().IsMatch(block.Search);
    private static bool IsDeletion(ResolvedEdit e) => e.NewText.Length == 0;
    private static bool IsInsertion(ResolvedEdit e) => e.Start == e.End;
    private static bool Overlaps(ResolvedEdit a, ResolvedEdit b) => a.Start < b.End && a.End > b.Start;

    private static readonly EditCaution NeedlessCondition = new(
        "The new part is fixed text, but you wrapped it in a new <xsl:if>, so it may never be printed. Unless the user asked for a condition, write it without the <xsl:if>.",
        "Eklenen yazı bir koşula bağlı; yalnız o koşulu sağlayan belgelerde görünür.");

    /// <summary>Yeni bölüm başka bir alanın koşulunun içine düştüyse derlenir ama çoğu belgede görünmez.</summary>
    private EditCaution? HiddenBy(ResolvedEdit insertion)
    {
        // Belgeden değer okumayan sabit yazıyı bütünüyle saran yeni koşul: model çoğu kez başka bir alandan kopyalar.
        var added = XsltNodeIndex.Build(insertion.NewText);
        if (added.Nodes is [{ Name: "xsl:if" }, ..] && added.Nodes.Count(n => n.Parent is null) == 1 && !added.Refs.Any(r => r.Attribute == "select")) return NeedlessCondition;
        var node = index.InnermostAt(insertion.Start);
        while (node is not null && node.Name is not ("xsl:if" or "xsl:when")) node = node.Parent;
        if (node is null || node.Lines > LocalConditionLines || index.RefsOf(node).FirstOrDefault(r => r.Attribute == "test") is not { } rule) return null;
        return new(
            $"The new part after line {insertion.StartLine} is inside <{node.Name} test=\"{XsltNodeIndex.Squash(rule.Value)}\"> (lines {node.StartLine}-{node.EndLine}), so it is printed only when that is true. Unless the user wants that, insert it after line {node.EndLine} or at another line outside this element.",
            $"Eklenen bölüm {node.StartLine}. satırdaki koşula bağlı; yalnız o koşulu sağlayan belgelerde görünür.");
    }

    /// <summary>
    /// Aynı yer iki blokta: birebir tekrar ve silinen elemanın içindeki blok gereksizdir; silinen elemanın ucuna
    /// ekleme "yerine şunu koy" demektir. Kalan çakışmalar kabul edilmez.
    /// </summary>
    private bool TryAdd(List<ResolvedEdit> edits, ResolvedEdit edit)
    {
        if (edits.Contains(edit)) return true;
        if (IsInsertion(edit) && edits.FindIndex(e => IsDeletion(e) && AtEdgeOf(edit, e)) is >= 0 and var at)
        {
            edits[at] = Fill(edits[at], edit);
            return true;
        }
        if (edits.Any(e => IsDeletion(e) && !e.Moved && e.Start <= edit.Start && edit.End <= e.End && !IsInsertion(edit))) return true;
        if (IsDeletion(edit))
        {
            var inserted = edits.Where(e => IsInsertion(e) && AtEdgeOf(e, edit)).ToList();
            if (edit.Moved && edits.Any(e => !inserted.Contains(e) && Overlaps(e, edit))) return false;
            edits.RemoveAll(e => inserted.Contains(e) || (edit.Start <= e.Start && e.End <= edit.End && !IsInsertion(e)));
            edit = inserted.Aggregate(edit, Fill);
        }
        if (edits.Any(e => Overlaps(edit, e))) return false;
        edits.Add(edit);
        return true;
    }

    private bool AtEdgeOf(ResolvedEdit insertion, ResolvedEdit deletion) =>
        deletion.Start == index.LineStart(deletion.StartLine)
        && (insertion.Start == index.LineEnd(deletion.StartLine) || insertion.Start == index.LineEnd(deletion.EndLine));

    private ResolvedEdit Fill(ResolvedEdit deletion, ResolvedEdit insertion) =>
        deletion with { NewText = deletion.NewText + insertion.NewText.TrimStart('\r', '\n') + (deletion.OldText.EndsWith('\n') ? _newline : string.Empty) };

    private Resolution ResolveReplace(EditBlock block)
    {
        var search = view.Expand(block.Search);
        var needle = DenseText.Of(search).Text;
        if (needle.Length < 3) return Fail(block, "the SEARCH part is empty");
        var hits = Find(needle).Where(h => !view.IsInsideElided(h.Start, h.End)).ToList();
        if (hits.Count == 0)
        {
            // Uzun bir elemanı silerken aradaki satırlar atlanmış olabilir: açılış ve kapanışı tutuyorsa eleman bellidir.
            return string.IsNullOrWhiteSpace(block.Replace) && IsWholeElement(search)
                ? ResolveDelete(block with { Kind = EditKind.Delete })
                : Fail(block, "the SEARCH text is not in the template exactly as written");
        }
        if (!TryClosest(hits, h => index.LineOf(h.Start), block.LineHint, out var hit)) return Ambiguous(block, hits.Count);
        return Done(Build(hit.Start, hit.End, Close(Clean(view.Expand(block.Replace), search), search), search));
    }

    /// <summary>Aynı metnin geçtiği bütün yerler ("tüm TL yazılarını ₺ yap").</summary>
    private Resolution ResolveAll(EditBlock block, List<ResolvedEdit> edits)
    {
        var search = view.Expand(block.Search);
        var needle = DenseText.Of(search).Text;
        var plain = !search.Contains('<') && !search.Contains('>');
        var hits = needle.Length < 2 ? [] : Find(needle).Where(h => !view.IsInsideElided(h.Start, h.End) && (!plain || IsWholeWord(h, needle.Length))).ToList();
        if (hits.Count == 0) return Fail(block, "the text to replace is not in the template exactly as written");

        // " TL" ile "TL" ayrı yazımlardır: birebir geçen yer varsa yalnız onlar değişir.
        var exact = search.Trim();
        if (hits.Any(IsExact)) hits.RemoveAll(h => !IsExact(h));
        if (plain && hits.Any(h => !IsCompared(h))) hits.RemoveAll(IsCompared);
        if ((_room -= (long)hits.Count * view.ExpandedLength(block.Replace)) < 0) return Fail(block, "the new text is too long to repeat at every place");
        var replace = Clean(view.Expand(block.Replace), search);
        // "TL" → " TL": etiketsiz metinde baştaki ve sondaki boşluk isteğin kendisidir.
        var spaced = plain && search.Length == exact.Length;
        if (!spaced) replace = Close(replace, search);
        // Başka bloğun zaten değiştirdiği yer atlanır; hepsi değişmişse blok gereksizdir, hata değildir.
        return new([.. hits.Where(h => !edits.Any(e => h.Start < e.End && h.End > e.Start)).Select(h => Build(h.Start, h.End, replace, search, spaced)).OfType<ResolvedEdit>()],
            Caution: hits.Count >= ManyBlanks && BlankRe().IsMatch(search) ? BlanksOf(hits.Count) : null);

        bool IsExact((int Start, int End) h) => string.CompareOrdinal(index.Source, h.Start, exact, 0, Math.Max(exact.Length, h.End - h.Start)) == 0;
    }

    private static EditCaution BlanksOf(int count) => new(
        $"That REPLACE ALL changes {count} places which only print blank space or a line break; most of them have nothing to do with the request. Edit the lines the request is about.",
        $"Bu öneri şablonda {count} yerdeki boşlukları ya da satır sonlarını değiştiriyor. Uygulamadan önce farkı inceleyin.");

    /// <summary>Etiketsiz metin sözcüğün ortasında ("TL" ⊂ "HTML") ya da kısaysa kod içinde değiştirilmez.</summary>
    private bool IsWholeWord((int Start, int End) hit, int length)
    {
        var s = index.Source;
        if (hit.Start > 0 && char.IsLetterOrDigit(s[hit.Start - 1]) && char.IsLetterOrDigit(s[hit.Start])) return false;
        if (hit.End < s.Length && char.IsLetterOrDigit(s[hit.End]) && char.IsLetterOrDigit(s[hit.End - 1])) return false;
        if (length >= MinPlainChars) return true;
        var bracket = s.AsSpan(0, hit.Start).LastIndexOfAny('<', '>');
        return bracket >= 0 && s[bracket] == '>' && index.InnermostAt(hit.Start)?.Name is not ("script" or "style");
    }

    /// <summary>Yazı bir koşulda karşılaştırılıyor ("… = 'IADE'"); belgede öyle yazdığı için ekrandaki adla birlikte değişmez.</summary>
    private bool IsCompared((int Start, int End) hit)
    {
        var tag = index.Source.LastIndexOf('<', Math.Max(0, hit.Start - 1));
        if (tag < 0 || hit.Start - tag > MaxTagChars || ExpressionRe().Match(index.Source[tag..hit.Start]) is not { Success: true } m) return false;
        var before = m.Groups["x"].Value.Split('\'');
        return before.Length % 2 == 0 && (m.Groups["a"].Value == "test" || before[^2].TrimEnd().EndsWith('='));
    }

    private Resolution ResolveDelete(EditBlock block)
    {
        if (FindElement(block, out var failure) is not { } node) return new([], failure);

        // Model tek açılış satırı yerine kardeş elemanların tamamını yazdıysa hepsi silinir (ardışık olmasalar da).
        var siblings = WrittenSiblings(view.Expand(block.Search), node);
        if (siblings.Count > 1) return new([.. siblings.Select(n => Build(n.Start, n.End, string.Empty)).OfType<ResolvedEdit>()]);

        if (!IsWrittenAs(node, block)) return Misread(block, node);
        node = WithCondition(node);
        return Done(Build(node.Start, node.End, string.Empty));
    }

    /// <summary>Eleman yerinden alınır, hedef satırın önüne (ya da arkasına) aynen yazılır; yalnız girintisi hedefe uyar.</summary>
    private Resolution ResolveMove(EditBlock block)
    {
        if (FindElement(block, out var failure) is not { } named) return new([], failure);
        if (!IsWrittenAs(named, block)) return Misread(block, named);
        var (plan, problem) = _moves.Resolve(named, block.Target, block.AfterTarget);
        if (plan is null) return new([], new(block, problem, block.Target ?? block.LineHint));

        var (node, above) = (plan.Node, plan.AfterLine);
        var (firstLine, lastLine) = (node.StartLine, index.LineOf(node.End - 1));
        if (above >= firstLine - 1 && above <= lastLine) return Done(null);
        var at = above == 0 ? 0 : index.LineEnd(above);
        var (indent, anchor) = (LineLayout.IndentOf(index.Line(firstLine)), index.Line(plan.AnchorLine));
        var newIndent = LineLayout.IndentOf(anchor) + (ClosingTagRe().IsMatch(anchor) ? LineLayout.UnitOf([anchor]) : string.Empty);
        var text = index.Source[index.LineStart(firstLine)..index.LineEnd(lastLine)].Split('\n')
            .Select(l => l.TrimEnd('\r')).Select(l => l.StartsWith(indent, StringComparison.Ordinal) ? newIndent + l[indent.Length..] : l);
        return new([new ResolvedEdit(at, at, Math.Max(1, above), Math.Max(1, above), string.Empty, _newline + string.Join(_newline, text)), Build(node.Start, node.End, string.Empty)! with { Moved = true }], Caution: plan.Caution);
    }

    /// <summary>Eleman açılış satırından tanınır.</summary>
    private XsltNode? FindElement(EditBlock block, out EditFailure? failure)
    {
        failure = null;
        var echo = DenseText.Of(view.Expand(block.Search)).Text;
        var candidates = index.Nodes.Where(n => echo.Length < 3 ? n.StartLine == block.LineHint : OpensWith(n, echo)).ToList();
        if (candidates.Count == 0)
        {
            failure = new(block, "no element opens with that line", block.LineHint);
            return null;
        }
        // Blok yalnız açılışı değil içeriği de yazdıysa içerik ayırt eder.
        if (candidates.Count > 1 && candidates.Where(n => ReadsLike(n, echo)).ToList() is { Count: > 0 } same) candidates = same;
        // Yalnız satır numarası verildiyse o satırda açılan en dıştaki eleman kastedilir.
        if (echo.Length < 3) candidates = [candidates[0]];
        if (TryClosest(candidates, n => n.StartLine, block.LineHint, out var node)) return node;
        failure = Ambiguous(block, candidates.Count).Failure;
        return null;
    }

    /// <summary>Blokta yazılan her satır elemanın içinde de var mı? Yoksa model başka bir elemanı kastediyordur.</summary>
    private bool IsWrittenAs(XsltNode node, EditBlock block)
    {
        var lines = view.Expand(block.Search).Split('\n').Where(l => !l.Contains('…') && !l.Contains("...", StringComparison.Ordinal) && !ClosingTagRe().IsMatch(l)).Select(Dense).Where(l => l.Length > 0).ToList();
        if (lines.Count < 2 && lines.All(l => l.Length <= node.TagEnd - node.Start)) return true;
        var text = Dense(index.Source[node.Start..node.End]);
        return lines.All(l => text.Contains(l, StringComparison.Ordinal));
    }

    private static Resolution Misread(EditBlock block, XsltNode node) => new([], new(block,
        "the element that opens there does not contain all the lines you wrote; check the line number and write only the opening line of the element", node.StartLine));

    /// <summary>Yalnız bu elemanı saran koşul elemanla birlikte gider; geride boş xsl:if ya da dalsız (geçersiz) xsl:choose kalmaz.</summary>
    private XsltNode WithCondition(XsltNode node)
    {
        while (node.Parent is { } parent && (parent.Name == "xsl:if" ? index.WrapsOnly(parent, node) : IsOnlyBranch(parent, node))) node = parent;
        return node;
    }

    private bool IsOnlyBranch(XsltNode choose, XsltNode when) =>
        choose.Name == "xsl:choose" && when.Name == "xsl:when"
        && choose.Children.All(c => ReferenceEquals(c, when) || (c.Name == "xsl:otherwise" && index.IsEmpty(c)));

    private bool OpensWith(XsltNode node, string echo)
    {
        var tag = DenseText.Of(index.Source[node.Start..node.TagEnd]).Text;
        return echo.StartsWith(tag, StringComparison.Ordinal) || tag.StartsWith(echo, StringComparison.Ordinal);
    }

    private bool ReadsLike(XsltNode node, string echo) =>
        node.Chars >= echo.Length
        && Dense(index.Source[node.Start..Math.Min(node.End, node.Start + 8 * echo.Length + 1_000)]).StartsWith(echo, StringComparison.Ordinal);

    private List<XsltNode> WrittenSiblings(string search, XsltNode first)
    {
        if (first.Parent is not { } parent) return [];
        var written = XsltNodeIndex.Build(search).Nodes.Where(n => n.Parent is null).Select(n => Dense(search[n.Start..n.End])).ToList();
        if (written.Count < 2) return [];
        // Sırayla aranır: aynı görünen kardeşlerden (boş satırlar) yazılanların yanındaki alınır.
        var found = new List<XsltNode>();
        foreach (var child in parent.Children.SkipWhile(c => !ReferenceEquals(c, first)))
            if (found.Count < written.Count && Dense(index.Source[child.Start..child.End]) == written[found.Count]) found.Add(child);
        return found.Count == written.Count ? found : [];
    }

    /// <summary>Metin tek ve kapanmış bir eleman mı?</summary>
    private static bool IsWholeElement(string search)
    {
        var text = search.Trim();
        return XsltNodeIndex.Build(text).Nodes.FirstOrDefault() is { Start: 0 } root && root.End == text.Length && text.EndsWith($"</{root.Name}>", StringComparison.Ordinal);
    }

    private Resolution ResolveInsert(EditBlock block)
    {
        if (block.LineHint is not { } line || line > index.LineCount) return Fail(block, "INSERT AFTER needs a valid line number");
        var content = Close(Clean(view.Expand(block.Replace), string.Empty), string.Empty);
        if (string.IsNullOrWhiteSpace(content)) return Fail(block, "nothing to insert");

        if (line == 0)
        {
            var top = index.Source.StartsWith('\uFEFF') ? 1 : 0;
            return Done(new ResolvedEdit(top, top, 1, 1, string.Empty, string.Join(_newline, LineLayout.Lines(content)) + _newline));
        }
        if (index.IsLongLine(line)) return Fail(block, "that line holds many elements; use SEARCH with the neighbouring element instead of INSERT AFTER");
        var anchor = index.Line(line);
        var unit = LineLayout.UnitOf([anchor]);
        var opens = index.Nodes.Any(n => n.StartLine == line && n.EndLine > line && index.LineOf(n.TagEnd - 1) == line);
        var placed = LineLayout.Place(LineLayout.Lines(content), LineLayout.IndentOf(anchor) + (opens ? unit : string.Empty), unit);
        var at = index.LineEnd(line);
        return Done(new ResolvedEdit(at, at, line, line, string.Empty, _newline + string.Join(_newline, placed)));
    }

    private List<(int Start, int End)> Find(string needle)
    {
        var hits = new List<(int, int)>();
        for (var at = _dense.Text.IndexOf(needle, StringComparison.Ordinal); at >= 0 && hits.Count < MaxHits; at = _dense.Text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
            hits.Add(_dense.SpanOf(at, needle.Length));
        return hits;
    }

    /// <summary>
    /// Tek aday doğrudan alınır. Birden çoksa satır numarası ayırt etmelidir: aday numaraya diğerlerinden yakın ve
    /// ya dibinde ya da belirgin farkla önde olmalı; aksi hâlde yanlış yeri değiştirmektense modele sorulur.
    /// </summary>
    private static bool TryClosest<T>(List<T> items, Func<T, int> lineOf, int? hint, out T closest)
    {
        closest = items[0];
        if (items.Count == 1) return true;
        if (hint is not { } line) return false;
        var ranked = items.Select(x => (Item: x, Distance: Math.Abs(lineOf(x) - line))).OrderBy(x => x.Distance).Take(2).ToList();
        closest = ranked[0].Item;
        var (first, second) = (ranked[0].Distance, ranked[1].Distance);
        return first < second && (first <= NearLines || first * 3 <= second);
    }

    /// <param name="search">Modelin aradığı metin; yeni metinde aynen duran satırları özgün biçimiyle kalır.</param>
    /// <param name="spaced">Satır içi metnin baştaki ve sondaki boşluğu korunur.</param>
    private ResolvedEdit? Build(int start, int end, string replace, string search = "", bool spaced = false)
    {
        var source = index.Source;
        var firstLine = index.LineOf(start);
        var lastLine = index.LineOf(end - 1);
        var newLines = LineLayout.Lines(replace);
        // Blok satır başından satır sonuna uzanıyorsa bütün satırlar değiştirilir; silmede boş satır kalmaz.
        var wholeLines = index.IsBlank(index.LineStart(firstLine), start) && index.IsBlank(end, index.LineEnd(lastLine));
        if (!wholeLines)
        {
            var inline = spaced ? replace.Trim('\r', '\n') : string.Join(_newline, newLines).Trim();
            return source[start..end] == inline ? null : new ResolvedEdit(start, end, firstLine, lastLine, source[start..end], inline);
        }

        start = index.LineStart(firstLine);
        if (newLines.All(l => l.Length == 0))
        {
            var next = lastLine < index.LineCount ? index.LineStart(lastLine + 1) : index.LineEnd(lastLine);
            return new ResolvedEdit(start, next, firstLine, lastLine, source[start..next], string.Empty);
        }

        end = index.LineEnd(lastLine);
        var old = source[start..end];
        var text = string.Join(_newline, LineLayout.Merge([.. old.Split('\n').Select(l => l.TrimEnd('\r'))], newLines, search.Split('\n').Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal)));
        return text == old ? null : new ResolvedEdit(start, end, firstLine, lastLine, old, text);
    }

    /// <summary>Çıktıya açıklama yorumu yazılmaz; modelin eklediği yorumlar atılır, belgede zaten olanlar kalır.</summary>
    private static string Clean(string replace, string search) =>
        CommentRe().Replace(replace, m => search.Contains(m.Value.Trim(), StringComparison.Ordinal) ? m.Value : string.Empty);

    /// <summary>
    /// Tam bir parçanın yerine yazılan da tam olmalıdır: modelin sonda kapatmayı unuttuğu etiketler ("&lt;span …&gt;" + eski
    /// satır) kapatılır. Kapanması gerekmeyen HTML etiketleri (br, img) nerede bittiği bilinmediği için modele sorulur.
    /// </summary>
    private string Close(string replace, string search)
    {
        if (_wrapsAcrossBlocks || XsltNodeIndex.Build(search) is not { HasStrayClosing: false, Unclosed.Count: 0 }) return replace;
        var written = XsltNodeIndex.Build(replace);
        if (written.HasStrayClosing || written.Unclosed.Any(n => n.Name is "br" or "hr" or "img" or "input" or "col")) return replace;
        var text = replace.TrimEnd();
        var ownLine = text.Contains('\n');
        return written.Unclosed.Aggregate(text, (s, n) => s + (ownLine ? "\n" + LineLayout.IndentOf(written.Line(n.StartLine)) : string.Empty) + $"</{n.Name}>");
    }

    private static string Dense(string s) => DenseText.Of(s).Text;
    private static Resolution Done(ResolvedEdit? edit) => new(edit is null ? [] : [edit]);
    private static Resolution Fail(EditBlock block, string reason) => new([], new(block, reason, block.LineHint));
    private static Resolution Ambiguous(EditBlock block, int count) =>
        Fail(block, $"that text occurs {count} times and the line number does not single one out; copy the exact line number, or add a neighbouring line that makes it unique");

    [GeneratedRegex(@"[ \t]*<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRe();

    /// <summary>Özniteliksiz etiketler ve boşluklar: &lt;br/&gt;, &lt;xsl:text&gt;&amp;#160;&lt;/xsl:text&gt;.</summary>
    [GeneratedRegex(@"^(?:\s|</?[\w:.-]+\s*/?>|&(?:nbsp|#160|#xA0|#32|#10|#13|#9);)*$", RegexOptions.IgnoreCase)]
    private static partial Regex BlankRe();

    [GeneratedRegex(@"\b(?<a>test|select|match|use)\s*=\s*""(?<x>[^""]*)$")]
    private static partial Regex ExpressionRe();

    [GeneratedRegex(@"^\s*</[\w:.-]+>\s*$")]
    private static partial Regex ClosingTagRe();
}
