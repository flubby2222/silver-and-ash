using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton and a player on ground too high for it to get to (issue #1871): it shoots as far as it sees, goes only
/// to places on its own podium and otherwise waits. All in the real world, tick by tick.
/// </summary>
public partial class CrossbowSkeletonPodiumTests
{
    private const int Cells = 20;
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Middle = Cells * Level.CellSize / 2f;

    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;

    // The player is on that side of the hall, seen from the skeleton.
    private static readonly Vector3[] Sides = [Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX];

    /// <summary>A point of the hall: so far from its middle towards the player's side, so far beside that line.</summary>
    private static Vector3 At(int side, float ahead, float beside, float y = 0f) =>
        new Vector3(Middle, y, Middle) + (Sides[side] * ahead) + (new Vector3(Sides[side].Z, 0f, Sides[side].X) * beside);

    /// <summary>A hall whose cells come from <paramref name="cellAt"/> (their middle: ahead, beside; both odd numbers), the skeleton stands at <paramref name="at"/>.</summary>
    private static (GameWorld World, CrossbowSkeleton Skeleton) Hall(Func<float, float, Cell> cellAt, Vector3 at, int side = 0)
    {
        var beside = new Vector3(Sides[side].Z, 0f, Sides[side].X);
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Cells).Select(z => (z == 0 ? "P" : ".") + new string('.', Cells - 1))))
            .WithCells(
                from x in Enumerable.Range(0, Cells)
                from z in Enumerable.Range(0, Cells)
                let middle = new Vector3((x + 0.5f) * Level.CellSize, 0f, (z + 0.5f) * Level.CellSize) - At(side, 0f, 0f)
                let isStart = x == 0 && z == 0
                select (x, z, isStart ? Cell.Floor : cellAt(MathF.Round(Vector3.Dot(middle, Sides[side])), MathF.Round(Vector3.Dot(middle, beside)))));
        var world = new GameWorld(level.WithEnemies([], [], skeletonCells: [Level.ToGrid(at.X, at.Z)]), 0, Balance.Default) { PlayersCannotDie = true };
        var skeleton = Assert.Single(world.CrossbowSkeletons);
        skeleton.PlaceAt(at);
        return (world, skeleton);
    }

    private static Cell Floor(float height) => new(false, height, 7f);

    /// <summary>The player stands where the skeleton sees him until it has noticed him, and then at <paramref name="then"/>.</summary>
    private static void NoticedAndThen(GameWorld world, CrossbowSkeleton skeleton, Vector3 seen, Vector3 then)
    {
        world.Player.PlaceAt(seen);
        Assert.True(RunUntil(world, PlayerInput.None, 2 * Second, _ => skeleton.State == CrossbowSkeletonState.Ready), "It did not notice him.");
        world.Player.PlaceAt(then);
    }

    /// <summary>Runs the world; the skeleton must not leave its height in any tick, nor its place if <paramref name="stands"/>.</summary>
    private static List<GameEvent> RunUpThere(GameWorld world, CrossbowSkeleton skeleton, int ticks, bool stands, Func<int, PlayerInput>? input = null)
    {
        var (at, events) = (skeleton.Position, new List<GameEvent>());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input?.Invoke(tick) ?? PlayerInput.None);
            events.AddRange(world.Events);
            Assert.True(MathF.Abs(skeleton.Position.Y - at.Y) < 0.001f, $"Tick {tick}: it left its podium at {skeleton.Position}.");
            Assert.True(!stands || skeleton.Position == at, $"Tick {tick}: it went from {at} to {skeleton.Position}.");
        }

        return events;
    }

    private static void ShootsAndHits(List<GameEvent> events)
    {
        Assert.True(events.Count(e => e is CrossbowSkeletonShot) >= 2, $"It shot {events.Count(e => e is CrossbowSkeletonShot)} times.");
        Assert.Contains(events, e => e is ProjectileHitPlayer);
    }

    public static TheoryData<float, float, float, int> PodiumsDistancesAndSides()
    {
        var all = new TheoryData<float, float, float, int>();
        foreach (var (own, other) in ((float, float)[])[(0.5f, 0.5f), (1f, 1f), (2f, 2f), (0f, 1f), (1f, 2f), (2f, 0.5f)])
        {
            foreach (var distance in (float[])[10f, 12.5f, 14f, 15.5f])
            {
                for (var side = 0; side < Sides.Length; side++)
                {
                    all.Add(own, other, distance, side);
                }
            }
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(PodiumsDistancesAndSides))]
    public void At_a_player_on_another_podium_it_shoots_from_where_it_stands(float own, float other, float distance, int side)
    {
        var (world, skeleton) = Hall((ahead, _) => Floor(ahead < -4f ? own : ahead > 4f ? other : 0f), At(side, -5f, 1f, own), side);
        world.Player.PlaceAt(At(side, distance - 5f, 1f, other));

        ShootsAndHits(RunUpThere(world, skeleton, 10 * Second, stands: true));
    }

    // It was on its way up to him and goes on until he is nearer than it would set off for. On the podium he is out of reach at once.
    [Fact]
    public void When_the_player_it_walks_up_to_gets_onto_a_podium_it_stops_and_shoots()
    {
        var (world, skeleton) = Hall((ahead, _) => Floor(ahead > 4f ? 1f : 0f), At(0, -5.5f, 1f));
        world.Player.PlaceAt(At(0, 3.5f, 11f));
        Assert.True(FlatDistance(world.Player.Position, skeleton.Position) > Values.ApproachRange);
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, _ => skeleton.Position.Z > At(0, -5.3f, 1f).Z), "It does not walk up.");

        world.Player.PlaceAt(At(0, 5.5f, 1f, 1f));
        Assert.InRange(FlatDistance(world.Player.Position, skeleton.Position), Values.StandRange, Values.ApproachRange);
        RunTicks(world, PlayerInput.None, Second);

        ShootsAndHits(RunUpThere(world, skeleton, 10 * Second, stands: true));
    }

    // A pillar between the podiums hides him, or he is farther away than it sees: it walks on its own podium to where it can shoot.
    [Theory]
    [InlineData(-5f, 9f, true, 0)]
    [InlineData(-5f, 9f, true, 1)]
    [InlineData(-5f, 9f, true, 2)]
    [InlineData(-5f, 9f, true, 3)]
    [InlineData(-13f, 5f, false, 0)]
    [InlineData(-13f, 5f, false, 3)]
    [InlineData(-13f, 7.1f, false, 0)] // the middle of the next cell but one is only just farther away than it sees
    public void From_where_it_cannot_shoot_it_goes_to_a_place_on_its_podium(float from, float to, bool pillar, int side)
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => pillar && ahead == 1f && beside == 1f ? Cell.Wall : Floor(MathF.Abs(ahead) > 4f ? 1f : 0f), At(side, from, 1f, 1f), side);
        NoticedAndThen(world, skeleton, At(side, from + 10f, 7f, pillar ? 1f : 0f), At(side, to, 1f, 1f));
        var start = skeleton.Position;

        ShootsAndHits(RunUpThere(world, skeleton, 15 * Second, stands: false));
        Assert.True(FlatDistance(start, skeleton.Position) > 0.5f, "It did not have to go - the test would prove nothing.");
    }

    // Below there would be places to shoot from, but it could not get up again. So it waits, without a step.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_a_place_on_its_podium_it_waits_until_it_can_shoot(bool pillar)
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => pillar && ahead == -1f && beside == 1f ? Cell.Wall : Floor(ahead > 4f || (ahead == -5f && beside == 1f) ? 1f : 0f),
            At(0, -5f, 1f, 1f));
        NoticedAndThen(world, skeleton, At(0, 5f, 11f, 1f), pillar ? At(0, 9f, 1f, 1f) : At(0, 15f, 1f, 1f));
        RunTicks(world, PlayerInput.None, Second, () => skeleton.State == CrossbowSkeletonState.Ready);

        var waits = RunUpThere(world, skeleton, 10 * Second, stands: true);
        Assert.DoesNotContain(waits, e => e is CrossbowSkeletonShot or CrossbowSkeletonStepped);

        world.Player.PlaceAt(At(0, 5f, 11f, 1f));
        ShootsAndHits(RunUpThere(world, skeleton, 10 * Second, stands: true));
    }

    // Steps lead off its podium, not up to his: it may use them, but does not jump off beside them.
    [Fact]
    public void Down_the_steps_of_its_podium_it_goes_but_over_no_edge()
    {
        // Steps down beside its podium (ahead -5), behind the wall that hides him.
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -3f && beside is > -6f and < 6f
                ? Cell.Wall
                : Floor(ahead > 4f ? 1f : ahead > -4f || ahead < -6f ? 0f : beside switch { < 4f => 1f, < 6f => 0.7f, < 8f => 0.35f, _ => 0f }),
            At(0, -5f, 1f, 1f));
        NoticedAndThen(world, skeleton, At(0, -5f, 11f), At(0, 7f, 1f, 1f));

        ShootsAndHits(RunOverNoEdge(world, skeleton, 20 * Second));
    }

    /// <summary>Runs the world; from one tick to the next the floor under the middle of the skeleton must not be more than a step lower.</summary>
    private static List<GameEvent> RunOverNoEdge(GameWorld world, CrossbowSkeleton skeleton, int ticks)
    {
        var (events, last) = (new List<GameEvent>(), world.Level.CellAt(skeleton.Position).FloorHeight);
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None);
            events.AddRange(world.Events);
            var floor = world.Level.CellAt(skeleton.Position).FloorHeight;
            Assert.True(last - floor <= BodySizes.Player.StepHeight, $"Tick {tick}: it went over an edge from {last} to {floor} at {skeleton.Position}.");
            last = floor;
        }

        return events;
    }

    // In the air, and with only the edge of the podium under his feet, he is above the floor that it could get to.
    [Theory]
    [InlineData(true, 9f)]
    [InlineData(false, 3.8f)]
    public void Also_while_he_jumps_or_stands_at_the_very_edge_it_stays_and_shoots(bool jumps, float ahead)
    {
        var (world, skeleton) = Hall((x, _) => Floor(MathF.Abs(x) > 4f ? 1f : 0f), At(0, ahead - 14f, 1f, 1f));
        world.Player.PlaceAt(At(0, ahead, 1f, 1f));

        var events = RunUpThere(world, skeleton, 12 * Second, stands: true, tick => PlayerInput.None with { Jump = jumps && tick % 50 == 0 });

        ShootsAndHits(events);
        Assert.True(world.Player.Position.Y > 0.999f, $"He fell down to {world.Player.Position}.");
    }

    // Between two podiums he is above the floor it could get to, but he need not come down there: until he lands it does not set off.
    [Fact]
    public void While_he_is_in_the_air_between_podiums_it_does_not_set_off()
    {
        var (world, skeleton) = Hall((ahead, _) => Floor(MathF.Abs(ahead) > 4f ? 1f : 0f), At(0, -11f, 1f, 1f));
        world.Player.PlaceAt(At(0, 4.5f, 1f, 1f));
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is CrossbowSkeletonShot)), "It did not shoot.");
        Assert.True(RunUntil(world, PlayerInput.None, 2 * Second, _ => skeleton.State == CrossbowSkeletonState.Ready), "It is not ready again.");
        RunTicks(world, PlayerInput.None, 10);
        var at = skeleton.Position;

        world.Player.PlaceAt(At(0, 3f, 1f, 4f));
        world.Tick(PlayerInput.None);
        var inTheAir = 0;
        for (; !world.Player.IsGrounded && inTheAir < 2 * Second; inTheAir++)
        {
            Assert.Equal(at, skeleton.Position);
            world.Tick(PlayerInput.None);
        }

        Assert.InRange(inTheAir, Second / 2, Second);
    }

    // Him it can get to: it walks down to him as ever.
    [Fact]
    public void To_a_player_below_it_walks_down()
    {
        var (world, skeleton) = Hall((ahead, _) => Floor(ahead < -4f ? 1f : 0f), At(0, -5f, 1f, 1f));
        world.Player.PlaceAt(At(0, 10f, 1f));

        var events = Run(world, PlayerInput.None, 15 * Second);

        Assert.Equal(0f, skeleton.Position.Y, 0.001f);
        Assert.InRange(FlatDistance(world.Player.Position, skeleton.Position), Values.EvadeRange, Values.ApproachRange);
        ShootsAndHits(events);
    }

    // It sees him, but a wall is in the way of its bolt, and its podium is too small for another place. To a player on the floor
    // it may go down. If he is on a podium, too, it would stand below him for good: it stays.
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void For_a_place_below_it_leaves_its_podium_only_if_it_can_get_to_the_player(float other)
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -3f && beside == 1f ? Cell.Wall : Floor(ahead == -5f && beside == 1f ? 1f : ahead > 0f ? other : 0f),
            At(0, -5.9f, 0.05f, 1f));
        world.Player.PlaceAt(At(0, 1.6f, -0.5f, other));
        Assert.True(
            Core.Physics.LineOfSight.IsClear(world.Level, skeleton.Position + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f), world.Player.EyePosition),
            "It does not see him.");
        Assert.False(CrossbowBoltLine.IsFree(world.Level, skeleton.Position, world.Player, Values.BoltRadius), "Nothing is in the way of its bolt.");

        if (other > 0f)
        {
            var waits = RunUpThere(world, skeleton, 10 * Second, stands: true);
            Assert.DoesNotContain(waits, e => e is CrossbowSkeletonShot);
            return;
        }

        ShootsAndHits(Run(world, PlayerInput.None, 15 * Second));
        Assert.Equal(0f, skeleton.Position.Y, 0.001f);
    }

    // The steps lead off the back of its podium. To the place beside it the way over the edge would be much shorter.
    [Fact]
    public void To_a_place_past_its_steps_it_takes_no_short_cut_over_the_edge()
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -3f && beside is > -8f and < 4f
                ? Cell.Wall
                : Floor(ahead > 4f ? 1f : (ahead, beside) switch
                {
                    (-7f or -5f, > -4f and < 4f) => 1f,
                    (-9f, 3f) => 0.7f,
                    (-11f, 3f) => 0.35f,
                    _ => 0f,
                }),
            At(0, -5f, 1f, 1f));
        NoticedAndThen(world, skeleton, At(0, -5f, 10f), At(0, 5f, 1f, 1f));

        ShootsAndHits(RunOverNoEdge(world, skeleton, 25 * Second));
        Assert.True(skeleton.Position.Y < 0.9f, $"It shot from its podium at {skeleton.Position} - the test would prove nothing.");
    }

    // The player is on the floor, where it may go. The nearest place to shoot from is down there, but there is one on its podium, too.
    [Fact]
    public void A_place_on_its_podium_comes_before_a_nearer_one_below()
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -3f && beside == -1f
                ? Cell.Wall
                : Floor(ahead is -7f or -5f && beside is > -2f and < 4f ? 1f : 0f),
            At(0, -5.5f, -1.9f, 1f));
        world.Player.PlaceAt(At(0, 4f, -3f));
        var start = skeleton.Position;

        ShootsAndHits(RunUpThere(world, skeleton, 15 * Second, stands: false));
        Assert.True(FlatDistance(start, skeleton.Position) > 2f, "It did not have to go - the test would prove nothing.");
    }

    // Down from his podium there is a way to him again. That counts at once, also while he goes on jumping: it comes nearer first.
    [Fact]
    public void To_a_player_who_has_come_down_it_walks_up_even_while_he_jumps()
    {
        var (world, skeleton) = Hall((_, beside) => Floor(beside > 4f ? 1f : 0f), At(0, -9f, 1f));
        world.Player.PlaceAt(At(0, 4f, 5f, 1f));
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is CrossbowSkeletonShot)), "It did not shoot.");
        Assert.Equal(At(0, -9f, 1f), skeleton.Position);

        world.Player.PlaceAt(At(0, 5f, 1f));
        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => skeleton.Position.Z > At(0, -8.5f, 1f).Z), "It does not walk up.");
        for (var tick = 0; tick < 10 * Second; tick++)
        {
            world.Tick(PlayerInput.None with { Jump = tick % 2 == 0 }); // pressed anew, so he jumps again as soon as he lands
            Assert.True(
                tick < 3 * Second || FlatDistance(world.Player.Position, skeleton.Position) < Values.StandRange + 0.5f,
                $"Tick {tick}: it is only at {skeleton.Position}.");
            Assert.False(
                world.Events.Any(e => e is CrossbowSkeletonWindUp) && FlatDistance(world.Player.Position, skeleton.Position) > Values.StandRange + 0.5f,
                $"Tick {tick}: it spans already at {skeleton.Position}.");
        }

        Assert.True(FlatDistance(world.Player.Position, skeleton.Position) < Values.StandRange + 0.5f, $"It is still at {skeleton.Position}.");
    }
}
