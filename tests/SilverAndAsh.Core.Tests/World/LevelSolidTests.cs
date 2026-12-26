using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #694: a solid the game knows only through <see cref="ILevelSolid"/> - one entry in <see cref="Level.WithSolids"/>
/// - blocks walking, shots, sight, the search for a free place and way-finding; taken out again, the way is free.
/// </summary>
public class LevelSolidTests
{
    private const float Step = BodySizes.Player.StepHeight;
    private const float Height = BodySizes.Player.Height;
    private static readonly float Radius = BodySizes.Player.Radius;

    // 5 cells wide; the player starts at (5, 1) looking along +Z, the dummy stands 8 m before them.
    private static readonly Level Empty = LevelParser.Parse("..P..\n.....\n.....\n.....\n..D..\n.....");

    // Half-way between them, from floor to ceiling: 1.2 m wide, 0.8 m deep.
    private static readonly TestPillar Pillar = new(new Vector2(4.4f, 4.6f), new Vector2(5.6f, 5.4f));
    private static readonly Level WithPillar = Empty.WithSolids([Pillar]);
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    [Fact]
    public void A_player_walking_at_it_stops_at_its_side_and_walks_on_once_it_is_gone()
    {
        var blocked = new GameWorld(WithPillar);
        var free = new GameWorld(WithPillar.WithSolids([]));

        RunTicks(blocked, Forward, 2 * SimulationClock.TicksPerSecond);
        RunTicks(free, Forward, 2 * SimulationClock.TicksPerSecond);

        Assert.Equal(Pillar.Min.Y - Radius, blocked.Player.Position.Z, 0.001f);
        Assert.True(free.Player.Position.Z > Pillar.Max.Y, $"stopped at {free.Player.Position} although nothing stands there");
    }

    [Fact]
    public void A_shot_ends_at_it_and_hits_the_dummy_behind_it_once_it_is_gone()
    {
        var shoot = PlayerInput.None with { Shoot = true };

        var blocked = Run(new GameWorld(WithPillar), shoot, 1);
        var free = Run(new GameWorld(WithPillar.WithSolids([])), shoot, 1);

        var impact = Assert.Single(blocked.OfType<BulletImpact>());
        Assert.Equal(Pillar.Min.Y, impact.Point.Z, 0.001f);
        Assert.Equal(-Vector3.UnitZ, impact.Normal);
        Assert.Empty(blocked.OfType<DummyHit>());
        Assert.Single(free.OfType<DummyHit>());
    }

    [Fact]
    public void Nobody_sees_through_it()
    {
        var (from, to) = (new Vector3(5f, 1.6f, 1f), new Vector3(5f, 1.6f, 9f));

        Assert.True(LineOfSight.IsClear(Empty, from, to));
        Assert.False(LineOfSight.IsClear(WithPillar, from, to));
        Assert.True(LineOfSight.IsClear(WithPillar, new Vector3(7f, 1.6f, 1f), new Vector3(7f, 1.6f, 9f)));
    }

    [Theory]
    [InlineData("the second column", 2f, 7f, 2.5f)]
    [InlineData("the staircase", 10f, 7f, 1.8f)]
    [InlineData("the portal's buttress", 4.14f, 2.5f, 2.26f)]
    public void A_ray_gets_the_normal_of_the_solid_it_hit_though_another_stands_first_in_the_list(string hitSolid, float x, float z, float distance)
    {
        // The first column stands aside of all three rays; its own outward direction there is another one.
        var first = new Column(10f, 2f);
        var high = Cell.Floor with { CeilingHeight = BossPortalShape.Height };
        var level = LevelParser.Parse("P.....\n......\n......\n......\n......\n......")
            .WithCells(Enumerable.Range(0, 6).SelectMany(cellX => Enumerable.Range(0, 6).Select(cellZ => (cellX, cellZ, high))))
            .WithSolids([first, new Column(2f, 10f), new StairsBody(10f, 10f), new BossPortal(6f, 6f, 0f, PassesAlongZ: true)]);
        Assert.Equal(first, level.Solids[0]);

        var hit = Raycast.AgainstLevel(level, new Vector3(x, 1.6f, z), Vector3.UnitZ, 8f);

        Assert.True(hit is not null, $"the ray at {hitSolid} hit nothing");
        Assert.Equal(distance, hit.Value.Distance, 0.012f);
        Assert.True(Vector3.Distance(-Vector3.UnitZ, hit.Value.Normal) < 0.001f, $"{hitSolid}: the normal is {hit.Value.Normal}");
    }

