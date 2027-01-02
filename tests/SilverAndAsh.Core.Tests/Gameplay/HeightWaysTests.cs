using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// How the walkers get to a player on ground of another height (issue #535): up and down a ledge, onto a podium, out of a pit
/// and into it. All in the real world, tick by tick. The steps are one cell wide and rise by a quarter of a metre, as in a room.
/// </summary>
public partial class HeightWaysTests
{
    private const int Width = 16;
    private const int Depth = 11;
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Rise = 0.25f;

    /// <summary>The walkers of the game; the stronger ghoul is bigger and leaps.</summary>
    public enum Walker
    {
        Ghoul,
        StrongGhoul,
        CryptWarden,
        CrossbowSkeleton,
    }

    /// <summary>The ground of a hall of 32 by 22 metres.</summary>
    public enum Ground
    {
        /// <summary>High on its left side (X below 10), with steps down along its upper wall.</summary>
        Ledge,

        /// <summary>The same without the steps.</summary>
        BareLedge,

        /// <summary>A podium of 6 by 6 metres at (11, 11), with steps down to the right.</summary>
        Podium,

        /// <summary>The same without the steps.</summary>
        BarePodium,

        /// <summary>High all round a pit (X from 10 to 28, Z from 4 to 18), with steps up along its upper wall to the left.</summary>
        Pit,
    }

    private static readonly Walker[] Walkers = Enum.GetValues<Walker>();

    private static float FloorAt(Ground ground, float high, int x, int z)
    {
        float StepsDown(int cellsAway) => MathF.Max(0f, high - (cellsAway * Rise));
        var isOnPodium = x is >= 4 and <= 6 && z is >= 4 and <= 6;
        return ground switch
        {
            Ground.Ledge => x <= 4 ? high : z == 1 ? StepsDown(x - 4) : 0f,
            Ground.BareLedge => x <= 4 ? high : 0f,
            Ground.Podium => isOnPodium ? high : z == 5 && x > 6 ? StepsDown(x - 6) : 0f,
            Ground.BarePodium => isOnPodium ? high : 0f,
            Ground.Pit => x is < 5 or > 13 || z is < 2 or > 8 ? high : z == 2 ? StepsDown(x - 4) : 0f,
            _ => throw new ArgumentOutOfRangeException(nameof(ground)),
        };
    }

    /// <summary>A hall with that ground, the walker at <paramref name="start"/> and a player at <paramref name="player"/>, both on their feet there.</summary>
    private static (GameWorld World, IEnemy Enemy) Hall(Ground ground, float high, Walker walker, Vector3 start, Vector3 player)
    {
        var world = HallWith(ground, high, walker, [Level.ToGrid(start.X, start.Z)], player);
        var enemy = Assert.Single(world.Enemies);
        enemy.PlaceAt(start);
        enemy.TakeDamage(0, []);   // it knows of him, wherever he stands
        return (world, enemy);
    }

    private static GameWorld HallWith(Ground ground, float high, Walker walker, (int X, int Z)[] at, Vector3 player)
    {
        var cells = new Cell[Width, Depth];
        for (var x = 0; x < Width; x++)
        {
            for (var z = 0; z < Depth; z++)
            {
                cells[x, z] = new Cell(false, FloorAt(ground, high, x, z), 9f);
            }
        }

        var level = new Level(
            cells, 0, 0, ghoulCells: walker is Walker.Ghoul or Walker.StrongGhoul ? at : null,
            wardenCells: walker == Walker.CryptWarden ? at : null, skeletonCells: walker == Walker.CrossbowSkeleton ? at : null);
        var balance = Balance.Default;
        var strength = balance.Variants.Ghoul with { MinDistance = 0, Chance = walker == Walker.StrongGhoul ? 1f : 0f, ChancePerStep = 0f, MaxChance = 1f };
        var world = new GameWorld(level, 0, balance with { Variants = balance.Variants with { Ghoul = strength } }) { PlayersCannotDie = true };
        world.Player.PlaceAt(player);
        return world;
    }

