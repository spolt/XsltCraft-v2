using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Tests.Ai.Edits;

/// <summary>
/// Model bloklarının şablona yerleştirilmesi. Ortak kural: yer kesin değilse hiçbir şey değişmez, gerekçe döner;
/// değişen yer dışında dosyanın tek baytı oynamaz.
/// </summary>
public class EditApplierTests
{
    private static readonly string Base64 = string.Concat(Enumerable.Repeat("iVBORw0KGgoTLAAA", 40));

    private static readonly string Template = $"""
        <xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
            <xsl:template match="/">
                <html>
                    <img src="data:image/png;base64,{Base64}"/>
                    <!-- mevcut yorum -->
                    <table>
                        <xsl:if test="$telefon">
                            <tr>
                                <td><b>Telefon</b></td>
                                <td>TL</td>
                            </tr>
                        </xsl:if>
                        <tr>
                            <td><b>Faks</b></td>
                            <td>TL</td>
                        </tr>
                        <tr>
                            <td><b>Banka</b></td>
                            <td class="TL">HTML TL</td>
                        </tr>
                    </table>
                </html>
            </xsl:template>
        </xsl:stylesheet>
        """.Replace("\r\n", "\n");

    private static (EditPlan Plan, string Result) Apply(string reply, string? template = null)
    {
        var index = XsltNodeIndex.Build(template ?? Template);
        var plan = new EditApplier(index, new XsltModelView(index)).Resolve(EditBlockParser.Parse(reply).Edits);
        return (plan, plan.ApplyTo(index.Source));
    }

    private static int LineOf(string text) => Template[..Template.IndexOf(text, StringComparison.Ordinal)].Count(c => c == '\n') + 1;

    [Fact]
    public void Replace_IgnoresModelIndentation_KeepsFileIndentationAndCrLf()
    {
        var crlf = Template.Replace("\n", "\r\n");

        var (plan, result) = Apply("<<<<<<< SEARCH\n<td><b>Banka</b></td>\n=======\n<td><b>Hesap</b></td>\n>>>>>>> REPLACE", crlf);

        Assert.Empty(plan.Failures);
        Assert.Equal(crlf.Replace("<b>Banka</b>", "<b>Hesap</b>"), result);
    }

    [Fact]
    public void Replace_TextInManyPlaces_WithoutLine_ChangesNothing()
    {
        var (plan, _) = Apply("<<<<<<< SEARCH\n<td>TL</td>\n=======\n<td>₺</td>\n>>>>>>> REPLACE");

        Assert.Empty(plan.Edits);
        Assert.Contains("occurs 2 times", Assert.Single(plan.Failures).Reason);
    }

    [Fact]
    public void Replace_TextInManyPlaces_ExactLinePicksTheRightOne()
    {
        var fax = LineOf("Faks") + 1;

        var (plan, result) = Apply($"<<<<<<< SEARCH {fax}\n<td>TL</td>\n=======\n<td>₺</td>\n>>>>>>> REPLACE");

        Assert.Equal(fax, Assert.Single(plan.Edits).StartLine);
        Assert.Contains("<td><b>Telefon</b></td>\n                        <td>TL</td>", result);
    }

    [Fact]
    public void Delete_RemovesWholeElement_WithTheConditionWrappingOnlyIt()
    {
        // Bazı modeller kapanış etiketini de ayrı blok yazar; ikinci blok hata sayılmaz.
        var (plan, result) = Apply($"<<<<<<< DELETE {LineOf("Telefon") - 1}\n<tr>\n>>>>>>> END\n<<<<<<< DELETE {LineOf("Telefon") + 2}\n</tr>\n>>>>>>> END");

        Assert.Empty(plan.Failures);
        Assert.DoesNotContain("Telefon", result);
        Assert.DoesNotContain("xsl:if", result);
        Assert.Contains("<table>\n                <tr>\n                    <td><b>Faks</b></td>", result);
    }

    /// <summary>Tek dalı silinen xsl:choose derlenmez; öbür dal boşsa birlikte gider, doluysa karar modele kalır.</summary>
    [Theory]
    [InlineData("<xsl:otherwise>\n</xsl:otherwise>", true)]
    [InlineData("<xsl:otherwise/>", true)]
    [InlineData("", true)]
    [InlineData("<xsl:otherwise>Yok</xsl:otherwise>", false)]
    [InlineData("<xsl:when test=\"$b\">B</xsl:when>", false)]
    public void Delete_OnlyBranchOfAChoice_TakesTheEmptyChoiceWithIt(string other, bool whole)
    {
        var (plan, result) = Apply("<<<<<<< DELETE 3\n<xsl:when test=\"$a\">\n>>>>>>> END", $"<div>\n<xsl:choose>\n<xsl:when test=\"$a\">\nA\n</xsl:when>\n{other}\n</xsl:choose>\n</div>");

        Assert.Empty(plan.Failures);
        Assert.DoesNotContain("$a", result);
        Assert.Equal(whole, !result.Contains("xsl:choose"));
    }