    [Theory]
    [InlineData(Step)]
    [InlineData(float.PositiveInfinity)]   // a flier
    public void A_body_in_it_overlaps_at_every_height_and_one_beside_it_does_not(float stepHeight)
    {
        var inside = new Vector3(5f, 0f, Pillar.Min.Y - Radius + 0.01f);

        Assert.True(CharacterCollision.Overlaps(WithPillar, inside, Radius, Height, stepHeight));
        Assert.True(CharacterCollision.Overlaps(WithPillar, inside with { Y = 1f }, Radius, Height, stepHeight));
        Assert.False(CharacterCollision.Overlaps(WithPillar, inside with { Z = inside.Z - 0.02f }, Radius, Height, stepHeight));
        Assert.False(CharacterCollision.BlockedAtHeight(WithPillar, inside, Radius, Height, stepHeight));
    }

    [Fact]
    public void No_loot_lies_in_it_or_closer_than_figures_need_to_walk_round_it()
    {
        // Gorm fell 3 m before the pillar; the wanted place lies right in it.
        var gorm = new Vector3(5f, 0f, 2f);
        var wanted = new Vector3(5f, 0f, 5f);
        const float Half = BodySizes.Pickup.Radius;
        Vector3 Place(Level level) => BossLootPlacement.FreePlace(level, null, wanted, Half, Half, gorm, -Vector3.UnitZ);

        var place = Place(WithPillar);

        Assert.Equal(wanted, Place(Empty));
        Assert.NotEqual(wanted, place);
        Assert.False(Pillar.Covers(new Vector2(place.X, place.Z), Half, BossLootPlacement.ColumnClearance), $"the piece lies at {place}");
        Assert.Equal(place, Place(Empty.WithSolids([new TestSlab(Pillar.Min, Pillar.Max, 0f, 1f) { Round = Pillar.WayRound }])));
    }

    [Theory]
    [InlineData(0.5f, false)]
    [InlineData(1.5f, true)]
    public void Loot_beside_one_that_figures_walk_round_keeps_the_gap_of_a_column(float gaps, bool stays)
    {
        // Beside the pillar's side, not in it: only the gap decides.
        const float Half = BodySizes.Pickup.Radius;
        var round = new TestSlab(Pillar.Min, Pillar.Max, 0f, 1f) { Round = Pillar.WayRound };
        var wanted = new Vector3(5f, 0f, Pillar.Min.Y - Half - (gaps * BossLootPlacement.ColumnClearance));

        var place = BossLootPlacement.FreePlace(
            Empty.WithSolids([round]), null, wanted, Half, Half, new Vector3(5f, 0f, 1f), -Vector3.UnitZ);

        Assert.Equal(stays, place == wanted);
    }

    [Fact]
    public void Loot_may_lie_right_beside_one_that_nobody_walks_round()
    {
        // Like the stone of a boss portal: no gap, but never in it.
        var slab = new TestSlab(Pillar.Min, Pillar.Max, 0f, 1f);
        var level = Empty.WithSolids([slab]);
        const float Half = BodySizes.Pickup.Radius;
        var beside = new Vector3(5f, 0f, slab.Min.Y - Half - 0.01f);
        Vector3 Place(Vector3 wanted) => BossLootPlacement.FreePlace(level, null, wanted, Half, Half, new Vector3(5f, 0f, 1f), -Vector3.UnitZ);

        Assert.Equal(beside, Place(beside));
        Assert.NotEqual(beside with { Z = beside.Z + 0.02f }, Place(beside with { Z = beside.Z + 0.02f }));
    }

