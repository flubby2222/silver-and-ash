using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton spans only if its bolt gets to the player (issue #334). The crossbow is lower than its eyes and beside
/// them: past a corner or a mirror of a teleporter it sees a player it cannot hit. Then it goes where it can.
/// </summary>
public class CrossbowSkeletonPlaceTests
{
    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;

    // Enough for the way to another place, the pause, the wind-up and the flight of the bolt.
    private const int LongEnough = 900;

    private static readonly string Open = Rows("............");

    // A block of stone in the middle.
    private static readonly string Block = Rows("............", (5, ".....##....."), (6, ".....##....."));

    private static string Rows(string row, params (int Z, string Row)[] others) =>
        string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 0 ? "P" + row[1..] : others.FirstOrDefault(o => o.Z == z).Row ?? row));

    // The player looks at nobody here, and some tests drive the skeleton alone, without the ticks of the world. So it does not
    // hold back behind him (issue #1403); CrossbowSkeletonTurnsTests has that.
    private static GameWorld World(string map, Vector3 skeleton, Vector3 player, bool teleporter, CrossbowSkeletonBalance? values = null, params Prop[] props) =>
        World(LevelParser.Parse(map).WithProps(props), skeleton, player, teleporter, values);

    private static GameWorld World(Level level, Vector3 skeleton, Vector3 player, bool teleporter = false, CrossbowSkeletonBalance? values = null)
    {
        var atOnce = Balance.Default with { CrossbowSkeleton = values ?? Values, AttackTurns = Balance.Default.AttackTurns with { BehindDelay = 0f } };
        var world = new GameWorld(
            level.WithEnemies([], [], skeletonCells: [Level.ToGrid(skeleton.X, skeleton.Z)]), 0, atOnce,
            teleporters: teleporter ? [new TeleporterPlan(5, 5, 0, TeleporterSite.Midway) { Facing = Vector2.UnitY }] : null)
        {
            PlayersCannotDie = true,
        };
        world.CrossbowSkeletons[0].PlaceAt(skeleton);
        world.Player.PlaceAt(player);
        return world;
    }

    private static bool Sees(Level level, Vector3 skeleton, Player player) =>
        LineOfSight.IsClear(level, skeleton + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f), player.EyePosition);

    // Places from which it sees the player although something is in the way of its bolt, a quarter of a metre apart.
    private static List<Vector3> BlockedPlaces(string map, Vector3 player, bool teleporter)
    {
        var world = World(map, new Vector3(3f, 0f, 3f), player, teleporter);
        return [.. from x in Enumerable.Range(3, 88)
                   from z in Enumerable.Range(3, 88)
                   let place = new Vector3(x * 0.25f, 0f, z * 0.25f)
                   let distance = FlatDistance(place, player)
                   where distance > Values.EvadeRange + 0.2f && distance < Values.StandRange
                       && !CharacterCollision.Overlaps(world.Level, place, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height)
                       && !world.EnemyLevel.CellAt(place).IsSolid
                       && Sees(world.Level, place, world.Player)
                       && !CrossbowBoltLine.IsFree(world.Level, place, world.Player, Values.BoltRadius)
                   select place];
    }

    [Theory]
    [InlineData(true, 11f, 15f)]
    [InlineData(true, 9.5f, 14f)]
    [InlineData(true, 13.5f, 13f)]
    [InlineData(false, 9f, 15f)]
    [InlineData(false, 15.2f, 14.6f)]
    public void From_where_its_bolt_would_be_stopped_it_goes_on_and_hits(bool teleporter, float x, float z)
    {
        var player = new Vector3(x, 0f, z);
        var map = teleporter ? Open : Block;
        var places = BlockedPlaces(map, player, teleporter);
        Assert.True(places.Count >= 5, $"Only {places.Count} places with a hidden way for the bolt - the test would prove nothing.");
        foreach (var place in places)
        {
            var world = World(map, place, player, teleporter);
            var skeleton = world.CrossbowSkeletons[0];
            var (hits, stopped, reversals, heading, last) = (0, 0, 0, Vector3.Zero, place);
            for (var tick = 0; tick < LongEnough; tick++)
            {
                world.Tick(PlayerInput.None);
                hits += world.Events.Count(e => e is ProjectileHitPlayer);
                stopped += world.Events.Count(e => e is ProjectileImpact);

                // To and fro would be a step against the one before.
                var step = (skeleton.Position - last) with { Y = 0f };
                last = skeleton.Position;
                if (step.Length() > 0.005f)
                {
                    var now = Vector3.Normalize(step);
                    reversals += Vector3.Dot(now, heading) < -0.5f ? 1 : 0;
                    heading = now;
                }
            }

            Assert.True(hits >= 2, $"From {place} it hit {hits} times.");
            Assert.True(stopped == 0, $"From {place} {stopped} bolts were stopped.");
            Assert.True(reversals <= 1, $"From {place} it turned back {reversals} times.");
            Assert.True(FlatDistance(skeleton.Position, player) > Values.EvadeRange, $"From {place} it went too near to him.");
        }
    }

    [Fact]
    public void A_shot_it_has_announced_still_comes_when_the_player_goes_behind_a_corner()
    {
        var world = World(Block, new Vector3(9f, 0f, 9f), new Vector3(9f, 0f, 16f), teleporter: false);
        Assert.True(RunUntil(world, PlayerInput.None, 300, w => w.Events.Any(e => e is CrossbowSkeletonWindUp)));

        // Behind the block: it sees him no more, and the bolt flies all the same.
        world.Player.PlaceAt(new Vector3(17f, 0f, 14.6f));
        world.CrossbowSkeletons[0].PlaceAt(new Vector3(9f, 0f, 9.4f));
        Assert.False(CrossbowBoltLine.IsFree(world.Level, world.CrossbowSkeletons[0].Position, world.Player, Values.BoltRadius));

        Assert.True(RunUntil(world, PlayerInput.None, SimulationClock.SecondsToTicks(Values.WindUpTime) + 1, w => w.Events.Any(e => e is CrossbowSkeletonShot)));
    }

    [Fact]
    public void Without_such_a_place_it_stands_and_waits_until_the_way_is_free()
    {
        // Every other place is nearer to him than where it runs away, or farther than where it walks up to him.
        var player = new Vector3(11f, 0f, 15f);
        var place = BlockedPlaces(Open, player, teleporter: true)[0];
        var distance = FlatDistance(place, player);
        var values = Values with { EvadeRange = distance - 0.02f, StandRange = distance, ApproachRange = distance + 0.005f };
        var world = World(Open, place, player, teleporter: true, values);
        for (var tick = 0; tick < LongEnough; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is CrossbowSkeletonWindUp or CrossbowSkeletonShot);
            Assert.Equal(place, world.CrossbowSkeletons[0].Position);
        }

        // To its side, as far away as before: nothing is between them.
        world.Player.PlaceAt(place + new Vector3(distance, 0f, 0f));
        Assert.True(RunUntil(world, PlayerInput.None, 300, w => w.Events.Any(e => e is CrossbowSkeletonWindUp)));
    }

    [Theory]
    [InlineData(true, 11f, 15f)]
    [InlineData(true, 13.5f, 13f)]
    [InlineData(false, 9f, 15f)]
    [InlineData(false, 15.2f, 14.6f)]
    public void At_the_place_the_way_is_free_also_a_little_beside_it(bool teleporter, float x, float z)
    {
        // It comes to a stand some centimetres before or beside the place: it must not have to go on from there.
        var target = new Vector3(x, 0f, z);
        var map = teleporter ? Open : Block;
        Assert.All(BlockedPlaces(map, target, teleporter), from =>
        {
            var world = World(map, from, target, teleporter);
            var place = ShootingPlace.Find(new ShootingPlace.Search(world.Level, world.EnemyLevel, [world.Player], world.Player, [], Values), from);
            Assert.NotNull(place);
            var look = Vector3.Normalize(target - place.Value.Point);
            var beside = new Vector3(look.Z, 0f, -look.X) * 0.15f;
            Assert.All([-beside, Vector3.Zero, beside], shift => Assert.True(
                CrossbowBoltLine.IsFree(world.Level, place.Value.Point + shift, world.Player, Values.BoltRadius), $"From {from}: {place.Value.Point} + {shift}."));
        });
    }

    [Fact]
    public void The_place_is_not_near_to_another_player_either()
    {
        // Online co-op: the one it shoots at is far enough away, the other one stands where it would go.
        var target = new Vector3(11f, 0f, 15f);
        var elsewhere = 0;
        foreach (var from in BlockedPlaces(Open, target, teleporter: true))
        {
            var world = World(Open, from, target, teleporter: true);
            var alone = Find([world.Player]);
            Assert.NotNull(alone);

            var other = new Player(world.Level, new Random(1));
            other.PlaceAt(from + (Vector3.Normalize(alone.Value.Point - from) * (Values.EvadeRange + ShootingPlace.Distance + 0.1f)));
            Assert.True(FlatDistance(alone.Value.Point, other.Position) < Values.EvadeRange + ShootingPlace.Distance, "He is not in its way.");
            if (Find([world.Player, other]) is { } both)
            {
                elsewhere++;
                Assert.All([world.Player, other], player => Assert.True(
                    FlatDistance(both.Point, player.Position) >= Values.EvadeRange + ShootingPlace.Distance - 0.001f, $"From {from} to {both.Point}."));
            }

            ShootingPlace? Find(IReadOnlyList<Player> players) => ShootingPlace.Find(
                new ShootingPlace.Search(world.Level, world.EnemyLevel, players, world.Player, [], Values), from);
        }

        Assert.True(elsewhere >= 3, $"Only {elsewhere} other places - the test would prove nothing.");
    }

    // ---- Others in its way -------------------------------------------------------------------------------------------

    private const float SomeonesRadius = 0.4f;
    private static readonly float Room = SomeonesRadius + BodySizes.CrossbowSkeleton.Radius;

    private static CylinderBody Someone(Vector3 at) => new(at, SomeonesRadius, 1.8f);

    private static ShootingPlace? Find(GameWorld world, Vector3 from, params CylinderBody[] others) => ShootingPlace.Find(
        new ShootingPlace.Search(world.Level, world.EnemyLevel, [world.Player], world.Player, others, Values), from);

    // Places at the teleporter from which it has a walk before it, and where that leads if nobody is in the way.
    private static List<(GameWorld World, Vector3 From, Vector3 To)> Walks()
    {
        var player = new Vector3(13.5f, 0f, 13f);
        var walks = (from place in BlockedPlaces(Open, player, teleporter: true)
                     let world = World(Open, place, player, teleporter: true)
                     let to = Find(world, place)
                     where to is not null && FlatDistance(place, to.Value.Point) > 1.65f
                     select (world, place, to.Value.Point)).ToList();
        Assert.True(walks.Count >= 5, $"Only {walks.Count} walks - the test would prove nothing.");
        return walks;
    }

    // One tick of the skeleton alone, the others standing where the test puts them; true if it begins to span.
    private static bool Spans(GameWorld world, params CylinderBody[] others)
    {
        var events = new List<GameEvent>();
        world.CrossbowSkeletons[0].Act(world.Level, [world.Player], [world.Player.Body, .. others], events, world.EnemyLevel);
        return events.Any(e => e is CrossbowSkeletonWindUp);
    }

    // Two so close to each other that it does not fit between them, across the way.
    private static CylinderBody[] Pair(Vector3 at, Vector3 way)
    {
        var side = new Vector3(way.Z, 0f, -way.X) * 0.45f;
        return [Someone(at + side), Someone(at - side)];
    }

    [Fact]
    public void Where_somebody_stands_is_no_place_for_it()
    {
        var touching = 0;
        foreach (var (map, player, teleporter) in new[] { (Open, new Vector3(13.5f, 0f, 13f), true), (Block, new Vector3(9f, 0f, 15f), false) })
        {
            foreach (var from in BlockedPlaces(map, player, teleporter))
            {
                var world = World(map, from, player, teleporter);
                var alone = Assert.NotNull(Find(world, from)).Point;
                Check(Someone(alone));

                // One it already touches, beside its way: that is not blocked, but at the place it would still stand in him.
                var way = Vector3.Normalize(alone - from);
                var beside = Someone(from + (new Vector3(way.Z, 0f, -way.X) * 0.6f));
                if (FlatDistance(alone, beside.Position) < Room)
                {
                    touching++;
                    Check(beside);
                }

                void Check(CylinderBody other) => Assert.True(
                    Find(world, from, other) is not { } place || FlatDistance(place.Point, other.Position) >= Room - 0.001f, $"From {from} into {other.Position}.");
            }
        }

        Assert.True(touching >= 5, $"Only {touching} beside somebody - the test would prove nothing.");
    }

    [Fact]
    public void Two_who_stand_side_by_side_in_its_way_do_not_hold_it_up()
    {
        Assert.All(Walks(), walk =>
        {
            var pair = Pair(Vector3.Lerp(walk.From, walk.To, 0.5f), Vector3.Normalize(walk.To - walk.From));
            var ticks = 0;
            for (; !Spans(walk.World, pair); ticks++)
            {
                Assert.True(ticks < CrossbowSkeletonGait.LongestStepAside, $"From {walk.From} it walks against them.");
            }
        });
    }

    [Fact]
    public void Two_who_step_into_its_way_do_not_hold_it_up_either()
    {
        Assert.All(Walks(), walk =>
        {
            var skeleton = walk.World.CrossbowSkeletons[0];
            CylinderBody[] pair = [];
            var ticks = 0;
            for (; !Spans(walk.World, pair); ticks++)
            {
                if (pair.Length == 0 && FlatDistance(skeleton.Position, walk.From) > 0.1f)
                {
                    var way = Vector3.Normalize(walk.To - walk.From);
                    pair = Pair(skeleton.Position + (way * 0.95f), way);
                }

                Assert.True(ticks < CrossbowSkeletonGait.LongestStepAside, $"From {walk.From} it walks against them.");
            }

            Assert.NotEmpty(pair);
        });
    }

    // Two pillars with a gap: across it, from corner to corner, it sees him, but the bolt is too thick. No few steps to the side help.
    private static readonly string Pillars = Rows("............", (1, ".......#...."), (3, ".......#...."));
    private static readonly Vector3 BehindThePillars = new(13f, 0f, 7f);
    private static readonly Vector3 PastThePillar = new(13f, 0f, 1f);

    public static TheoryData<float, float> AcrossTheGap() => new() { { 17f, 3f }, { 17.5f, 2.5f }, { 18f, 2f }, { 18.5f, 1.5f }, { 19f, 1f } };

    [Theory]
    [MemberData(nameof(AcrossTheGap))]
    public void Where_no_step_to_the_side_helps_it_takes_the_way_round_and_hits(float x, float z)
    {
        var from = new Vector3(x, 0f, z);
        var world = World(Pillars, from, BehindThePillars, teleporter: false);
        Assert.Equal(new ShootingPlace(PastThePillar, false), Find(world, from));

        var events = Run(world, PlayerInput.None, LongEnough);

        Assert.True(FlatDistance(world.CrossbowSkeletons[0].Position, PastThePillar) < 0.5f, $"It stands at {world.CrossbowSkeletons[0].Position}.");
        Assert.True(events.Count(e => e is ProjectileHitPlayer) >= 2, "It did not hit him.");
        Assert.DoesNotContain(events, e => e is ProjectileImpact);
    }

    // Straight ahead to that place it would run into a nook and stay there.
    [Fact]
    public void The_way_round_leads_out_of_a_nook()
    {
        var map = string.Join('\n',
            "P..#...#.#..",
            "...#........",
            ".#..........",
            "............",
            ".#..#.#.....",
            ".#.....#.#..",
            ".#.#........",
            "#..#......#.",
            "........#.##",
            ".....#...##.",
            "........#...",
            "#...#.......");
        var from = new Vector3(14.5f, 0f, 12.5f);
        var world = World(map, from, new Vector3(8.5f, 0f, 6.5f), teleporter: false);
        Assert.Equal(new ShootingPlace(new Vector3(15f, 0f, 7f), false), Find(world, from));

        Assert.Contains(Run(world, PlayerInput.None, LongEnough), e => e is ProjectileHitPlayer);
    }

    // A crate stands right in that way.
    [Fact]
    public void The_way_round_leads_past_a_crate()
    {
        var map = string.Join('\n',
            "P#.....#....",
            ".....#.#....",
            "............",
            "...........#",
            "............",
            "...#..#..#..",
            "........#...",
            "............",
            "#...........",
            "............",
            "...........#",
            ".......#....");
        var from = new Vector3(15f, 0f, 8.5f);
        var world = World(map, from, new Vector3(7f, 0f, 12.5f), teleporter: false, props: new Prop(PropLibrary.LargeCrate, 15f, 10.25f));
        Assert.Equal(new ShootingPlace(new Vector3(15f, 0f, 13f), false), Find(world, from));

        Assert.Contains(Run(world, PlayerInput.None, LongEnough), e => e is ProjectileHitPlayer);
    }

    // A few steps to the side along a wall: it goes straight there, although the search for ways keeps farther away from walls.
    [Fact]
    public void To_a_place_beside_it_it_goes_straight()
    {
        var map = string.Join('\n',
            "P........##.",
            "..#...#.#..#",
            "....#.#.#...",
            "..........#.",
            ".#.#...#....",
            ".#..#...#...",
            "..#..#......",
            "#......#....",
            "............",
            "....#......#",
            ".....###....",
            "#...#.##....");
        var from = new Vector3(19f, 0f, 6f);
        var world = World(map, from, new Vector3(22f, 0f, 12f), teleporter: false);
        var place = Assert.NotNull(Find(world, from));
        Assert.True(place.IsStraight);
        var skeleton = world.CrossbowSkeletons[0];
        var (walked, last) = (0f, from);

        Assert.True(RunUntil(world, PlayerInput.None, LongEnough, w =>
        {
            walked += FlatDistance(skeleton.Position, last);
            last = skeleton.Position;
            return w.Events.Any(e => e is CrossbowSkeletonShot);
        }));

        Assert.True(FlatDistance(skeleton.Position, place.Point) < 0.1f, $"It stands at {skeleton.Position}, not at {place.Point}.");
        Assert.Equal(FlatDistance(from, place.Point), walked, 0.1f);
    }

    // A few steps to the side there would be a place, but one of the pillars stands in between: it does not walk against it.
    [Theory]
    [InlineData(16.5f, 6.5f, 12f, 2f, 13f, 9f)]
    [InlineData(16.5f, 3.5f, 12f, 8f, 13f, 1f)]
    [InlineData(13.5f, 6.5f, 18f, 2f, 17f, 9f)]
    public void It_does_not_step_aside_through_a_pillar(float x, float z, float playerX, float playerZ, float placeX, float placeZ)
    {
        var (from, place) = (new Vector3(x, 0f, z), new Vector3(placeX, 0f, placeZ));
        var world = World(Pillars, from, new Vector3(playerX, 0f, playerZ), teleporter: false);
        Assert.Equal(new ShootingPlace(place, false), Find(world, from));

        GoesThereAndHits(world, place);
    }

    // A column fills only a part of its cell, so for the search for ways that cell is free.
    [Fact]
    public void It_does_not_step_aside_through_a_column()
    {
        var (from, player, column) = (new Vector3(6.25f, 0f, 8.25f), new Vector3(13.5f, 0f, 13f), new Column(5.6f, 9.25f));
        var alone = Assert.NotNull(Find(World(Open, from, player, teleporter: true), from));
        Assert.True(EscapeRoute.DistanceToWay(new Vector3(column.X, 0f, column.Z), from, alone.Point) < 0.1f, $"It would not go there anyway, but to {alone.Point}.");
        var world = World(LevelParser.Parse(Open).WithColumns([column]), from, player, teleporter: true);
        var place = Assert.NotNull(Find(world, from));
        Assert.True(FlatDistance(place.Point, alone.Point) > 2f);

        GoesThereAndHits(world, place.Point);
    }

    // The nearest place is over the edge of a pit: it takes one on the floor.
    [Fact]
    public void It_does_not_step_aside_into_a_pit()
    {
        var pit = LevelParser.Parse("P_")[1, 0];
        var (from, player) = (new Vector3(10.25f, 0f, 8.75f), new Vector3(9f, 0f, 15f));
        var level = LevelParser.Parse(Block).WithCells([(4, 3, pit), (4, 4, pit)]);
        var alone = Assert.NotNull(Find(World(Block, from, player, teleporter: false), from));
        Assert.Equal(pit, level.CellAt(alone.Point));
        var world = World(level, from, player);
        var place = Assert.NotNull(Find(world, from));
        Assert.Equal((true, 0f), (place.IsStraight, place.Point.Y));

        GoesThereAndHits(world, place.Point);
        Assert.Equal(0f, world.CrossbowSkeletons[0].Position.Y, 0.001f);
    }

    // Nothing in the way: a step to the side is enough, on every floor.
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void It_steps_aside_on_a_floor_of_any_height(float floor)
    {
        var level = LevelParser.Parse(Block);
        level = level.WithCells(from x in Enumerable.Range(0, 12) from z in Enumerable.Range(0, 12)
                                where !level[x, z].IsSolid
                                select (x, z, new Cell(false, floor, floor + Cell.DefaultCeilingHeight)));
        var from = new Vector3(10.25f, floor, 8.75f);
        var world = World(level, from, new Vector3(9f, floor, 15f));
        var place = Assert.NotNull(Find(world, from));
        Assert.True(place.IsStraight, $"It goes a long way round to {place.Point}.");
        Assert.InRange(FlatDistance(from, place.Point), 0.7f, 0.9f);

        GoesThereAndHits(world, place.Point);
    }

    // The only place, past the pillar, is on a podium it cannot climb now: it stays where it is and does not walk against it.
    [Theory]
    [MemberData(nameof(AcrossTheGap))]
    public void It_does_not_choose_a_place_it_cannot_get_to(float x, float z)
    {
        var from = new Vector3(x, 0f, z);
        var level = LevelParser.Parse(Pillars).WithCells([(6, 0, new Cell(false, 0.7f, Cell.DefaultCeilingHeight))]);
        var world = World(level, from, BehindThePillars);
        Assert.True(ShootingPlace.IsGood(level, level.CellCenter(6, 0), world.Player, Values.BoltRadius, ShootingPlace.Spare), "It would not hit from up there anyway.");
        Assert.Null(Find(world, from));

        for (var tick = 0; tick < LongEnough; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(from, world.CrossbowSkeletons[0].Position);
        }
    }

    // On its way it never stands still, as it would against something solid.
    private static void GoesThereAndHits(GameWorld world, Vector3 place)
    {
        var skeleton = world.CrossbowSkeletons[0];
        var (hits, fast) = (0, false);
        for (var tick = 0; tick < LongEnough; tick++)
        {
            var before = skeleton.Position;
            world.Tick(PlayerInput.None);
            hits += world.Events.Count(e => e is ProjectileHitPlayer);
            Assert.DoesNotContain(world.Events, e => e is ProjectileImpact);
            var speed = FlatDistance(before, skeleton.Position) * SimulationClock.TicksPerSecond;
            fast |= speed > Values.WalkSpeed * 0.9f;
            Assert.True(!fast || speed > 0.1f || FlatDistance(skeleton.Position, place) < 0.2f, $"It is held up at {skeleton.Position}.");
        }

        Assert.True(FlatDistance(skeleton.Position, place) < 0.2f, $"It stands at {skeleton.Position}, not at {place}.");
        Assert.True(hits >= 2, $"It hit him {hits} times.");
    }

    [Theory]
    [MemberData(nameof(AcrossTheGap))]
    public void The_way_round_does_not_lead_through_somebody_nor_past_another_player(float x, float z)
    {
        var from = new Vector3(x, 0f, z);
        var world = World(Pillars, from, BehindThePillars, teleporter: false);
        var between = new Vector3(15f, 0f, 1f);     // the way there is as wide as one cell

        Assert.NotEqual(PastThePillar, Find(world, from, Someone(between))?.Point);

        var other = new Player(world.Level, new Random(1));
        other.PlaceAt(between);
        var search = new ShootingPlace.Search(world.Level, world.EnemyLevel, [world.Player, other], world.Player, [], Values);
        Assert.NotEqual(PastThePillar, ShootingPlace.Find(search, from)?.Point);
    }

    // It gets slower in time and stands at the place, not past it - and it looks where it goes until it stands.
    [Fact]
    public void It_comes_to_a_stand_at_the_place()
    {
        Assert.All(Walks(), walk =>
        {
            var skeleton = walk.World.CrossbowSkeletons[0];
            var (fastest, speed, braked) = (0f, 0f, 0);
            for (var tick = 0; fastest < Values.WalkSpeed - 0.01f || speed > 0f; tick++)
            {
                Assert.True(tick < CrossbowSkeletonGait.LongestStepAside, $"From {walk.From} it never stands.");
                var (before, facing) = (speed, skeleton.Facing);
                Spans(walk.World);
                speed = skeleton.Velocity.Length();
                fastest = MathF.Max(fastest, speed);
                if (speed < before && speed > 0.2f)
                {
                    braked++;
                    Assert.True(Vector3.Distance(facing, skeleton.Facing) < 0.001f, $"From {walk.From} it turns before it stands.");
                }
            }

            var rest = (walk.To - skeleton.Position) with { Y = 0f };
            var way = Vector3.Normalize(walk.To - walk.From);
            Assert.InRange(Vector3.Dot(rest, way), 0f, 0.1f);
            Assert.True(rest.Length() < 0.1f, $"From {walk.From} it stands {rest} beside the place.");
            Assert.True(braked > CrossbowSkeletonGait.WalkUp / 2, $"From {walk.From} it stops within {braked} ticks.");
        });
    }

    [Fact]
    public void When_the_player_goes_on_it_does_not_go_to_a_place_that_is_of_no_use_any_more()
    {
        var checkedWalks = 0;
        foreach (var (world, from, to) in Walks())
        {
            var skeleton = world.CrossbowSkeletons[0];
            for (var tick = 0; tick < 120 && FlatDistance(skeleton.Position, from) < 0.3f; tick++)
            {
                Assert.False(Spans(world));
            }

            // Where he is hit from here but not from the place it goes to.
            var spots = from degrees in Enumerable.Range(0, 72)
                        let spot = skeleton.Position + (Vector3.Transform(Vector3.UnitZ, Matrix4x4.CreateRotationY(degrees * 5f * MathF.PI / 180f)) * 7f)
                        where !CharacterCollision.Overlaps(world.Level, spot, BodySizes.Player.Radius, BodySizes.Player.Height)
                        select spot;
            foreach (var spot in spots)
            {
                world.Player.PlaceAt(spot);
                if (ShootingPlace.IsGood(world.Level, skeleton.Position, world.Player, Values.BoltRadius, ShootingPlace.Spare)
                    && !ShootingPlace.IsGood(world.Level, to, world.Player, Values.BoltRadius))
                {
                    checkedWalks++;
                    Assert.Contains(Enumerable.Range(0, 240), _ => Spans(world));
                    Assert.True(FlatDistance(skeleton.Position, to) > 0.5f, $"From {from} it still went to {to}.");
                    break;
                }
            }
        }

        Assert.True(checkedWalks >= 3, $"Only {checkedWalks} walks - the test would prove nothing.");
    }

    [Fact]
    public void A_place_it_never_reaches_it_gives_up_after_a_while()
    {
        // Something keeps carrying it back a little, so it always gets on and never arrives. It looks every six ticks how far it got.
        const int Look = CrossbowSkeletonGait.LooksEvery;
        var (world, from, _) = Walks()[0];
        var skeleton = world.CrossbowSkeletons[0];
        while (skeleton.StateTicks == 0 || skeleton.State != CrossbowSkeletonState.Ready)
        {
            Assert.False(Spans(world));
        }

        // About now it has its place.
        var back = skeleton.Position;
        for (var tick = 1; tick <= CrossbowSkeletonGait.LongestStepAside; tick++)
        {
            if (tick > 30 && tick % (2 * Look) == 0)
            {
                skeleton.PlaceAt(back);
            }

            back = tick % (2 * Look) == 0 ? skeleton.Position : back;
            Assert.False(Spans(world));
            Assert.True(tick < 40 || skeleton.Velocity.Length() > Values.WalkSpeed * 0.99f, $"It stopped in tick {tick}, {FlatDistance(from, skeleton.Position)} m from where it began.");
        }

        // It may have found the place only at its first look.
        Assert.Contains(Enumerable.Range(0, Look), _ => !Spans(world) && skeleton.Velocity.Length() < Values.WalkSpeed * 0.99f);
    }
}
