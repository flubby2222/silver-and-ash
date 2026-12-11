using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Which action breaks off which (issue #1025): a dodge or dash breaks off the recovery of a swing and a reload. Every
/// test plays tick by tick and reads the ticks from the events the player really reports; all durations come from
/// <see cref="Balance.Default"/>.
/// </summary>
public class PlayerActionPriorityTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Evade = PlayerInput.None with { Dash = true };
    private static readonly PlayerInput Jump = PlayerInput.None with { Jump = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Reload = PlayerInput.None with { Reload = true };

    private static readonly int DashTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);
    private static readonly int DodgeTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DodgeDuration);
    private static readonly int BladeCooldown = SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown);
    private static readonly int AxeCooldown = SimulationClock.SecondsToTicks(Balance.Default.HuntersAxe.Cooldown);

    private static string Corridor => string.Join('\n', Enumerable.Repeat(".", 60).Prepend("P"));

    private static Player NewPlayer() => new(LevelParser.Parse(Corridor), new Random(0));

    /// <summary>Plays ticks 0 to <paramref name="lastTick"/> from <paramref name="script"/>; every event with its tick.</summary>
    private static List<(int Tick, GameEvent Event)> Play(
        Player player, int lastTick, Func<int, PlayerInput> script, Action<int>? before = null)
    {
        var seen = new List<(int, GameEvent)>();
        for (var tick = 0; tick <= lastTick; tick++)
        {
            before?.Invoke(tick);
            player.Tick(script(tick));
            seen.AddRange(player.Events.Select(e => (tick, e)));
        }

        return seen;
    }

    private static List<int> TicksOf<T>(List<(int Tick, GameEvent Event)> seen) =>
        seen.Where(e => e.Event is T).Select(e => e.Tick).ToList();

    // A swing in tick 1 (pressed in 0), a jump in 2, the dash in tick DashAt - in the air, with the recovery running.
    private const int DashAt = 4;

    /// <summary>Swing, jump, dash in the air - and what <paramref name="after"/> gives from the tick after the dash on.</summary>
    private static Func<int, PlayerInput> SwingJumpDash(Func<int, PlayerInput> after) => tick => tick switch
    {
        0 => Melee,
        1 => PlayerInput.None,
        2 => Jump,
        DashAt => Evade,
        _ when tick > DashAt => after(tick),
        _ => PlayerInput.None,
    };

    // ---- Dash and dodge break off the recovery of a swing ---------------------------------------------------------

    [Fact]
    public void A_dash_ends_the_blade_recovery_with_itself()
    {
        // The blade swung in tick 1 and would be ready in 1 + BladeCooldown; the dash makes it ready the tick after it.
        Assert.InRange(DashAt + DashTicks, 2, BladeCooldown);   // the dash ends before the recovery would
        var player = NewPlayer();

        // The last dash tick: still dashing in it, the blade not yet ready.
        var seen = Play(player, DashAt + DashTicks - 1, SwingJumpDash(_ => PlayerInput.None));
        Assert.Equal([DashAt], TicksOf<PlayerDashed>(seen));
        Assert.False(player.MeleeCooldown.IsReady);

        // The tick after the dash: ready.
        player.Tick(PlayerInput.None);
        Assert.False(player.IsDashing);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_remembered_press_from_the_dash_starts_once_in_the_first_tick_after_it()
    {
        // Pressed in the second dash tick (the recovery still runs): the charge starts in the first tick that is no
        // dash tick, exactly once, never in the middle of the dash - and the swing follows when the button is let go.
        var player = NewPlayer();
        var seen = Play(player, DashAt + DashTicks + BladeCooldown,
            SwingJumpDash(tick => tick == DashAt + 1 ? Melee : PlayerInput.None));
        var starts = TicksOf<MeleeChargeStarted>(seen);
        var swings = TicksOf<MeleeSwung>(seen);

        Assert.Single(seen, e => e.Event is PlayerDashed);
        Assert.Equal([0, DashAt + DashTicks], starts);
        Assert.Equal([1, DashAt + DashTicks + 1], swings);
    }

    [Fact]
    public void No_charge_starts_in_the_middle_of_the_dash()
    {
        // The press held through the whole dash: the recovery is broken off, but the blade is only ready after it.
        var player = NewPlayer();
        var chargingInDash = false;
        var seen = Play(player, DashAt + DashTicks + 2,
            SwingJumpDash(tick => tick < DashAt + DashTicks ? Melee : PlayerInput.None),
            before: tick => chargingInDash |= player.IsDashing && player.MeleeCharge.IsCharging);

        Assert.False(chargingInDash);
        Assert.Equal([0, DashAt + DashTicks], TicksOf<MeleeChargeStarted>(seen));
    }

    [Fact]
    public void A_dash_in_the_recovery_moves_in_the_tick_it_is_pressed()
    {
        var player = NewPlayer();
        var speedBefore = 0f;
        var seen = Play(player, DashAt, SwingJumpDash(_ => PlayerInput.None),
            before: tick => { if (tick == DashAt) speedBefore = player.Velocity.Length(); });

        Assert.False(player.MeleeCooldown.IsReady);   // the recovery was running when the dash came
        Assert.Equal([DashAt], TicksOf<PlayerDashed>(seen));
        Assert.True(player.IsDashing);
        Assert.True(player.Velocity.Length() > speedBefore);
    }

    [Fact]
    public void A_dodge_ends_the_axe_recovery_with_itself()
    {
        Assert.InRange(1 + DodgeTicks, 2, AxeCooldown);   // the axe recovers longer than a dodge lasts
        var player = NewPlayer();
        player.EquipMelee(WeaponKind.HuntersAxe);
        var groundedAtDodge = false;

        // Swung in tick 1, dodged in tick 2: the last dodge tick is 1 + DodgeTicks - not ready in it.
        var seen = Play(player, 1 + DodgeTicks, tick => tick switch
        {
            0 => Melee,
            2 => Evade,
            _ => PlayerInput.None,
        }, before: tick => groundedAtDodge |= tick == 2 && player.IsGrounded);

        Assert.True(groundedAtDodge);
        Assert.Equal([1], TicksOf<MeleeSwung>(seen));
        Assert.Equal([2], TicksOf<PlayerDodged>(seen));
        Assert.False(player.MeleeCooldown.IsReady);

        // The tick after the dodge: ready, long before the axe's own recovery would end.
        player.Tick(PlayerInput.None);
        Assert.False(player.IsDodging);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_dodge_never_lengthens_a_recovery_that_ends_sooner()
    {
        // Blade swung in tick 1, dodge started late in the recovery: the blade is ready when it would be anyway.
        var dodgeAt = BladeCooldown - 2;
        Assert.InRange(dodgeAt, 2, BladeCooldown);
        var player = NewPlayer();

        // Swung in tick 1: the blade is ready in tick 1 + BladeCooldown, in the middle of the dodge.
        Play(player, BladeCooldown, tick => tick switch
        {
            0 => Melee,
            _ when tick == dodgeAt => Evade,
            _ => PlayerInput.None,
        });
        Assert.False(player.MeleeCooldown.IsReady);

        player.Tick(PlayerInput.None);

        Assert.True(player.IsDodging);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_swing_let_go_in_the_tick_of_the_dodge_still_hits_and_keeps_its_full_recovery()
    {
        // The swing comes in the same tick as the dodge, after it: it is a new decision, nothing breaks it off.
        var player = NewPlayer();
        var seen = Play(player, 1 + BladeCooldown - 1, tick => tick switch
        {
            0 => Melee,
            1 => Evade,
            _ => PlayerInput.None,
        });

        Assert.Equal([1], TicksOf<PlayerDodged>(seen));
        Assert.Equal([1], TicksOf<MeleeSwung>(seen));
        Assert.False(player.MeleeCooldown.IsReady);   // full recovery: ready only in tick 1 + BladeCooldown

        player.Tick(PlayerInput.None);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_dodge_without_stamina_breaks_off_nothing()
    {
        var player = NewPlayer();
        player.EquipMelee(WeaponKind.HuntersAxe);
        player.Tick(Melee);
        player.Tick(PlayerInput.None);   // the swing: the axe recovers
        while (player.Stamina.TryPay())
        {
        }

        player.Tick(Evade);   // tick 2

        Assert.DoesNotContain(player.Events, e => e is PlayerDodged);
        for (var tick = 3; tick <= AxeCooldown; tick++)
        {
            player.Tick(PlayerInput.None);
        }

        Assert.False(player.MeleeCooldown.IsReady);   // still the full axe recovery: ready only in tick 1 + AxeCooldown
        player.Tick(PlayerInput.None);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    // ---- Dash and dodge break off a reload ------------------------------------------------------------------------

    /// <summary>Fires one round, waits for the pistol, then presses R: the reload runs.</summary>
    private static void StartReload(Player player)
    {
        player.Tick(Shoot);
        for (var tick = 0; tick <= SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown); tick++)
        {
            player.Tick(PlayerInput.None);
        }

        player.Tick(Reload);
        Assert.Contains(player.Events, e => e is ReloadStarted);
    }

    [Fact]
    public void A_dodge_breaks_off_the_reload_and_the_next_one_starts_from_the_beginning()
    {
        var player = NewPlayer();
        StartReload(player);
        var rounds = player.Ranged.Magazine.Rounds;
        player.Tick(PlayerInput.None);
        Assert.True(player.Ranged.Magazine.ReloadProgress > 0f);

        player.Tick(Evade);

        Assert.Contains(player.Events, e => e is PlayerDodged);
        Assert.Contains(player.Events, e => e is ReloadCancelled);
        Assert.False(player.Ranged.Magazine.IsReloading);
        Assert.Equal(rounds, player.Ranged.Magazine.Rounds);

        // A new R needs the whole reload time again: no progress was kept.
        var reloadTicks = player.Ranged.Magazine.ReloadTicks;
        player.Tick(Reload);
        Assert.Contains(player.Events, e => e is ReloadStarted);
        var finished = new List<int>();
        for (var tick = 1; tick <= reloadTicks; tick++)
        {
            player.Tick(PlayerInput.None);
            if (player.Events.Any(e => e is ReloadFinished))
            {
                finished.Add(tick);
            }
        }

        Assert.Equal([reloadTicks], finished);
    }

    [Fact]
    public void A_dash_breaks_off_the_reload()
    {
        var player = NewPlayer();
        StartReload(player);
        player.Tick(Jump);
        player.Tick(PlayerInput.None);
        Assert.False(player.IsGrounded);
        Assert.True(player.Ranged.Magazine.IsReloading);

        player.Tick(Evade);

        Assert.Contains(player.Events, e => e is PlayerDashed);
        Assert.Contains(player.Events, e => e is ReloadCancelled);
        Assert.False(player.Ranged.Magazine.IsReloading);
    }

    [Fact]
    public void R_pressed_in_the_tick_of_the_dodge_starts_a_reload_that_runs()
    {
        // The dodge comes first in the tick; the reload pressed with it is a new decision and runs.
        var player = NewPlayer();
        player.Tick(Shoot);
        for (var tick = 0; tick <= SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown); tick++)
        {
            player.Tick(PlayerInput.None);
        }

        player.Tick(Evade with { Reload = true });

        Assert.Contains(player.Events, e => e is PlayerDodged);
        Assert.Contains(player.Events, e => e is ReloadStarted);
        Assert.DoesNotContain(player.Events, e => e is ReloadCancelled);
        Assert.True(player.Ranged.Magazine.IsReloading);
    }

    [Fact]
    public void A_dodge_leaves_the_ranged_recovery_as_it_is()
    {
        var player = NewPlayer();
        player.Tick(Shoot);
        var left = player.Ranged.Cooldown.RemainingSeconds;
        Assert.True(left > 0f);

        player.Tick(Evade);

        Assert.Contains(player.Events, e => e is PlayerDodged);
        Assert.Equal(left - SimulationClock.SecondsPerTick, player.Ranged.Cooldown.RemainingSeconds, 0.0001f);
    }

    // ---- Co-op: every player has their own --------------------------------------------------------------------------

    [Fact]
    public void A_dodge_of_one_player_breaks_off_nothing_of_the_other()
    {
        var a = NewPlayer();
        var b = NewPlayer();
        a.EquipMelee(WeaponKind.HuntersAxe);
        b.EquipMelee(WeaponKind.HuntersAxe);
        StartReload(a);
        StartReload(b);
        a.Tick(Melee);
        b.Tick(Melee);
        a.Tick(PlayerInput.None);
        b.Tick(PlayerInput.None);   // both swung: both axes recover, both pistols reload

        a.Tick(Evade);
        b.Tick(PlayerInput.None);

        Assert.Contains(a.Events, e => e is PlayerDodged);
        Assert.False(a.Ranged.Magazine.IsReloading);
        Assert.True(b.Ranged.Magazine.IsReloading);
        Assert.DoesNotContain(b.Events, e => e is ReloadCancelled);

        for (var tick = 0; tick < DodgeTicks; tick++)
        {
            a.Tick(PlayerInput.None);
            b.Tick(PlayerInput.None);
        }

        Assert.True(a.MeleeCooldown.IsReady);
        Assert.False(b.MeleeCooldown.IsReady);   // B still has the rest of the full axe recovery
    }
}
