using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1146 (follow-up step): the wait of a melee weapon only runs while the weapon is in the hand, also when it is
/// swapped with one on the floor (F, issues #1576 and #1665). What is left when it is put down is found unchanged when it
/// is taken again; a weapon that was never struck is ready. Played tick by tick with the real input and
/// <see cref="Balance.Default"/>.
/// </summary>
public class MeleeWaitInHandTests
{
    private static readonly int BladeWait = SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown);
    private static readonly PlayerInput Hold = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    // Blade in the hand, a club on the floor at the player's feet.
    private static GameWorld NewWorld()
    {
        var level = LevelParser.Parse("P");
        var world = new GameWorld(level, 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [new ExhibitWeapon(WeaponKind.Club, level.CellCenter(0, 0))], []),
        };
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    private static void Tick(GameWorld world, PlayerInput input, int ticks = 1)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input);
        }
    }

    private static void Strike(GameWorld world)
    {
        Tick(world, Hold);
        Tick(world, PlayerInput.None);   // letting go swings
    }

    private static void SwapAtFeet(GameWorld world) => Tick(world, PressF);

    [Fact]
    public void A_struck_blade_put_away_keeps_its_remaining_wait_and_does_not_run_down_on_the_floor()
    {
        var world = NewWorld();
        var player = world.Player;
        Strike(world);
        Assert.False(player.MeleeCooldown.IsReady);

        SwapAtFeet(world);
        Assert.Equal(WeaponKind.Club, player.Melee);
        Assert.True(player.MeleeCooldown.IsReady, "the club was never struck");
        Assert.Equal(WeaponKind.SilverBlade, Assert.Single(world.WeaponDrops).Kind);

        Tick(world, PlayerInput.None, BladeWait * 3);   // much longer than the whole wait
        SwapAtFeet(world);

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.False(player.MeleeCooldown.IsReady, "the wait did not run while the blade was away");
        Assert.InRange(player.MeleeCooldown.RemainingFraction, 0.01f, 1f);
    }

    [Fact]
    public void The_remaining_wait_is_the_same_after_the_swap_back_as_when_put_away()
    {
        var world = NewWorld();
        var player = world.Player;
        Strike(world);
        Tick(world, PlayerInput.None, BladeWait / 3);
        var blade = player.MeleeCooldown;
        var before = blade.RemainingSeconds;
        Assert.True(before > 0f);

        SwapAtFeet(world);   // the player's tick counts the blade's wait once more before F lays it down
        var atPutAway = blade.RemainingSeconds;
        Tick(world, PlayerInput.None, 200);
        SwapAtFeet(world);

        Assert.Same(blade, player.MeleeCooldown);
        // F swaps after the player's own tick: the tick of the swap back counts nothing off the blade, nor did the ticks away.
        Assert.Equal(atPutAway, player.MeleeCooldown.RemainingSeconds, 5);
        Assert.True(atPutAway <= before);
    }

    [Fact]
    public void After_the_swap_back_the_blade_runs_down_in_the_hand_and_is_then_ready()
    {
        var world = NewWorld();
        var player = world.Player;
        Strike(world);
        SwapAtFeet(world);
        Tick(world, PlayerInput.None, 100);
        SwapAtFeet(world);

        var ticks = 0;
        while (!player.MeleeCooldown.IsReady && ticks < BladeWait * 2)
        {
            Tick(world, PlayerInput.None);
            ticks++;
        }

        Assert.True(player.MeleeCooldown.IsReady);
        Assert.InRange(ticks, 1, BladeWait);
    }

    [Fact]
    public void A_weapon_never_struck_is_ready_when_taken_into_the_hand()
    {
        var world = NewWorld();
        var player = world.Player;
        SwapAtFeet(world);
        Assert.True(player.MeleeCooldown.IsReady);
        SwapAtFeet(world);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void Two_weapons_of_one_kind_each_keep_their_own_wait()
    {
        var world = NewWorld();
        var player = world.Player;
        player.EquipMelee(WeaponKind.Club);
        Strike(world);
        Assert.False(player.MeleeCooldown.IsReady);

        SwapAtFeet(world);   // the fresh club in the hand, the struck one on the floor
        Assert.True(player.MeleeCooldown.IsReady);
        SwapAtFeet(world);
        Assert.False(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_charge_does_not_go_over_to_the_weapon_taken_into_the_hand()
    {
        var world = NewWorld();
        var player = world.Player;
        Tick(world, Hold, 20);
        Assert.True(player.MeleeCharge.IsCharging);

        Tick(world, Hold with { Interact = true });   // F with the button still down

        Assert.Equal(WeaponKind.Club, player.Melee);
        Assert.False(player.MeleeCharge.IsCharging);
        Assert.Equal(0f, player.MeleeCharge.Fraction);
    }
}
