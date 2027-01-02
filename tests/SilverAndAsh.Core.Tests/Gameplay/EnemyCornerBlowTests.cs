using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1681: an enemy in reach of a player behind the corner of a wall walks on until it sees them. It used to draw
/// back at once, hit nothing, rest and draw back again - for good, as long as the player stood still.
/// </summary>
public class EnemyCornerBlowTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    public enum Walker
    {
        Ghoul,
        BigGhoul,
        CryptWarden,
    }

    // The six runs of the issue: where the walker stood for good and where the player stood, in metres from the middle of
    // the teleporter "Midway Hall", at the place it had then (FarthestMidway). The seeds are others since the rooms of issue
    // #1011; the surroundings are the same, cell by cell (TeleporterPlaces).
    [Theory]
    [InlineData(640, Walker.CryptWarden, -1.5569f, 5.3499985f, -0.18634415f, 3.7829666f)]
    [InlineData(4902, Walker.CryptWarden, 1.3500061f, -3.162056f, -0.5674591f, -2.341507f)]
    [InlineData(165, Walker.BigGhoul, 7.350006f, 3.7004566f, 6.2698517f, 1.9614487f)]
    [InlineData(128, Walker.CryptWarden, -9.349998f, 2.323967f, -7.891533f, 3.8168335f)]
    [InlineData(3516, Walker.CryptWarden, 3.6072693f, 3.350006f, 1.8751984f, 2.1852875f)]
    [InlineData(1545, Walker.CryptWarden, -1.3500004f, -3.673336f, -0.2884636f, -1.8657875f)]
    public void In_the_catacombs_a_player_behind_a_corner_is_hit(
        int seed, Walker walker, float playerX, float playerZ, float walkerX, float walkerZ)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var world = new GameWorld(
            With(walker, generated.Level, (plan.X, plan.Z)), seed, BalanceFor(walker), chests: generated.Chests, teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);
        var playerPlace = middle + new Vector3(playerX, 0f, playerZ);
        var walkerPlace = middle + new Vector3(walkerX, 0f, walkerZ);
        Assert.False(
            LineOfSight.IsClear(
                generated.Level.WithSolids([]), walkerPlace + new Vector3(0f, 1f, 0f), playerPlace + new Vector3(0f, 1f, 0f)),
            "No wall hides the player from the walker - the rooms have changed, and the test proves nothing at this place.");

        var blows = BlowsUntilOneLands(world, playerPlace, walkerPlace);

        Assert.Equal([true], blows);
    }

    // One block of wall in the open. The player leans against its north side, the walker stands at its west side: in reach,
    // the corner between them.
    private const string Block =
        "P....\n" +
        ".....\n" +
        "..#..\n" +
        ".....\n" +
        ".....";

    private static readonly Vector3 NorthOfTheBlock = new(4.7f, 0f, 3.64f);
    private static readonly Vector3 WestOfTheBlock = new(3.45f, 0f, 4.6f);

    [Theory]
    [InlineData(Walker.Ghoul)]
    [InlineData(Walker.BigGhoul)]
    [InlineData(Walker.CryptWarden)]
    public void Behind_the_corner_of_a_wall_the_first_blow_is_one_that_lands(Walker walker)
    {
        var level = LevelParser.Parse(Block);
        var world = new GameWorld(With(walker, level, (1, 2)), 1, BalanceFor(walker));
        Assert.False(LineOfSight.IsClear(level, WestOfTheBlock + new Vector3(0f, 1f, 0f), NorthOfTheBlock + new Vector3(0f, 1f, 0f)));

        var blows = BlowsUntilOneLands(world, NorthOfTheBlock, WestOfTheBlock);

        Assert.Equal([true], blows);
    }

    // A wall in row 2 with a doorway in cell (2, 2); the ghoul comes through it from the south.
    private const string Doorway =
        "P....\n" +
        ".....\n" +
        "##.##\n" +
        ".....\n" +
        ".....\n" +
        ".....";

    [Theory]
    [InlineData(5f)]      // straight ahead of the doorway
    [InlineData(4.4f)]    // beside its middle, in plain view past the jamb
    public void Through_an_open_doorway_the_ghoul_draws_back_as_soon_as_it_is_in_reach(float playerX)
    {
        var world = new GameWorld(With(Walker.Ghoul, LevelParser.Parse(Doorway), (2, 5)), 1, BalanceFor(Walker.Ghoul));
        var ghoul = world.Ghouls[0];
        world.Player.TeleportTo(new Vector3(playerX, 0f, 3.5f));
        ghoul.TakeDamage(1, []);

        var before = float.MaxValue;
        for (var tick = 0; tick < 5 * Second && ghoul.State != GhoulState.WindingUp; tick++)
        {
            before = EnemySteering.FlatDistance(ghoul.Position, world.Player.Position);
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(GhoulState.WindingUp, ghoul.State);
        var reach = Balance.Default.Ghoul.AttackReach;
        var step = Balance.Default.Ghoul.Speed * SimulationClock.SecondsPerTick;
        Assert.InRange(before, reach - step, reach);
        Assert.True(ghoul.Position.Z > 4f, "It has to strike out of the doorway - else the test proves nothing.");
        Assert.Equal([true], BlowsUntilOneLands(world));
    }

    // Whether to walk on and whether the blow lands have to look at the same line: a corner it only grazes must not count
    // for the one and not for the other. The walker goes past the corner in steps of a centimetre.
    [Fact]
    public void It_walks_on_exactly_where_the_wall_would_stop_the_blow()
    {
        var level = LevelParser.Parse(Block);
        var steering = new EnemySteering(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, gravity: 20f, repathTicks: Second);
        var player = new Player(level, new Random(0));
        player.PlaceAt(NorthOfTheBlock);
        var answers = new List<bool>();

        for (var step = 0; step <= 200; step++)
        {
            var feet = WestOfTheBlock with { Z = 5f - (step * 0.01f) };
            var eye = feet + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f);
            var walksOn = steering.MustGoRoundTo(level, feet, eye, player);

            Assert.Equal(!EnemySteering.CanSee(level, feet, eye, player, 10f, SightMeasure.AlongTheFloor), walksOn);
            answers.Add(walksOn);
        }

        Assert.Contains(true, answers);
        Assert.Contains(false, answers);
    }

    private static Level With(Walker walker, Level level, (int X, int Z) cell) =>
        walker == Walker.CryptWarden ? level.WithEnemies([], [], null, [cell]) : level.WithEnemies([cell], []);

    // Every ghoul is a big one, or none.
    private static Balance BalanceFor(Walker walker) => Balance.Default with
    {
        Variants = new VariantsBalance
        {
            Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = walker == Walker.BigGhoul ? 0 : 99, Chance = 1f, MaxChance = 1f },
        },
    };

    // The player stands still, the only enemy is awake and stands there: whether each of its blows landed, up to the first
    // that did, for 15 s at most.
    private static List<bool> BlowsUntilOneLands(GameWorld world, Vector3 player, Vector3 walker)
    {
        world.Player.TeleportTo(player);
        var enemy = world.Enemies.Single();
        enemy.PlaceAt(walker);
        enemy.TakeDamage(1, []);
        return BlowsUntilOneLands(world);
    }

    private static List<bool> BlowsUntilOneLands(GameWorld world)
    {
        var blows = new List<bool>();
        for (var tick = 0; tick < 15 * Second && !blows.Contains(true); tick++)
        {
            world.Tick(PlayerInput.None);
            blows.AddRange(world.Events.OfType<GhoulStruck>().Select(blow => blow.Hit));
            blows.AddRange(world.Events.OfType<CryptWardenStruck>().Select(blow => blow.Hit));
        }

        return blows;
    }
}
