using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests;

/// <summary>The limits of the props' values in the balancing file (issue #1443): how often they hold silver, how much, and how often a small place is taken.</summary>
public class PropsBalanceTests
{
    // Every kind that breaks, by its name in props.silverChances, with each of these chances.
    private static TheoryData<string, float> EveryKindWith(float first, float second)
    {
        var data = new TheoryData<string, float>();
        foreach (var key in PropLibrary.Kinds.Where(kind => kind.Breaks).Select(SilverKey))
        {
            data.Add(key, first);
            data.Add(key, second);
        }

        return data;
    }

    public static TheoryData<string, float> EveryKindBeyondItsLimits => EveryKindWith(-0.01f, 1.01f);

    public static TheoryData<string, float> EveryKindAtItsLimits => EveryKindWith(0f, 1f);

    [Theory]
    [MemberData(nameof(EveryKindBeyondItsLimits))]
    public void A_chance_of_silver_just_beyond_its_limit_falls_back_to_its_standard(string kind, float chance)
    {
        var result = BalanceFile.Parse(FormattableString.Invariant($$"""{ "props": { "silverChances": { "{{kind}}": {{chance}} } } }"""));

        Assert.Equal(Balance.Default, result.Balance);
        Assert.StartsWith($"'props.silverChances.{kind}' = ", Assert.Single(result.Warnings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "props": { "smallChance": -0.01 } }""", "props.smallChance")]
    [InlineData("""{ "props": { "smallChance": 1.01 } }""", "props.smallChance")]
    [InlineData("""{ "props": { "silverMin": -1 } }""", "props.silverMin")]
    [InlineData("""{ "props": { "silverMax": -1 } }""", "props.silverMax")]
    [InlineData("""{ "props": { "dashDamage": -1 } }""", "props.dashDamage")]
    public void A_value_just_beyond_its_limit_falls_back_to_its_standard(string json, string name)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.StartsWith($"'{name}' = ", Assert.Single(result.Warnings), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EveryKindAtItsLimits))]
    public void Props_may_hold_silver_never_or_always(string kind, float chance)
    {
        var result = BalanceFile.Parse(FormattableString.Invariant($$"""{ "props": { "silverChances": { "{{kind}}": {{chance}} } } }"""));

        Assert.Empty(result.Warnings);
        var chances = result.Balance.Props.SilverChances;
        Assert.Equal(chance, chances.Of(PropLibrary.Kinds.Single(prop => prop.Breaks && SilverKey(prop) == kind)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void The_places_of_small_props_may_be_taken_never_or_always(float chance)
    {
        var result = BalanceFile.Parse($$"""{ "props": { "smallChance": {{chance}} } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(chance, result.Balance.Props.SmallChance);
    }

    [Fact]
    public void The_least_silver_in_a_prop_may_be_none()
    {
        var result = BalanceFile.Parse("""{ "props": { "silverMin": 0 } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(0, result.Balance.Props.SilverMin);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void The_least_and_the_most_silver_may_be_the_same_even_none(int silver)
    {
        var result = BalanceFile.Parse($$"""{ "props": { "silverMin": {{silver}}, "silverMax": {{silver}} } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(silver, result.Balance.Props.SilverMin);
        Assert.Equal(silver, result.Balance.Props.SilverMax);
    }

    [Fact]
    public void More_minimum_than_maximum_silver_falls_back_to_both_standards()
    {
        var result = BalanceFile.Parse("""{ "props": { "silverMin": 6, "silverMax": 5 } }""");

        Assert.Equal(Balance.Default.Props, result.Balance.Props);
        var warning = Assert.Single(result.Warnings);
        Assert.Contains("props.silverMin", warning);
        Assert.Contains("props.silverMax", warning);
    }
}
