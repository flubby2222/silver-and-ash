using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

// Ghouls at a high edge: one alone, and several, which come from different sides (issue #1816) and must not wait on one heap.
public partial class HeightWaysTests
{
    public static TheoryData<Walker, Ground, float, float, float, float> GhoulsToTheEdge()
    {
        var all = new TheoryData<Walker, Ground, float, float, float, float>();
        foreach (var walker in (Walker[])[Walker.Ghoul, Walker.StrongGhoul])
        {
            all.Add(walker, Ground.Ledge, 10.25f, 14.57f, 21.11f, 15.08f);
            all.Add(walker, Ground.Podium, 11.94f, 14.09f, 15.54f, 4.73f);
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(GhoulsToTheEdge))]
    public void To_a_player_right_at_the_edge_a_ghoul_takes_the_steps(Walker walker, Ground ground, float playerX, float playerZ, float x, float z)
    {
        var (world, ghoul) = Hall(ground, 2f, walker, new Vector3(x, 0f, z), new Vector3(playerX, 2f, playerZ));

        ComesAndHits(world, ghoul, seconds: 25);
        Assert.Equal(2f, ghoul.Body.Position.Y, 0.01f);
    }

    [Theory]
    [InlineData(Walker.Ghoul)]
    [InlineData(Walker.StrongGhoul)]
    public void Where_no_way_leads_up_to_him_a_ghoul_waits_below_and_looks_at_him(Walker walker)
    {
        var (world, ghoul) = Hall(Ground.BareLedge, 2.5f, walker, new Vector3(20f, 0f, 3f), new Vector3(4f, 2.5f, 11f));
        RunTicks(world, PlayerInput.None, 10 * Second);
        var stands = ghoul.Body.Position;
        Assert.True(FlatDistance(stands, new Vector3(10f + ghoul.Body.Radius, 0f, 11f)) < 0.15f, $"It waits at {stands}.");

        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(stands, ghoul.Body.Position);
            Assert.Equal(EnemySteering.FacingTowards(stands, world.Player.Position, default), Assert.IsType<Ghoul>(ghoul).Facing);
        }
    }

    [Fact]
    public void A_ghoul_that_waits_below_him_still_falls_to_the_floor()
    {
        var (world, ghoul) = Hall(Ground.BareLedge, 2.5f, Walker.Ghoul, new Vector3(13f, 0f, 11f), new Vector3(4f, 2.5f, 11f));
        RunTicks(world, PlayerInput.None, 5 * Second);
        ghoul.PlaceAt(ghoul.Body.Position with { Y = 1f });

        RunTicks(world, PlayerInput.None, Second);

        Assert.Equal(0f, ghoul.Body.Position.Y, 0.001f);
    }

    /// <summary>Ghouls in a loose heap on the floor to the right, all after a player at <paramref name="player"/>.</summary>
    private static (GameWorld World, IReadOnlyList<Ghoul> Ghouls) Pack(Ground ground, float high, int count, Vector3 player)
    {
        var world = HallWith(ground, high, Walker.Ghoul, [.. Enumerable.Range(0, count).Select(i => (10 + (i % 2), 4 + (i / 2)))], player);
        for (var i = 0; i < count; i++)
        {
            world.Ghouls[i].PlaceAt(new Vector3(21f + (1.2f * (i % 2)), 0f, 9f + (1.2f * (i / 2))));
            world.Ghouls[i].TakeDamage(0, []);
        }

        return (world, world.Ghouls);
    }

    private static (int X, int Z) CellOf(Ghoul ghoul) => Level.ToGrid(ghoul.Position.X, ghoul.Position.Z);

    [Theory]
    [InlineData(Ground.BareLedge, 4f, 11f)]
    [InlineData(Ground.BareLedge, 9f, 15f)]
    [InlineData(Ground.BarePodium, 11f, 11f)]
    public void Several_ghouls_below_a_player_wait_each_in_a_cell_of_its_own_and_stand_still(Ground ground, float playerX, float playerZ)
    {
        var (world, ghouls) = Pack(ground, 2.5f, 5, new Vector3(playerX, 2.5f, playerZ));
        RunTicks(world, PlayerInput.None, 20 * Second);

        Assert.Equal(ghouls.Count, ghouls.Select(CellOf).Distinct().Count());
        var stand = ghouls.Select(ghoul => ghoul.Position).ToList();
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(stand, ghouls.Select(ghoul => ghoul.Position));
        }
    }

    // He walks along the edge above them: they come along, and stand still again when he does.
    [Fact]
    public void Several_ghouls_follow_a_player_along_the_edge_and_come_to_rest_again()
    {
        var (world, ghouls) = Pack(Ground.BareLedge, 2.5f, 4, new Vector3(8f, 2.5f, 5f));
        RunTicks(world, PlayerInput.None, 10 * Second);

        world.Player.PlaceAt(new Vector3(8f, 2.5f, 17f));
        RunTicks(world, PlayerInput.None, 15 * Second);

        Assert.Equal(ghouls.Count, ghouls.Select(CellOf).Distinct().Count());
        Assert.All(ghouls, ghoul => Assert.True(FlatDistance(ghoul.Position, new Vector3(10f, 0f, 17f)) < 6f, $"One stayed at {ghoul.Position}."));
        var stand = ghouls.Select(ghoul => ghoul.Position).ToList();
        RunTicks(world, PlayerInput.None, 2 * Second);
        Assert.Equal(stand, ghouls.Select(ghoul => ghoul.Position));
    }

    // Low enough to strike from below: they take turns (issue #1403) and do not step to and fro meanwhile.
    [Fact]
    public void Several_ghouls_strike_a_player_at_a_low_edge_without_trembling()
    {
        var (world, ghouls) = Pack(Ground.BareLedge, 0.75f, 4, new Vector3(9.5f, 0.75f, 11f));
        var (hits, turnsBack) = (0, 0);
        var before = ghouls.Select(ghoul => ghoul.Position).ToArray();
        var headings = new Vector3[ghouls.Count];
        for (var tick = 0; tick < 20 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            hits += world.Events.Count(e => e is PlayerHit);
            for (var i = 0; i < ghouls.Count; i++)
            {
                var step = (ghouls[i].Position - before[i]) with { Y = 0f };
                before[i] = ghouls[i].Position;
                if (step.Length() > 0.004f)
                {
                    turnsBack += Vector3.Dot(headings[i], Vector3.Normalize(step)) < -0.5f ? 1 : 0;
                    headings[i] = Vector3.Normalize(step);
                }
            }
        }

        Assert.True(hits >= 5, $"They hit him {hits} times.");
        Assert.True(turnsBack <= 5 * ghouls.Count, $"They turned back {turnsBack} times in 20 s.");
    }
}
