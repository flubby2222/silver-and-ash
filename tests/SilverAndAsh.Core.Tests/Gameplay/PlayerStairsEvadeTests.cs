using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1420: dash and dodge go up stairs without getting stuck. The stairs have the measures of the ones planned for
/// the gallery (#1406): 0.25 m up every 0.3125 m. The cells of the grid (2 m) are too coarse for that, so every step is a
/// solid standing on the floor, as the real ones will be.
/// <para>
/// A dash covers about 0.44 m per tick, so in some ticks two edges lie in its way. Which ticks these are depends on where
/// it starts, so every test runs through many starting distances, tick by tick, and compares with the same move on flat
/// ground.
/// </para>
/// </summary>
public class PlayerStairsEvadeTests
{
    private const float Rise = 0.25f;
    private const float Tread = 0.3125f;
    private const int Steps = 24;

    private const float StairsStart = 12f;
    private const float Middle = 15f;

    /// <summary>Starting distances between the front of the body and the first edge: every centimetre over almost three ticks of a dash.</summary>
    private const int Distances = 130;

    private const float Tolerance = 0.002f;

    private static readonly int DashTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);
    private static readonly int DodgeTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DodgeDuration);
    private static readonly float DodgeDistance = Balance.Default.Player.DodgeSpeed * DodgeTicks * SimulationClock.SecondsPerTick;

    // 30 x 28 m, 20 m high. The player looks along +Z, up the stairs.
    private static readonly Level Flat = HighHall();
    private static readonly Level Stairs = Flat.WithProps(Enumerable.Range(0, Steps).Select(i => Step(i, (i + 1) * Rise)));

    [Theory]
    [InlineData(0f)]
    [InlineData(30f)]
    [InlineData(-45f)]
    [InlineData(60f)]
    public void A_flat_dash_goes_up_the_stairs_as_far_as_on_flat_ground(float degreesAside) =>
        AssertFromEveryDistance(distance =>
        {
            var player = InTheAir(Stairs, distance, degreesAside, degreesUp: 0f, ticksInAir: 2);

            var way = Dash(player);

            return Shortfall(way, Balance.Default.Player.DashDistance, degreesAside) ?? InTheStairs(player);
        });

    [Theory]
    [InlineData(0f, -10f)]
    [InlineData(0f, -20f)]
    [InlineData(30f, -10f)]
    [InlineData(-45f, -10f)]
    [InlineData(-45f, -20f)]
    [InlineData(60f, -10f)]
    [InlineData(0f, 10f)]
    public void A_dash_looking_a_little_down_or_up_goes_up_the_stairs_as_far_as_on_flat_ground(float degreesAside, float degreesUp) =>
        AssertFromEveryDistance(distance =>
        {
            // High enough that the stairs, not the floor before them, stop the way down.
            var player = InTheAir(Stairs, distance, degreesAside, degreesUp, ticksInAir: 8);

            var way = Dash(player);

            var length = Balance.Default.Player.DashDistance * MathF.Cos(degreesUp * MathF.PI / 180f);
            return Shortfall(way, length, degreesAside) ?? InTheStairs(player);
        });

    [Theory]
    [InlineData(0f)]
    [InlineData(30f)]
    [InlineData(-45f)]
    [InlineData(60f)]
    public void A_dodge_goes_up_the_stairs_as_far_as_on_flat_ground(float degreesAside) =>
        AssertFromEveryDistance(distance =>
        {
            var player = OnTheFloor(Stairs, distance, degreesAside);
            var start = player.Position;

            player.Tick(ForwardDash);
            Assert.True(player.IsDodging);
            RunTicks(player, Forward, DodgeTicks - 1);

            Assert.False(player.IsDodging);
            return Shortfall(player.Position - start, DodgeDistance, degreesAside) ?? InTheStairs(player);
        });

    [Fact]
    public void Along_a_wall_a_slanted_dash_slides_up_the_stairs()
    {
        // Issue #995: pressed against the wall the dash keeps the part of its way that goes along it.
        const float Aside = 30f;
        const float AtTheWall = Level.CellSize + BodySizes.Player.Radius;
        var along = Balance.Default.Player.DashDistance * MathF.Cos(Aside * MathF.PI / 180f);
        AssertFromEveryDistance(distance =>
        {
            var onTheFlat = Dash(InTheAir(Flat, distance, Aside, degreesUp: 0f, ticksInAir: 2, AtTheWall));
            var player = InTheAir(Stairs, distance, Aside, degreesUp: 0f, ticksInAir: 2, AtTheWall);

            var way = Dash(player);

            // The seams between the cells of the wall push a body on by a few centimetres, on the flat just the same.
            Assert.InRange(onTheFlat.Z, along - Tolerance, along + 0.1f);
            Assert.Equal(AtTheWall, player.Position.X, Tolerance);
            return Shortfall(way, onTheFlat.Z, degreesAside: 0f) ?? InTheStairs(player);
        });
    }

    [Theory]
    [InlineData(0.39f, false)]
    [InlineData(0.41f, true)]
    public void Steps_a_body_cannot_climb_still_stop_the_dash(float rise, bool stops)
    {
        // In the air the first step is within reach; from there every further one is a whole rise higher.
        var level = Flat.WithProps(Enumerable.Range(0, Steps).Select(i => Step(i, (i + 1) * rise)));
        AssertFromEveryDistance(distance =>
        {
            var player = InTheAir(level, distance, degreesAside: 0f, degreesUp: 0f, ticksInAir: 2);

            var way = Dash(player);

            var length = stops ? distance + Tread : Balance.Default.Player.DashDistance;
            return Shortfall(way, length, degreesAside: 0f);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_ceiling_too_low_for_the_next_step_still_stops_the_dash(bool asSolid)
    {
        // Under the ceiling a body fits up to the second step (0.5 m); the third one is too high for it.
        const float Underside = 0.5f + BodySizes.Player.Height + 0.01f;
        const float LowFrom = 14f;
        var level = asSolid
            ? Stairs.WithProps([.. Stairs.Props, new Prop(
                new PropKind("gallery", "none", PropBody.Box(26f, 26f - LowFrom, 0.25f), PropAlignment.Free, PropMaterial.Stone),
                Middle, (LowFrom + 26f) / 2f, Underside)])
            : HighHall(lowFrom: LowFrom, ceiling: Underside).WithProps(Stairs.Props);

        // The stairs are higher than 0.5 m long before the low ceiling begins, so nobody gets under it.
        AssertFromEveryDistance(distance =>
        {
            var player = InTheAir(level, distance, degreesAside: 0f, degreesUp: 0f, ticksInAir: 2);

            Dash(player);

            var front = player.Position.Z + BodySizes.Player.Radius;
            return front <= LowFrom + Tolerance ? InTheStairs(player) : $"the front is at {front} m";
        });
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-20f)]   // down on the floor before the step, and from there flat over it
    public void Touching_a_step_in_the_middle_of_a_dash_gives_no_second_air_dash(float degreesUp)
    {
        // One step only: the dash goes over it and ends in the air behind it.
        var level = Flat.WithProps([Step(0, Rise)]);
        var touched = 0;
        AssertFromEveryDistance(distance =>
        {
            var player = InTheAir(level, distance, degreesAside: 0f, degreesUp, ticksInAir: 2);
            player.Tick(ForwardDash);
            var onTheStep = false;
            while (player.IsDashing)
            {
                onTheStep |= player.IsGrounded && player.Position.Y == Rise;
                player.Tick(Forward);
            }

            player.Tick(Forward);
            if (!onTheStep || player.IsGrounded)
            {
                return null;   // a dash that ends on the ground: from there the next one is allowed
            }

            touched++;
            player.Tick(ForwardDash);
            return player.IsDashing ? "a second dash started" : null;
        });
        Assert.True(touched > Distances / 4, $"only {touched} dashes touched the step and ended in the air - the test would prove nothing");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.7f)]
    [InlineData(null)]
    public void A_dash_downwards_before_a_ledge_or_a_wall_still_ends_on_the_floor(float? ledge)
    {
        // Two cells deep, so a body two ticks further on stands wholly in it.
        var level = HighHall(ledgeFrom: StairsStart, ledge: ledge is { } top ? new Cell(false, top, 20f) : Cell.Wall);
        AssertFromEveryDistance(distance =>
        {
            var player = InTheAir(level, distance, degreesAside: 0f, degreesUp: -40f, ticksInAir: 2);
            player.Tick(ForwardDash);
            var ticks = 1;
            while (!player.IsGrounded && ticks < DashTicks)
            {
                player.Tick(Forward);
                ticks++;
            }

            return player.Position.Y != 0f || !player.IsGrounded ? $"never came down, at {player.Position}"
                : player.IsDashing ? "the dash goes on along the floor" : null;
        });
    }

    /// <summary>Runs from every distance; <paramref name="run"/> returns what went wrong, or null.</summary>
    private static void AssertFromEveryDistance(Func<float, string?> run)
    {
        // Never exactly an edge at the end of a way: there a rounding error would decide which step carries the body.
        var wrong = Enumerable.Range(0, Distances).Select(i => 0.003f + (i * 0.01f))
            .Select(distance => (Distance: distance, Text: run(distance))).Where(result => result.Text is not null).ToList();
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {Distances} distances: "
            + string.Join("; ", wrong.Take(5).Select(result => FormattableString.Invariant($"{result.Distance:0.000} m: {result.Text}"))));
    }

    private static string? Shortfall(Vector3 way, float length, float degreesAside)
    {
        var (sin, cos) = MathF.SinCos(degreesAside * MathF.PI / 180f);
        var along = MathF.Abs(way.Z - (length * cos)) < Tolerance;
        var aside = MathF.Abs(MathF.Abs(way.X) - MathF.Abs(length * sin)) < Tolerance;
        return along && aside ? null : FormattableString.Invariant($"went {FlatDistance(way, Vector3.Zero):0.000} m instead of {length:0.000} m");
    }

    private static string? InTheStairs(Player player) =>
        player.Position.Y >= TopUnder(player.Position) ? null : $"the feet are in the stairs at {player.Position}";

    private static Vector3 Dash(Player player)
    {
        var start = player.Position;
        player.Tick(ForwardDash);
        Assert.True(player.IsDashing);
        RunTicks(player, Forward, DashTicks - 1);
        Assert.False(player.IsDashing);
        return player.Position - start;
    }

    /// <summary>A player who jumped on the spot <paramref name="ticksInAir"/> ticks ago, that far in front of the first step.</summary>
    private static Player InTheAir(Level level, float distance, float degreesAside, float degreesUp, int ticksInAir, float x = Middle)
    {
        var player = OnTheFloor(level, distance, degreesAside, degreesUp, x);
        player.Tick(PlayerInput.None with { Jump = true });
        RunTicks(player, PlayerInput.None, ticksInAir - 1);
        Assert.False(player.IsGrounded);
        return player;
    }

    private static Player OnTheFloor(Level level, float distance, float degreesAside, float degreesUp = 0f, float x = Middle)
    {
        var player = new Player(level, new Random(0));
        player.PlaceAt(new Vector3(x, 0f, StairsStart - BodySizes.Player.Radius - distance));
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(degreesAside, -degreesUp) * (MathF.PI / 180f / ControlSettings.MouseSensitivity),
        });
        player.Tick(PlayerInput.None);
        Assert.True(player.IsGrounded);
        return player;
    }

    /// <summary>The height a body stands at there: the highest step its circle touches, 0 on the floor.</summary>
    private static float TopUnder(Vector3 position)
    {
        var front = position.Z + BodySizes.Player.Radius - StairsStart;
        return Math.Clamp((int)MathF.Ceiling(front / Tread), 0, Steps) * Rise;
    }

    private static Prop Step(int index, float top) => new(
        new PropKind("step", "none", PropBody.Box(26f, Tread, top), PropAlignment.Free, PropMaterial.Stone),
        Middle, StairsStart + ((index + 0.5f) * Tread));

    /// <summary>Open floor; from <paramref name="lowFrom"/> on under a lower ceiling, from <paramref name="ledgeFrom"/> on other cells.</summary>
    private static Level HighHall(
        float lowFrom = float.PositiveInfinity, float ceiling = 0f, float ledgeFrom = float.PositiveInfinity, Cell ledge = default)
    {
        var cells = new Cell[15, 14];
        for (var x = 0; x < 15; x++)
        {
            for (var z = 0; z < 14; z++)
            {
                var edge = x is 0 or 14 || z is 0 or 13;
                var from = z * Level.CellSize;
                cells[x, z] = edge ? Cell.Wall
                    : from >= ledgeFrom ? ledge
                    : new Cell(false, 0f, from >= lowFrom ? ceiling : 20f);
            }
        }

        return new Level(cells, 7, 5);
    }
}
