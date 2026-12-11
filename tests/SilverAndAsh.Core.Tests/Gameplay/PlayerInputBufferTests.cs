using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Input buffering (issue #1024): a melee press shortly before the blade has recovered from the last swing starts the
/// next charge in the first tick the cooldown allows. Every test plays a script tick by tick and reads the ticks from
/// the events the player really reports; all durations come from <see cref="Balance.Default"/>.
/// </summary>
public class PlayerInputBufferTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly int Cooldown = SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown);
    private static readonly int Window = SimulationClock.SecondsToTicks(Balance.Default.Player.AttackBufferWindow);

    // The opening swing: pressed in tick 0, let go in tick 1 - the swing (and with it the cooldown) comes in tick 1.
    private const int Swing = 1;

    // The first tick in which the cooldown of the opening swing allows the next charge.
    private static int Ready => Swing + Cooldown;

    private static string Corridor => string.Join('\n', Enumerable.Repeat(".", 60).Prepend("P"));

    private static Player NewPlayer(Balance? balance = null) =>
        new(LevelParser.Parse(Corridor), new Random(0), balance: balance);

    /// <summary>
    /// Plays ticks 0 to <paramref name="lastTick"/>: the opening swing, then what <paramref name="script"/> gives for
    /// each later tick. <paramref name="before"/> runs before each tick (to hurt or rearm the player). Returns every
    /// event with the tick it came in.
    /// </summary>
    private static List<(int Tick, GameEvent Event)> Play(
        Player player, int lastTick, Func<int, PlayerInput> script, Action<int>? before = null)
    {
        var seen = new List<(int, GameEvent)>();
        for (var tick = 0; tick <= lastTick; tick++)
        {
            before?.Invoke(tick);
            player.Tick(tick == 0 ? Melee : tick == Swing ? PlayerInput.None : script(tick));
            seen.AddRange(player.Events.Select(e => (tick, e)));
        }

        // The opening swing came where the script expects it.
        Assert.Equal(Swing, seen.First(e => e.Item2 is MeleeSwung).Item1);
        return seen;
    }

    /// <summary>The ticks in which a charge started, after the opening swing.</summary>
    private static List<int> Starts(List<(int Tick, GameEvent Event)> seen) =>
        seen.Where(e => e.Tick > Swing && e.Event is MeleeChargeStarted).Select(e => e.Tick).ToList();

    /// <summary>The ticks in which a swing came, after the opening swing.</summary>
    private static List<int> Swings(List<(int Tick, GameEvent Event)> seen) =>
        seen.Where(e => e.Tick > Swing && e.Event is MeleeSwung).Select(e => e.Tick).ToList();

    /// <summary>A single tap (press, let go) in tick <paramref name="pressTick"/>.</summary>
    private static Func<int, PlayerInput> TapAt(int pressTick) => tick => tick == pressTick ? Melee : PlayerInput.None;

    [Fact]
    public void The_window_is_shorter_than_the_blade_cooldown()
    {
        // Otherwise the tests below could not press too early; a press right after the swing would always count.
        Assert.InRange(Window, 1, Cooldown - 3);
    }

    [Theory]
    [InlineData(0)]   // the earliest press the window keeps: the cooldown has exactly Window ticks left
    [InlineData(1)]
    [InlineData(-1)]  // the last tick before the blade is ready (the far end of the window)
    public void A_press_in_the_window_starts_the_charge_in_the_first_ready_tick(int fromWindowStart)
    {
        var pressTick = fromWindowStart < 0 ? Ready - 1 : Ready - Window + fromWindowStart;
        var player = NewPlayer();

        var seen = Play(player, Ready + Window, TapAt(pressTick));

        Assert.Equal([Ready], Starts(seen));
        Assert.Equal([Ready + 1], Swings(seen));   // let go already: the swing follows in the next tick, as for a tap
    }

    [Fact]
    public void The_first_ready_tick_is_the_one_where_the_cooldown_ends()
    {
        // Without the buffer a press in tick Ready would start the charge at once - one tick earlier it is not ready.
        var player = NewPlayer();
        Play(player, Ready - 1, _ => PlayerInput.None);
        Assert.False(player.MeleeCooldown.IsReady);

        player.Tick(PlayerInput.None);

        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_press_one_tick_before_the_window_is_lost()
    {
        var player = NewPlayer();

        var seen = Play(player, Ready + (2 * Window), TapAt(Ready - Window - 1));

        Assert.Empty(Starts(seen));
        Assert.Empty(Swings(seen));
        Assert.False(player.HasBufferedMelee);
    }

    [Fact]
    public void A_remembered_press_runs_out_with_its_window()
    {
        // Pressed right after the swing - far too early: still remembered Window ticks later, gone in the tick after.
        const int PressTick = Swing + 1;
        var player = NewPlayer();
        Play(player, PressTick + Window, TapAt(PressTick));
        Assert.True(player.HasBufferedMelee);

        player.Tick(PlayerInput.None);

        Assert.False(player.HasBufferedMelee);
        Assert.False(player.MeleeCooldown.IsReady);   // it ran out by itself, not because a charge used it
    }

    [Fact]
    public void Pressing_again_and_again_in_the_window_brings_exactly_one_swing()
    {
        // Pressed every other tick from the swing on (like the fight bot) and let go right after the buffered start.
        var player = NewPlayer();
        var seen = Play(
            player, Ready + Window,
            tick => tick < Ready && (tick - Swing) % 2 == 0 ? Melee : PlayerInput.None);

        Assert.Equal([Ready], Starts(seen));
        Assert.Equal([Ready + 1], Swings(seen));
    }

    [Fact]
    public void A_used_press_is_gone_even_when_the_window_is_longer_than_the_cooldown()
    {
        // A window of two cooldowns would still hold the press after the swing it started - it must not start a second.
        var seconds = 2f * Balance.Default.Blade.Cooldown;
        var balance = Balance.Default with { Player = Balance.Default.Player with { AttackBufferWindow = seconds } };
        var player = NewPlayer(balance);

        var seen = Play(player, Ready + (3 * Cooldown), TapAt(Swing + 1));

        Assert.Equal([Ready], Starts(seen));
        Assert.Equal([Ready + 1], Swings(seen));
        Assert.False(player.HasBufferedMelee);
    }

    [Fact]
    public void A_fresh_press_in_the_ready_tick_uses_up_a_remembered_one()
    {
        // Tapped before and again in the first ready tick: one start, and nothing is left for the next cooldown, even
        // with a window of two cooldowns.
        var seconds = 2f * Balance.Default.Blade.Cooldown;
        var balance = Balance.Default with { Player = Balance.Default.Player with { AttackBufferWindow = seconds } };
        var player = NewPlayer(balance);

        var seen = Play(
            player, Ready + (3 * Cooldown),
            tick => tick == Ready - 2 || tick == Ready ? Melee : PlayerInput.None);

        Assert.Equal([Ready], Starts(seen));
        Assert.Equal([Ready + 1], Swings(seen));
    }

    [Fact]
    public void A_press_right_after_a_buffered_start_holds_the_charge_instead_of_starting_it_again()
    {
        // Tapped before the blade was ready: the charge starts in tick Ready with the button already let go. A fresh
        // press in the next tick only holds it - one start, one swing when it is let go.
        var player = NewPlayer();
        var seen = Play(
            player, Ready + Window,
            tick => tick == Ready - 2 || tick == Ready + 1 ? Melee : PlayerInput.None);

        Assert.Equal([Ready], Starts(seen));
        var swing = Assert.Single(seen, e => e.Tick > Swing && e.Event is MeleeSwung);
        Assert.Equal(Ready + 2, swing.Tick);
        Assert.Equal(1f / player.MeleeCharge.FullTicks, ((MeleeSwung)swing.Event).Charge, 0.0001f);
    }

    [Fact]
    public void A_press_held_through_the_end_of_the_cooldown_charges_from_the_first_ready_tick()
    {
        var player = NewPlayer();
        const int Held = 5;
        var seen = Play(
            player, Ready + Held + 2,
            tick => tick >= Ready - Window && tick <= Ready + Held ? Melee : PlayerInput.None);

        Assert.Equal([Ready], Starts(seen));
        var swing = Assert.Single(seen, e => e.Tick > Swing && e.Event is MeleeSwung);
        Assert.Equal(Ready + Held + 1, swing.Tick);
        Assert.Equal((float)Held / player.MeleeCharge.FullTicks, ((MeleeSwung)swing.Event).Charge, 0.0001f);
    }

    [Fact]
    public void A_press_during_a_dash_starts_the_charge_in_the_first_ready_tick()
    {
        // Jump right after the swing, dash one tick before the press: the press falls into the dash. Since issue #1025
        // the dash breaks off the blade's recovery - the first ready tick is the one after the dash, no longer Ready.
        var dashTick = Ready - Window - 1;
        var firstReady = dashTick + SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);
        Assert.InRange(firstReady, dashTick + 2, Ready - 1);   // the dash really is shorter than the recovery left
        var player = NewPlayer();
        var dashingAtPress = false;
        var seen = Play(
            player, Ready + Window,
            tick => tick == Swing + 1 ? PlayerInput.None with { Jump = true }
                : tick == dashTick ? PlayerInput.None with { Dash = true }
                : tick == dashTick + 1 ? Melee
                : PlayerInput.None,
            before: tick => dashingAtPress |= tick == dashTick + 2 && player.IsDashing);

        Assert.True(dashingAtPress);
        Assert.Single(seen, e => e.Event is PlayerDashed);
        Assert.Equal([firstReady], Starts(seen));
        Assert.Equal([firstReady + 1], Swings(seen));
    }

    [Fact]
    public void A_dead_player_keeps_no_remembered_press()
    {
        var player = NewPlayer();
        Play(player, Ready - Window, TapAt(Ready - Window));
        Assert.True(player.HasBufferedMelee);

        player.TakeDamage(player.Health, new List<GameEvent>());
        player.Tick(PlayerInput.None);

        Assert.True(player.IsDead);
        Assert.False(player.HasBufferedMelee);
    }

    [Fact]
    public void Another_melee_weapon_does_not_swing_from_a_press_meant_for_the_old_one()
    {
        // The new weapon comes ready: a press remembered for the blade would start it at once in the next tick.
        var player = NewPlayer();
        var seen = Play(
            player, Ready + Window, TapAt(Ready - 1),
            before: tick =>
            {
                if (tick == Ready)
                {
                    Assert.True(player.HasBufferedMelee);
                    player.EquipMelee(WeaponKind.Club);
                }
            });

        Assert.Empty(Starts(seen));
        Assert.False(player.HasBufferedMelee);
    }

    [Fact]
    public void Each_player_remembers_their_own_press()
    {
        // Player A taps in the window, player B, two ticks behind, swings and never presses again: only A swings in
        // A's first ready tick. Then B taps in its own window and starts in B's first ready tick - A is not moved.
        var a = NewPlayer();
        var b = NewPlayer();
        var seenA = new List<int>();
        var seenB = new List<int>();
        const int Behind = 2;
        for (var tick = 0; tick <= Ready + Behind + Window; tick++)
        {
            a.Tick(tick == 0 ? Melee : tick == Ready - 1 ? Melee : PlayerInput.None);
            var tickB = tick - Behind;
            b.Tick(tickB == 0 ? Melee : tickB == Ready - Window ? Melee : PlayerInput.None);
            seenA.AddRange(a.Events.OfType<MeleeChargeStarted>().Select(_ => tick));
            seenB.AddRange(b.Events.OfType<MeleeChargeStarted>().Select(_ => tick));
        }

        Assert.Equal([0, Ready], seenA);
        Assert.Equal([Behind, Ready + Behind], seenB);
    }

    [Fact]
    public void A_window_of_zero_remembers_nothing()
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { AttackBufferWindow = 0f } };
        var player = NewPlayer(balance);

        var seen = Play(player, Ready + Window, TapAt(Ready - 1));

        Assert.Empty(Starts(seen));
    }

    [Fact]
    public void A_fresh_press_in_the_first_ready_tick_starts_at_once_as_before()
    {
        var player = NewPlayer();

        var seen = Play(player, Ready + Window, TapAt(Ready));

        Assert.Equal([Ready], Starts(seen));
        Assert.False(player.HasBufferedMelee);
    }
}
