using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Issue #994: the dash (air) and the dodge (ground) backwards (S + Shift) behave exactly like forwards (W + Shift).</summary>
public class PlayerBackwardEvadeTests
{
    private const float Tolerance = 0.01f;

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput Backward = PlayerInput.None with { Move = new Vector2(0f, -1f) };

    private static float SegmentFraction => 1f / Balance.Default.Player.StaminaJumps;

    [Fact]
    public void The_air_dash_backwards_covers_the_same_way_in_the_same_time_as_forwards()
    {
        var ticks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);
        var (forwardPlayer, forwardMoved) = AirDash(Forward, ticks);
        var (backwardPlayer, backwardMoved) = AirDash(Backward, ticks);

        Assert.False(forwardPlayer.IsDashing);
        Assert.False(backwardPlayer.IsDashing);
        Assert.Equal(Balance.Default.Player.DashDistance, forwardMoved.Length(), Tolerance);
        Assert.Equal(forwardMoved.Length(), backwardMoved.Length(), Tolerance);
        Assert.Equal(-1f, Vector3.Dot(Vector3.Normalize(backwardMoved), backwardPlayer.View.FlatForward), Tolerance);
    }

    [Fact]
    public void The_air_dash_backwards_costs_a_segment_and_is_used_up_like_forwards()
    {
        var player = InTheAir(new Player(OpenField(), new Random(0)));
        var before = player.Stamina.Fraction;

        player.Tick(Backward with { Dash = true });
        Assert.True(player.IsDashing);
        Assert.Equal(before - SegmentFraction, player.Stamina.Fraction, Tolerance);

        RunTicks(player, Backward, SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration));
        Assert.False(player.IsDashing);

        // Once per stay in the air, as forwards.
        player.Tick(Backward);
        player.Tick(Backward with { Dash = true });
        Assert.False(player.IsDashing);
    }

    [Fact]
    public void The_dodge_backwards_covers_the_same_way_in_the_same_time_as_forwards()
    {
        var ticks = SimulationClock.SecondsToTicks(Balance.Default.Player.DodgeDuration);
        var (forwardPlayer, forwardMoved) = GroundDodge(Forward, ticks);
        var (backwardPlayer, backwardMoved) = GroundDodge(Backward, ticks);

        Assert.False(forwardPlayer.IsDodging);
        Assert.False(backwardPlayer.IsDodging);
        Assert.True(forwardMoved.Length() > 1f);
        Assert.Equal(forwardMoved.Length(), backwardMoved.Length(), Tolerance);
        Assert.Equal(-1f, Vector3.Dot(Vector3.Normalize(backwardMoved), backwardPlayer.View.FlatForward), Tolerance);
    }

    [Fact]
    public void The_dodge_backwards_costs_the_same_stamina_as_forwards()
    {
        var player = new Player(OpenField(), new Random(0));
        player.Tick(Backward with { Dash = true });

        Assert.True(player.IsDodging);
        Assert.Equal(1f - Balance.Default.Player.DodgeStaminaSegments * SegmentFraction, player.Stamina.Fraction, Tolerance);
    }

    /// <summary>Jumps, then presses the dash with <paramref name="move"/> held and runs the whole dash.</summary>
    private static (Player Player, Vector3 Moved) AirDash(PlayerInput move, int ticks)
    {
        var player = InTheAir(new Player(OpenField(), new Random(0)));
        var start = player.Position;
        player.Tick(move with { Dash = true });
        RunTicks(player, move, ticks - 1);
        return (player, (player.Position - start) with { Y = 0f });
    }

    private static (Player Player, Vector3 Moved) GroundDodge(PlayerInput move, int ticks)
    {
        var player = new Player(OpenField(), new Random(0));
        var start = player.Position;
        player.Tick(move with { Dash = true });
        RunTicks(player, move, ticks - 1);
        return (player, (player.Position - start) with { Y = 0f });
    }

    private static Player InTheAir(Player player)
    {
        player.Tick(PlayerInput.None with { Jump = true });
        RunTicks(player, PlayerInput.None, 5);
        Assert.False(player.IsGrounded);
        return player;
    }

    /// <summary>A wide open room with the player in the middle: room to go either way.</summary>
    private static Level OpenField()
    {
        var row = new string('.', 21);
        var rows = Enumerable.Repeat(row, 21).ToArray();
        rows[10] = new string('.', 10) + "P" + new string('.', 10);
        return LevelParser.Parse(string.Join('\n', rows));
    }
}
