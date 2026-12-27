using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Tests.Ai.Retrieval;

/// <summary>
/// Gerçek GİB şablonlarında kullanıcı diliyle sorulan yerin modele giden bağlamda olması. Asistanın eski yapıdaki
/// ana hatası buydu: model doğru satırları hiç görmüyordu.
/// </summary>
public class XsltLocatorTests
{
    private const int Budget = 10_000;

    [Theory]
    [InlineData("gib-einvoice", "Fatura No yazısını Belge No olarak değiştir", "<xsl:text>Fatura No:")]
    [InlineData("gib-einvoice", "ettn'yi faturanın en altına taşı", "<xsl:text>ETTN:")]
    [InlineData("gib-einvoice", "Mal hizmet toplam tutarı satırını gizle", "<xsl:text>Mal Hizmet Toplam Tutarı</xsl:text>")]
    [InlineData("gib-einvoice", "genel toplamı bold yap", "<xsl:text>Ödenecek Tutar</xsl:text>")]
    [InlineData("gib-einvoice", "Logoyu büyüt", "<img ")]
    [InlineData("gib-einvoice", "KDV oranı sütununu kaldır", "<xsl:text>KDV Oranı", @"\./cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory|cbc:Percent")]
    [InlineData("gib-einvoice", "Miktar kolonunda birim yazmasın", @"\./cbc:InvoicedQuantity/@unitCode")]
    [InlineData("gib-einvoice", "Gönderici firmanın telefonunu gizle", "AccountingSupplierParty/cac:Party/cac:Contact/cbc:Telephone")]
    [InlineData("gib-einvoice", "InvoicedQuantity nerede kullanılıyor", @"\./cbc:InvoicedQuantity")]
    [InlineData("gib-eirsaliye", "Sevk tarihi yerine çıkış tarihi yazsın", "<xsl:text>Sevk Tarihi:")]
    [InlineData("gib-eirsaliye", "Plaka bilgisi nerede", "cbc:LicensePlateID")]
    [InlineData("gib-eirsaliye", "sıra numarası sütununu sil", "<xsl:text>Sıra No</xsl:text>")]
    public void RequestedPlace_IsInTheContext(string fixture, string question, params string[] targets)
    {
        var source = Read(fixture);
        var index = XsltNodeIndex.Build(source);
        var view = new XsltModelView(index);

        var regions = XsltContextBuilder.Regions(index, view, XsltLocator.Locate(index, question).Blocks, Budget);

        Assert.True(XsltContextBuilder.Render(view, regions).Length <= Budget * 1.2, "bağlam bütçeyi aştı");
        foreach (var target in targets)
            Assert.True(Regex.Matches(source, target).Any(m => regions.Any(r => r.Start <= m.Index && m.Index < r.End)), $"bağlamda yok: {target}");
    }

    /// <summary>Karekodun gizli verisi ({"ettn":"…"}) görünen alanla karışmaz; yalnız sorulunca gösterilir.</summary>
    [Theory]
    [InlineData("ETTN satırını tamamen kaldır", false)]
    [InlineData("Ödenecek Tutar toplamların ilk satırı olsun", false)]
    [InlineData("Karekodun içindeki ettn nereden geliyor?", true)]
    [InlineData("3428. satır ne işe yarıyor?", true)]
    public void HiddenQrData_IsLocatedOnlyWhenAsked(string question, bool expected)
    {
        var index = XsltNodeIndex.Build(Read("gib-einvoice"));

        Assert.Equal(expected, XsltLocator.Locate(index, question).Blocks.Any(b => Assert.Single(index.QrData).Contains(b.Node)));
    }

    private static string Read(string fixture) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ThemeSlots", "Fixtures", $"{fixture}.xslt"));

    [Fact]
    public void FollowUp_LooksAtTheLastChange_SelectionWinsOverIt()
    {
        const string template = "<table>\n<tr>\n<td>Banka</td>\n</tr>\n<tr>\n<td>Faks</td>\n</tr>\n</table>";
        var index = XsltNodeIndex.Build(template);
        var hints = new LocateHints { PreviousQuestions = ["Faks yazısını kalın yap"], ChangedLines = [6] };

        Assert.Contains(XsltLocator.Locate(index, "onu da kırmızı yap", hints).Blocks, b => b.Node.StartLine <= 6 && 6 <= b.Node.EndLine);

        var selected = index.InnermostAt(template.IndexOf("Banka", StringComparison.Ordinal));
        Assert.Equal(3, XsltLocator.Locate(index, "bunu kırmızı yap", hints with { Selected = selected }).Blocks[0].Node.StartLine);
    }
}