    [Fact]
    public void None_of_Gorms_stones_falls_into_it()
    {
        // His hook draws the player to the middle of the hall; the pillar stands beside that spot, and his stones fall round it.
        var balance = Tough with { Gorm = Tough.Gorm with { StoneCount = 400 } };
        var pillar = new TestPillar(new Vector2(8.2f, 13.8f), new Vector2(9.4f, 15f));
        var world = GormHallWorld(LevelParser.Parse(GormHallMap).WithSolids([pillar]), balance: balance);
        EnterGormHall(world);
        var events = new List<GameEvent>();
        world.Gorm!.TakeDamage((int)(balance.Gorm.MaxHealth * 0.6f), events);

        events.AddRange(Run(world, PlayerInput.None, 60 * SimulationClock.TicksPerSecond));

        var stones = events.OfType<StoneFalling>().Select(stone => new Vector2(stone.At.X, stone.At.Z)).ToList();
        var near = stones.Count(at => pillar.Covers(at, 0f, 0.4f));
        Assert.True(near > 20, $"only {near} of {stones.Count} stones fell next to the pillar (the player stands at {world.Player.Position}) - the test would prove nothing");
        Assert.DoesNotContain(stones, at => pillar.Covers(at, 0f, 0f));
    }

    [Fact]
    public void An_enemy_goes_round_its_circle_as_round_a_column()
    {
        // The same circle as a column's: the same way round it.
        var column = new Column(5f, 5f);
        var pillar = new TestSlab(new Vector2(4.65f), new Vector2(5.35f), 0f, 4f) { Round = new GroundCircle(column.Centre, Column.Radius) };
        var (from, to) = (new Vector3(5.1f, 0f, 1f), new Vector3(5f, 0f, 9f));
        var body = BodySizes.Ghoul.Radius;

        var heading = ColumnDetour.Around(Empty.WithSolids([pillar]), from, to, body);

        Assert.NotEqual(to, heading);
        Assert.Equal(ColumnDetour.Around(Empty.WithColumns([column]), from, to, body), heading);
        Assert.False(ColumnDetour.CanStandAt(Empty.WithSolids([pillar]), new Vector3(5f, 0f, 5f), body));
        Assert.Equal(to, ColumnDetour.Around(Empty.WithSolids([new TestSlab(pillar.Min, pillar.Max, 0f, 4f)]), from, to, body));
    }

    [Fact]
    public void No_straight_way_leads_over_the_ground_it_blocks()
    {
        var (from, to) = (new Vector3(5f, 0f, 1f), new Vector3(5f, 0f, 9f));

        Assert.True(Pathfinder.CanWalkStraight(Empty.WithSolids([new TestSlab(Pillar.Min, Pillar.Max, 0f, 4f) { Round = Pillar.WayRound }]), from, to, Radius));
        Assert.False(Pathfinder.CanWalkStraight(Empty.WithSolids([new TestSlab(Pillar.Min, Pillar.Max, 0f, 4f)]), from, to, Radius));
    }

    [Fact]
    public void One_open_above_and_below_is_floor_under_the_feet_and_ceiling_over_the_head()
    {
        // A slab from 2.2 to 2.5 m: a body comes down on it and bumps its head on it from below.
        var level = HallWithSlab();
        var above = new Vector3(3f, 2.6f, 3f);
        var below = new Vector3(3f, 0.3f, 3f);
        const float Tick = SimulationClock.SecondsPerTick;

        var (landed, _, grounded) = CharacterCollision.MoveVertically(level, above, new Vector3(0f, -9f, 0f), Radius, Height, 20f, Tick);
        var (bumped, speed, _) = CharacterCollision.MoveVertically(level, below, new Vector3(0f, 9f, 0f), Radius, Height, 20f, Tick);

        Assert.Equal(2.5f, landed.Y);
        Assert.True(grounded);
        Assert.Equal(2.2f - Height, bumped.Y, 0.0001f);
        Assert.Equal(0f, speed.Y);
    }

