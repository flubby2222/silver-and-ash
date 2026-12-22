namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// The limits of the coat in the hunter's frame (issue #1135; the probe's <c>zwang</c> and <c>ecken_raus</c>): links keep
/// their length and lean at most their cone from where they hang at rest, neighbouring lanes keep their distance, links
/// and corners stay out of legs and body.
/// </summary>
internal static class CoatLimits
{
    /// <summary>All passes of the link limits over <paramref name="points"/> (lane * 5 + level, body frame).</summary>
    public static void Apply(CoatRig rig, Point3d[] points)
    {
        for (var pass = 0; pass < rig.Values.Passes; pass++)
        {
            for (var level = 1; level <= CoatRig.Links; level++)
            {
                for (var lane = 0; lane < CoatRig.Lanes; lane++)
                {
                    Chain(rig, points, (lane * CoatRig.PerLane) + level);
                }
            }

            foreach (var pair in rig.Cross)
            {
                Neighbours(rig.Values, points, pair);
            }

            for (var p = 0; p < CoatRig.Points; p++)
            {
                if (p % CoatRig.PerLane != 0)
                {
                    points[p] = OutOfCapsules(rig, points[p], p);
                }
            }
        }
    }

    /// <summary>
    /// Pushes the corners and the support points of the triangles out of legs and body, at most the corner passes of the
    /// values; what a support point is pushed is spread back onto its corners. The first <see cref="NeighbourPasses"/> passes
    /// look again at the corners spread onto and at all support points on them, later passes only at the support points that
    /// moved in the pass before: the rest lie where the last pass left them.
    /// </summary>
    public static void PushCornersOut(CoatRig rig, Point3d[] corners, CornerScratch scratch)
    {
        scratch.Begin(corners.Length);
        for (var pass = 0; pass < rig.Values.CornerPasses; pass++)
        {
            PushMarked(rig, corners, scratch);
            if (!PushSupport(rig, corners, scratch, pass >= NeighbourPasses))
            {
                return;
            }

            scratch.ClearMarks();
            foreach (var s in scratch.MovedSupports)
            {
                for (var j = 0; j < 3; j++)
                {
                    var i = (3 * s) + j;
                    var c = rig.SupportCorner[i];
                    scratch.Spread[c] += scratch.Support[s] * rig.SupportSpread[i];
                    scratch.Mark(c);
                }
            }

            foreach (var c in scratch.Marked)
            {
                corners[c] += scratch.Spread[c] / Math.Max(rig.CornerShare[c], 1e-9);
                scratch.Spread[c] = Point3d.Zero;
            }
        }

        PushMarked(rig, corners, scratch);
    }

    private static void Chain(CoatRig rig, Point3d[] points, int p)
    {
        var d = points[p] - points[p - 1];
        var length = Math.Max(d.Length, 1e-9);
        var way = d / length;
        var rest = rig.RestWays[p];
        var cos = Math.Clamp(Point3d.Dot(way, rest), -1.0, 1.0);
        if (cos < rig.CosCone[p])
        {
            var across = way - (rest * cos);
            way = (rest * rig.CosCone[p]) + (across / Math.Max(across.Length, 1e-9) * rig.SinCone[p]);
        }

        points[p] = points[p - 1] + (way * rig.LinkLengths[p]);
    }

    private static void Neighbours(CoatBalance values, Point3d[] points, (int A, int B, double Length) pair)
    {
        var d = points[pair.A] - points[pair.B];
        var l = Math.Max(d.Length, 1e-9);
        var goal = Math.Min(Math.Max(l, values.CrossSquash * pair.Length), values.CrossStretch * pair.Length);
        goal += (pair.Length - goal) * values.CrossStiffness;
        var k = (l - goal) / l * 0.5;
        points[pair.A] -= d * k;
        points[pair.B] += d * k;
    }

