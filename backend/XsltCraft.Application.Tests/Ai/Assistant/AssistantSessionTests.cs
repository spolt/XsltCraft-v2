using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Assistant;
using XsltCraft.Application.Ai.Chat;
using XsltCraft.Application.Tests.ThemeSlots;

namespace XsltCraft.Application.Tests.Ai.Assistant;

/// <summary>Bir sorunun baştan sona yolu; model sahte, düzenleme yerleştirme ve derleme gerçek.</summary>
public class AssistantSessionTests
{
    private const string Template = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:n1="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
            <xsl:template match="/">
                <table>
                    <tr>
                        <td><b>Fatura No:</b></td>
                        <td><xsl:value-of select="n1:Invoice/cbc:ID"/></td>
                    </tr>
                    <tr>
                        <td><b>ETTN:</b></td>
                        <td><xsl:value-of select="n1:Invoice/cbc:UUID"/></td>
                    </tr>
                </table>
            </xsl:template>
        </xsl:stylesheet>
        """;

    private const string LineTable = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:n1="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
            <xsl:template match="/">
                <table>
                    <tr>
                        <td>Sıra No</td>
                        <td>Mal Hizmet</td>
                        <td>Miktar</td>
                        <td>Birim Fiyat</td>
                    </tr>
                    <xsl:for-each select="n1:Invoice/cac:InvoiceLine">
                        <tr>
                            <td><xsl:value-of select="cbc:ID"/></td>
                            <td><xsl:value-of select="cac:Item/cbc:Name"/></td>
                            <td><xsl:value-of select="cbc:InvoicedQuantity"/></td>
                            <td><xsl:value-of select="cac:Price/cbc:PriceAmount"/></td>
                        </tr>
                    </xsl:for-each>
                </table>
            </xsl:template>
        </xsl:stylesheet>
        """;

    private const string Good = "Fatura No yazısını Belge No yaptım.\n<<<<<<< SEARCH 5\n<td><b>Fatura No:</b></td>\n=======\n<td><b>Belge No:</b></td>\n>>>>>>> REPLACE\n";
    private const string WrongPlace = "Değiştiriyorum.\n<<<<<<< SEARCH 5\n<td><b>Fatura Numarası:</b></td>\n=======\n<td><b>Belge No:</b></td>\n>>>>>>> REPLACE\n";
    private const string DoesNotCompile = "Değiştirdim.\n<<<<<<< SEARCH 5\n<td><b>Fatura No:</b></td>\n=======\n<td><xsl:value-of select=\"((\"/></td>\n>>>>>>> REPLACE\n";

    private static async Task<List<AiChunk>> Ask(AssistantTurn turn, params IAiAssistantProvider[] providers)
    {
        var chunks = new List<AiChunk>();
        await foreach (var chunk in new AssistantSession(new FixedRouter(providers), new DotNetThemeExecution()).RunAsync(turn, CancellationToken.None))
            chunks.Add(chunk);
        return chunks;
    }

    private static AssistantTurn Turn(string question = "Fatura No yazısını Belge No yap", string? xslt = Template) =>
        new() { UserId = Guid.NewGuid(), Question = question, Xslt = xslt };

    private static AiChunk Edits(List<AiChunk> chunks) => Assert.Single(chunks, c => c.Type == "edits");

    /// <summary>İstemcinin gördüğü metin: <c>delta</c> eklenir, <c>text</c> yerine geçer.</summary>
    private static string Shown(List<AiChunk> chunks) =>
        chunks.Aggregate(string.Empty, (text, c) => c.Type switch { "delta" => text + c.Text, "text" => c.Text!, _ => text }).Trim();

