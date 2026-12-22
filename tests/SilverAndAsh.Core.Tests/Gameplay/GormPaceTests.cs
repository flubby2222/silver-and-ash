using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1372: Gorm is never hidden, yet before his fight begins (the boss room seals around a player) he does not count
/// as an enemy for the faster walking pace of issue #978. From the start of the fight the plain pace applies, after his
/// death the factor again. Driven through the world's tick.
/// </summary>
public class GormPaceTests
{
    private static readonly PlayerBalance Values = Balance.Default.Player;

    [Fact]
    public void Before_the_fight_Gorm_does_not_count_and_the_player_walks_fast()
    {
        var world = GormHallWorld();

        world.Tick(PlayerInput.None);

        Assert.False(world.IsBossFightOn);
        Assert.True(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, world.Player.CurrentWalkSpeed, 0.001f);
    }

    [Fact]
    public void From_the_start_of_the_fight_the_plain_pace_applies()
    {
        var world = GormHallWorld();
        EnterGormHall(world);

        world.Tick(PlayerInput.None);

        Assert.True(world.IsBossFightOn);
        Assert.False(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed, world.Player.CurrentWalkSpeed, 0.001f);
    }

    [Fact]
    public void After_Gorms_death_the_factor_comes_back()
    {
        var world = GormHallWorld();
        EnterGormHall(world);
        world.Tick(PlayerInput.None);

        world.Gorm!.TakeDamage(10_000, []);
        world.Tick(PlayerInput.None);

        Assert.False(world.IsBossFightOn);
        Assert.True(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, world.Player.CurrentWalkSpeed, 0.001f);
    }
}
