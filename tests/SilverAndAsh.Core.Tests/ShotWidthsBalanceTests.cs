namespace SilverAndAsh.Core.Tests;

/// <summary>The radii of the shots in the balancing file (issue #1028): what it takes and what it refuses.</summary>
public class ShotWidthsBalanceTests
{
    public static TheoryData<string> Weapons => ["pistol", "rifle", "blunderbuss", "stakeCrossbow", "throwingKnives"];

    private static ShotWidthBalance Of(Balance balance, string weapon) => weapon switch
    {
        "pistol" => balance.ShotWidths.Pistol,
        "rifle" => balance.ShotWidths.Rifle,
        "blunderbuss" => balance.ShotWidths.Blunderbuss,
        "stakeCrossbow" => balance.ShotWidths.StakeCrossbow,
        _ => balance.ShotWidths.ThrowingKnives,
    };

    private static BalanceLoadResult Parse(string weapon, string enemies, string world) =>
        BalanceFile.Parse($$"""{ "shotWidths": { "{{weapon}}": { "enemies": {{enemies}}, "world": {{world}} } } }""");

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_shot_may_be_a_line_and_as_wide_for_the_stone_as_for_an_enemy(string weapon)
    {
        var line = Parse(weapon, "0", "0");
        Assert.Empty(line.Warnings);
        Assert.Equal(new ShotWidthBalance(), Of(line.Balance, weapon));

        var widest = Parse(weapon, "0.25", "0.25");
        Assert.Empty(widest.Warnings);
        Assert.Equal(new ShotWidthBalance { Enemies = 0.25f, World = 0.25f }, Of(widest.Balance, weapon));
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_shot_too_wide_or_wider_for_the_stone_than_for_an_enemy_falls_back_to_its_standard(string weapon)
    {
        foreach (var (enemies, world) in new[] { ("0.26", "0"), ("0.1", "0.11") })
        {
            var result = Parse(weapon, enemies, world);

            Assert.Contains($"shotWidths.{weapon}", Assert.Single(result.Warnings));
            Assert.Equal(Of(Balance.Default, weapon), Of(result.Balance, weapon));
        }
    }

    [Theory]
    [InlineData("bloodBolt", "radius", "worldRadius")]
    [InlineData("crossbowSkeleton", "boltRadius", "boltWorldRadius")]
    public void The_ball_of_an_enemys_shot_is_never_wider_for_the_stone_than_for_a_player(string section, string player, string world)
    {
        Assert.Empty(BalanceFile.Parse($$"""{ "{{section}}": { "{{player}}": 0.2, "{{world}}": 0.2 } }""").Warnings);
        Assert.Empty(BalanceFile.Parse($$"""{ "{{section}}": { "{{world}}": 0 } }""").Warnings);

        var refused = BalanceFile.Parse($$"""{ "{{section}}": { "{{player}}": 0.2, "{{world}}": 0.21 } }""");

        Assert.Contains($"{section}.{world}", Assert.Single(refused.Warnings));
        Assert.Equal(Balance.Default.BloodBolt, refused.Balance.BloodBolt);
        Assert.Equal(Balance.Default.CrossbowSkeleton, refused.Balance.CrossbowSkeleton);
    }
}
