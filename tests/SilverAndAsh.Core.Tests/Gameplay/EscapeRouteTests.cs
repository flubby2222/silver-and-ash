using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Which way the crossbow skeleton backs away (issue #334), one decision at a time.</summary>
public class EscapeRouteTests
{
    private const float Radius = BodySizes.CrossbowSkeleton.Radius;
    private const float StepHeight = BodySizes.Player.StepHeight;

    // 10 x 10 cells of 2 m: the floor reaches from 0 to 20 m, stone all round it.
    private static readonly Level Hall = LevelParser.Parse("P.........\n" + string.Join('\n', Enumerable.Repeat("..........", 9)));

    private static Vector3? Find(Level level, Vector3 position, IReadOnlyList<Vector3> threats, params CylinderBody[] bodies) =>
        EscapeRoute.Find(level, position, Radius, StepHeight, threats, bodies);

    // The wall it backs up to is so far off that only a turn of at least `degrees` leads anywhere, and somebody stands
    // on one side of it: it turns by that much to the other side.
    [Theory]
    [InlineData(5f, 40f, 1)]
    [InlineData(5f, 40f, -1)]
    [InlineData(1.2f, 70f, 1)]
    [InlineData(1.2f, 70f, -1)]
    [InlineData(0.45f, 95f, 1)]
    [InlineData(0.45f, 95f, -1)]
    public void It_turns_to_the_side_that_is_free(float toTheWall, float degrees, int blocked)
    {
        var position = new Vector3(10f, 0f, 20f - toTheWall);
        var threat = position - new Vector3(0f, 0f, 3f);
        var other = new CylinderBody(position + (toTheWall > 2f ? new Vector3(blocked * 0.5f, 0f, 1.4f) : new Vector3(blocked * 1.2f, 0f, 0f)), 0.4f, 1.8f);

        var way = Assert.NotNull(Find(Hall, position, [threat], other));

        var expected = new Vector3(-blocked * MathF.Sin(degrees * MathF.PI / 180f), 0f, MathF.Cos(degrees * MathF.PI / 180f));
        Assert.True(Vector3.Distance(expected, way) < 0.001f, $"It goes {way} instead of {expected}.");
    }

    [Theory]
    [InlineData(1.6f, true)]
    [InlineData(1f, false)]
    public void With_two_metres_blocked_everywhere_it_goes_one_metre(float toTheWall, bool goes)
    {
        // A passage one cell wide: straight back or not at all.
        var passage = LevelParser.Parse("P\n.\n.\n.\n.");
        var position = new Vector3(1f, 0f, 10f - toTheWall);

        var way = Find(passage, position, [position - new Vector3(0f, 0f, 3f)]);

        Assert.Equal(goes ? Vector3.UnitZ : null, way);
    }

    // Whatever stands round it: a way it takes leads through nobody, past no player at arm's length, over no edge and to
    // no player - neither the first nor any other.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Its_way_leads_past_everybody_and_over_no_edge(int players)
    {
        var random = new Random(334);
        var pits = Hall.WithCells(Enumerable.Range(0, 100).Where(cell => cell % 10 is 3 or 6 && cell / 10 % 4 < 2).Select(cell => (cell % 10, cell / 10, new Cell(false, -2f, 3.5f))));
        var ways = 0;
        for (var i = 0; i < 2000; i++)
        {
            var position = Spot(8f, 12f);
            if (pits.CellAt(position).FloorHeight < 0f)
            {
                continue;
            }

            var threats = Enumerable.Range(0, players).Select(_ => position + Around(0.8f, 5f)).ToList();
            var bodies = Enumerable.Range(0, 3).Select(_ => new CylinderBody(position + Around(0.9f, 2.5f), 0.4f, 1.8f)).ToArray();
            if (Find(pits, position, threats, bodies) is not { } way)
            {
                continue;
            }

            ways++;
            Assert.Equal(1f, way.Length(), 0.001f);
            Assert.Equal(0f, way.Y);

            // It asks anew every tick, so what it takes is good for the shorter look ahead at least.
            var goal = position + (way * EscapeRoute.ShortLookAhead);
            var overAnEdge = 0;
            for (var step = 1; step <= 20; step++)
            {
                var at = Vector3.Lerp(position, goal, step / 20f);
                overAnEdge += pits.CellAt(at).FloorHeight < 0f ? 1 : 0;
                Assert.All(bodies, body => Assert.True(
                    FlatDistance(at, body.Position) >= MathF.Min(body.Radius + Radius, FlatDistance(position, body.Position)) - 0.02f, $"case {i}: through somebody"));
                Assert.All(threats, threat => Assert.True(
                    FlatDistance(at, threat) >= MathF.Min(EscapeRoute.PassingDistance, FlatDistance(position, threat)) - 0.02f, $"case {i}: past a player"));
            }

            // It may cut the corner of a pit by less than the half of its own body: it does not fall there.
            Assert.True(overAnEdge * 0.05f < Radius && pits.CellAt(goal).FloorHeight == 0f, $"case {i}: over an edge");

            // Farther away from the nearest of them at the end of the look ahead it took, the long or the short one.
            Assert.True(MathF.Max(Nearest(goal), Nearest(position + (way * EscapeRoute.LookAhead))) > Nearest(position), $"case {i}: no farther away");

            float Nearest(Vector3 point) => threats.Min(threat => FlatDistance(point, threat));
        }

        Assert.InRange(ways, 100, 1990);

        Vector3 Spot(float from, float to) => new(from + ((to - from) * random.NextSingle()), 0f, from + ((to - from) * random.NextSingle()));

        Vector3 Around(float from, float to)
        {
            var angle = random.NextSingle() * 2f * MathF.PI;
            return new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * (from + ((to - from) * random.NextSingle()));
        }
    }

    // ---- Online co-op: from two at once ------------------------------------------------------------------------------

    [Fact]
    public void Somebody_ahead_makes_it_go_aslant()
    {
        var position = new Vector3(10f, 0f, 8f);

        var way = Assert.NotNull(Find(Hall, position, [position - Vector3.UnitZ, position + (Vector3.UnitZ * 4f)]));

        Assert.Equal(MathF.Cos(40f * MathF.PI / 180f), way.Z, 0.001f);
    }

    [Fact]
    public void It_goes_away_from_the_nearer_one_above_all()
    {
        var position = new Vector3(10f, 0f, 10f);

        var way = Assert.NotNull(Find(Hall, position, [position - (Vector3.UnitZ * 1.5f), position - (Vector3.UnitX * 4f)]));

        Assert.True(way.Z > 0.9f && way.X > 0.1f, $"It goes {way}.");
    }

    [Fact]
    public void Exactly_between_two_it_goes_off_to_the_side()
    {
        var position = new Vector3(6f, 0f, 14f);
        var aside = new Vector3(2f, 0f, 2f);

        var way = Assert.NotNull(Find(Hall, position, [position + aside, position - aside]));

        Assert.Equal(0f, Vector3.Dot(way, Vector3.Normalize(aside)), 0.001f);
        Assert.Equal(1f, way.Length(), 0.001f);
    }

    // Two steps down within its look ahead: each one it can take, so together they are no edge.
    [Fact]
    public void It_runs_down_a_staircase()
    {
        var stairs = Hall.WithCells(from x in Enumerable.Range(0, 3) from z in Enumerable.Range(0, 3) select (x, z, new Cell(false, (x + z) * -0.3f, 3.5f)));
        var position = new Vector3(1.7f, 0f, 1.2f);
        var straight = Vector3.Normalize(new Vector3(1f, 0f, 1f));
        Assert.True(-stairs.CellAt(position + (straight * EscapeRoute.LookAhead)).FloorHeight > StepHeight, "It is one step - the test would prove nothing.");

        var way = Assert.NotNull(Find(stairs, position, [position - straight]));

        Assert.True(Vector3.Distance(straight, way) < 0.001f, $"It goes {way}.");
    }
}
