namespace SilverAndAsh.Core.Tests;

/// <summary>The aim help of melee blows in the balancing file (issue #1029): what it takes and what it refuses.</summary>
public class MeleeAssistBalanceTests
{
    [Fact]
    public void The_file_of_the_game_has_the_help_switched_off()
    {
        var loaded = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Empty(loaded.Warnings);
        Assert.Equal(new MeleeAssistBalance(), loaded.Balance.MeleeAssist);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(8f, 0.3f)]
    [InlineData(30f, 1f)]
    public void It_takes_both_numbers_from_nothing_up_to_their_limits(float angle, float range)
    {
        var loaded = Parse(angle, range);

        Assert.Empty(loaded.Warnings);
        Assert.Equal(new MeleeAssistBalance { ExtraAngle = angle, ExtraRange = range }, loaded.Balance.MeleeAssist);
    }

    [Theory]
    [InlineData(-1f, 0f, "meleeAssist.extraAngle")]
    [InlineData(31f, 0f, "meleeAssist.extraAngle")]
    [InlineData(0f, -0.1f, "meleeAssist.extraRange")]
    [InlineData(0f, 1.1f, "meleeAssist.extraRange")]
    public void A_number_below_nothing_or_too_large_leaves_the_help_off(float angle, float range, string named)
    {
        var loaded = Parse(angle, range);

        Assert.Contains(named, Assert.Single(loaded.Warnings));
        Assert.Equal(new MeleeAssistBalance(), loaded.Balance.MeleeAssist);
    }

    private static BalanceLoadResult Parse(float angle, float range) =>
        BalanceFile.Parse(FormattableString.Invariant($$"""{ "meleeAssist": { "extraAngle": {{angle}}, "extraRange": {{range}} } }"""));
}
