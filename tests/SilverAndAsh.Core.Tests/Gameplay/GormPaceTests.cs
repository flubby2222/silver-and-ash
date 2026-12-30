using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1372: Gorm is never hidden, yet before his fight begins he does not count
/// as an enemy for the faster walking pace of issue #978. He counts as soon as a player enters his arena or hits him (even
/// from afar), the moment that wakes him; then the plain pace applies, after his death the factor again. Driven through the world's tick.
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

        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        world.Tick(PlayerInput.None);

        Assert.False(world.IsBossFightOn);
        Assert.True(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, world.Player.CurrentWalkSpeed, 0.001f);
    }

    [Fact]
    public void A_hit_from_afar_wakes_Gorm_and_ends_the_fast_pace_without_the_room_sealing()
    {
        var world = GormHallWorld();
        Run(world, PlayerInput.None with { Interact = true }, 1);
        Run(world, PlayerInput.None, 60);
        Assert.True(world.IsAsleep(world.Gorm!));
        Assert.True(world.Player.LevelIsEmpty);

        var gorm = world.Gorm!;
        var direction = Vector3.Normalize(gorm.Body.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f) - world.Player.EyePosition);
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
        Run(world, PlayerInput.None with { Shoot = true }, 1);
        Run(world, PlayerInput.None, 1);

        Assert.False(world.IsAsleep(gorm));
        Assert.False(world.Rooms[1].IsSealed);
        Assert.False(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed, world.Player.CurrentWalkSpeed, 0.001f);
    }
}