    private static Point3d OutOfCapsules(CoatRig rig, Point3d p, int point)
    {
        for (var c = 0; c < rig.Capsules.Length; c++)
        {
            p = rig.Capsules[c].PushOut(p, rig.PointNeeds[(point * rig.Capsules.Length) + c]);
        }

        return p;
    }

    private static void PushMarked(CoatRig rig, Point3d[] corners, CornerScratch scratch)
    {
        foreach (var c in scratch.Marked)
        {
            corners[c] = rig.PushOut(corners[c], rig.CornerLimits[c]);
        }
    }

    // A support point pushed less than this (half a millimetre) counts as resting: spreading it would only make the corners
    // and the support points push one another back and forth by fractions of a millimetre, pass after pass.
    internal const double MoveTolerance = 5e-4;

    // How many passes also ask the untouched support points next to a pushed corner. Without them the neighbours of a pushed
    // corner are not looked at again, and corners jump by 3 cm in one tick while the hunter stands (review of f58413c6);
    // two passes catch that, later passes settle only what still moves and keep the cost near the old one (median Debug about
    // 10 ms per frame instead of 17.6 ms when every pass asks all neighbours).
    internal const int NeighbourPasses = 2;

    // Writes how far each asked support point had to be pushed; false when none moved. Asked are all support points on the
    // marked corners, or with movedOnly only those that moved in the pass before.
    private static bool PushSupport(CoatRig rig, Point3d[] corners, CornerScratch scratch, bool movedOnly)
    {
        scratch.Ask.Clear();
        if (movedOnly)
        {
            scratch.Ask.AddRange(scratch.MovedSupports);
        }
        else
        {
            AskAround(rig, scratch);
        }

        scratch.MovedSupports.Clear();
        foreach (var s in scratch.Ask)
        {
            var at = rig.Support(corners, s);
            var d = rig.PushOut(at, rig.SupportLimits[s]) - at;
            if (d.MaxAbs > MoveTolerance)
            {
                scratch.Support[s] = d;
                scratch.MovedSupports.Add(s);
            }
        }

        return scratch.MovedSupports.Count > 0;
    }

    private static void AskAround(CoatRig rig, CornerScratch scratch)
    {
        scratch.NextRound();
        foreach (var c in scratch.Marked)
        {
            for (var k = rig.CornerSupportStart[c]; k < rig.CornerSupportStart[c + 1]; k++)
            {
                if (scratch.Visit(rig.CornerSupport[k]))
                {
                    scratch.Ask.Add(rig.CornerSupport[k]);
                }
            }
        }
    }
}

/// <summary>Working memory of <see cref="CoatLimits.PushCornersOut"/>: one per coat, so nothing is allocated per frame.</summary>
internal sealed class CornerScratch(int corners, int supports)
{
    private readonly bool[] _marked = new bool[corners];
    private readonly int[] _visited = new int[supports];
    private int _round;

    public Point3d[] Support { get; } = new Point3d[supports];

    public Point3d[] Spread { get; } = new Point3d[corners];

    public List<int> Marked { get; } = new(corners);

    public List<int> MovedSupports { get; } = new(supports);

    public List<int> Ask { get; } = new(supports);

    /// <summary>Marks all corners for the first pass.</summary>
    public void Begin(int count)
    {
        ClearMarks();
        for (var c = 0; c < count; c++)
        {
            Mark(c);
        }
    }

    public void ClearMarks()
    {
        foreach (var c in Marked)
        {
            _marked[c] = false;
        }

        Marked.Clear();
    }

    public void Mark(int corner)
    {
        if (!_marked[corner])
        {
            _marked[corner] = true;
            Marked.Add(corner);
        }
    }

    public void NextRound() => _round++;

    /// <summary>True the first time <paramref name="support"/> is asked for in this round.</summary>
    public bool Visit(int support)
    {
        if (_visited[support] == _round)
        {
            return false;
        }

        _visited[support] = _round;
        return true;
    }
}
