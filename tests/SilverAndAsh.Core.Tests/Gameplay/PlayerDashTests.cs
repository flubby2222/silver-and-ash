using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

public class PlayerDashTests
{
    private const float Tolerance = 0.01f;

    private static readonly int DashTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);

    private static readonly PlayerInput DashOnly = PlayerInput.None with { Dash = true };

    private static float SegmentFraction => 1f / Balance.Default.Player.StaminaJumps;

    [Fact]
    public void On_the_ground_there_is_no_dash()
    {
        // Found while playing: on the ground the bar refills, so dashing there could be repeated again and again.
        // On the ground the same button starts the (more expensive) dodge instead.
        var player = StandingPlayer();

        player.Tick(DashOnly);

        Assert.False(player.IsDashing);
        Assert.True(player.IsDodging);
    }

    [Fact]
    public void A_dash_covers_the_dash_distance_in_the_dash_duration()
    {
        var player = InTheAir(StandingPlayer());
        var start = player.Position;

        player.Tick(DashOnly);
        RunTicks(player, PlayerInput.None, DashTicks - 1);

        Assert.False(player.IsDashing);
        Assert.Equal(Balance.Default.Player.DashDistance, FlatDistance(start, player.Position), Tolerance);
    }

    [Fact]
    public void Without_a_walking_direction_the_dash_goes_forward()
    {
        var player = InTheAir(StandingPlayer());
        var start = player.Position;

        player.Tick(DashOnly);
        RunTicks(player, PlayerInput.None, DashTicks - 1);

        Assert.Equal(1f, Vector3.Dot(FlatDirection(start, player.Position), player.View.FlatForward), Tolerance);
    }

    [Fact]
    public void The_dash_follows_the_walking_direction()
    {
        var player = InTheAir(new Player(OpenField(), new Random(0)));
        var right = PlayerInput.None with { Move = new Vector2(1f, 0f) };
        var start = player.Position;

        player.Tick(right with { Dash = true });
        RunTicks(player, right, DashTicks - 1);

        Assert.Equal(1f, Vector3.Dot(FlatDirection(start, player.Position), player.View.FlatRight), Tolerance);
    }

    [Fact]
    public void A_dash_costs_one_segment()
    {
        var player = InTheAir(StandingPlayer());
        var before = player.Stamina.Fraction;

        player.Tick(DashOnly);

        Assert.True(player.IsDashing);
        Assert.Equal(before - SegmentFraction, player.Stamina.Fraction, Tolerance);
    }

    [Fact]
    public void Holding_the_dash_button_dashes_only_once()
    {
        // Counts dash starts directly instead of looking at the stamina
        // (code review: a weaker check let two dashes slip through).
        var player = InTheAir(StandingPlayer());
        var starts = 0;

        for (var i = 0; i < 3 * DashTicks; i++)
        {
            var wasDashing = player.IsDashing;
            player.Tick(DashOnly);
            if (!wasDashing && player.IsDashing)
            {
                starts++;
            }
        }

        Assert.Equal(1, starts);
    }

    [Fact]
    public void A_jump_pressed_early_in_a_dash_is_not_buffered()
    {
        // Found by the code review: an air dash that lands on a low step (0.25 m) while jump is being pressed.
        // The press was buffered, and the jump fired after the dash - late, but still as a perfect jump.
        // A dash ignores the jump button - except at its very end (see the test below), so here the
        // presses stop before the last perfect window of the dash.
        var scenarios = 0;
        for (var flat = 3; flat <= 8; flat++)
        {
            var rows = Enumerable.Repeat(".", flat).Prepend("P").Concat(Enumerable.Repeat("1", 30));
            var player = new Player(LevelParser.Parse(string.Join('\n', rows)), new Random(0));
            RunTicks(player, Forward, 30);
            player.Tick(ForwardJump);
            while (!player.IsGrounded && !(player.Velocity.Y < 0f && player.Position.Y < 0.2f))
            {
                player.Tick(Forward);
            }

            player.Tick(ForwardDash);
            var landedDuringDash = false;
            for (var i = 0; player.IsDashing; i++)
            {
                var early = i < DashTicks - 1 - Window;
                player.Tick(early && i % 2 == 0 ? ForwardJump : Forward);
                landedDuringDash |= player.IsGrounded;
            }

            if (!landedDuringDash)
            {
                continue;
            }

            scenarios++;
            RunTicks(player, Forward, 20);
            Assert.True(player.IsGrounded, $"{flat} flat cells: a buffered jump fired after the dash.");
            Assert.False(player.HasPerfectJumpBonus, $"{flat} flat cells: perfect bonus from a press during the dash.");
        }

        Assert.True(scenarios > 0, "No setup landed during the dash - the test proves nothing.");
    }

    [Fact]
    public void A_jump_pressed_at_the_end_of_a_dash_is_a_perfect_jump_on_landing()
    {
        // Wish from playtesting: press jump at the end of the dash, get a perfect jump on landing - however long
        // the fall after the dash takes (at least about 0.15 s, longer than the normal window).
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        RunTicks(player, Forward, 20);
        player.Tick(ForwardDash);
        RunTicks(player, Forward, DashTicks - 4);        // 3 ticks of the dash left

        player.Tick(ForwardJump);
        Assert.True(player.IsDashing, "The dash is not cut short.");

        RunUntilLanded(player);
        player.Tick(Forward);

        Assert.False(player.IsGrounded, "The jump comes right after landing.");
        Assert.True(player.HasPerfectJumpBonus);

        // Used up: the next landing without a press stays on the ground (no endless hopping).
        RunUntilLanded(player);
        RunTicks(player, Forward, 5);
        Assert.True(player.IsGrounded);
    }

    [Fact]
    public void A_jump_at_the_end_of_a_dash_that_already_landed_comes_right_after_the_dash()
    {
        // Found in the own review: the dash lands on a low step, jump is pressed at its end - on the ground,
        // so no landing follows. The press must still come as the jump after the dash and not stay
        // "remembered" until some much later landing.
        var scenarios = 0;
        for (var flat = 3; flat <= 8; flat++)
        {
            var rows = Enumerable.Repeat(".", flat).Prepend("P").Concat(Enumerable.Repeat("1", 60));
            var player = new Player(LevelParser.Parse(string.Join('\n', rows)), new Random(0));
            RunTicks(player, Forward, 30);
            player.Tick(ForwardJump);
            while (!player.IsGrounded && !(player.Velocity.Y < 0f && player.Position.Y < 0.2f))
            {
                player.Tick(Forward);
            }

            player.Tick(ForwardDash);
            var pressedOnTheGround = false;
            for (var i = 0; player.IsDashing; i++)
            {
                var atTheEnd = i >= DashTicks - 1 - Window;
                var press = atTheEnd && !pressedOnTheGround && player.IsGrounded;
                pressedOnTheGround |= press;
                player.Tick(press ? ForwardJump : Forward);
            }

            if (!pressedOnTheGround)
            {
                continue;
            }

            scenarios++;
            player.Tick(Forward);
            Assert.False(player.IsGrounded, $"{flat} flat cells: no jump after the dash.");
            Assert.True(player.HasPerfectJumpBonus, $"{flat} flat cells: the jump after the dash is not perfect.");
        }

        Assert.True(scenarios > 0, "No setup landed during the dash - the test proves nothing.");
    }

    [Fact]
    public void A_jump_pressed_early_in_a_dash_is_forgotten_on_landing()
    {
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        RunTicks(player, Forward, 20);
        player.Tick(ForwardDash);
        player.Tick(ForwardJump);

        RunUntilLanded(player);
        RunTicks(player, Forward, 5);

        Assert.True(player.IsGrounded);
        Assert.False(player.HasPerfectJumpBonus);
    }

    [Fact]
    public void With_an_empty_bar_there_is_no_dash()
    {
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        ChainTimedJumps(player, Balance.Default.Player.StaminaJumps - 1);   // in the air, bar empty
        Assert.Equal(0f, player.Stamina.Fraction);

        player.Tick(ForwardDash);

        Assert.False(player.IsDashing);
    }

    [Fact]
    public void In_the_air_there_is_only_one_dash_per_jump()
    {
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        RunTicks(player, Forward, 5);

        player.Tick(ForwardDash);
        Assert.True(player.IsDashing);
        RunTicks(player, Forward, DashTicks);
        Assert.False(player.IsGrounded);
        var afterFirst = player.Stamina.Fraction;

        player.Tick(ForwardDash);                           // second dash in the same jump

        Assert.False(player.IsDashing);
        Assert.Equal(afterFirst, player.Stamina.Fraction);
    }

    [Fact]
    public void After_landing_the_air_dash_is_available_again()
    {
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        RunTicks(player, Forward, 5);
        player.Tick(ForwardDash);
        RunUntilLanded(player);
        player.Tick(Forward);

        player.Tick(ForwardJump);
        RunTicks(player, Forward, 5);
        player.Tick(ForwardDash);

        Assert.True(player.IsDashing);
    }

    [Fact]
    public void There_is_no_gravity_during_a_dash()
    {
        var player = RunningPlayer();
        player.Tick(ForwardJump);
        RunTicks(player, Forward, 10);
        player.Tick(ForwardDash);
        var height = player.Position.Y;

        RunTicks(player, Forward, DashTicks - 1);

        Assert.Equal(height, player.Position.Y, Tolerance);
    }

    [Fact]
    public void A_wall_stops_the_dash()
    {
        // Wall 2 cells ahead: the start is in the middle of cell 0, the wall begins 3 m ahead.
        var player = InTheAir(new Player(LevelParser.Parse("P\n.\n#"), new Random(0)));
        var start = player.Position;

        player.Tick(DashOnly);
        RunTicks(player, PlayerInput.None, DashTicks + 5);

        var travelled = FlatDistance(start, player.Position);
        Assert.True(travelled < 3f - BodySizes.Player.Radius + Tolerance, $"Travelled {travelled:0.00} m into a wall 3 m away.");
    }

    [Fact]
    public void After_the_dash_the_speed_falls_back_to_the_top_speed()
    {
        var player = InTheAir(StandingPlayer());

        player.Tick(ForwardDash);
        RunTicks(player, Forward, DashTicks - 1);

        Assert.False(player.IsDashing);
        Assert.False(player.IsGrounded);
        Assert.Equal(NormalAirSpeed, HorizontalSpeed(player), Tolerance);
    }

    /// <summary>A player standing at the start of a long corridor.</summary>
    private static Player StandingPlayer() =>
        new(LevelParser.Parse(string.Join('\n', Enumerable.Repeat(".", 40).Prepend("P"))), new Random(0));

    /// <summary>Jumps straight up (no walking) and waits a few ticks, so the player is clearly in the air.</summary>
    private static Player InTheAir(Player player)
    {
        player.Tick(PlayerInput.None with { Jump = true });
        RunTicks(player, PlayerInput.None, 5);
        Assert.False(player.IsGrounded);
        return player;
    }

    /// <summary>A wide open room, so the dash can go sideways, too.</summary>
    private static Level OpenField()
    {
        var row = new string('.', 11);
        var rows = Enumerable.Repeat(row, 11).ToArray();
        rows[5] = "....." + "P" + ".....";
        return LevelParser.Parse(string.Join('\n', rows));
    }

    private static Vector3 FlatDirection(Vector3 from, Vector3 to) => Vector3.Normalize((to - from) with { Y = 0f });
}
