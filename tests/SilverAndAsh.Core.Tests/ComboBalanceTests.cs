using System.Globalization;

namespace SilverAndAsh.Core.Tests;

/// <summary>What the balancing file may say about the combo (issue #1593).</summary>
public class ComboBalanceTests
{
    [Theory]
    [InlineData("firstTierHits", 11, "secondTierHits", 10)]
    [InlineData("secondTierHits", 16, "thirdTierHits", 15)]
    [InlineData("firstTierBonus", 0.6, "secondTierBonus", 0.5)]
    [InlineData("secondTierBonus", 0.8, "thirdTierBonus", 0.75)]
    [InlineData("firstTierDamage", 0.25, "secondTierDamage", 0.2)]
    [InlineData("secondTierDamage", 0.35, "thirdTierDamage", 0.3)]
    public void A_higher_tier_that_is_easier_or_gives_less_falls_back_to_the_standards(string lower, double low, string higher, double high)
    {
        var result = BalanceFile.Parse($$"""{ "combo": { "{{lower}}": {{Text(low)}}, "{{higher}}": {{Text(high)}} } }""");

        Assert.Equal(Balance.Default.Combo, result.Balance.Combo);
        Assert.Contains(result.Warnings, warning => warning.Contains($"combo.{lower}") && warning.Contains($"combo.{higher}"));
    }

    [Fact]
    public void Without_extra_time_and_without_a_bonus_the_file_is_still_fine()
    {
        var result = BalanceFile.Parse(
            """{ "combo": { "extraTime": 0, "firstTierBonus": 0, "secondTierBonus": 0, "thirdTierBonus": 0 } }""");

        Assert.Equal((0f, 0f, 0f, 0f), (result.Balance.Combo.ExtraTime, result.Balance.Combo.FirstTierBonus, result.Balance.Combo.SecondTierBonus, result.Balance.Combo.ThirdTierBonus));
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("combo."));
    }

    [Fact]
    public void The_file_switches_between_the_two_variants()
    {
        // Issue #1797: without a new build. As shipped the combo gives damage (the user's choice of 2027-01-01, rule at the
        // top of the issue: "combo.bonusIsDamage is true as shipped").
        Assert.True(Balance.Default.Combo.BonusIsDamage);

        var result = BalanceFile.Parse("""{ "combo": { "bonusIsDamage": false } }""");

        Assert.Equal(Balance.Default.Combo with { BonusIsDamage = false }, result.Balance.Combo);
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("combo."));
    }

    [Fact]
    public void Without_a_damage_bonus_the_file_is_still_fine()
    {
        var result = BalanceFile.Parse(
            """{ "combo": { "firstTierDamage": 0, "secondTierDamage": 0, "thirdTierDamage": 0 } }""");

        Assert.Equal((0f, 0f, 0f), (result.Balance.Combo.FirstTierDamage, result.Balance.Combo.SecondTierDamage, result.Balance.Combo.ThirdTierDamage));
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("combo."));
    }

    [Fact]
    public void A_combo_that_would_never_end_falls_back_to_the_standard()
    {
        var result = BalanceFile.Parse("""{ "combo": { "extraTime": 60 } }""");

        Assert.Equal(Balance.Default.Combo.ExtraTime, result.Balance.Combo.ExtraTime);
        Assert.Contains(result.Warnings, warning => warning.Contains("combo.extraTime"));
    }

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);
}
