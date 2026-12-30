using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Where the called ghouls rise - in a ring round the warden (verdict of 2026-12-27) - and when they may strike first.</summary>
public partial class CryptWardenSummonTests
{
    /// <summary>The middle of the open hall, far from every wall.</summary>
    private static readonly Vector3 Open = new(11f, 0f, 16f);

    /// <summary>A call with the warden at <paramref name="warden"/> and the player at <paramref name="player"/> while it is announced and done.</summary>
    private static (GameWorld World, List<Ghoul> Ghouls) CallAt(
        Vector3 warden, Vector3 player, int seed = 1, Balance? balance = null, Func<Level, Level>? furnish = null,
        IReadOnlyList<ChestPlan>? chests = null, IReadOnlyList<TeleporterPlan>? teleporters = null, WellPlan? well = null)
    {
        var world = Hall(balance ?? OnlyCalls, seed, furnish: furnish, chests: chests, teleporters: teleporters, well: well);
        UntilAnnounced(world);
        world.CryptWardens[0].PlaceAt(warden);
        world.Player.PlaceAt(player);
        return (world, UntilCalled(world, Ticks(Values.SummonWindUpTime)));
    }

    private static void AssertRule(GameWorld world, IReadOnlyList<Ghoul> ghouls)
    {
        Assert.All(ghouls, ghoul =>
        {
            var warden = world.CryptWardens.Single(warden => warden.Id == ghoul.SummonedBy);
            Assert.InRange(FlatDistance(ghoul.Position, warden.Position), Values.SummonRingMin - 0.001f, Values.SummonRingMax + 0.001f);
            Assert.True(FlatDistance(ghoul.Position, world.Player.Position) >= Values.SummonPlayerDistance - 0.001f, "Beside the player.");
            Assert.False(CharacterCollision.Overlaps(world.Level, ghoul.Position, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height), "In a wall or a column.");
            Assert.Contains(Cell(ghoul.Position), world.Rooms[0].Cells);
        });
        AssertClearOfEachOther(world);
    }

