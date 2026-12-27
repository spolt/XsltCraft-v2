using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Tests.Ai.Edits;

/// <summary>MOVE bloğunun gerçekte neyi nereye taşıdığı: satır/hücre bütünlüğü, koşullar ve XPath bağlamı korunur.</summary>
public class MoveResolverTests
{
    private static readonly string Template = """
        <xsl:template match="/">
            <table id="ust">
                <tr id="baslik">
                    <td id="sira">
                        <b>Sıra</b>
                    </td>
                    <xsl:choose>
                        <xsl:when test="$kod">
                            <td id="kod">Kod</td>
                        </xsl:when>
                        <xsl:otherwise/>
                    </xsl:choose>
                </tr>
                <xsl:for-each select="//cac:TaxTotal">
                    <tr id="vergi">
                        <td id="tutar"><xsl:value-of select="cbc:TaxAmount"/></td>
                    </tr>
                </xsl:for-each>
                <xsl:for-each select="//cac:AllowanceCharge">
                    <tr id="iskonto">
                        <td>İskonto</td>
                    </tr>
                    <tr id="neden">
                        <td>Neden</td>
                    </tr>
                </xsl:for-each>
                <xsl:if test="$doviz">
                    <tr id="kur">
                        <td>Kur</td>
                    </tr>
                    <tr id="tl">
                        <td>TL karşılığı</td>
                    </tr>
                </xsl:if>
            </table>
            <div id="kutu">
                <table id="notlar">
                    <tr>
                        <td>Notlar</td>
                    </tr>
                </table>
            </div>
        </xsl:template>
        """.ReplaceLineEndings("\n");

    [Theory]
    // Hedef satır hücrenin içinde: hücrenin kendisi kastedilir. Koşula bağlı hücre koşuluyla birlikte gider.
    [InlineData("id=\"kod\"", "BEFORE", "<b>Sıra", "<xsl:choose>", "id=\"sira\"")]
    // Döngünün tek satırı döngüyle birlikte gider; yoksa değeri boş kalırdı.
    [InlineData("id=\"vergi\"", "BEFORE", "id=\"baslik\"", "<xsl:for-each", "id=\"baslik\"")]
    [InlineData("id=\"baslik\"", "AFTER", "id=\"vergi\"", "</xsl:for-each>", "id=\"baslik\"")]
    // Tablo satırların arasına değil, hücrenin içine ya da tablonun dışına konabilir.
    [InlineData("id=\"notlar\"", "BEFORE", "<b>Sıra", "id=\"notlar\"", "<b>Sıra")]
    [InlineData("id=\"notlar\"", "BEFORE", "id=\"ust\"", "id=\"notlar\"", "id=\"ust\"")]
    public void Move_KeepsRowsCellsAndLoopsWhole(string moved, string side, string target, string first, string second)
    {
        var (plan, result) = Move(moved, side, target);

        Assert.Empty(plan.Failures);
        Assert.Empty(plan.Cautions);
        Assert.InRange(result.IndexOf(first, StringComparison.Ordinal), 0, result.IndexOf(second, StringComparison.Ordinal));
        Assert.Equal(Lines(Template), Lines(result));

        static IEnumerable<string> Lines(string s) => s.Split('\n').Select(l => l.Trim()).Order(StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("id=\"tutar\"", "AFTER", "id=\"sira\"", "relative to")]
    [InlineData("id=\"baslik\"", "BEFORE", "id=\"kutu\"", "cannot stand")]
    [InlineData("id=\"notlar\"", "BEFORE", "id=\"baslik\"", "cannot stand")]
    public void MoveThatWouldBreakThePage_IsRejected(string moved, string side, string target, string reason)
    {
        var (plan, _) = Move(moved, side, target);

        Assert.Empty(plan.Edits);
        Assert.Contains(reason, Assert.Single(plan.Failures).Reason);
    }

    [Theory]
    [InlineData("id=\"baslik\"", "AFTER", "id=\"kur\"", "$doviz")]
    [InlineData("id=\"baslik\"", "AFTER", "id=\"iskonto\"", "//cac:AllowanceCharge")]
    [InlineData("id=\"notlar\"", "BEFORE", "id=\"kutu\"", "görünen bir yazı yok")]
    public void MoveWithADoubtfulResult_CarriesACaution(string moved, string side, string target, string warning)
    {
        var (plan, _) = Move(moved, side, target);

        Assert.NotEmpty(plan.Edits);
        Assert.Contains(warning, Assert.Single(plan.Cautions).ForUser);
    }

    private static (EditPlan Plan, string Result) Move(string moved, string side, string target)
    {
        var index = XsltNodeIndex.Build(Template);
        var reply = $"<<<<<<< MOVE {LineOf(moved)} {side} {LineOf(target)}\n{index.Line(LineOf(moved))}\n>>>>>>> END\n";
        var plan = new EditApplier(index, new XsltModelView(index)).Resolve(EditBlockParser.Parse(reply).Edits);
        return (plan, plan.ApplyTo(Template));

        int LineOf(string text) => index.LineOf(Template.IndexOf(text, StringComparison.Ordinal));
    }
}
