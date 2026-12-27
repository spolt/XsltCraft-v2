using XsltCraft.Application.Ai.Edits;

namespace XsltCraft.Application.Tests.Ai.Edits;

/// <summary>Zayıf modellerin sık yaptığı biçim hataları düzenlemeyi kaybettirmemeli.</summary>
public class EditBlockParserTests
{
    [Fact]
    public void CopiedLinePrefixesAndFences_AreStripped_TextStays()
    {
        var reply = EditBlockParser.Parse("""
            Banka yazısı Hesap oldu.
            ```xslt
            <<<<<<< SEARCH 12
            12|  <xsl:text>Banka</xsl:text>
            =======
            12.1| <xsl:text>Hesap</xsl:text>
            >>>>>>> REPLACE
            ```
            """);

        var edit = Assert.Single(reply.Edits);
        Assert.Equal((EditKind.Replace, 12), (edit.Kind, edit.LineHint));
        Assert.Equal("<xsl:text>Banka</xsl:text>", edit.Search.Trim());
        Assert.Equal("<xsl:text>Hesap</xsl:text>", edit.Replace.Trim());
        Assert.Equal("Banka yazısı Hesap oldu.", reply.Text);
    }

    [Fact]
    public void Move_ReadsBothLines()
    {
        var edit = Assert.Single(EditBlockParser.Parse("<<<<<<< MOVE 12-18 BEFORE 7\n12| <tr>\n>>>>>>> END").Edits);

        Assert.Equal((EditKind.Move, 12, 7, false, "<tr>"), (edit.Kind, edit.LineHint, edit.Target, edit.AfterTarget, edit.Search));
    }

    [Fact]
    public void MissingClose_IsAccepted_UnlessReplyWasCutOff()
    {
        const string text = "Sildim.\n<<<<<<< DELETE 7\n<tr>";

        Assert.Single(EditBlockParser.Parse(text).Edits);

        var cut = EditBlockParser.Parse(text, cutOff: true);
        Assert.Empty(cut.Edits);
        Assert.True(cut.Truncated);
    }

    [Fact]
    public void DividerInADeleteBlock_IsNotPartOfTheElement()
    {
        Assert.Equal((EditKind.Delete, "<tr>"), Kind("<<<<<<< DELETE 4\n<tr>\n=======\n>>>>>>> END"));
        Assert.Equal((EditKind.Replace, "<tr>"), Kind("<<<<<<< DELETE 4\n<tr>\n=======\n<tr id=\"x\">\n>>>>>>> END"));

        static (EditKind, string) Kind(string reply) => Assert.Single(EditBlockParser.Parse(reply).Edits) is var e ? (e.Kind, e.Search) : default;
    }

    [Fact]
    public void Need_GivesRanges_AndIsNotShown()
    {
        var reply = EditBlockParser.Parse("NEED: 640-720, 2040-2075");

        Assert.Equal([(640, 720), (2040, 2075)], reply.NeededRanges);
        Assert.Empty(reply.Text);
    }

    [Theory]
    [InlineData(">>>>>>> REPLACE ALL")]
    [InlineData(">>>>>>> END REPLACE")]
    [InlineData(">>>>>>> REPLACE 4")]
    [InlineData("```")]
    public void OddClosingLine_EndsTheBlock_TextAfterItIsNotInserted(string closing)
    {
        var edit = Assert.Single(EditBlockParser.Parse($"<<<<<<< SEARCH 4\n<b>A</b>\n=======\n<b>B</b>\n{closing}\nYazıyı değiştirdim.").Edits);

        Assert.Equal(("<b>B</b>", false), (edit.Replace, edit.Unclosed));
    }

    [Fact]
    public void MissingClose_FollowedByAnExplanation_IsNotTrusted()
    {
        Assert.True(Assert.Single(EditBlockParser.Parse("<<<<<<< INSERT AFTER 4\n<b>B</b>\n\nYazıyı ekledim.").Edits).Unclosed);
        Assert.False(Assert.Single(EditBlockParser.Parse("<<<<<<< INSERT AFTER 4\n<b>B</b>\n").Edits).Unclosed);
    }
}
