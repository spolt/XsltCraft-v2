using XsltCraft.Application.Ai.Assistant;

namespace XsltCraft.Application.Tests.Ai.Assistant;

/// <summary>Modele giden isteğin biçimi; değişirse cevap kalitesi yeniden ölçülmelidir (docs/ecc/evaluations/prompt).</summary>
public class AssistantPromptGoldenTests
{
    private const string Template = """
        <xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:n1="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2">
            <xsl:template match="/">
                <html>
                    <table id="ust">
                        <tr><td>Fatura No:</td><td><xsl:value-of select="n1:Invoice/cbc:ID"/></td></tr>
                        <tr><td>Fatura Tarihi:</td><td><xsl:value-of select="n1:Invoice/cbc:IssueDate"/></td></tr>
                    </table>
                    <table id="kalemler">
                        <tr>
                            <td>Sıra No</td>
                            <td>Mal Hizmet</td>
                            <td>Miktar</td>
                            <td>Tutar</td>
                        </tr>
                        <xsl:for-each select="n1:Invoice/cac:InvoiceLine">
                            <tr>
                                <td><xsl:value-of select="cbc:ID"/></td>
                                <td><xsl:value-of select="cac:Item/cbc:Name"/></td>
                                <td><xsl:value-of select="cbc:InvoicedQuantity"/></td>
                                <td><xsl:value-of select="cbc:LineExtensionAmount"/></td>
                            </tr>
                        </xsl:for-each>
                    </table>
                </html>
            </xsl:template>
        </xsl:stylesheet>
        """;

    private const string Xml = """
        <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2">
          <cbc:ID>ABC2026000000123</cbc:ID>
          <cac:InvoiceLine><cbc:InvoicedQuantity unitCode="C62">12</cbc:InvoicedQuantity><cac:Item><cbc:Name>Defter</cbc:Name></cac:Item></cac:InvoiceLine>
          <cac:InvoiceLine><cbc:InvoicedQuantity unitCode="C62">3</cbc:InvoicedQuantity><cac:Item><cbc:Name>Kalem</cbc:Name></cac:Item></cac:InvoiceLine>
        </Invoice>
        """;

    [Fact]
    public Task FollowUpRequest_WithXmlAndHistory()
    {
        var turn = new AssistantTurn
        {
            UserId = Guid.Empty,
            Question = "Miktar kolonunu kaldır",
            Xslt = Template.ReplaceLineEndings("\n"),
            Xml = Xml,
            History =
            [
                new AssistantMessage(true, "Fatura No yazısını Belge No yap", ImageCount: 1),
                new AssistantMessage(false, "Fatura No yazısını Belge No yaptım.", Lines: [5], Applied: true),
            ],
        }.Bounded();

        // Sistem kuralları Prompts/Core/Assistant.md'dedir; burada yalnız şablona göre kurulan kısım sabitlenir.
        var messages = AssistantPrompt.Build(turn, TemplateContext.Create(turn)).Skip(1);
        return Verifier.Verify(string.Join("\n\n", messages.Select(m => $"### {m.Role}\n{m.Content}"))).UseDirectory("../__snapshots__");
    }
}
