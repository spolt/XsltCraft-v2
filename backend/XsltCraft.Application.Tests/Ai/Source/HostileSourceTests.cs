using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Tests.Ai.Source;

/// <summary>
/// Editördeki metin yarım yazılmış, bozuk ya da kötü niyetli olabilir. Bütün adımlar istisnasız ve doğrusal sürede
/// bitmeli: 1 MB'lık örneklerde karesel bir gerileme dakikalar sürerdi.
/// </summary>
public class HostileSourceTests
{
    private const int Size = 1_000_000;

    private static string Repeat(string part) => string.Concat(Enumerable.Repeat(part, Size / part.Length));

    public static TheoryData<string, string> Sources => new()
    {
        { "boş", string.Empty },
        { "açık eleman", Repeat("<a>") },
        { "eşi olmayan kapanış", "<a>" + Repeat("</b>") },
        { "açık tırnak", Repeat("<a b=\"") },
        { "eşittir yığını", "<a " + Repeat("= ") + ">" },
        { "tek satırda etiketler", Repeat("<td>Miktar</td>") },
        { "kalem tablosu", "<xsl:template match=\"cac:InvoiceLine\"><table>" + Repeat("<tr><td>Miktar</td><td>KDV Oranı</td></tr>\n") },
        { "tek satır base64", "<img src=\"data:image/png;base64," + Repeat("QUJD") + "\"/>" },
    };

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Sources))]
    public Task EveryStep_Finishes(string name, string source) => Task.Run(() =>
    {
        Assert.NotNull(name);
        var index = XsltNodeIndex.Build(source);
        var view = new XsltModelView(index);
        var located = XsltLocator.Locate(index, "Miktar kolonunu kaldır, KDV oranı da görünmesin satır 1");
        var regions = XsltContextBuilder.Regions(index, view, located.Blocks, 10_000);

        Assert.True(XsltContextBuilder.Render(view, regions).Length < 20_000);
        Assert.True(XsltOutline.Build(index).Length < 20_000);
        Assert.True(XsltMap.Build(index, 9_000).Length < 10_000);

        var plan = new EditApplier(index, view).Resolve([new(EditKind.Delete, "<td>", string.Empty, 1), new(EditKind.ReplaceAll, "Miktar", "Adet", null)]);
        Assert.True(plan.ApplyTo(source).Length <= source.Length);
    });

    /// <summary>Kısa ama karesel ya da kübik adım arayan girdiler; her biri saniyenin altında biter.</summary>
    [Fact(Timeout = 30_000)]
    public Task SlowPatterns_Finish() => Task.Run(() =>
    {
        XmlMask.Fragment($"<{new string('a', 400_000)}>", 2_000);
        XsltQuery.Parse("1" + new string(' ', 7_900) + "x");
        Assert.Empty(XsltQuery.Parse("٣. satır").Lines);

        var ids = string.Concat(Enumerable.Repeat(" id=\"\"", 20_000));
        XsltLocator.Locate(XsltNodeIndex.Build($"<xsl:template{ids}>{string.Concat(Enumerable.Repeat("<i id=\"Telephone\"/>", 20_000))}</xsl:template>"), "alıcı telefon");

        string Row(string cell) => $"<tr>{string.Concat(Enumerable.Repeat(cell, 8_000))}</tr>";
        XsltLocator.Locate(XsltNodeIndex.Build($"<table>{Row("<td>Miktar</td>")}<xsl:for-each select=\"cac:InvoiceLine\">{Row("<td>x</td>")}</xsl:for-each></table>"), "Miktar kolonunu kaldır");

        var name = new string('n', 500_000);
        Assert.True(XmlDigest.Build($"<{name}><a>1</a></{name}>", 3_000, new HashSet<string>()).Length < 4_000);
    });
}
