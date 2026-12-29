using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The value list of the level up window (issue #1326): what a pointed card changes, read from the real rules.</summary>
public class LevelUpSheetTests
{
    private static readonly Balance Default = Balance.Default;

    // Every level up offers the whole pool - so a test can choose any boon.
    private static readonly Balance OfferAll = Default with { Boons = Default.Boons with { Offered = Enum.GetValues<Boon>().Length } };

    private static GameWorld World() => new(LevelParser.Parse("P"), balance: Default);

    // One more level up whose boon waits.
    private static void LevelUp(Player player) =>
        player.AddExperience(player.ExperienceToNextLevel - player.Experience, []);

    private static LevelUpRow Row(LevelUpValues values, string label) => values.Rows.Single(row => row.Label == label);

    [Fact]
    public void The_level_row_always_changes_by_one_and_other_rows_stay_without_a_preview()
    {
        var world = World();
        LevelUp(world.Player);

        var values = LevelUpSheet.For(world, world.Player, null);

        Assert.Equal(0, values.FromLevel);
        Assert.Equal(1, values.ToLevel);
        Assert.Equal(new LevelUpRow("Level", "0", "1"), values.Rows[0]);
        Assert.All(values.Rows.Skip(1).Where(row => row.Label != "Skill points"), row => Assert.False(row.Changed));
    }

    [Theory]
    [InlineData(Boon.Health, "Health")]
    [InlineData(Boon.Damage, "Melee")]
    [InlineData(Boon.StaminaRegen, "Stamina regen")]
    [InlineData(Boon.Experience, "Experience")]
    [InlineData(Boon.CritDamage, "Crit damage")]
    public void A_previewed_boon_changes_its_own_row_and_no_other(Boon boon, string label)
    {
        var world = World();
        LevelUp(world.Player);

        var values = LevelUpSheet.For(world, world.Player, boon);

        var changed = values.Rows.Where(row => row.Changed && row.Label != "Level").Select(row => row.Label).ToList();
        Assert.Equal(label, changed.Single(name => name != "Ranged" && name != "Skill points"));
        Assert.DoesNotContain(changed, name => name is "Speed" or "Stamina");
    }

    [Fact]
    public void The_damage_preview_uses_the_damage_rules_of_the_world()
    {
        var world = World();
        LevelUp(world.Player);
        var before = LevelUpSheet.For(world, world.Player, null).Rows.Single(row => row.Label == "Melee").Before;

        var after = Row(LevelUpSheet.For(world, world.Player, Boon.Damage), "Melee").After;

        Assert.True(int.Parse(after!) > int.Parse(before));
    }

    [Fact]
    public void The_health_preview_raises_health_and_the_maximum_by_the_boon_amount()
    {
        var world = World();
        LevelUp(world.Player);
        var player = world.Player;
        var amount = Default.Boons.Health;

        var row = Row(LevelUpSheet.For(world, player, Boon.Health), "Health");

        Assert.Equal($"{player.Health} / {player.MaxHealth}", row.Before);
        Assert.Equal($"{player.Health + amount} / {player.MaxHealth + amount}", row.After);
    }

    [Fact]
    public void Several_waiting_level_ups_start_from_the_oldest()
    {
        var world = World();
        LevelUp(world.Player);
        LevelUp(world.Player);

        var values = LevelUpSheet.For(world, world.Player, null);

        Assert.Equal(2, world.Player.PendingBoons);
        Assert.Equal(0, values.FromLevel);
        Assert.Equal(1, values.ToLevel);
    }

    [Fact]
    public void A_level_that_is_a_multiple_of_the_step_brings_a_skill_point_row_and_footer()
    {
        var world = World();
        var step = Default.Skills.LevelsPerPoint;
        for (var i = 0; i < step; i++)
        {
            LevelUp(world.Player);
        }

        // Choose all but the last waiting level up, so the window is on the one reaching the step.
        for (var i = 0; i < step - 1; i++)
        {
            Assert.True(world.Player.Choose(world.Player.CurrentOffer[0], []));
        }

        var values = LevelUpSheet.For(world, world.Player, null);

        Assert.Equal(step, values.ToLevel);
        Assert.True(values.NewSkillPoint);
        Assert.Equal(new LevelUpRow("Skill points", "0", "1"), Row(values, "Skill points"));
        Assert.Equal("New skill point", values.Footer);
    }

    [Fact]
    public void A_level_between_two_points_names_the_next_one()
    {
        var world = World();
        LevelUp(world.Player);

        var values = LevelUpSheet.For(world, world.Player, null);

        Assert.False(values.NewSkillPoint);
        Assert.DoesNotContain(values.Rows, row => row.Label == "Skill points");
        Assert.Equal($"Next skill point: level {Default.Skills.LevelsPerPoint}", values.Footer);
    }

    [Fact]
    public void Boons_chosen_before_enter_the_old_value_and_the_late_case_changes_on_top()
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: OfferAll);
        var player = world.Player;
        var step = Default.Skills.LevelsPerPoint;
        for (var i = 0; i < (2 * step) - 1; i++)
        {
            LevelUp(player);
            Assert.True(player.Choose(Boon.Health, []));
        }

        LevelUp(player);
        var values = LevelUpSheet.For(world, player, Boon.Health);

        Assert.Equal((2 * step) - 1, values.FromLevel);
        Assert.Equal(2 * step, values.ToLevel);
        Assert.Equal(new LevelUpRow("Skill points", "1", "2"), Row(values, "Skill points"));
        Assert.Equal($"{player.Health} / {player.MaxHealth}", Row(values, "Health").Before);
        Assert.NotNull(Row(values, "Health").After);
    }

    [Theory]
    [InlineData(Boon.Health, 1)]
    [InlineData(Boon.Damage, 1)]
    [InlineData(Boon.StaminaRegen, 1)]
    [InlineData(Boon.Experience, 1)]
    [InlineData(Boon.Health, 4)]
    [InlineData(Boon.Damage, 4)]
    [InlineData(Boon.StaminaRegen, 4)]
    [InlineData(Boon.Experience, 4)]
    [InlineData(Boon.CritDamage, 1)]
    [InlineData(Boon.CritDamage, 4)]
    public void The_preview_of_a_boon_equals_the_values_after_the_real_choice(Boon boon, int levelUps)
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: OfferAll);
        var player = world.Player;
        for (var i = 0; i < levelUps; i++)
        {
            LevelUp(player);
        }

        // Earlier boons of the same kind count too (the damage rules and the sums grow with them).
        for (var i = 0; i < levelUps - 1; i++)
        {
            Assert.True(player.Choose(boon, []));
        }

        var preview = LevelUpSheet.For(world, player, boon);
        Assert.True(player.Choose(boon, []));
        var after = LevelUpSheet.For(world, player, null);

        var rows = preview.Rows.Where(row => row.Label is not ("Level" or "Skill points")).ToList();
        Assert.Equal(9, rows.Count);   // one more since issue #1551: "Crit damage", and since #1595: "Stagger chance"
        foreach (var row in rows)
        {
            Assert.Equal(Row(after, row.Label).Before, row.After ?? row.Before);
        }
    }
}
