using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Gorm's chain swing can be jumped over - at the right moment, not too early, not too late (issue #1252).</summary>
public class GormSwingJumpTests
{
    private const int GormX = 7;
    private const int GormZ = 6;

    private static readonly GormBalance Values = Balance.Default.Gorm;
    private static readonly PlayerInput JumpPressed = new(Vector2.Zero, Vector2.Zero, true);

    private static Level Hall(int playerX, int playerZ)
    {
        var rows = Enumerable.Range(0, 25).Select(row => new string(Enumerable.Range(0, 15).Select(column => (column, row) == (playerX, playerZ) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    // A player three cells in front of Gorm, who is looking at them.
    private static (Level Level, Player Player, Gorm Gorm, List<Player> Players) Setup()
    {
        var level = Hall(GormX, GormZ - 3);
        var player = new Player(level, new Random(0), balance: Tough);
        var gorm = new Gorm(9, level.CellCenter(GormX, GormZ), new Random(1), -Vector3.UnitZ, Tough);
        return (level, player, gorm, [player]);
    }

    private static void Step(Level level, Player player, Gorm gorm, List<Player> players, PlayerInput input)
    {
        player.Tick(input);
        gorm.Act(level, players, players.Select(p => p.Body).ToList(), []);
    }

    /// <summary>
    /// One duel tick by tick: the player presses jump <paramref name="pressBeforePass"/> ticks before the chain passes
    /// them (null: stands still). Returns whether the sweep hit and how high the feet were as the chain passed.
    /// </summary>
    private static (bool Hit, float FeetAtPass) Duel(int? pressBeforePass)
    {
        var (level, player, gorm, players) = Setup();
        var sweepStart = SweepStartTick();
        var passAt = sweepStart + PassTick; // the chain passes in this tick's Act call (index passAt - 1)
        var health = player.Health;
        var feetAtPass = 0f;
        for (var tick = 0; tick < passAt + 60 && (tick < sweepStart || gorm.State == GormState.Swinging); tick++)
        {
            if (tick == sweepStart)
            {
                health = player.Health; // earlier attacks (the hammer) are not what this is about
            }

            Step(level, player, gorm, players, pressBeforePass is { } before && tick == passAt - before ? JumpPressed : PlayerInput.None);
            if (tick == passAt - 1)
            {
                feetAtPass = player.Position.Y;
            }
        }

        return (player.Health < health, feetAtPass);
    }

    // The tick the sweep starts at; the fight does not depend on the jump, so a run without one finds it.
    private static int SweepStartTick()
    {
        var (level, player, gorm, players) = Setup();
        var tick = 0;
        for (; tick < 3600 && gorm.State != GormState.Swinging; tick++)
        {
            Step(level, player, gorm, players, PlayerInput.None);
        }

        Assert.Equal(GormState.Swinging, gorm.State);
        return tick;
    }

    /// <summary>Ticks from the start of the sweep to the moment the chain passes the player in front.</summary>
    private static int PassTick => SimulationClock.SecondsToTicks(Values.SwingTime) / 2;

    [Fact]
    public void Standing_still_the_chain_hits()
    {
        Assert.True(Duel(null).Hit);
    }

    [Fact]
    public void A_jump_at_the_top_while_the_chain_passes_goes_over_it()
    {
        // The jump lasts JumpDuration; its top is half of it after the press.
        var (hit, feet) = Duel(SimulationClock.SecondsToTicks(Balance.Default.Player.JumpDuration / 2f));

        Assert.True(feet >= Values.SwingHigh, $"feet {feet} m, chain up to {Values.SwingHigh} m");
        Assert.False(hit);
    }

    [Fact]
    public void A_jump_pressed_too_late_has_not_left_the_ground_when_the_chain_passes_and_is_hit()
    {
        var (hit, feet) = Duel(0);

        Assert.True(feet < Values.SwingHigh);
        Assert.True(hit);
    }

    [Fact]
    public void A_jump_pressed_too_early_is_back_down_when_the_chain_passes_and_is_hit()
    {
        var (hit, feet) = Duel(SimulationClock.SecondsToTicks(Balance.Default.Player.JumpDuration) + 3);

        Assert.True(feet < Values.SwingHigh);
        Assert.True(hit);
    }

    [Fact]
    public void Only_a_short_window_of_jump_moments_goes_over_the_chain()
    {
        var jumpTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.JumpDuration);
        var safe = Enumerable.Range(0, jumpTicks + 1).Count(before => !Duel(before).Hit);

        Assert.InRange(safe, 5, jumpTicks / 2);
    }

    [Fact]
    public void The_drawn_chain_lies_at_the_height_that_hits_below_the_feet_at_the_top_of_a_jump()
    {
        var end = GormChain.SwingEnd(Vector3.Zero, Vector3.UnitZ, (Values.SwingReach, Values.SwingLow, Values.SwingHigh));

        Assert.InRange(end.Y, Values.SwingLow, Values.SwingHigh);
        Assert.True(end.Y < Balance.Default.Player.JumpHeight, $"chain at {end.Y} m, feet at the top of a jump {Balance.Default.Player.JumpHeight} m");
    }
}