    [Theory]
    [InlineData("<b>Faks</b>", "<span class=\"x\">\n <b>Faks</b>", "<b>Faks</b>\n</span>")]
    [InlineData("<b>Faks</b>", "<span class=\"x\"><b>Faks</b>", "<span class=\"x\"><b>Faks</b></span>")]
    [InlineData("<b>Faks</b>", "<i><b>Faks</i>", "<i><b>Faks</i>")]
    [InlineData("<b>Faks</b>", "<b>Faks</b><br>", "<b>Faks</b><br>")]
    [InlineData("<td><b>Faks</b>", "<td class=\"x\"><b>Faks</b>", "<td class=\"x\"><b>Faks</b></td>\n<td>TL</td>")]
    public void ForgottenClosingTag_IsAddedOnlyWhenItsPlaceIsCertain(string search, string replace, string expected)
    {
        var (plan, result) = Apply($"<<<<<<< SEARCH\n{search}\n=======\n{replace}\n>>>>>>> REPLACE");

        Assert.Empty(plan.Failures);
        Assert.Contains(string.Concat(expected.Where(c => !char.IsWhiteSpace(c))), string.Concat(result.Where(c => !char.IsWhiteSpace(c))));
    }

    [Fact]
    public void WrapperWrittenInTwoBlocks_IsNotClosedTwice()
    {
        var (_, result) = Apply("<<<<<<< SEARCH\n<td><b>Faks</b></td>\n=======\n<i><td><b>Faks</b></td>\n>>>>>>> REPLACE\n<<<<<<< SEARCH\n<td><b>Banka</b></td>\n=======\n<td><b>Banka</b></td></i>\n>>>>>>> REPLACE");

        Assert.Equal(1, result.Split("</i>").Length - 1);
    }

    [Fact]
    public void LongSearchWithSkippedLines_AndEmptyReplacement_DeletesTheElement()
    {
        var (plan, result) = Apply($"<<<<<<< SEARCH {LineOf("$telefon")}\n<xsl:if test=\"$telefon\">\n…\n</xsl:if>\n=======\n>>>>>>> REPLACE");

        Assert.Empty(plan.Failures);
        Assert.DoesNotContain("Telefon", result);
        Assert.Contains("Faks", result);
    }

    [Fact]
    public void ReplaceAll_ShortText_ChangesOnlyPrintedText()
    {
        var (plan, result) = Apply("<<<<<<< REPLACE ALL\nTL\n=======\n₺\n>>>>>>> END");

        Assert.Equal(3, plan.Edits.Count);
        Assert.Contains("<td class=\"TL\">HTML ₺</td>", result);
        Assert.Contains(Base64, result);
    }

    [Theory]
    [InlineData("<xsl:text>&#160;</xsl:text>", true)]
    [InlineData("<br/>", true)]
    [InlineData("<b>Not</b>", false)]
    public void ReplaceAll_OfBlankText_IsQuestioned(string search, bool questioned)
    {
        var source = "<div>" + string.Concat(Enumerable.Repeat($"\n  <p>{search}</p>", 5)) + "\n</div>";
        var index = XsltNodeIndex.Build(source);

        var plan = new EditApplier(index, new XsltModelView(index)).Resolve(EditBlockParser.Parse($"<<<<<<< REPLACE ALL\n{search}\n=======\n>>>>>>> END").Edits);

        Assert.Equal(5, plan.Edits.Count);
        Assert.Equal(questioned, plan.Cautions.Count == 1);
    }

    [Fact]
    public void DeleteThenInsertAtTheSamePlace_IsOneReplacement()
    {
        var row = LineOf("Faks") - 1;

        var (plan, result) = Apply($"<<<<<<< DELETE {row}\n<tr>\n>>>>>>> END\n<<<<<<< INSERT AFTER {row + 3}\n<tr>\n <td>Yeni</td>\n</tr>\n>>>>>>> END");

        Assert.Empty(plan.Failures);
        Assert.Single(plan.Edits);
        Assert.DoesNotContain("Faks", result);
        Assert.Contains("        <tr>\n                    <td>Yeni</td>\n                </tr>\n", result);
    }

