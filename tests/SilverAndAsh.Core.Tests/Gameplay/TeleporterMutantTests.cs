using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Issue #1611: tests for the mutants Stryker found alive (see pull request #1626 for the table).</summary>
public class TeleporterMutantTests
{
    private const float Body = 0.4f;
    private const float Gravity = 20f;

    // A round hole in the straight ways, much smaller than a body: only the probe that goes over it finds it.
    private sealed record Spot(Vector2 At) : ILevelSolid
    {
        public GroundCircle? WayRound => null;

        public bool BlocksStraightWay(Vector2 point) => Vector2.Distance(point, At) < 0.06f;

        public bool Contains(Vector3 point) => false;

        public Vector3? SideNormal(Vector3 free, Vector3 blocked) => null;

        public bool Overlaps(Vector3 position, float radius, float height, float stepHeight) => false;

        public bool Covers(Vector2 point, float halfWidth, float gap) => false;

        public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) => false;
    }

    // 9 x 9 open cells, the player's start south.
    private static Level Hall() => LevelParser.Parse(string.Join("\n", Enumerable.Range(0, 9).Select(z => z == 8 ? "....P...." : ".........")));

    private static EnemySteering Steering() =>
        new(Body, BodySizes.Player.Height, Gravity, repathTicks: SimulationClock.TicksPerSecond);

    private static Level WithTeleporter(Level level, float x, float z, float floor = 0f) =>
        level.WithSolids([.. level.Solids, new TeleporterBody(x, z, floor, Vector2.UnitY)]);

    // The way from (3, 5) to (7, 5): a spot in its middle, past its ends and to either side.
    [Theory]
    [InlineData(5f, 5f)]
    [InlineData(7.4f, 5f)]
    [InlineData(2.6f, 5f)]
    [InlineData(5f, 5.4f)]
    [InlineData(5f, 4.6f)]
    public void A_solid_that_bars_the_way_stops_every_side_of_the_round_body(float x, float z)
    {
        var (from, to) = (new Vector3(3f, 0f, 5f), new Vector3(7f, 0f, 5f));
        var barred = Hall().WithSolids([new Spot(new Vector2(x, z))]);
        var beside = Hall().WithSolids([new Spot(new Vector2(5f, 5.6f))]);

        Assert.False(Pathfinder.CanWalkStraightRound(barred, from, to, Body));
        Assert.True(Pathfinder.CanWalkStraightRound(beside, from, to, Body));
    }

    [Theory]
    [InlineData(0.4f, true)]
    [InlineData(0.41f, false)]
    public void The_round_body_gets_up_a_floor_of_exactly_one_step(float raised, bool walks)
    {
        var level = Hall().WithCells([(3, 2, new Cell(false, raised, Cell.DefaultCeilingHeight))]);

        Assert.Equal(walks, Pathfinder.CanWalkStraightRound(level, new Vector3(5f, 0f, 5f), new Vector3(7f, 0f, 5f), Body, 0.4f));
    }

    // The same corner as at the teleporter's diagonal cell, but what closes the cell is a column: not a way into it.
    [Fact]
    public void A_column_is_no_teleporter_to_head_straight_past()
    {
        var level = Hall().WithColumns([Column.AtCell(4, 4)]);
        var ways = level.WithCells([(4, 4, Cell.Wall)]);
        var player = new Vector3(8.3f, 0f, 7.7f);

        var next = Steering().NextPoint(ways, level, new Vector3(7.7f, 0f, 8.3f), player);

        Assert.NotEqual(player, next);
    }

    // A wall beside the teleporter, between the walker and the player: its corner is in the part of the way looked at.
    [Fact]
    public void By_the_mirrors_a_wall_further_along_the_way_still_counts()
    {
        var level = WithTeleporter(Hall().WithCells([(3, 3, Cell.Wall)]), 9f, 9f);
        var ways = level.WithCells([(4, 4, Cell.Wall)]);
        var player = new Vector3(8.4f, 0f, 7.7f);

        var next = Steering().NextPoint(ways, level, new Vector3(7.7f, 0f, 8.4f), player);

        Assert.NotEqual(player, next);
    }

    // A player nearer than the stretch left out: only the walker's own place is looked at, nothing behind it.
    [Fact]
    public void By_the_mirrors_a_wall_behind_the_walker_does_not_keep_it_from_a_player_right_by_it()
    {
        var level = WithTeleporter(Hall().WithCells([(3, 4, Cell.Wall)]), 9f, 9f);
        var ways = level.WithCells([(4, 4, Cell.Wall)]);
        var player = new Vector3(8.8f, 0f, 9f);

        var next = Steering().NextPoint(ways, level, new Vector3(8.5f, 0f, 9f), player);

        Assert.Equal(player, next);
    }

    // The player behind the back mirror of a teleporter has to be walked round to, and since issue #1731 one behind a column too:
    // a blow at them would only hit the stone.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Only_what_one_can_go_round_or_into_makes_an_enemy_walk_on_instead_of_striking(bool mirrors, bool walksOn)
    {
        var hall = Hall();
        var level = mirrors ? WithTeleporter(hall, 9f, 9f) : hall.WithColumns([Column.AtCell(4, 4)]);
        var world = new GameWorld(hall, 1, Balance.Default);
        var feet = new Vector3(9f, 0f, 7f);
        world.Player.TeleportTo(new Vector3(9f, 0f, 11f));

        Assert.Equal(walksOn, Steering().MustGoRoundTo(level, feet, feet + new Vector3(0f, 1.6f, 0f), world.Player));
    }

    // The jamb of a boss portal stops the blow, but names no way round it (no circle, no openings, no box): the enemy does not
    // walk on for it.
    [Fact]
    public void What_names_no_way_round_it_does_not_make_an_enemy_walk_on()
    {
        var hall = Hall();
        var level = hall.WithSolids([new BossPortal(10f, 10f, 0f, PassesAlongZ: true)]);
        var world = new GameWorld(hall, 1, Balance.Default);
        var feet = new Vector3(11.85f, 0f, 8f);
        var eye = feet + new Vector3(0f, 1.6f, 0f);
        world.Player.TeleportTo(new Vector3(11.85f, 0f, 12f));
        Assert.False(EnemySteering.BlowReaches(level, eye, world.Player), "The jamb is not in the way - the test would prove nothing.");

        Assert.False(Steering().MustGoRoundTo(level, feet, eye, world.Player));
    }

    // The mouth of the north-east side lies by a cell corner: a wall that only the body's corner towards it reaches.
    [Fact]
    public void A_side_whose_mouth_is_in_a_wall_by_one_corner_is_no_way_in()
    {
        var level = WithTeleporter(Hall().WithCells([(5, 3, Cell.Wall)]), 9f, 9f);
        var south = new Vector3(9f, 0f, 9f + TeleporterBody.OuterRadius + Body + ColumnDetour.Margin + 0.05f);

        var around = ColumnDetour.Around(level, new Vector3(13f, 0f, 10f), new Vector3(9f, 0f, 9f), Body);

        Assert.Equal(0f, Vector3.Distance(south, around), 0.001f);
    }

    // The same wall shuts the north-east side. A player behind the back mirror's edge, outside: from the front side, the
    // nearer one, a mirror is in the way of seeing them, from the north-west side it is not.
    [Fact]
    public void Out_of_the_teleporter_the_walker_takes_the_side_it_sees_the_player_from()
    {
        var level = WithTeleporter(Hall().WithCells([(5, 3, Cell.Wall)]), 9f, 9f);
        var reach = TeleporterBody.OuterRadius + Body + ColumnDetour.Margin + 0.05f;
        var northWest = new Vector3(9f - (0.866f * reach), 0f, 9f - (0.5f * reach));
        var player = new Vector3(10.231f, 0f, 8.783f);

        var around = ColumnDetour.Around(level, new Vector3(9f, 0f, 9f), player, Body);

        Assert.Equal(0f, Vector3.Distance(northWest, around), 0.001f);
    }

    // Round a teleporter from the west to just east of its middle, south of it. A wall on the south side turns the
    // walker north - and one right behind the goal is not in the way there: it leaves the circle before it.
    [Fact]
    public void A_wall_behind_the_goal_does_not_keep_a_walker_from_the_free_side()
    {
        var level = WithTeleporter(Hall().WithCells([(4, 5, Cell.Wall), (5, 4, Cell.Wall)]), 8.35f, 9f);
        var from = new Vector3(4.35f, 0f, 9.1f);

        var around = ColumnDetour.Around(level, from, new Vector3(9.55f, 0f, 9f), Body);

        Assert.True(around.Z < from.Z, $"Heads to {around}, into the wall on the south side.");
    }

    // The back mirror from above and from the front; the floor at 1 m.
    [Fact]
    public void A_ray_gets_the_top_of_a_mirror_from_above_and_its_side_from_beside()
    {
        var mirrors = new TeleporterBody(0f, 0f, 1f, Vector2.UnitY);
        var top = 1f + TeleporterBody.TallHeight;
        var inside = new Vector3(0f, 3.6f, -TeleporterBody.MirrorDistance);

        Assert.Equal(Vector3.UnitY, mirrors.SideNormal(new Vector3(0f, 3.75f, -0.75f), inside));
        Assert.Equal(Vector3.UnitY, mirrors.SideNormal(new Vector3(0f, top, -0.75f), inside));
        var side = mirrors.SideNormal(new Vector3(0f, 2f, -0.5f), inside with { Y = 2f, Z = -0.7f });
        Assert.NotNull(side);
        Assert.Equal(0f, side.Value.Y);
        Assert.True(side.Value.Z > 0.9f, $"The side looks {side}.");

        // Every circle of the back mirror has a surface, its first one too; the middle of the teleporter has none.
        Assert.NotNull(mirrors.SideNormal(new Vector3(0.24f, 2f, -0.5f), new Vector3(0.24f, 2f, -0.7f)));
        Assert.NotNull(mirrors.SideNormal(new Vector3(-0.24f, 2f, -0.5f), new Vector3(-0.24f, 2f, -0.7f)));
        Assert.Null(mirrors.SideNormal(new Vector3(0f, 2f, 0.3f), new Vector3(0f, 2f, 0f)));
    }

    [Fact]
    public void Nothing_is_put_down_by_a_mirror_but_in_the_middle_and_away_from_it()
    {
        var mirrors = new TeleporterBody(0f, 0f, 0f, Vector2.UnitY);

        Assert.True(mirrors.Covers(new Vector2(0f, -TeleporterBody.MirrorDistance), 0.1f, 0f));
        Assert.False(mirrors.Covers(Vector2.Zero, 0.1f, 0f));
        Assert.False(mirrors.Covers(new Vector2(5f, 5f), 0.1f, 0f));
    }

    // Pushed out of one circle of the back mirror, the body still reaches into the next one: two pushes, one answer.
    [Fact]
    public void A_body_pushed_out_of_two_circles_of_a_mirror_counts_as_pushed()
    {
        var mirrors = new TeleporterBody(0f, 0f, 0f, Vector2.UnitY);
        var position = new Vector3(0.055f, 0f, -0.55f);
        var velocity = Vector3.Zero;

        var pushed = mirrors.PushOut(ref position, ref velocity, Body, 1.8f, 0.4f);

        Assert.True(pushed);
        Assert.False(mirrors.Overlaps(position, Body - 0.001f, 1.8f, 0.4f));
    }

    // A flier pressed against a mirror may still climb over it: the mirror does not stop it at every height.
    [Fact]
    public void A_mirror_stops_a_body_only_at_its_own_heights()
    {
        var level = WithTeleporter(Hall(), 9f, 9f);
        var beside = new Vector3(9f, 1f, 9f - TeleporterBody.MirrorDistance - 0.2f);

        Assert.True(CharacterCollision.BlockedAtHeight(level, beside, 0.25f, 0.4f, 0f));
        Assert.False(CharacterCollision.BlockedAtHeight(level, beside with { Y = 3f }, 0.25f, 0.4f, 0f));
    }

    // A small body falling onto the back mirror, and onto a lower one, lands on its frame.
    [Theory]
    [InlineData(0f, -TeleporterBody.MirrorDistance, TeleporterBody.TallHeight)]
    [InlineData(0.6495f, 0.375f, TeleporterBody.Height)]
    public void A_body_that_comes_down_on_a_mirror_stands_on_its_frame(float x, float z, float top)
    {
        var level = WithTeleporter(Hall(), 9f, 9f);
        var position = new Vector3(9f + x, 2.9f, 9f + z);
        var velocity = Vector3.Zero;

        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            (position, velocity, _) = CharacterCollision.MoveVertically(
                level, position, velocity, 0.2f, 0.5f, Gravity, SimulationClock.SecondsPerTick);
        }

        Assert.Equal(top, position.Y, 0.001f);
    }
}
