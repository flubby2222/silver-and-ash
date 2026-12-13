using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1146: the wait after a shot only runs while the weapon is in the hand. Put away before the buffer
/// (<see cref="PlayerBalance.RangedPutAwayBuffer"/>), it starts again in full when drawn; put away within the buffer,
/// it is ready when drawn. Played tick by tick with the real input and <see cref="Balance.Default"/>.
/// </summary>
public class RangedWaitInHandTests
{
    private static readonly int PistolWait = SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown);
    private static readonly float Buffer = Balance.Default.Player.RangedPutAwayBuffer;

    // Pistol in slot 0, rifle in slot 1.
    private static Player NewPlayer(Balance? balance = null)
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0), balance: balance ?? Balance.Default);
        player.Equip(1, WeaponKind.Rifle);
        return player;
    }

    private static void Tick(Player player, PlayerInput input, int ticks = 1)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            player.Tick(input);
        }
    }

    private static void Shoot(Player player)
    {
        Tick(player, PlayerInput.None with { Shoot = true });
        Tick(player, PlayerInput.None);   // lets go of the trigger
    }

    private static void Select(Player player, int slot) => Tick(player, PlayerInput.None with { SelectSlot = slot });

    /// <summary>Ticks, counted from now, until the weapon in the hand can shoot (at most <paramref name="limit"/>).</summary>
    private static int TicksUntilReady(Player player, int limit = 400)
    {
        var ticks = 0;
        while (!player.Ranged.Cooldown.IsReady && ticks < limit)
        {
            Tick(player, PlayerInput.None);
            ticks++;
        }

        return ticks;
    }

    private static int PutAwayAfter(int ticksWaited)
    {
        // Wait ticksWaited ticks after the shot, switch away, stay away much longer than any wait, switch back.
        var player = NewPlayer();
        Shoot(player);
        Tick(player, PlayerInput.None, ticksWaited);
        Select(player, 1);
        Tick(player, PlayerInput.None, PistolWait * 3);
        Select(player, 0);
        return TicksUntilReady(player);
    }

    [Fact]
    public void The_wait_does_not_run_while_the_weapon_is_in_the_pocket()
    {
        var player = NewPlayer();
        Shoot(player);
        Tick(player, PlayerInput.None, 3);
        var pistol = player.Ranged;
        Select(player, 1);
        var before = pistol.Cooldown.RemainingFraction;

        Tick(player, PlayerInput.None, PistolWait * 3);

        Assert.Equal(before, pistol.Cooldown.RemainingFraction);
        Assert.False(pistol.Cooldown.IsReady);
    }

    [Fact]
    public void Put_away_before_the_buffer_the_full_wait_runs_again_after_drawing()
    {
        var full = PutAwayAfter(3);

        Assert.InRange(full, PistolWait - 1, PistolWait + 1);
    }

    [Fact]
    public void Shoot_switch_shoot_switch_back_before_the_buffer_costs_the_full_wait_again()
    {
        var player = NewPlayer();
        Shoot(player);
        Tick(player, PlayerInput.None, 5);
        Select(player, 1);
        Assert.True(player.Ranged.Cooldown.IsReady);   // the rifle was never shot
        Shoot(player);
        Select(player, 0);

        Assert.False(player.Ranged.Cooldown.IsReady);
        Assert.Equal(1f, player.RangedWaitRemaining);
        Assert.InRange(TicksUntilReady(player), PistolWait - 1, PistolWait + 1);
    }

    [Fact]
    public void Put_away_within_the_buffer_the_weapon_is_ready_after_drawing()
    {
        var bufferTicks = (int)(PistolWait * Buffer);
        var player = NewPlayer();
        Shoot(player);
        Tick(player, PlayerInput.None, PistolWait - 1 - bufferTicks + 1);   // a few ticks into the last fifth
        Assert.False(player.Ranged.Cooldown.IsReady);
        Select(player, 1);
        Tick(player, PlayerInput.None, 10);

        Select(player, 0);

        Assert.True(player.Ranged.Cooldown.IsReady);
        Assert.Equal(0f, player.RangedWaitRemaining);
        var events = new List<GameEvent>();
        player.Tick(PlayerInput.None with { Shoot = true });
        events.AddRange(player.Events);
        Assert.Contains(events, e => e is ShotFired);
    }

    [Fact]
    public void The_first_tick_outside_the_buffer_still_starts_again_and_the_last_inside_does_not()
    {
        var bufferTicks = (int)(PistolWait * Buffer);
        // Measure the real remaining ticks tick by tick instead of guessing them.
        var outside = 0;
        var inside = 0;
        for (var waited = 0; waited < PistolWait; waited++)
        {
            var player = NewPlayer();
            Shoot(player);
            Tick(player, PlayerInput.None, waited);
            // The switching tick still counts one tick of the wait down before the weapon is put away.
            var fraction = player.Ranged.Cooldown.RemainingFraction - (1f / PistolWait);
            if (player.Ranged.Cooldown.IsReady)
            {
                break;
            }

            Select(player, 1);
            Select(player, 0);
            if (player.Ranged.Cooldown.IsReady)
            {
                inside++;
                Assert.True(fraction <= Buffer, $"Ready after putting away with {fraction:P0} left.");
            }
            else
            {
                outside++;
                Assert.True(fraction > Buffer, $"Not ready after putting away with {fraction:P0} left.");
            }
        }

        Assert.InRange(inside, bufferTicks - 1, bufferTicks + 1);
        Assert.True(outside > inside);
    }

    [Fact]
    public void With_one_weapon_only_the_wait_runs_as_before()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0));
        Shoot(player);

        var ticks = TicksUntilReady(player);

        Assert.InRange(ticks, PistolWait - 3, PistolWait);
        Select(player, 0);   // the same slot: no switch, nothing put away
        Assert.True(player.Ranged.Cooldown.IsReady);
    }

    [Fact]
    public void Selecting_an_empty_slot_puts_nothing_away()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0));
        Shoot(player);
        Tick(player, PlayerInput.None, 3);
        var before = player.RangedWaitRemaining;

        Select(player, 2);   // empty place

        Assert.Equal(WeaponKind.Pistol, player.Ranged.Kind);
        Assert.True(player.RangedWaitRemaining <= before);
        Assert.True(player.RangedWaitRemaining > 0f);
    }

    [Fact]
    public void Without_a_buffer_a_weapon_put_away_during_its_wait_always_starts_again()
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { RangedPutAwayBuffer = 0f } };
        var player = NewPlayer(balance);
        Shoot(player);
        Tick(player, PlayerInput.None, PistolWait - 5);
        Assert.False(player.Ranged.Cooldown.IsReady);

        Select(player, 1);
        Select(player, 0);

        Assert.Equal(1f, player.RangedWaitRemaining);
    }

    [Fact]
    public void Each_player_keeps_their_own_wait()
    {
        var one = NewPlayer();
        var two = NewPlayer();
        Shoot(one);
        Shoot(two);
        Tick(one, PlayerInput.None, 3);
        Tick(two, PlayerInput.None, 3);

        Select(one, 1);
        Tick(one, PlayerInput.None, 30);
        Tick(two, PlayerInput.None, 30);

        Assert.True(two.Ranged.Cooldown.RemainingFraction < 1f);
        Assert.Equal(1f, one.RangedSlots[0]!.Cooldown.RemainingFraction);
    }

    [Fact]
    public void The_wait_reported_is_the_one_of_the_weapon_in_the_hand_not_of_a_place()
    {
        var player = NewPlayer();   // pistol in place 0, rifle in place 1
        Select(player, 1);
        Assert.Equal(0f, player.RangedWaitRemaining);

        Shoot(player);   // the rifle, in place 1

        Assert.Equal(WeaponKind.Rifle, player.Ranged.Kind);
        Assert.True(player.RangedWaitRemaining > 0f);
        Assert.True(player.RangedSlots[0]!.Cooldown.IsReady);
        Tick(player, PlayerInput.None, 10);
        Assert.Equal(player.RangedSlots[1]!.Cooldown.RemainingFraction, player.RangedWaitRemaining);
        Select(player, 0);
        Assert.Equal(0f, player.RangedWaitRemaining);   // the pistol was never shot
    }

    private static Player FullHandsAfterAShot()
    {
        var player = NewPlayer();
        player.Equip(2, WeaponKind.Blunderbuss);
        Shoot(player);
        Tick(player, PlayerInput.None, 3);   // well before the buffer
        return player;
    }

    [Fact]
    public void Swapping_the_weapon_in_the_hand_for_one_from_the_bag_settles_its_wait_like_putting_it_away()
    {
        var player = FullHandsAfterAShot();
        var pistol = player.Ranged;
        player.Stow(WeaponKind.Rifle);
        player.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });

        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0) });

        Assert.NotSame(pistol, player.Ranged);
        Assert.Equal(1f, pistol.Cooldown.RemainingFraction);
        Assert.Same(pistol, player.BagRanged(0));
    }

    [Fact]
    public void Dropping_the_weapon_in_the_hand_settles_its_wait_like_putting_it_away()
    {
        var player = FullHandsAfterAShot();
        var pistol = player.Ranged;
        player.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });

        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Ranged, 0, Drop: true) });

        Assert.NotSame(pistol, player.Ranged);
        Assert.Equal(1f, pistol.Cooldown.RemainingFraction);
    }
}