    /// <summary>
    /// Runs the world until the walker hits the player, at most <paramref name="seconds"/>. It must not step to and fro on its way:
    /// going round a corner it turns by less than a right angle from one tick to the next.
    /// </summary>
    private static void ComesAndHits(GameWorld world, IEnemy enemy, int seconds)
    {
        const int MostTurnsBack = 3;
        var (turnsBack, heading, before) = (0, Vector3.Zero, enemy.Body.Position);
        var hit = RunUntil(world, PlayerInput.None, seconds * Second, _ =>
        {
            var step = (enemy.Body.Position - before) with { Y = 0f };
            before = enemy.Body.Position;
            if (step.Length() > 0.004f)
            {
                turnsBack += Vector3.Dot(heading, Vector3.Normalize(step)) < -0.5f ? 1 : 0;
                heading = Vector3.Normalize(step);
            }

            return world.Events.Any(e => e is PlayerHit or ProjectileHitPlayer);
        });

        Assert.True(hit, $"It did not get to the player at {world.Player.Position} within {seconds} s, but to {enemy.Body.Position}.");
        Assert.True(turnsBack <= MostTurnsBack, $"It turned back {turnsBack} times on its way.");
    }

    public static TheoryData<Walker, Ground, float, float, float, float, float> WaysUp()
    {
        var all = new TheoryData<Walker, Ground, float, float, float, float, float>();
        foreach (var walker in Walkers)
        {
            // ground, its height, the player's X and Z, the walker's X and Z
            all.Add(walker, Ground.Ledge, 0.5f, 3.57f, 11.1f, 22.24f, 8.62f);
            all.Add(walker, Ground.Ledge, 0.75f, 3.49f, 13.93f, 17.88f, 13.25f);
            all.Add(walker, Ground.Ledge, 2f, 7.38f, 14.27f, 19.41f, 17.32f);
            all.Add(walker, Ground.Podium, 1f, 9.68f, 8.41f, 15.55f, 2.07f);
            all.Add(walker, Ground.Podium, 2f, 8.69f, 8.97f, 5.96f, 14.19f);
            all.Add(walker, Ground.Pit, 0.75f, 8.27f, 18.6f, 15.88f, 9.5f);
            all.Add(walker, Ground.Pit, 2f, 7.7f, 15.42f, 10.94f, 10.4f);
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WaysUp))]
    public void Up_a_ledge_a_podium_and_out_of_a_pit_it_takes_the_steps(
        Walker walker, Ground ground, float high, float playerX, float playerZ, float x, float z)
    {
        var (world, enemy) = Hall(ground, high, walker, new Vector3(x, 0f, z), new Vector3(playerX, high, playerZ));

        ComesAndHits(world, enemy, seconds: 45);
    }

    public static TheoryData<Walker, Ground, float, float, float, float, float> WaysDown()
    {
        var all = new TheoryData<Walker, Ground, float, float, float, float, float>();
        foreach (var walker in Walkers)
        {
            all.Add(walker, Ground.BareLedge, 0.75f, 20f, 13f, 4f, 11f);
            all.Add(walker, Ground.BareLedge, 2f, 20f, 13f, 4f, 11f);
            all.Add(walker, Ground.Podium, 1f, 17f, 19f, 11f, 11f);
            all.Add(walker, Ground.Pit, 2f, 20f, 13f, 5f, 15f);
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WaysDown))]
    public void Down_from_a_ledge_a_podium_and_into_a_pit_it_goes_over_the_edge(
        Walker walker, Ground ground, float high, float playerX, float playerZ, float x, float z)
    {
        var (world, enemy) = Hall(ground, high, walker, new Vector3(x, high, z), new Vector3(playerX, 0f, playerZ));

        ComesAndHits(world, enemy, seconds: 30);
    }
}