    /// <summary>Üç satırın sırası değişir, içeriklerinin tek baytı değişmez; Telefon'u saran koşul onunla gider.</summary>
    [Theory]
    [InlineData("Banka Faks Telefon", "MOVE {Telefon} BEFORE {Banka}", "MOVE {Banka} BEFORE {Telefon}")]
    [InlineData("Faks Telefon Banka", "MOVE {Telefon} BEFORE {Faks}", "MOVE {Faks} BEFORE {Telefon}")]
    [InlineData("Banka Telefon Faks", "MOVE {Banka} BEFORE {Telefon}")]
    [InlineData("Faks Banka Telefon", "MOVE {Telefon} AFTER {Banka}")]
    public void Move_ReordersRows_WithoutChangingThem(string expected, params string[] moves)
    {
        var crlf = Template.Replace("\n", "\r\n");
        var rows = new Dictionary<string, string>
        {
            ["Telefon"] = Between(crlf, "                <xsl:if", "</xsl:if>\r\n"),
            ["Faks"] = Row(crlf, "Faks"),
            ["Banka"] = Row(crlf, "Banka"),
        };
        var reply = string.Concat(moves.Select(m =>
            $"<<<<<<< {rows.Keys.Aggregate(m, (t, name) => t.Replace($"{{{name}}}", $"{LineOf(name) - 1}"))}\n<tr>\n>>>>>>> END\n"));

        var (plan, result) = Apply(reply, crlf);

        Assert.Empty(plan.Failures);
        Assert.Equal(crlf.Replace(rows["Telefon"] + rows["Faks"] + rows["Banka"], string.Concat(expected.Split(' ').Select(name => rows[name]))), result);

        static string Between(string text, string from, string to)
        {
            var start = text.IndexOf(from, StringComparison.Ordinal);
            return text[start..(text.IndexOf(to, start, StringComparison.Ordinal) + to.Length)];
        }
        static string Row(string text, string label) =>
            Between(text[text.LastIndexOf("                <tr>", text.IndexOf(label, StringComparison.Ordinal), StringComparison.Ordinal)..], "                <tr>", "</tr>\r\n");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MoveAndChangeOfTheSameElement_IsSentBack_NotHalfApplied(bool moveFirst)
    {
        var move = $"<<<<<<< MOVE {LineOf("Banka") - 1} BEFORE {LineOf("Faks") - 1}\n<tr>\n>>>>>>> END\n";
        const string change = "<<<<<<< SEARCH\n<td><b>Banka</b></td>\n=======\n<td><b>Hesap</b></td>\n>>>>>>> REPLACE\n";

        var (plan, _) = Apply(moveFirst ? move + change : change + move);

        Assert.Contains("DELETE the element and INSERT", Assert.Single(plan.Failures).Reason);
    }

    [Fact]
    public void InsertAfterZero_GoesAboveTheFirstLine()
    {
        const string declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";

        var (_, result) = Apply($"<<<<<<< INSERT AFTER 0\n{declaration}\n>>>>>>> END");

        Assert.Equal($"{declaration}\n{Template}", result);
    }

    [Fact]
    public void ModelComments_AreDropped_ExistingOnesStay()
    {
        var (_, result) = Apply("<<<<<<< SEARCH\n<!-- mevcut yorum -->\n<table>\n=======\n<!-- mevcut yorum -->\n<!-- kenarlık eklendi -->\n<table border=\"1\">\n>>>>>>> REPLACE");

        Assert.Contains("<!-- mevcut yorum -->", result);
        Assert.Contains("<table border=\"1\">", result);
        Assert.DoesNotContain("kenarlık", result);
    }

    [Fact]
    public void ImagePlaceholder_RoundTrips_InventedOneIsRejected()
    {
        const string search = "<<<<<<< SEARCH\n<img src=\"data:image/png;base64,[[GORSEL_1]]\"/>\n=======\n";

        var (_, result) = Apply(search + "<img width=\"200\" src=\"data:image/png;base64,[[GORSEL_1]]\"/>\n>>>>>>> REPLACE");
        Assert.Contains($"<img width=\"200\" src=\"data:image/png;base64,{Base64}\"/>", result);

        var (plan, _) = Apply(search + "<img src=\"data:image/png;base64,[[GORSEL_7]]\"/>\n>>>>>>> REPLACE");
        Assert.Empty(plan.Edits);
        Assert.Single(plan.Failures);
    }

    [Fact]
    public void ReplaceWithoutDivider_IsNotTakenAsDeletion()
    {
        var (plan, _) = Apply("<<<<<<< SEARCH\n<td><b>Banka</b></td>\n>>>>>>> REPLACE");

        Assert.Empty(plan.Edits);
        Assert.Single(plan.Failures);
    }

    [Theory]
    [InlineData("<<<<<<< DELETE {0}\n<tr>\n<td><b>Banka</b></td>\n</tr>\n>>>>>>> END")]
    [InlineData("<<<<<<< SEARCH {0}\n<tr>\n<td><b>Banka</b></td>\n</tr>\n=======\n>>>>>>> REPLACE")]
    public void Delete_WhenTheLinePointsAtAnotherRow_RemovesNothing(string reply)
    {
        var (plan, result) = Apply(string.Format(reply, LineOf("Faks") - 1));

        Assert.Equal(Template, result);
        Assert.Contains("does not contain all the lines", Assert.Single(plan.Failures).Reason);
    }

    [Fact]
    public void Delete_SiblingsThatLookAlike_TakesTheOnesNextToTheFirst()
    {
        const string rows = "<table>\n<tr><td/></tr>\n<tr><td>A</td></tr>\n<tr><td>B</td></tr>\n<tr><td/></tr>\n</table>";

        var (_, result) = Apply("<<<<<<< DELETE 4\n<tr><td>B</td></tr>\n<tr><td/></tr>\n>>>>>>> END", rows);

        Assert.Equal("<table>\n<tr><td/></tr>\n<tr><td>A</td></tr>\n</table>", result);
    }

    [Fact]
    public void Replace_ThatOnlyAddsASpace_IsApplied()
    {
        const string source = "<td>\n    <b>MüşteriNo</b>\n</td>";

        Assert.Equal(source.Replace("MüşteriNo", "Müşteri No"), Apply("<<<<<<< SEARCH 2\n<b>MüşteriNo</b>\n=======\n<b>Müşteri No</b>\n>>>>>>> REPLACE", source).Result);
        Assert.Equal(source.Replace("MüşteriNo", " MüşteriNo"), Apply("<<<<<<< REPLACE ALL\nMüşteriNo\n=======\n MüşteriNo\n>>>>>>> REPLACE", source).Result);
    }

    [Fact]
    public void ReplaceAll_KeepsTheValueAConditionComparesWith()
    {
        const string source = "<xsl:if test=\"$tip = 'IADE'\">\n<b>IADE</b>\n<xsl:value-of select=\"concat('IADE ', $no)\"/>\n</xsl:if>";

        var (_, result) = Apply("<<<<<<< REPLACE ALL\nIADE\n=======\nDÖNÜŞ\n>>>>>>> REPLACE", source);

        Assert.Equal("<xsl:if test=\"$tip = 'IADE'\">\n<b>DÖNÜŞ</b>\n<xsl:value-of select=\"concat('DÖNÜŞ ', $no)\"/>\n</xsl:if>", result);
    }

    [Fact]
    public void Insert_IntoAnotherFieldsCondition_IsQuestioned()
    {
        const string row = "\n<tr>\n<td>Yeni</td>\n</tr>\n>>>>>>> END";

        Assert.Contains("$telefon", Assert.Single(Apply($"<<<<<<< INSERT AFTER {LineOf("Telefon") + 2}{row}").Plan.Cautions).ForModel);
        Assert.Empty(Apply($"<<<<<<< INSERT AFTER {LineOf("Faks") + 2}{row}").Plan.Cautions);
        Assert.Contains("fixed text", Assert.Single(Apply($"<<<<<<< INSERT AFTER {LineOf("Faks") + 2}\n<xsl:if test=\"$x\">\n<tr><td>Yeni</td></tr>\n</xsl:if>\n>>>>>>> END").Plan.Cautions).ForModel);
    }

    [Fact]
    public void InsertAtTheTop_WithAChangeOnTheFirstLine_DoesNotThrow()
    {
        var (_, result) = Apply("<<<<<<< SEARCH 1\n<a>\n=======\n<b>\n>>>>>>> REPLACE\n<<<<<<< INSERT AFTER 0\n<?xml version=\"1.0\"?>\n>>>>>>> END", "<a>\nx");

        Assert.Equal("<?xml version=\"1.0\"?>\n<b>\nx", result);
    }

    [Fact]
    public void RepeatedImagePlaceholder_IsNotExpandedWithoutLimit()
    {
        var source = $"<div>\n<img src=\"data:image/png;base64,{string.Concat(Enumerable.Repeat(Base64, 400))}\"/>\n{string.Concat(Enumerable.Repeat("<b>Banka</b>\n", 400))}</div>";
        var index = XsltNodeIndex.Build(source);
        var token = System.Text.RegularExpressions.Regex.Match(new XsltModelView(index).Shorten(), @"\[\[.+?\]\]").Value;

        var (plan, _) = Apply($"<<<<<<< REPLACE ALL\nBanka\n=======\n{token}\n>>>>>>> REPLACE", source);

        Assert.NotEmpty(token);
        Assert.Empty(plan.Edits);
        Assert.Single(plan.Failures);
    }

    [Fact]
    public void ImageWrappedOverManyLines_IsEditedWithoutAQuadraticTable()
    {
        var lines = Enumerable.Range(0, 20_000).Select(i => $"{i:D6}QUJDREVG").ToList();
        List<string> old = ["<img width=\"1\" src=\"", .. lines, "\"/>"], changed = ["<img width=\"2\" src=\"", .. lines, "\"/>"];
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(changed, LineLayout.Merge(old, changed, new HashSet<string>()));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 100_000_000);
    }
}
