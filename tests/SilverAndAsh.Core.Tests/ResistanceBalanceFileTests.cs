namespace SilverAndAsh.Core.Tests;

/// <summary>Issue #1036: the table of resistances in balance.json, and what the log is told about a faulty entry.</summary>
public class ResistanceBalanceFileTests
{
    private static BalanceLoadResult Load(string rows) => BalanceFile.Parse($$"""{ "resistances": {{rows}} }""");

    [Fact]
    public void A_row_takes_what_it_says_and_keeps_the_rest()
    {
        var result = Load("""{ "gorm": { "stun": 0, "marked": false }, "bat": { "stagger": 0.5, "leech": false } }""");

        Assert.Empty(result.Warnings);
        var table = result.Balance.Resistances;
        Assert.Equal(new ResistanceBalance { Stun = 0f, Marked = false }, table.Gorm);
        Assert.Equal(new ResistanceBalance { Stagger = 0.5f, Leech = false }, table.Bat);
        Assert.Equal(new ResistanceBalance(), table.Ghoul);
    }

    [Theory]
    [InlineData("stagger")]
    [InlineData("stun")]
    [InlineData("graveChill")]
    public void A_share_is_0_to_1_and_anything_else_is_named_and_left_at_1(string state)
    {
        foreach (var fine in new[] { "0", "0.5", "1" })
        {
            Assert.Empty(Load($$"""{ "cryptWarden": { "{{state}}": {{fine}} } }""").Warnings);
        }

        foreach (var (wrong, why) in new[] { ("1.5", "above its limit of 1"), ("-0.5", "negative") })
        {
            var result = Load($$"""{ "cryptWarden": { "{{state}}": {{wrong}} } }""");

            var warning = Assert.Single(result.Warnings);
            Assert.Contains($"resistances.cryptWarden.{state}", warning);
            Assert.Contains(why, warning);
            Assert.Equal(new ResistanceBalance(), result.Balance.Resistances.CryptWarden);
        }
    }

    [Theory]
    [InlineData("""{ "wyvern": { "stun": 0 } }""", "resistances.wyvern")]
    [InlineData("""{ "ghoul": { "freeze": 0 } }""", "resistances.ghoul.freeze")]
    [InlineData("""{ "ghoul": null }""", "resistances.ghoul")]
    [InlineData("""{ "ghoul": { "stagger": "no" } }""", "resistances.ghoul.stagger")]
    [InlineData("""{ "ghoul": { "marked": 0 } }""", "resistances.ghoul.marked")]
    public void A_faulty_entry_is_named_in_a_warning_and_changes_nothing(string rows, string named)
    {
        var result = Load(rows);

        Assert.Contains(named, Assert.Single(result.Warnings));
        Assert.Equal(Balance.Default.Resistances.Ghoul, result.Balance.Resistances.Ghoul);
    }
}
