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

    private static GameWorld World(string map, Vector3 skeleton, Vector3 player, bool teleporter, CrossbowSkeletonBalance? values = null)
    {
        var world = new GameWorld(
            LevelParser.Parse(map).WithEnemies([], [], skeletonCells: [Level.ToGrid(skeleton.X, skeleton.Z)]), 0, Balance.Default with { CrossbowSkeleton = values ?? Values },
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
}