    [Theory]
    [InlineData(Step)]
    [InlineData(float.PositiveInfinity)]   // a flier
    public void One_open_above_and_below_blocks_only_at_its_own_heights(float stepHeight)
    {
        var level = HallWithSlab();
        bool BlockedAt(float y) => CharacterCollision.BlockedAtHeight(level, new Vector3(3f, y, 3f), Radius, Height, stepHeight);

        Assert.False(BlockedAt(2.5f));
        Assert.True(BlockedAt(1f));
        Assert.False(BlockedAt(2.2f - Height));
    }

    // Six metres high, a slab of 2 x 2 m from 2.2 to 2.5 m over its middle cell.
    private static Level HallWithSlab() => LevelParser.Parse("P..\n...\n...")
        .WithCells(Enumerable.Range(0, 9).Select(i => (i % 3, i / 3, new Cell(false, 0f, 6f))))
        .WithSolids([new TestSlab(new Vector2(2f), new Vector2(4f), 2.2f, 2.5f)]);

    [Fact]
    public void A_ray_takes_short_steps_where_a_solid_has_thin_edges()
    {
        // Two centimetres of stone across the ray: steps of 10 cm pass over it, unless the solid says it is thin.
        var slab = new TestSlab(new Vector2(4f, 5.03f), new Vector2(6f, 5.05f), 0f, 4f);
        var origin = new Vector3(5f, 1f, 1f);

        Assert.True(Raycast.AgainstLevel(Empty.WithSolids([slab]), origin, Vector3.UnitZ, 20f)!.Value.Distance > 5f);
        Assert.Equal(4.03f, Raycast.AgainstLevel(Empty.WithSolids([slab with { Thin = true }]), origin, Vector3.UnitZ, 20f)!.Value.Distance, 0.001f);
    }

    [Fact]
    public void Every_copy_of_the_level_keeps_it_and_each_kind_replaces_only_its_own()
    {
        var column = new Column(1f, 5f);
        var stairs = new StairsBody(7f, 9f);
        var portal = new BossPortal(5f, 7f, 0f, PassesAlongZ: true);
        ILevelSolid[] all = [portal, Pillar, stairs, column];
        var level = Empty.WithSolids(all);

        // Pushed out of the portal last, right before the walls.
        Assert.Equal([column, stairs, Pillar, portal], level.Solids);
        Assert.Equal([column], level.Columns);
        Assert.Equal([stairs], level.Stairs);
        Assert.Equal([portal], level.Portals);
        Assert.Equal(level.Solids, level.WithCells([(0, 0, Cell.Wall)]).Solids);
        Assert.Equal(level.Solids, level.WithWallCutouts([]).Solids);
        Assert.Equal(level.Solids, level.WithEnemies([], []).Solids);
        Assert.Equal(level.Solids, Empty.WithSolids([Pillar]).WithPortals([portal]).WithStairs([stairs]).WithColumns([column]).Solids);
        Assert.Equal([stairs, Pillar, portal], level.WithColumns([]).Solids);
        Assert.Equal([column, Pillar, portal], level.WithStairs([]).Solids);
        Assert.Equal([column, stairs, Pillar], level.WithPortals([]).Solids);
        Assert.Equal([Pillar], WithPillar.Solids);
        Assert.Empty(Empty.Solids);
    }

