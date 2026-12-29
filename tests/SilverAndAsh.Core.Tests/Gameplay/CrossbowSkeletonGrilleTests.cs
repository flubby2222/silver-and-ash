using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton (issue #334) sees through a grille door and past a hanging chain, but both stop its bolt (issue #1475).
/// Close to them its crossbow reaches past them: the bolt must not start on the other side.
/// </summary>
public class CrossbowSkeletonGrilleTests
{
    // Enough for the way to another place, the pause, the wind-up and the flight of several bolts.
    private const int LongEnough = 900;

    // The side of the grille door that looks at the skeleton: the door stands in the middle of its cell and is 0.3 m thick.
    private const float NearSide = 10.85f;

    // Two rooms with nothing but the door between them; the skeleton is in the first, the player in the second.
    private static readonly Level Door = Room("#####g######");

    private static readonly Level Chain = Room(".....h......");

    private static Level Room(string middle) =>
        LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 0 ? "P..........." : z == 5 ? middle : "............")));

    // The player looks at nobody here: without this it would hold back behind him (issue #1403).
    private static GameWorld World(Level level, Vector3 skeleton, Vector3 player)
    {
        var atOnce = Balance.Default with { AttackTurns = Balance.Default.AttackTurns with { BehindDelay = 0f } };
        var world = new GameWorld(level.WithEnemies([], [], skeletonCells: [Level.ToGrid(skeleton.X, skeleton.Z)]), 0, atOnce) { PlayersCannotDie = true };
        world.CrossbowSkeletons[0].PlaceAt(skeleton);
        world.Player.PlaceAt(player);
        return world;
    }

    private static Vector3 Up(Vector3 feet, float height) => feet + new Vector3(0f, height, 0f);

    // It walks up from the room, or stands before the door already: 5 cm from it, or up to a metre.
    [Theory]
    [InlineData(9f, 4f, 12f, 17f)]
    [InlineData(11f, 4f, 11f, 17f)]
    [InlineData(11f, 10.4f, 11f, 16f)]
    [InlineData(11f, 10.4f, 12f, 17f)]
    [InlineData(10.6f, 10.4f, 11f, 16f)]
    [InlineData(11.4f, 10.4f, 10f, 17f)]
    [InlineData(11f, 10.2f, 11f, 16f)]
    [InlineData(11f, 9.9f, 11f, 16f)]
    [InlineData(11f, 9.5f, 11f, 16f)]
    public void It_does_not_shoot_through_a_shut_grille_door(float x, float z, float playerX, float playerZ)
    {
        var world = World(Door, new Vector3(x, 0f, z), new Vector3(playerX, 0f, playerZ));
        var saw = false;
        for (var tick = 0; tick < LongEnough; tick++)
        {
            world.Tick(PlayerInput.None);
            saw |= LineOfSight.IsClear(world.Level, Up(world.CrossbowSkeletons[0].Position, BodySizes.CrossbowSkeleton.EyeHeight), world.Player.EyePosition);
            NothingGetsThrough(world);
        }

        Assert.True(saw, "It never saw him - the test would prove nothing.");
    }

    // It has begun to span in the open and lets fly before the door: the bolt ends at the grille.
    [Theory]
    [InlineData(10.4f)]
    [InlineData(10.2f)]
    [InlineData(9.5f)]
    public void A_bolt_it_shoots_before_the_door_ends_there(float z)
    {
        var world = World(Door, new Vector3(11f, 0f, 2f), new Vector3(11f, 0f, 9f));
        var skeleton = world.CrossbowSkeletons[0];
        for (var tick = 0; tick < LongEnough && skeleton.State != CrossbowSkeletonState.Announcing; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(CrossbowSkeletonState.Announcing, skeleton.State);
        skeleton.PlaceAt(new Vector3(11f, 0f, z));
        world.Player.PlaceAt(new Vector3(11f, 0f, 16f));

        var (shots, impacts) = (0, new List<ProjectileImpact>());
        for (var tick = 0; tick < LongEnough; tick++)
        {
            world.Tick(PlayerInput.None);
            shots += world.Events.Count(e => e is CrossbowSkeletonShot);
            impacts.AddRange(world.Events.OfType<ProjectileImpact>());
            NothingGetsThrough(world);
        }

        Assert.Equal(1, shots);
        Assert.InRange(Assert.Single(impacts).Point.Z, NearSide - 0.1f, NearSide);
    }

    // Right behind a chain it steps aside and hits, but never starts a bolt on the other side of the chain.
    [Theory]
    [InlineData(11f, 10.7f)]
    [InlineData(11f, 10.5f)]
    [InlineData(10.95f, 10.4f)]
    [InlineData(11f, 10.3f)]
    public void It_shoots_past_a_hanging_chain_and_not_through_it(float x, float z)
    {
        var from = new Vector3(x, 0f, z);
        var world = World(Chain, from, new Vector3(11f, 0f, 17f));
        var hits = 0;
        for (var tick = 0; tick < LongEnough; tick++)
        {
            world.Tick(PlayerInput.None);
            hits += world.Events.Count(e => e is ProjectileHitPlayer);
            Assert.DoesNotContain(world.Events, e => e is ProjectileImpact);
            StartsBeforeWhatStopsIt(world);
        }

        Assert.True(FlatDistance(from, world.CrossbowSkeletons[0].Position) > 0.1f, "It did not step aside: the chain was not in its way.");
        Assert.True(hits >= 2, $"It hit him {hits} times.");
    }

    private static void NothingGetsThrough(GameWorld world)
    {
        StartsBeforeWhatStopsIt(world);
        Assert.DoesNotContain(world.Events, e => e is ProjectileHitPlayer);
        Assert.All(world.Projectiles, bolt => Assert.True(bolt.Position.Z < NearSide, $"A bolt is behind the grille at {bolt.Position}."));
    }

    private static void StartsBeforeWhatStopsIt(GameWorld world)
    {
        foreach (var shot in world.Events.OfType<CrossbowSkeletonShot>())
        {
            var chest = Up(world.CrossbowSkeletons[0].Position, BodySizes.CrossbowSkeleton.MuzzleHeight);
            Assert.True(LineOfSight.IsClearForShots(world.Level, chest, shot.Origin), $"From {chest} the bolt starts at {shot.Origin}, past what stops it.");
        }
    }
}
