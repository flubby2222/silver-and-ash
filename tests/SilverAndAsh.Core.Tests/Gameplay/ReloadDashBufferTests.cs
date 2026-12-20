using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// A dodge or dash that starts when a reload is nearly done does not break it off (issue #1281):
/// <see cref="PlayerBalance.ReloadDashBuffer"/> seconds before the end, at the latest. Played tick by tick; the moment of
/// the evade is read from the magazine's own countdown, the buffer from <see cref="Balance.Default"/>.
/// </summary>
public class ReloadDashBufferTests
{
    private static readonly PlayerInput Evade = PlayerInput.None with { Dash = true };
    private static readonly PlayerInput Jump = PlayerInput.None with { Jump = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Reload = PlayerInput.None with { Reload = true };

    private static int BufferTicks(Balance? balance = null) =>
        SimulationClock.SecondsToTicks((balance ?? Balance.Default).Player.ReloadDashBuffer);

    public static TheoryData<WeaponKind> RangedKinds => new()
    {
        WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow,
    };

    private static Player NewPlayer(WeaponKind kind, bool holster = false, Balance? balance = null)
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0), balance: balance ?? Balance.Default);
        player.Equip(0, kind);
        player.Equip(1, WeaponKind.Rifle);
        if (holster)
        {
            player.Take(ItemKind.QuickdrawHolster);
        }

        // One shot, wait until the weapon may be used again, then R: the reload runs.
        player.Tick(Shoot);
        player.Tick(PlayerInput.None);
        for (var guard = 0; guard < 600 && !player.Ranged.Cooldown.IsReady; guard++)
        {
            player.Tick(PlayerInput.None);
        }

        Assert.True(player.Ranged.Cooldown.IsReady);
        Assert.True(player.Ranged.Magazine.Rounds < player.Ranged.Magazine.Size);
        player.Tick(Reload);
        Assert.Contains(player.Events, e => e is ReloadStarted);
        return player;
    }

    /// <summary>Plays on until the reload still needs <paramref name="left"/> ticks (read before the next tick).</summary>
    private static void PlayUntilLeft(Player player, int left)
    {
        for (var guard = 0; guard < 600 && player.Ranged.Magazine.ReloadTicksLeft > left; guard++)
        {
            player.Tick(PlayerInput.None);
        }

        Assert.Equal(left, player.Ranged.Magazine.ReloadTicksLeft);
    }

    /// <summary>
    /// The evade starts when the reload still needs <paramref name="missing"/> ticks. The timers count down first in a
    /// tick, then the input acts, so the countdown read before that tick is one more.
    /// </summary>
    private static void EvadeWithLeft(Player player, bool inTheAir, int missing)
    {
        var left = missing + 1;
        if (inTheAir)
        {
            PlayUntilLeft(player, left + 2);
            player.Tick(Jump);
            player.Tick(PlayerInput.None);
            Assert.False(player.IsGrounded);
        }
        else
        {
            PlayUntilLeft(player, left);
        }

        Assert.Equal(left, player.Ranged.Magazine.ReloadTicksLeft);
        player.Tick(Evade);
        Assert.Contains(player.Events, e => e is PlayerDodged or PlayerDashed);
        Assert.Equal(inTheAir, player.Events.Any(e => e is PlayerDashed));
    }

    /// <summary>True if the reload was broken off in the evade tick; otherwise it must run to the end during the move.</summary>
    private static bool BrokenOff(Player player)
    {
        if (player.Events.Any(e => e is ReloadCancelled))
        {
            Assert.False(player.Ranged.Magazine.IsReloading);
            Assert.True(player.Ranged.Magazine.Rounds < player.Ranged.Magazine.Size);
            return true;
        }

        Assert.True(player.Ranged.Magazine.IsReloading || player.Events.Any(e => e is ReloadFinished));
        return false;
    }

    private static void AssertRunsToTheEnd(Player player, bool evadeTickFinishedIt)
    {
        var finished = evadeTickFinishedIt || player.Events.Any(e => e is ReloadFinished);
        for (var tick = 0; tick <= BufferTicks() + 2 && !finished; tick++)
        {
            player.Tick(PlayerInput.None);
            Assert.DoesNotContain(player.Events, e => e is ReloadCancelled);
            finished = player.Events.Any(e => e is ReloadFinished);
        }

        Assert.True(finished);
        Assert.Equal(player.Ranged.Magazine.Size, player.Ranged.Magazine.Rounds);
        Assert.False(player.Ranged.Magazine.IsReloading);
    }

    [Theory]
    [MemberData(nameof(RangedKinds))]
    public void A_dodge_within_the_buffer_lets_the_reload_finish(WeaponKind kind)
    {
        var player = NewPlayer(kind);
        EvadeWithLeft(player, inTheAir: false, BufferTicks());

        Assert.False(BrokenOff(player));
        AssertRunsToTheEnd(player, evadeTickFinishedIt: false);
    }

    [Theory]
    [MemberData(nameof(RangedKinds))]
    public void A_dodge_one_tick_outside_the_buffer_breaks_the_reload_off(WeaponKind kind)
    {
        var player = NewPlayer(kind);
        EvadeWithLeft(player, inTheAir: false, BufferTicks() + 1);

        Assert.True(BrokenOff(player));
    }

    [Theory]
    [MemberData(nameof(RangedKinds))]
    public void A_dash_within_the_buffer_lets_the_reload_finish(WeaponKind kind)
    {
        var player = NewPlayer(kind);
        EvadeWithLeft(player, inTheAir: true, BufferTicks());

        Assert.False(BrokenOff(player));
        AssertRunsToTheEnd(player, evadeTickFinishedIt: false);
    }

    [Theory]
    [MemberData(nameof(RangedKinds))]
    public void A_dash_one_tick_outside_the_buffer_breaks_the_reload_off(WeaponKind kind)
    {
        var player = NewPlayer(kind);
        EvadeWithLeft(player, inTheAir: true, BufferTicks() + 1);

        Assert.True(BrokenOff(player));
    }

    [Theory]
    [MemberData(nameof(RangedKinds))]
    public void A_dash_in_the_last_tick_of_the_reload_lets_it_finish(WeaponKind kind)
    {
        var player = NewPlayer(kind);
        EvadeWithLeft(player, inTheAir: true, 1);

        Assert.False(BrokenOff(player));
        AssertRunsToTheEnd(player, evadeTickFinishedIt: false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void With_the_holster_the_buffer_is_the_same_for_the_shorter_reload(bool inTheAir)
    {
        var inside = NewPlayer(WeaponKind.Pistol, holster: true);
        Assert.True(inside.Ranged.Magazine.ReloadTicksLeft > BufferTicks() + 3);   // the shorter reload is still longer than the buffer
        EvadeWithLeft(inside, inTheAir, BufferTicks());
        Assert.False(BrokenOff(inside));
        AssertRunsToTheEnd(inside, evadeTickFinishedIt: false);

        var outside = NewPlayer(WeaponKind.Pistol, holster: true);
        EvadeWithLeft(outside, inTheAir, BufferTicks() + 1);
        Assert.True(BrokenOff(outside));
    }

    [Fact]
    public void A_weapon_switch_always_breaks_the_reload_off_even_in_its_last_tick()
    {
        var player = NewPlayer(WeaponKind.Pistol);
        PlayUntilLeft(player, 2);   // the switch sees 1 tick missing

        player.Tick(PlayerInput.None with { SelectSlot = 1 });

        Assert.Contains(player.Events, e => e is WeaponSwitched);
        Assert.Contains(player.Events, e => e is ReloadCancelled);
        Assert.True(player.RangedSlots[0]!.Magazine.Rounds < player.RangedSlots[0]!.Magazine.Size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Without_a_buffer_an_evade_breaks_the_reload_off_as_before(bool inTheAir)
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { ReloadDashBuffer = 0f } };
        var player = NewPlayer(WeaponKind.Pistol, balance: balance);

        EvadeWithLeft(player, inTheAir, 1);

        Assert.True(BrokenOff(player));
    }

    [Fact]
    public void The_buffer_is_read_from_the_balance_file_and_a_negative_one_warns()
    {
        var off = BalanceFile.Parse("""{ "player": { "reloadDashBuffer": 0 } }""");
        Assert.Equal(0f, off.Balance.Player.ReloadDashBuffer);

        var negative = BalanceFile.Parse("""{ "player": { "reloadDashBuffer": -0.1 } }""");
        Assert.Equal(Balance.Default.Player.ReloadDashBuffer, negative.Balance.Player.ReloadDashBuffer);
        Assert.Contains(negative.Warnings, w => w.Contains("player.reloadDashBuffer"));
    }
}