    [Fact]
    public void A_missing_solid_or_one_that_cannot_stand_there_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => Empty.WithSolids(null!));
        Assert.Throws<ArgumentException>(() => Empty.WithSolids([null!]));
        Assert.Throws<ArgumentException>(() => Empty.WithSolids([new Column(-1f, 5f)]));
        Assert.Throws<ArgumentException>(() => Empty.WithSolids([new StairsBody(float.NaN, 5f)]));
        Assert.Throws<ArgumentException>(() => Empty.WithSolids([new BossPortal(5f, 99f, 0f, PassesAlongZ: true)]));
    }

    /// <summary>
    /// The least a new solid has to say: a rectangle on the ground plane from <paramref name="Min"/> to
    /// <paramref name="Max"/> (X, Z), from floor to ceiling, that enemies walk round.
    /// </summary>
    private record TestPillar(Vector2 Min, Vector2 Max) : ILevelSolid
    {
        public virtual GroundCircle? WayRound => new GroundCircle((Min + Max) / 2f, Vector2.Distance(Min, Max) / 2f);

        public virtual bool Contains(Vector3 point) => Covers(new Vector2(point.X, point.Z), 0f, 0f);

        public Vector3? SideNormal(Vector3 free, Vector3 blocked) =>
            !Contains(blocked) ? null
            : free.Z <= Min.Y ? -Vector3.UnitZ
            : free.Z >= Max.Y ? Vector3.UnitZ
            : free.X <= Min.X ? -Vector3.UnitX : Vector3.UnitX;

        public virtual bool Overlaps(Vector3 position, float radius, float height, float stepHeight) => Depth(position, radius) > 1e-5f;

        public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) =>
            Overlaps(position, radius, height, stepHeight)
            && CharacterCollision.PushOutOfRectangle(ref position, ref velocity, radius, Min, Max);

        public bool Covers(Vector2 point, float halfWidth, float gap)
        {
            var reach = new Vector2(halfWidth + gap);
            var (from, to) = (Min - reach, Max + reach);
            return point.X > from.X && point.X < to.X && point.Y > from.Y && point.Y < to.Y;
        }

        public virtual bool BlocksStraightWay(Vector2 point) => false;

        protected float Depth(Vector3 position, float radius)
        {
            var flat = new Vector2(position.X, position.Z);
            return radius - Vector2.Distance(flat, Vector2.Clamp(flat, Min, Max));
        }
    }

    /// <summary>A solid open above and below, from <paramref name="Bottom"/> to <paramref name="Top"/>, that answers everything itself.</summary>
    private sealed record TestSlab(Vector2 Min, Vector2 Max, float Bottom, float Top) : TestPillar(Min, Max), ILevelSolid
    {
        public GroundCircle? Round { get; init; }

        public bool Thin { get; init; }

        public override GroundCircle? WayRound => Round;

        bool ILevelSolid.StopsAtEveryHeight => false;

        public override bool Contains(Vector3 point) => base.Contains(point) && point.Y > Bottom && point.Y < Top;

        public override bool Overlaps(Vector3 position, float radius, float height, float stepHeight) =>
            base.Overlaps(position, radius, height, stepHeight)
            && Top > position.Y + (float.IsPositiveInfinity(stepHeight) ? 0f : stepHeight) && Bottom < position.Y + height - 1e-4f;

        public override bool BlocksStraightWay(Vector2 point) => Round is null && Covers(point, 0f, 0f);

        float ILevelSolid.TopUnder(Vector3 position, float radius, float stepHeight) =>
            Depth(position, radius) > 0f && Top <= position.Y + stepHeight ? Top : float.NegativeInfinity;

        float ILevelSolid.BottomOver(Vector3 position, float radius, float height) =>
            Depth(position, radius) > 0f && Bottom >= position.Y + height - 1e-4f ? Bottom : float.PositiveInfinity;

        bool ILevelSolid.HasThinEdgesNear(Vector3 point, float distance) =>
            Thin && Vector3.Distance(point, Vector3.Clamp(point, new Vector3(Min.X, Bottom, Min.Y), new Vector3(Max.X, Top, Max.Y))) <= distance;
    }
}
