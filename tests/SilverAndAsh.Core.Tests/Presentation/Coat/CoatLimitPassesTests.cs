using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// Which points each pass of the coat's limits looks at, and how far neighbouring lanes may part (issue #1135, mutation
/// testing of #1374).
/// </summary>
public class CoatLimitPassesTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void Each_corner_pass_asks_only_the_points_the_pass_before_could_have_disturbed()
    {
        // The model's own corners reach into the legs, so the passes have work to do. Stopped after one, two and three
        // passes, the working memory shows what the last of them asked and moved.
        var first = After(1);
        Assert.Equal(Enumerable.Range(0, coat.Rig.SupportCount), Sorted(first.Ask));
        Assert.Equal(CornersOf(first.MovedSupports), Sorted(first.Marked));
        Assert.InRange(first.Marked.Count, 1, coat.Rig.CornerCount - 1);

        // The second pass asks all support points on the corners the first one moved, each once.
        var second = After(2);
        Assert.Equal(SupportsOn(first.Marked), Sorted(second.Ask));
        Assert.Equal(CornersOf(second.MovedSupports), Sorted(second.Marked));
        Assert.NotEmpty(second.MovedSupports);
        Assert.True(second.MovedSupports.Count < SupportsOn(second.Marked).Length, "Every neighbour moved too: the third pass shows nothing.");

        // From the third pass on only those that moved in the pass before.
        var third = After(3);
        Assert.Equal(Sorted(second.MovedSupports), Sorted(third.Ask));
    }

    [Fact]
    public void A_lane_pulled_away_stays_within_the_stretch_of_the_balance()
    {
        var rig = coat.Rig;
        var stretch = (double)Balance.Default.Coat.CrossStretch;
        var points = rig.RestPoints.ToArray();
        for (var level = 1; level < CoatRig.PerLane; level++)
        {
            points[level] = points[level] with { X = points[level].X * 1.5, Z = points[level].Z * 1.5 };
        }

        Assert.True(Widest(rig, points) > stretch, "The lane was not pulled far enough to need the limit.");

        CoatLimits.Apply(rig, points);

        // The balance promises this factor; the links and the body, which come after, may not undo it.
        Assert.InRange(Widest(rig, points), 0.0, stretch);
    }

    // The working memory after pushing the model's corners out with at most this many passes.
    private CornerScratch After(int passes)
    {
        var rig = CoatRig.Build(coat.Shape, Balance.Default.Coat with { CornerPasses = passes });
        var scratch = new CornerScratch(rig.CornerCount, rig.SupportCount);
        CoatLimits.PushCornersOut(rig, [.. rig.Corners], scratch);
        return scratch;
    }

    // The largest distance between neighbouring lanes as a factor of their distance at rest.
    private static double Widest(CoatRig rig, Point3d[] points)
    {
        var widest = 0.0;
        for (var p = 0; p < CoatRig.Points; p++)
        {
            var next = (p + CoatRig.PerLane) % CoatRig.Points;
            if (p % CoatRig.PerLane > 0)
            {
                widest = Math.Max(widest, (points[p] - points[next]).Length / (rig.RestPoints[p] - rig.RestPoints[next]).Length);
            }
        }

        return widest;
    }

    // Sorted but with doubles kept: a point asked twice must show.
    private static int[] Sorted(IEnumerable<int> numbers) => [.. numbers.Order()];

    private int[] CornersOf(IEnumerable<int> supports) =>
        [.. supports.SelectMany(s => coat.Rig.SupportCorner.Skip(3 * s).Take(3)).Distinct().Order()];

    private int[] SupportsOn(IEnumerable<int> corners)
    {
        var wanted = corners.ToHashSet();
        return [.. Enumerable.Range(0, coat.Rig.SupportCount).Where(s => Enumerable.Range(3 * s, 3).Any(i => wanted.Contains(coat.Rig.SupportCorner[i])))];
    }
}
