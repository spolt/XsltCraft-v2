using XsltCraft.Application.Ai.Retrieval;

namespace XsltCraft.Application.Tests.Ai.Retrieval;

/// <summary>Kullanıcının fatura verisi modele değer olarak gitmez; yalnız alan yolları ve biçim gider.</summary>
public class XmlPrivacyTests
{
    private const string Xml = """
        <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2">
          <cbc:ID>ABC2026000000123</cbc:ID>
          <cbc:UUID>f47ac10b-58cc-4372-a567-0e02b2c3d479</cbc:UUID>
          <cbc:IssueDate>2026-11-17</cbc:IssueDate>
          <cbc:InvoiceTypeCode>SATIS</cbc:InvoiceTypeCode>
          <cbc:Note>IBAN: TR330006100519786457841326</cbc:Note>
          <cac:AccountingCustomerParty><cac:Party>
            <cac:PartyIdentification><cbc:ID schemeID="TCKN">12345678901</cbc:ID></cac:PartyIdentification>
            <cac:PostalAddress><cbc:StreetName>Gizli Sokak No 5</cbc:StreetName></cac:PostalAddress>
            <cac:Person><cbc:FirstName>Ayşe</cbc:FirstName><cbc:FamilyName>Örnek</cbc:FamilyName></cac:Person>
          </cac:Party></cac:AccountingCustomerParty>
          <cac:LegalMonetaryTotal><cbc:PayableAmount currencyID="TRY">4321.09</cbc:PayableAmount></cac:LegalMonetaryTotal>
        </Invoice>
        """;

    private static readonly string[] Secrets =
        ["ABC2026", "f47ac10b", "2026-11-17", "TR3300", "12345678901", "Gizli Sokak", "Ayşe", "Örnek", "4321"];

    [Fact]
    public void Digest_ShowsFieldsAndCodes_NotValues()
    {
        var digest = XmlDigest.Build(Xml, 10_000, new HashSet<string>());

        Assert.All(Secrets, s => Assert.DoesNotContain(s, digest));
        Assert.Contains("cbc:InvoiceTypeCode = SATIS", digest);
        Assert.Contains("cbc:ID[@schemeID='TCKN']", digest);
        Assert.Contains("cbc:PayableAmount[@currencyID='TRY'] = 9999.99", digest);
    }

    [Theory]
    [InlineData("<Invoice")]
    [InlineData("6100519")] // seçim bir değerin ya da etiketin ortasından başlayabilir
    [InlineData("schemeID=")]
    public void SelectedFragment_IsMasked(string from)
    {
        var fragment = XmlMask.Fragment(Xml[Xml.IndexOf(from, StringComparison.Ordinal)..], 10_000);

        Assert.All(Secrets, s => Assert.DoesNotContain(s, fragment));
        Assert.Contains("<cbc:StreetName>", fragment);
    }

    [Fact]
    public void Digest_BrokenOrDtdXml_DoesNotThrow()
    {
        Assert.Contains("cbc:ID", XmlDigest.Build(Xml[..600], 10_000, new HashSet<string>()));
        Assert.DoesNotContain("genişledi", XmlDigest.Build("<!DOCTYPE a [<!ENTITY x \"genişledi\">]><a>&x;</a>", 10_000, new HashSet<string>()));
    }

    [Theory]
    [InlineData("<cbc:Note><![CDATA[Gizli Kişi 12345678901]]></cbc:Note>")]
    [InlineData("<cbc:Note><![CDATA[Gizli Kişi 12345678901")]
    [InlineData("<!-- Gizli Kişi --><cbc:Note>x</cbc:Note>")]
    [InlineData("<?not Gizli Kişi?><cbc:Note>x</cbc:Note>")]
    [InlineData("<cbc:Note a=\"1 > Gizli Kişi\">x</cbc:Note>")]
    public void SelectedFragment_CDataAndComments_AreNotSent(string xml)
    {
        var fragment = XmlMask.Fragment(xml, 2_000);

        Assert.DoesNotContain("Gizli", fragment);
        Assert.DoesNotContain("12345678901", fragment);
    }
}