    [Fact]
    public async Task Change_IsLocatedVerifiedAndOffered_BlocksAreNotShownAsText()
    {
        var model = new ScriptedProvider("m", Good);

        var chunks = await Ask(Turn(), model);

        var edits = Edits(chunks);
        var edit = Assert.Single(edits.Edits!);
        Assert.Equal(AiEditCheck.Compiled, edits.Verified);
        Assert.Null(edits.Warnings);
        Assert.Equal((5, 5), (edit.StartLine, edit.EndLine));
        Assert.Equal(edit.OldText, Template.Substring(edit.Start, edit.OldText.Length));
        Assert.Contains("Belge No:", edit.NewText);
        Assert.Equal("Fatura No yazısını Belge No yaptım.", Shown(chunks));
        Assert.Contains("5| ", model.Calls[0].Request);
        Assert.Equal("done", chunks[^1].Type);
    }

    [Fact]
    public async Task MisplacedEdit_IsSentBackAndCorrected()
    {
        var model = new ScriptedProvider("m", WrongPlace, Good);

        var chunks = await Ask(Turn(), model);

        Assert.Contains("Belge No:", Assert.Single(Edits(chunks).Edits!).NewText);
        Assert.Contains("Actual lines there", model.Calls[1].Request);
        Assert.Equal("Fatura No yazısını Belge No yaptım.", Shown(chunks));
    }

    [Fact]
    public async Task EditThatNeverCompiles_IsOfferedWithAWarning_StrongModelTriedLast()
    {
        var model = new ScriptedProvider("m", DoesNotCompile, DoesNotCompile, DoesNotCompile);

        var edits = Edits(await Ask(Turn(), model));

        Assert.Equal(AiEditCheck.Failed, edits.Verified);
        Assert.Contains("derlenmiyor", Assert.Single(edits.Warnings!));
        Assert.Equal([AiModelTier.Standard, AiModelTier.Standard, AiModelTier.Strong], model.Calls.Select(c => c.Tier));
    }

    [Fact]
    public async Task TemplateBrokenBefore_DoesNotBlameTheEdit()
    {
        var broken = Template.Replace("n1:Invoice/cbc:UUID", "((");
        var model = new ScriptedProvider("m", Good);

        var edits = Edits(await Ask(Turn(xslt: broken), model));

        Assert.Single(model.Calls);
        Assert.Contains("önce de derlenmiyordu", Assert.Single(edits.Warnings!));
    }

    [Fact]
    public async Task PlaceThatCannotBeFound_GivesNoEdit_ButTellsTheUser()
    {
        var chunks = await Ask(Turn(), new ScriptedProvider("m", WrongPlace, WrongPlace, WrongPlace));

        Assert.DoesNotContain(chunks, c => c.Type == "edits");
        Assert.Contains(chunks, c => c.Type == "notice");
    }

    [Fact]
    public async Task Need_ShowsTheRequestedLines()
    {
        var model = new ScriptedProvider("m", "NEED: 8-10", "ETTN satır 10'da cbc:UUID alanından geliyor.");

        var chunks = await Ask(Turn("bu değer nereden geliyor?"), model);

        Assert.Contains("10| ", model.Calls[1].Request[model.Calls[1].Request.IndexOf("Requested lines", StringComparison.Ordinal)..]);
        Assert.Equal("ETTN satır 10'da cbc:UUID alanından geliyor.", Shown(chunks));
        Assert.DoesNotContain(chunks, c => c.Type == "edits");
    }

