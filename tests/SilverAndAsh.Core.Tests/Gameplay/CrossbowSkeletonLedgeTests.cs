using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton at the edge of a high floor (issue #1772): the whip pulls it until its circle only just touches that
/// floor and its middle hangs over the cell below. It still runs, walks and shoots from there. Every test pulls it there in the
/// real world, tick by tick.
/// </summary>
public class CrossbowSkeletonLedgeTests
{
    private const int Cells = 14;
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Middle = Cells * Level.CellSize / 2f;

    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;

    // The ledge takes the half of the hall on that side.
    private static readonly Vector3[] Sides = [Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX];

    public static TheoryData<float, int> HeightsAndSides()
    {
        var all = new TheoryData<float, int>();
        foreach (var height in (float[])[0.5f, 0.75f, 1f])
        {
            for (var side = 0; side < Sides.Length; side++)
            {
                all.Add(height, side);
            }
        }

        return all;
    }

    /// <summary>A point of the hall: so far onto the ledge from its edge (negative: in front of it), so far along the edge from the middle.</summary>
    private static Vector3 At(int side, float onto, float along, float y) =>
        new Vector3(Middle, y, Middle) + (Sides[side] * onto) + (new Vector3(Sides[side].Z, 0f, Sides[side].X) * along);

    /// <summary>
    /// A hall with a ledge of <paramref name="height"/>; the player below it has just pulled the skeleton to its edge with the
    /// whip. <paramref name="walls"/> are middles of cells that are stone.
    /// </summary>
    private static (GameWorld World, CrossbowSkeleton Skeleton) PulledToTheEdge(float height, int side, params Vector3[] walls) =>
        PulledToTheEdge(height, side, 1f, 1f, level => new GameWorld(level, 0, Balance.Default) { PlayersCannotDie = true }, walls);

    // So far along the edge the skeleton starts and the player stands; what else is in the hall comes with the world.
    private static (GameWorld World, CrossbowSkeleton Skeleton) PulledToTheEdge(
        float height, int side, float along, float playerAlong, Func<Level, GameWorld> worldOf, params Vector3[] walls)
    {
        var stone = walls.Select(wall => Level.ToGrid(wall.X, wall.Z)).ToHashSet();
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Cells).Select(z => (z == 0 ? "P" : ".") + new string('.', Cells - 1))))
            .WithCells(
                from x in Enumerable.Range(0, Cells)
                from z in Enumerable.Range(0, Cells)
                let onto = Vector3.Dot(new Vector3((x + 0.5f) * Level.CellSize, 0f, (z + 0.5f) * Level.CellSize) - At(side, 0f, 0f, 0f), Sides[side])
                select (x, z, stone.Contains((x, z)) ? Cell.Wall : new Cell(false, onto > 0f ? height : 0f, 5f)));

        var start = At(side, 1.5f, along, height);
        var world = worldOf(level.WithEnemies([], [], skeletonCells: [Level.ToGrid(start.X, start.Z)]));
        var skeleton = Assert.Single(world.CrossbowSkeletons);
        skeleton.PlaceAt(start);
        world.Player.PlaceAt(At(side, -3.8f, playerAlong, 0f));
        world.Player.EquipMelee(WeaponKind.Whip);
        PhotoStudio.Face(world.Player, start + new Vector3(0f, 1f, 0f));

        world.Tick(PlayerInput.None with { Melee = true });
        Assert.True(RunUntil(world, PlayerInput.None, Second, w => w.Events.Any(e => e is MeleePulled)), "The whip did not pull it.");
        RunTicks(world, PlayerInput.None, Second, () => !skeleton.Knockback.IsActive);

        Assert.Equal(height, skeleton.Position.Y, 0.001f);
        Assert.Equal(0f, level.CellAt(skeleton.Position).FloorHeight);
        return (world, skeleton);
    }

    [Theory]
    [MemberData(nameof(HeightsAndSides))]
    public void Pulled_to_the_edge_it_runs_back_over_the_ledge_and_shoots(float height, int side)
    {
        var (world, skeleton) = PulledToTheEdge(height, side);
        var from = skeleton.Position;

        var events = Run(world, PlayerInput.None, 15 * Second);

        Assert.True(FlatDistance(from, skeleton.Position) > 2f, $"It is still at {skeleton.Position}, {skeleton.State}.");
        Assert.Equal(height, skeleton.Position.Y, 0.001f);
        Assert.True(events.Count(e => e is CrossbowSkeletonShot) >= 2, $"It shot {events.Count(e => e is CrossbowSkeletonShot)} times.");
        Assert.Contains(events, e => e is ProjectileHitPlayer);
    }

    // It looks for its way from the ledge: from the cell under its middle none would lead up there again.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void From_the_edge_it_walks_up_to_a_player_far_back_on_the_ledge(int side)
    {
        var (world, skeleton) = PulledToTheEdge(1f, side);
        world.Player.PlaceAt(At(side, 12.5f, 1f, 1f));
        Assert.True(FlatDistance(world.Player.Position, skeleton.Position) > Values.ApproachRange);

        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.True(
            FlatDistance(world.Player.Position, skeleton.Position) < Values.ApproachRange, $"It is still at {skeleton.Position}, {skeleton.State}.");
        Assert.Contains(events, e => e is ProjectileHitPlayer);
    }

    // A pillar stands in the way of its bolt, and below there is no place nearby to shoot from: it steps aside on the ledge.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Past_a_pillar_it_steps_aside_on_the_ledge(int side)
    {
        var (world, skeleton) = PulledToTheEdge(1f, side, At(side, -3f, -3f, 0f));
        world.Player.PlaceAt(At(side, -2.5f, -5.5f, 0f));
        var eye = skeleton.Position + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f);
        Assert.True(Core.Physics.LineOfSight.IsClear(world.Level, eye, world.Player.EyePosition), "It does not see him.");
        Assert.False(CrossbowBoltLine.IsFree(world.Level, skeleton.Position, world.Player, Values.BoltRadius), "Nothing is in the way of its bolt.");

        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.Contains(events, e => e is ProjectileHitPlayer);
        Assert.Equal(1f, skeleton.Position.Y, 0.001f);
    }

    // The place it can shoot from lies round a corner of the ledge: the way there begins on the ledge, too.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void To_a_place_round_a_corner_it_walks_over_the_ledge(int side)
    {
        var (world, skeleton) = PulledToTheEdge(1f, side, At(side, -3f, -1f, 0f), At(side, 1f, 3f, 0f), At(side, 3f, 1f, 0f));
        world.Player.PlaceAt(At(side, -6f, -0.5f, 0f));

        var events = Run(world, PlayerInput.None, 15 * Second);

        Assert.Contains(events, e => e is ProjectileHitPlayer);
        Assert.Equal(1f, skeleton.Position.Y, 0.001f);
    }

    // On the map of ways the cell of a chest, a well, a teleporter or a prop is a wall. The skeleton has its
    // footing in that cell, and no way can begin there; it still gets to a player far off.
    [Theory]
    [MemberData(nameof(ThingsAndSides))]
    public void Beside_a_thing_on_the_edge_it_still_walks_and_shoots(string thing, float height, int side)
    {
        var (x, z) = Level.ToGrid(At(side, 1f, 1f, 0f).X, At(side, 1f, 1f, 0f).Z);
        var (world, skeleton) = PulledToTheEdge(height, side, -0.6f, 1.5f, level => WorldWith(thing, level, x, z));
        world.Player.PlaceAt(At(side, -13f, 0.2f, 0f));
        var from = skeleton.Position;
        var foothold = from + (Sides[side] * 0.5f);
        Assert.Equal((x, z), Level.ToGrid(foothold.X, foothold.Z));
        Assert.True(FlatDistance(world.Player.Position, from) > Values.ApproachRange);

        var events = Run(world, PlayerInput.None, 20 * Second);

        Assert.True(FlatDistance(from, skeleton.Position) > 2f, $"It is still at {skeleton.Position}, {skeleton.State}.");
        Assert.True(events.Count(e => e is CrossbowSkeletonShot) >= 2, $"It shot {events.Count(e => e is CrossbowSkeletonShot)} times.");
        Assert.Contains(events, e => e is ProjectileHitPlayer);
    }

    // Its footing is in an open cell, but nearer to the closed one beside it than its body is wide: no way could begin there.
    [Theory]
    [MemberData(nameof(WallOrChest))]
    public void Right_beside_a_closed_cell_on_the_edge_it_still_shoots(string thing, float height, int side)
    {
        var beside = At(side, 1f, -1f, 0f);
        var (x, z) = Level.ToGrid(beside.X, beside.Z);
        var (_, skeleton, events) = thing == "wall"
            ? After15Seconds(PulledToTheEdge(height, side, 1.2f, -1.3f, level => new GameWorld(level, 0, Balance.Default) { PlayersCannotDie = true }, beside))
            : After15Seconds(PulledToTheEdge(height, side, 1.2f, -1.3f, level => WorldWith(thing, level, x, z)));

        Assert.True(events.Any(e => e is ProjectileHitPlayer), $"It never hit: it is at {skeleton.Position}, {skeleton.State}.");

        (GameWorld, CrossbowSkeleton, List<GameEvent>) After15Seconds((GameWorld World, CrossbowSkeleton Skeleton) pulled)
        {
            var along = Vector3.Dot(pulled.Skeleton.Position - At(side, 0f, 0f, 0f), new Vector3(Sides[side].Z, 0f, Sides[side].X));
            Assert.InRange(along, 0.01f, BodySizes.CrossbowSkeleton.Radius - 0.01f);
            return (pulled.World, pulled.Skeleton, [.. Run(pulled.World, PlayerInput.None, 15 * Second)]);
        }
    }

    public static TheoryData<string, float, int> WallOrChest()
    {
        var all = new TheoryData<string, float, int>();
        foreach (var thing in (string[])["wall", "chest"])
        {
            foreach (var height in (float[])[0.5f, 0.75f, 1f])
            {
                for (var side = 0; side < Sides.Length; side++)
                {
                    all.Add(thing, height, side);
                }
            }
        }

        return all;
    }

    // A step it can climb is no high edge: it flees from where its middle is, straight along the step - not as if it stood further in.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void On_the_edge_of_a_low_step_it_flees_straight_away(int side)
    {
        const float Step = 0.25f;
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Cells).Select(z => (z == 0 ? "P" : ".") + new string('.', Cells - 1))))
            .WithCells(
                from x in Enumerable.Range(0, Cells)
                from z in Enumerable.Range(0, Cells)
                let onto = Vector3.Dot(new Vector3((x + 0.5f) * Level.CellSize, 0f, (z + 0.5f) * Level.CellSize) - At(side, 0f, 0f, 0f), Sides[side])
                select (x, z, new Cell(false, onto > 0f ? Step : 0f, 5f)));
        var start = At(side, -0.3f, 0f, Step);
        var world = new GameWorld(level.WithEnemies([], [], skeletonCells: [Level.ToGrid(start.X, start.Z)]), 0, Balance.Default) { PlayersCannotDie = true };
        var skeleton = Assert.Single(world.CrossbowSkeletons);
        skeleton.PlaceAt(start);
        world.Player.PlaceAt(At(side, -0.3f, 4f, Step));

        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => FlatDistance(start, skeleton.Position) > 2f), $"It is still at {skeleton.Position}, {skeleton.State}.");

        Assert.Equal(-0.3f, Vector3.Dot(skeleton.Position - At(side, 0f, 0f, 0f), Sides[side]), 0.02f);
    }

    public static TheoryData<string, float, int> ThingsAndSides()
    {
        var all = new TheoryData<string, float, int>();
        foreach (var thing in (string[])["chest", "well", "teleporter", "prop"])
        {
            for (var side = 0; side < Sides.Length; side++)
            {
                all.Add(thing, 0.5f, side);
                all.Add(thing, 1f, side);
            }
        }

        return all;
    }

    private static GameWorld WorldWith(string thing, Level level, int x, int z) => thing switch
    {
        "chest" => new GameWorld(level, 0, Balance.Default, chests: [new ChestPlan(x, z, 0, ItemTier.Common, false, false)]) { PlayersCannotDie = true },
        "well" => new GameWorld(level, 0, Balance.Default, well: new WellPlan(x, z, 0)) { PlayersCannotDie = true },
        "teleporter" => new GameWorld(level, 0, Balance.Default, teleporters: [new TeleporterPlan(x, z, 0, TeleporterSite.Start)]) { PlayersCannotDie = true },
        _ => new GameWorld( // a stand of iron: the whip would break a barrel
            level.WithProps([new Prop(PropLibrary.CandleStand, level.CellCenter(x, z).X, level.CellCenter(x, z).Z, level[x, z].FloorHeight)]),
            0, Balance.Default) { PlayersCannotDie = true },
    };

    // Its middle is 0.2 m from the cell in the north and 0.3 m from the one in the west. Heights are over the floor of all others.
    [Theory]
    [InlineData(0f, 1f, 1f, 2.3f, 1.99f)] // both as high: the nearer one
    [InlineData(-1f, 1f, 1f, 2.3f, 1.99f)] // at the edge of a pit
    [InlineData(0f, 0.7f, 1f, 1.99f, 2.2f)] // it stands on the higher one
    [InlineData(0f, -1f, 1f, 1.99f, 2.41f)] // a wall is no footing, and the body has to fit beside it
    [InlineData(0f, 0.4f, 0.4f, 2.3f, 2.2f)] // no higher than a step: where it is
    [InlineData(0f, 0f, 0f, 2.3f, 2.2f)]
    public void The_foothold_is_the_nearest_point_over_the_floor_it_stands_on(float low, float north, float west, float x, float z)
    {
        Cell Of(float height) => new(height < 0f, low + MathF.Abs(height), 5f);
        var level = LevelParser.Parse("P..\n...\n...").WithCells(
            from cellX in Enumerable.Range(0, 3)
            from cellZ in Enumerable.Range(0, 3)
            select (cellX, cellZ, Of((cellX, cellZ) == (1, 0) ? north : (cellX, cellZ) == (0, 1) ? west : 0f)));
        var at = new Vector3(2.3f, low + MathF.Max(north, west), 2.2f);

        var foothold = Foothold.Of(level, level, at, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, BodySizes.Player.StepHeight);

        Assert.Equal(at.Y, foothold.Y);
        Assert.Equal(x, foothold.X, 0.0001f);
        Assert.Equal(z, foothold.Z, 0.0001f);
    }

    // As above, with both floors as high and one or both of their cells closed on the map of ways: the body fits beside that cell.
    [Theory]
    [InlineData(true, false, 1.99f, 2.41f)]
    [InlineData(false, true, 2.41f, 1.99f)]
    [InlineData(true, true, 2.3f, 2.2f)] // nowhere a way could begin: where it is
    public void A_cell_closed_on_the_map_of_ways_is_no_foothold(bool northIsClosed, bool westIsClosed, float x, float z)
    {
        var level = LevelParser.Parse("P..\n...\n...").WithCells([(1, 0, new Cell(false, 1f, 5f)), (0, 1, new Cell(false, 1f, 5f))]);
        (int X, int Z, bool IsClosed)[] cells = [(1, 0, northIsClosed), (0, 1, westIsClosed)];
        var ways = level.WithCells(cells.Where(cell => cell.IsClosed).Select(cell => (cell.X, cell.Z, Cell.Wall)));

        var foothold = Foothold.Of(
            level, ways, new Vector3(2.3f, 1f, 2.2f), BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, BodySizes.Player.StepHeight);

        Assert.Equal(x, foothold.X, 0.0001f);
        Assert.Equal(z, foothold.Z, 0.0001f);
    }

    // The cell in the north-west is so high that no way leads onto it: the body has to fit beside it as beside a wall.
    [Fact]
    public void The_foothold_keeps_clear_of_a_cell_too_high_to_step_on()
    {
        var level = LevelParser.Parse("P..\n...\n...").WithCells([(1, 0, new Cell(false, 1f, 5f)), (0, 0, new Cell(false, 2f, 5f))]);

        var foothold = Foothold.Of(
            level, level, new Vector3(2.35f, 1f, 2.25f), BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, BodySizes.Player.StepHeight);

        Assert.Equal(2.41f, foothold.X, 0.0001f);
        Assert.Equal(1.99f, foothold.Z, 0.0001f);
    }

    // As above, but that cell is exactly one step higher: the body can step onto it and need not keep clear of it.
    [Fact]
    public void The_foothold_does_not_keep_clear_of_a_cell_one_step_higher()
    {
        var level = LevelParser.Parse("P..\n...\n...").WithCells(
            [(1, 0, new Cell(false, 1f, 5f)), (0, 0, new Cell(false, 1f + BodySizes.Player.StepHeight, 5f))]);

        var foothold = Foothold.Of(
            level, level, new Vector3(2.35f, 1f, 2.25f), BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, BodySizes.Player.StepHeight);

        Assert.Equal(2.35f, foothold.X, 0.0001f);
        Assert.Equal(1.99f, foothold.Z, 0.0001f);
    }
}
