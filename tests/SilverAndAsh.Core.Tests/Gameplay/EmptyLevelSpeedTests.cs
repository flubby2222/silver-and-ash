using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #978: with no enemy alive in the level the player walks <c>player.emptyLevelSpeedFactor</c> times as fast;
/// as soon as one is alive the plain walking speed applies. Driven through the world's tick, never the player alone.
/// </summary>
public class EmptyLevelSpeedTests
{
    private static readonly PlayerBalance Values = Balance.Default.Player;

    // A long corridor along the walking direction (the player at its start), and beside it, behind a wall, a column the
    // ghoul cannot leave it by - so it stays alive without ever reaching the player.
    private static string Map(bool withGhoul)
    {
        var rows = Enumerable.Repeat(".#.", 120).ToList();
        rows[0] = "P#" + (withGhoul ? "G" : ".");
        return string.Join('\n', rows);
    }

    private static GameWorld World(bool withGhoul) =>
        new(LevelParser.Parse(Map(withGhoul)), 1, Balance.Default);

    // Walks straight ahead until at full speed, then reports the speed of the last tick.
    private static float TopSpeedReached(GameWorld world)
    {
        RunTicks(world, JumpTestKit.Forward, 40);
        return world.Player.HorizontalSpeed;
    }

    [Fact]
    public void Without_a_living_enemy_the_player_walks_with_the_factor_from_the_balance()
    {
        var world = World(withGhoul: true);
        world.Ghouls[0].TakeDamage(10_000, []);

        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, TopSpeedReached(world), 0.01f);
    }

    [Fact]
    public void With_a_living_enemy_the_player_walks_at_the_plain_speed()
    {
        var world = World(withGhoul: true);

        Assert.Equal(Values.MaxSpeed, TopSpeedReached(world), 0.01f);
    }

    [Fact]
    public void The_speed_changes_when_the_last_enemy_dies_tick_by_tick()
    {
        var world = World(withGhoul: true);
        Assert.Equal(Values.MaxSpeed, TopSpeedReached(world), 0.01f);

        world.Ghouls[0].TakeDamage(10_000, []);
        RunTicks(world, JumpTestKit.Forward, 40);

        Assert.True(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, world.Player.HorizontalSpeed, 0.01f);
    }

    [Fact]
    public void The_factor_comes_from_the_balance_not_from_the_code()
    {
        var balance = Balance.Default with { Player = Values with { EmptyLevelSpeedFactor = 1.2f } };
        var world = new GameWorld(LevelParser.Parse(Map(withGhoul: true)), 1, balance);
        world.Ghouls[0].TakeDamage(10_000, []);

        Assert.Equal(Values.MaxSpeed * 1.2f, TopSpeedReached(world), 0.01f);
    }

    [Fact]
    public void A_player_not_told_by_a_world_keeps_the_plain_speed()
    {
        var player = new Player(LevelParser.Parse(Map(withGhoul: false)), new Random(0));
        RunTicks(player, JumpTestKit.Forward, 40);

        Assert.False(player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed, player.HorizontalSpeed, 0.01f);
    }

    [Fact]
    public void The_character_sheet_keeps_the_plain_speed_and_the_hands_follow_the_current_one()
    {
        var world = World(withGhoul: true);
        world.Ghouls[0].TakeDamage(10_000, []);
        RunTicks(world, JumpTestKit.Forward, 40);
        var player = world.Player;

        Assert.Equal(Values.MaxSpeed, player.WalkSpeed, 0.001f);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, player.CurrentWalkSpeed, 0.001f);
        Assert.Contains(CharacterSheet.Stats(world, player), row => row.Value.Contains("6 m/s"));
    }

    [Fact]
    public void A_world_that_never_had_an_enemy_keeps_the_plain_speed()
    {
        var world = World(withGhoul: false);

        Assert.Equal(Values.MaxSpeed, TopSpeedReached(world), 0.01f);
    }
}