    /// <summary>No body on the floor touches another one, the wardens included.</summary>
    private static void AssertClearOfEachOther(GameWorld world)
    {
        var bodies = world.Enemies.Select(enemy => enemy.Body).ToList();
        for (var i = 0; i < bodies.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                Assert.True(FlatDistance(bodies[i].Position, bodies[j].Position) > bodies[i].Radius + bodies[j].Radius + 0.2f, "Two bodies in one place.");
            }
        }
    }

    /// <summary>The angles (degrees) between neighbours round the warden, all the way round.</summary>
    private static List<float> Gaps(GameWorld world, IEnumerable<Ghoul> ghouls)
    {
        var angles = ghouls.Select(ghoul => ghoul.Position - world.CryptWardens[0].Position)
            .Select(way => MathF.Atan2(way.X, way.Z) * 180f / MathF.PI).Order().ToList();
        return angles.Select((angle, i) => i + 1 < angles.Count ? angles[i + 1] - angle : angles[0] + 360f - angle).ToList();
    }

    [Theory]
    [InlineData(9f)]
    [InlineData(4f)]
    [InlineData(3f)]
    [InlineData(1.5f)]
    public void On_open_floor_they_rise_evenly_round_the_warden_wherever_the_player_stands(float toPlayer)
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -toPlayer), seed);

            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.All(Gaps(world, ghouls), gap => Assert.Equal(120f, gap, 0.5f));
        }
    }

    [Fact]
    public void Where_the_player_leaves_the_middle_free_they_rise_in_the_middle_of_the_ring()
    {
        var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -9f));

        Assert.All(ghouls, ghoul => Assert.Equal((Values.SummonRingMin + Values.SummonRingMax) / 2f, FlatDistance(ghoul.Position, world.CryptWardens[0].Position), 0.01f));
    }

    [Theory]
    [InlineData(2.6f, 2.6f, 25f)]   // in a corner: a quarter of the ring is left
    [InlineData(11f, 2.6f, 50f)]    // a wall at its back: half of it
    public void Before_a_wall_all_three_rise_as_far_apart_as_the_floor_allows(float x, float z, float leastGap)
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var warden = new Vector3(x, 0f, z);
            var (world, ghouls) = CallAt(warden, warden + new Vector3(3f, 0f, 3f), seed);

            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.True(Gaps(world, ghouls).Min() >= leastGap, $"seed {seed}: {string.Join(' ', Gaps(world, ghouls))}");
        }
    }

    [Fact]
    public void Between_columns_they_rise_beside_them_and_in_the_wardens_sight()
    {
        // Eight columns in the middle of the ring: hardly a direction is free all the way.
        var columns = Enumerable.Range(0, 8).Select(i => MathF.Tau * i / 8f)
            .Select(angle => new Column(Open.X + (3f * MathF.Sin(angle)), Open.Z + (3f * MathF.Cos(angle)))).ToList();
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -9f), seed, furnish: level => level.WithColumns(columns));

            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            var up = new Vector3(0f, 0.5f, 0f);
            Assert.All(ghouls, ghoul => Assert.True(LineOfSight.IsClear(world.Level, world.CryptWardens[0].Position + up, ghoul.Position + up), "Behind a column."));
        }
    }

    /// <summary>The middle of cell (5, 7); the cells one step aside and one step on lie 2.8 m from it, in the middle of the ring.</summary>
    private static readonly Vector3 OnACell = new(11f, 0f, 15f);

    [Fact]
    public void Nobody_rises_among_the_mirrors_of_a_teleporter()
    {
        // Four of them round the warden, each with an open side towards it.
        TeleporterPlan[] teleporters = [.. new[] { (4, 6), (6, 6), (4, 8), (6, 8) }.Select(cell =>
            new TeleporterPlan(cell.Item1, cell.Item2, 0, TeleporterSite.Midway) { Facing = new Vector2(5 - cell.Item1, 7 - cell.Item2) })];
        for (var seed = 1; seed <= 24; seed++)
        {
            var (world, ghouls) = CallAt(OnACell, OnACell + new Vector3(0f, 0f, -9f), seed, teleporters: teleporters);

            // Every other rule would let one rise there: a ghoul fits in between the mirrors, in the ring and in the warden's sight.
            var up = new Vector3(0f, BodySizes.Ghoul.Height / 2f, 0f);
            Assert.All(teleporters, teleporter =>
            {
                var middle = world.Level.CellCenter(teleporter.X, teleporter.Z);
                Assert.False(CharacterCollision.Overlaps(world.Level, middle, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));
                Assert.InRange(FlatDistance(middle, OnACell), Values.SummonRingMin, Values.SummonRingMax);
                Assert.True(LineOfSight.IsClear(world.Level, OnACell + up, middle + up));
            });

            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.All(ghouls, ghoul => Assert.DoesNotContain(teleporters, teleporter => (teleporter.X, teleporter.Z) == Cell(ghoul.Position)));
        }
    }

    [Fact]
    public void Nobody_rises_in_or_against_a_standing_chest()
    {
        ChestPlan[] chests = [new(4, 6, 0, ItemTier.Common, false, false), new(6, 8, 0, ItemTier.Common, false, false)];
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghouls) = CallAt(OnACell, OnACell + new Vector3(0f, 0f, -9f), seed, chests: chests);

            Assert.All(world.Chests, chest => Assert.Equal(1f, chest.RiseFraction));
            Assert.Equal(3, ghouls.Count);
            AssertRule(world, ghouls);
            Assert.All(ghouls, ghoul => Assert.All(world.Chests, chest => Assert.True(
                FlatDistance(ghoul.Position, chest.Position) > BodySizes.Ghoul.Radius + chest.RoundBody.Radius + 0.2f, $"seed {seed}: at a chest.")));
        }
    }

    [Fact]
    public void The_first_blow_lands_no_sooner_than_the_delay_after_they_are_out_and_then_at_once()
    {
        // Whoever the player cannot see holds back longer still (issue #1403): without that rule the delay stands alone.
        static int First(float delay, int seed, bool alone = true)
        {
            var balance = OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonFirstHitDelay = delay } };
            balance = alone ? balance with { AttackTurns = new AttackTurnsBalance { Gap = 0f, BehindDelay = 0f } } : balance;
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -1.5f), seed, balance);
            Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => ghouls.All(ghoul => ghoul.Emergence.IsPresent)));
            var ids = ghouls.Select(ghoul => ghoul.Id).ToHashSet();
            for (var tick = 1; tick <= 5 * Second; tick++)
            {
                world.Tick(PlayerInput.None);
                if (world.Events.OfType<GhoulStruck>().Any(blow => ids.Contains(blow.GhoulId)))
                {
                    return tick;
                }
            }

            return int.MaxValue;
        }

        for (var seed = 1; seed <= 6; seed++)
        {
            // It is the delay that holds them back, not the way: without it they strike long before.
            Assert.Equal(Ticks(Values.SummonFirstHitDelay), First(Values.SummonFirstHitDelay, seed));
            Assert.True(First(0f, seed) < Ticks(Values.SummonFirstHitDelay) - 5);

            // With the shipped values it may be later, never sooner - and not much later.
            Assert.InRange(
                First(Values.SummonFirstHitDelay, seed, alone: false),
                Ticks(Values.SummonFirstHitDelay),
                Ticks(Values.SummonFirstHitDelay) + Ticks(Balance.Default.AttackTurns.BehindDelay) + 5);
        }
    }

    [Fact]
    public void Their_blows_on_one_player_land_one_after_the_other_as_those_of_the_enemies_of_the_level()
    {
        // Issue #1403: all three come out in the same tick and go for the player at once.
        for (var seed = 1; seed <= 6; seed++)
        {
            var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -1.5f), seed);
            var ids = ghouls.Select(ghoul => ghoul.Id).ToHashSet();
            var blows = new List<(long Tick, int Ghoul)>();
            for (var tick = 0; tick < 8 * Second; tick++)
            {
                world.Tick(PlayerInput.None);
                blows.AddRange(world.Events.OfType<GhoulStruck>().Where(blow => ids.Contains(blow.GhoulId)).Select(blow => (world.Ticks, blow.GhoulId)));
            }

            Assert.Equal(3, blows.Select(blow => blow.Ghoul).Distinct().Count());
            var least = blows.Zip(blows.Skip(1), (one, next) => next.Tick - one.Tick).Min();
            Assert.True(least >= Ticks(Balance.Default.AttackTurns.Gap), $"seed {seed}: two blows {least} ticks apart.");
        }
    }

    [Fact]
    public void They_search_their_ways_with_the_enemies_of_the_level()
    {
        // Issue #1510: one search in a tick for all of them. Between the ring and the player is a wall, and in its only opening
        // a prop that leaves just room for a ghoul. The warden falls first: every search counted here is one of theirs.
        const float gap = (2f * 0.4f) + 0.12f;
        Assert.Equal(0.4f, BodySizes.Ghoul.Radius);
        var map = string.Join('\n', Enumerable.Range(0, 16).Select(z => string.Concat(Enumerable.Range(0, Width).Select(x =>
            x is 0 or Width - 1 || z is 0 or 15 || (z == 5 && x != Width / 2) ? '#' : x == Width / 2 && z == 1 ? 'P' : '.'))));
        var opening = new Prop(PropLibrary.Table with { Body = PropBody.Box(2f - gap, 1f, 2.4f) }, 11f + (gap / 2f), 11f);
        var world = Hall(OnlyCalls, furnish: _ => LevelParser.Parse(map).WithEnemies([], [], null, [(Width / 2, 3)]).WithProps([opening]));

        // It came out behind the wall, far from the player: it announces in their sight and calls on the other side.
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Difficulty.EmergeTime) + 5);
        world.CryptWardens[0].PlaceAt(new Vector3(11f, 0f, 8f));
        UntilAnnounced(world);
        world.CryptWardens[0].PlaceAt(Open);
        var ghouls = UntilCalled(world, Ticks(Values.SummonWindUpTime));
        Kill(world.CryptWardens[0]);
        var searches = new List<int>();
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            searches.Add(world.FittedWays.ThisTick);
        }

        Assert.Equal(3, ghouls.Count);
        Assert.Equal(1, searches.Max());
    }

    [Fact]
    public void A_player_who_stands_where_one_rises_is_neither_struck_early_nor_stuck_in_it()
    {
        var (world, ghouls) = CallAt(Open, Open + new Vector3(0f, 0f, -9f));
        world.Player.PlaceAt(ghouls[0].Position);
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Difficulty.EmergeTime) + 5);

        Assert.True(ghouls[0].Emergence.IsPresent);
        Assert.True(
            FlatDistance(world.Player.Position, ghouls[0].Position) >= world.Player.Body.Radius + BodySizes.Ghoul.Radius - 0.05f, "They stand in each other.");
        var before = world.Player.Position;
        RunTicks(world, PlayerInput.None with { Move = Vector2.UnitY }, Second / 2);
        Assert.True(FlatDistance(before, world.Player.Position) > 1f, "The player cannot get away.");
    }
}