    [Fact]
    public async Task ProviderDown_NextOneAnswers_AndTheUserIsTold()
    {
        var down = new ScriptedProvider("birinci") { Failure = new AiProviderException("x_unavailable", "Birinci şu an ulaşılamıyor.", providerDown: true) };

        var chunks = await Ask(Turn(), down, new ScriptedProvider("ikinci", Good));

        Assert.Single(down.Calls);
        Assert.Equal("Birinci şu an ulaşılamıyor. ikinci deneniyor.", Assert.Single(chunks, c => c.Type == "notice").Text);
        Assert.Equal("ikinci", chunks[^1].Provider);

        var error = await Assert.ThrowsAsync<AiProviderException>(() => Ask(Turn(), down));
        Assert.Equal("x_unavailable", error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task TransientFailure_AsksTheSameModelAgain_WithoutTroublingTheUser(int breakAfter)
    {
        var model = new ScriptedProvider("m", Good) { BreakOnceAfter = breakAfter };

        var chunks = await Ask(Turn(), model);

        Assert.Equal(2, model.Calls.Count);
        Assert.Single(Edits(chunks).Edits!);
        Assert.Equal("Fatura No yazısını Belge No yaptım.", Shown(chunks));
        Assert.DoesNotContain(chunks, c => c.Type == "notice");
    }

    [Fact]
    public async Task HalfRemovedColumn_IsSentBackOnce_ThenOfferedWithAWarning()
    {
        const string onlyHeader = "Kolonu kaldırdım.\n<<<<<<< DELETE 7\n<td>Miktar</td>\n>>>>>>> END\n";
        const string both = onlyHeader + "<<<<<<< DELETE 14\n<td><xsl:value-of select=\"cbc:InvoicedQuantity\"/></td>\n>>>>>>> END\n";
        var turn = Turn("Miktar kolonunu kaldır", LineTable);

        var corrected = new ScriptedProvider("m", onlyHeader, both);
        var edits = Edits(await Ask(turn, corrected));
        Assert.Equal([7, 14], edits.Edits!.Select(e => e.StartLine));
        Assert.Null(edits.Warnings);
        Assert.Contains("value cell at line 14", corrected.Calls[1].Request);

        var stubborn = new ScriptedProvider("m", onlyHeader, onlyHeader);
        edits = Edits(await Ask(turn, stubborn));
        Assert.Equal(2, stubborn.Calls.Count);
        Assert.Contains("kayabilir", Assert.Single(edits.Warnings!));
    }

    [Fact]
    public async Task MoveRequest_AnsweredWithOnlyADeletion_IsSentBack()
    {
        const string onlyDeletes = "ETTN satırını yukarı taşıdım.\n<<<<<<< DELETE 8\n<tr>\n>>>>>>> END\n";
        const string moves = "ETTN satırını yukarı taşıdım.\n<<<<<<< MOVE 8 BEFORE 4\n<tr>\n>>>>>>> END\n";
        var model = new ScriptedProvider("m", onlyDeletes, moves);

        var edits = Edits(await Ask(Turn("ETTN satırını Fatura No satırının üstüne taşı"), model));

        Assert.Equal(2, model.Calls.Count);
        Assert.Contains("cbc:UUID", edits.Edits![0].NewText);
        Assert.Null(edits.Warnings);
    }

    [Fact]
    public async Task StyleOnAnXslCommand_IsSentBack()
    {
        const string noEffect = "Kırmızı yaptım.\n<<<<<<< SEARCH 6\n<td><xsl:value-of select=\"n1:Invoice/cbc:ID\"/></td>\n=======\n<td><xsl:value-of select=\"n1:Invoice/cbc:ID\" style=\"color:red\"/></td>\n>>>>>>> REPLACE\n";
        const string visible = "Kırmızı yaptım.\n<<<<<<< SEARCH 6\n<td><xsl:value-of select=\"n1:Invoice/cbc:ID\"/></td>\n=======\n<td style=\"color:red\"><xsl:value-of select=\"n1:Invoice/cbc:ID\"/></td>\n>>>>>>> REPLACE\n";
        var model = new ScriptedProvider("m", noEffect, visible);

        var edits = Edits(await Ask(Turn("Fatura numarasını kırmızı yap", Template.Replace("version=\"1.0\"", "version=\"2.0\"")), model));

        Assert.Contains("cannot carry a style", model.Calls[1].Request);
        Assert.Contains("<td style=", Assert.Single(edits.Edits!).NewText);
        Assert.Null(edits.Warnings);
    }

    [Theory]
    [InlineData("Birim Fiyat kolonunu en başa al", "MOVE 8 BEFORE 7", "MOVE 15 BEFORE 14", "BEFORE 5")]
    [InlineData("Sıra No kolonu en son kolon olsun", "MOVE 5 AFTER 6", "MOVE 12 AFTER 13", "AFTER 8")]
    public async Task MoveToTheEnd_ThatStopsShort_IsSentBackWithTheExactPlace(string question, string header, string value, string expected)
    {
        static string Move(string block) => $"<<<<<<< {block}\n<td>\n>>>>>>> END\n";
        var right = header.Contains("BEFORE") ? Move("MOVE 8 BEFORE 5") + Move("MOVE 15 BEFORE 12") : Move("MOVE 5 AFTER 8") + Move("MOVE 12 AFTER 15");
        var model = new ScriptedProvider("m", Move(header) + Move(value), right);

        var edits = Edits(await Ask(Turn(question, LineTable), model));

        Assert.Equal(2, model.Calls.Count);
        Assert.Contains(expected, model.Calls[1].Request);
        Assert.Null(edits.Warnings);
    }

    [Fact]
    public async Task HalfDoneSwap_IsNeverOffered()
    {
        const string halfSwap = "Yerlerini değiştirdim.\n<<<<<<< SEARCH 5\n<td><b>Fatura No:</b></td>\n=======\n<td><b>ETTN:</b></td>\n>>>>>>> REPLACE\n<<<<<<< SEARCH 9\n<td><b>Olmayan:</b></td>\n=======\n<td><b>Fatura No:</b></td>\n>>>>>>> REPLACE\n";
        var model = new ScriptedProvider("m", halfSwap, halfSwap, halfSwap);

        var chunks = await Ask(Turn("Fatura No ve ETTN satırlarının yerini değiştir"), model);

        Assert.DoesNotContain(chunks, c => c.Type == "edits");
        Assert.Contains("write MOVE", model.Calls[1].Request);
        Assert.Contains("hazırlayamadım", Shown(chunks));
    }

    /// <summary>Karekodun verisi görünen alanların adlarını taşır; istek karekodla ilgili değilse model dokunsa da korunur.</summary>
    [Fact]
    public async Task QrData_ChangesOnlyWhenTheRequestIsAboutIt()
    {
        const string withQr = """
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:n1="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
                <xsl:template match="/">
                    <table>
                        <tr>
                            <td><b>ETTN:</b><xsl:value-of select="n1:Invoice/cbc:UUID"/></td>
                        </tr>
                    </table>
                    <div id="qrvalue" style="display:none">
                        {"ettn":"<xsl:value-of select="n1:Invoice/cbc:UUID"/>"}
                    </div>
                </xsl:template>
            </xsl:stylesheet>
            """;
        const string row = "Kaldırdım.\n<<<<<<< DELETE 4\n<tr>\n>>>>>>> END\n";
        const string data = "<<<<<<< DELETE 8\n<div id=\"qrvalue\" style=\"display:none\">\n>>>>>>> END\n";
        const string everything = "Kaldırdım.\n<<<<<<< SEARCH 3\n" + "<table>\n<tr>\n<td><b>ETTN:</b><xsl:value-of select=\"n1:Invoice/cbc:UUID\"/></td>\n</tr>\n</table>\n<div id=\"qrvalue\" style=\"display:none\">\n{\"ettn\":\"<xsl:value-of select=\"n1:Invoice/cbc:UUID\"/>\"}\n</div>" + "\n=======\n>>>>>>> REPLACE\n";

        var model = new ScriptedProvider("m", row + data);
        var edits = Edits(await Ask(Turn("ETTN satırını tamamen kaldır", withQr), model));
        Assert.Equal(4, Assert.Single(edits.Edits!).StartLine);
        Assert.Contains("karekod", Assert.Single(edits.Warnings!), StringComparison.OrdinalIgnoreCase);
        Assert.Single(model.Calls);

        var onlyData = new ScriptedProvider("m", data, row);
        edits = Edits(await Ask(Turn("ETTN satırını tamamen kaldır", withQr), onlyData));
        Assert.Equal(4, Assert.Single(edits.Edits!).StartLine);
        Assert.Contains("QR code data", onlyData.Calls[1].Request);

        var stubborn = new ScriptedProvider("m", everything, everything);
        edits = Edits(await Ask(Turn("ETTN satırını tamamen kaldır", withQr), stubborn));
        Assert.Contains("karekodun verisini de siliyor", Assert.Single(edits.Warnings!));

        edits = Edits(await Ask(Turn("Karekodu kaldır", withQr), new ScriptedProvider("m", data)));
        Assert.Equal(8, Assert.Single(edits.Edits!).StartLine);
        Assert.Null(edits.Warnings);
    }

    [Fact]
    public async Task InvoiceValues_AreNotSentToTheModel()
    {
        var model = new ScriptedProvider("m", "Tamam.");
        const string xml = """<Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"><cbc:ID>ABC2026000000123</cbc:ID><cbc:Note>Gizli not</cbc:Note></Invoice>""";

        await Ask(Turn("fatura no nereden geliyor?") with { Xml = xml, XmlSelection = "<cbc:Note>Gizli not</cbc:Note>" }, model);

        var request = Assert.Single(model.Calls).Request;
        Assert.Contains("cbc:ID", request);
        Assert.DoesNotContain("ABC2026", request);
        Assert.DoesNotContain("Gizli not", request);
    }

    [Fact]
    public async Task CutOffReply_GivesNoPartialEdit()
    {
        var cut = new ScriptedProvider("m", Good[..90], Good[..90], Good[..90]) { CutOff = true };

        Assert.DoesNotContain(await Ask(Turn(), cut), c => c.Type == "edits");
    }

    private const string OnlyOneOfTwo = "İkisini de yaptım.\n<<<<<<< SEARCH 5\n<td><b>Fatura No:</b></td>\n=======\n<td><b>Belge No:</b></td>\n>>>>>>> REPLACE\n<<<<<<< SEARCH 9\n<td><b>Yok:</b></td>\n=======\n<td><b>Var:</b></td>\n>>>>>>> REPLACE\n";

    [Fact]
    public async Task ProviderFailsWhileCorrecting_TheProposalInHandIsStillOffered()
    {
        var model = new ScriptedProvider("m", OnlyOneOfTwo) { FailWhenOutOfReplies = true };

        var chunks = await Ask(Turn(), model);

        Assert.Contains("Belge No:", Assert.Single(Edits(chunks).Edits!).NewText);
        Assert.Contains(chunks, c => c.Type == "notice" && c.Text!.Contains("düzeltilemeden"));
        Assert.Equal("done", chunks[^1].Type);
    }

    [Fact]
    public async Task CutOffReply_WithACompleteBlock_IsOfferedWithANotice()
    {
        var chunks = await Ask(Turn(), new ScriptedProvider("m", Good) { CutOff = true });

        Assert.Single(Edits(chunks).Edits!);
        Assert.Contains(chunks, c => c.Type == "notice" && c.Text!.Contains("yarıda kesildi"));
    }

    [Fact]
    public async Task AddedScript_IsSentBack_AndMarkedForTheUser()
    {
        const string script = "Yaptım.\n<<<<<<< SEARCH 5\n<td><b>Fatura No:</b></td>\n=======\n<td><b onclick=\"x()\">Belge No:</b></td>\n>>>>>>> REPLACE\n";
        var model = new ScriptedProvider("m", script, script);

        var chunks = await Ask(Turn(), model);

        Assert.Equal(2, model.Calls.Count);
        Assert.Contains("betik", Assert.Single(Edits(chunks).Warnings!));
    }

    [Theory]
    [InlineData("Banka satırını ilk satırın altına taşı", false, false)]
    [InlineData("İlk satır ile son satırın yerini değiştir", false, false)]
    [InlineData("Banka satırını en sona taşı", false, true)]
    [InlineData("Ödenecek Tutar toplamların ilk satırı olsun", true, false)]
    public void Edge_IsWantedOnlyWhenItIsTheTarget(string question, bool first, bool last)
    {
        var intent = new RequestIntent(question);

        Assert.Equal((first, last), (intent.WantsFirst, intent.WantsLast));
    }
}
