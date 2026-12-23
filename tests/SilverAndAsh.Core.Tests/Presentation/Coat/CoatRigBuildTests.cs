using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// What the rig works out once from the model and the values (issue #1135, mutation testing of #1374). Every expected
/// value is worked out here a second time from the corners, the triangles and the balance, never read from the rig.
/// </summary>
public class CoatRigBuildTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    // Rounding of sums over a few hundred corners in double precision; a real difference is millimetres (1e-3) or more.
    private const double Rounding = 1e-9;

    // Rest heights of root and links, from EBENEN_Y of the probe (tools/models/mantel_lib.py).
    private static readonly double[] Heights = [1.03, 0.86, 0.68, 0.52, 0.36];

    [Fact]
    public void Each_link_is_damped_by_the_share_of_the_balance_at_the_frequency_of_its_level()
    {
        var values = Balance.Default.Coat;
        double[] frequencies = [values.Upper.Frequency, values.Thigh.Frequency, values.Knee.Frequency, values.Hem.Frequency];
        for (var p = 0; p < CoatRig.Points; p++)
        {
            var level = p % CoatRig.PerLane;
            if (level > 0)
            {
                // What a spring of this damping loses of its speed in one tick: exp(-2 * damping * frequency * time) stays.
                var stays = Math.Exp(-2.0 * values.Damping * frequencies[level - 1] * CoatSway.TickSeconds);
                Assert.Equal(1.0 - stays, coat.Rig.Damp[p], Rounding);
            }
        }
    }

    [Fact]
    public void Each_corner_hangs_on_the_two_lanes_beside_it_and_the_two_levels_around_it()
    {
        var rig = coat.Rig;
        var aboveRoot = 0;
        for (var c = 0; c < rig.CornerCount; c++)
        {
            var expected = WeightsOf(rig.Corners[c]);
            var actual = new double[CoatRig.Points];
            for (var i = rig.WeightStart[c]; i < rig.WeightStart[c + 1]; i++)
            {
                actual[rig.WeightPoint[i]] += rig.WeightValue[i];
            }

            Assert.Equal(1.0, actual.Sum(), Rounding);
            for (var p = 0; p < CoatRig.Points; p++)
            {
                Assert.True(Math.Abs(expected[p] - actual[p]) < Rounding, $"corner {c}, point {p}: {actual[p]} instead of {expected[p]}");
            }

            aboveRoot += rig.Corners[c].Y >= Heights[0] ? 1 : 0;
        }

        // The coat ends just above the level of its hem: only the end at the root is ever held.
        Assert.InRange(aboveRoot, 1, rig.CornerCount - 1);
    }

    [Fact]
    public void Each_point_rests_at_the_weighted_middle_of_the_corners_that_hang_on_it()
    {
        var rig = coat.Rig;
        var sum = new Point3d[CoatRig.Points];
        var weight = new double[CoatRig.Points];
        foreach (var corner in rig.Corners)
        {
            var weights = WeightsOf(corner);
            for (var p = 0; p < CoatRig.Points; p++)
            {
                sum[p] += corner * weights[p];
                weight[p] += weights[p];
            }
        }

        for (var p = 0; p < CoatRig.Points; p++)
        {
            Assert.True(weight[p] > 0.0, $"No corner hangs on point {p}.");
            var middle = sum[p] / weight[p];
            Assert.True((middle - rig.RestPoints[p]).MaxAbs < Rounding, $"point {p}: {rig.RestPoints[p]} instead of {middle}");
        }
    }

    [Fact]
    public void Every_free_link_is_tied_to_the_link_of_the_same_level_in_the_next_lane()
    {
        var rig = coat.Rig;
        var expected = new HashSet<(int, int)>();
        for (var lane = 0; lane < CoatRig.Lanes; lane++)
        {
            for (var level = 1; level < Heights.Length; level++)
            {
                var next = lane == CoatRig.Lanes - 1 ? 0 : lane + 1;
                expected.Add(((lane * Heights.Length) + level, (next * Heights.Length) + level));
            }
        }

        Assert.Equal(expected.Count, rig.Cross.Length);
        Assert.True(expected.SetEquals(rig.Cross.Select(pair => (pair.A, pair.B))), "The ties are not those between neighbouring lanes.");
        Assert.All(rig.Cross, pair => Assert.Equal((rig.RestPoints[pair.A] - rig.RestPoints[pair.B]).Length, pair.Length, Rounding));
    }

    [Fact]
    public void Every_triangle_is_held_at_its_centre_and_at_the_middle_of_each_edge_once()
    {
        // Counted from the triangles alone: how many triangles share each edge.
        var rig = coat.Rig;
        var triangles = coat.Shape.Triangles;
        var centres = new List<(int, int, int)>();
        var edges = new Dictionary<(int, int), int>();
        for (var t = 0; t < triangles.Count; t += 3)
        {
            var corners = new[] { triangles[t], triangles[t + 1], triangles[t + 2] }.Order().ToArray();
            centres.Add((corners[0], corners[1], corners[2]));
            foreach (var edge in new[] { (corners[0], corners[1]), (corners[1], corners[2]), (corners[0], corners[2]) })
            {
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }
        }

        Assert.Equal(centres.Count + edges.Count, rig.SupportCount);
        Assert.Contains(edges.Values, n => n > 1);

        var foundCentres = new List<(int, int, int)>();
        var foundEdges = new HashSet<(int, int)>();
        for (var s = 0; s < rig.SupportCount; s++)
        {
            var on = Enumerable.Range(3 * s, 3).Where(i => rig.SupportWeight[i] > 0.0).OrderBy(i => rig.SupportCorner[i]).ToArray();
            var corners = on.Select(i => rig.SupportCorner[i]).ToArray();
            var shared = 1;
            if (on.Length == 3)
            {
                foundCentres.Add((corners[0], corners[1], corners[2]));
            }
            else
            {
                Assert.Equal(2, on.Length);
                Assert.True(foundEdges.Add((corners[0], corners[1])), $"Edge {corners[0]}-{corners[1]} has two middles.");
                shared = edges[(corners[0], corners[1])];
            }

            // The middle of an edge pushes its corners once for every triangle that has the edge.
            foreach (var i in on)
            {
                Assert.Equal(1.0 / on.Length, rig.SupportWeight[i], Rounding);
                Assert.Equal((double)shared / on.Length, rig.SupportSpread[i], Rounding);
            }
        }

        Assert.Equal(centres.Order(), foundCentres.Order());
        Assert.True(foundEdges.SetEquals(edges.Keys), "The edge middles are not those of the triangles' edges.");
    }

    // How much a corner follows each point: linear between the middles of the two lanes beside it, and between the two
    // levels above and below it; beyond the root and the hem it follows that level alone.
    private static double[] WeightsOf(Point3d corner)
    {
        var weights = new double[CoatRig.Points];
        var turn = (Math.Atan2(corner.X, corner.Z) / (2 * Math.PI) * CoatRig.Lanes) - 0.5;
        var before = (int)Math.Floor(turn);
        var toNext = turn - before;
        var below = Array.FindIndex(Heights, h => h <= corner.Y);
        foreach (var (lane, share) in new[] { (before, 1 - toNext), (before + 1, toNext) })
        {
            var first = (lane + CoatRig.Lanes) % CoatRig.Lanes * Heights.Length;
            if (below <= 0)
            {
                weights[first + (below == 0 ? 0 : Heights.Length - 1)] += share;
                continue;
            }

            var up = (corner.Y - Heights[below]) / (Heights[below - 1] - Heights[below]);
            weights[first + below - 1] += share * up;
            weights[first + below] += share * (1 - up);
        }

        return weights;
    }
}
