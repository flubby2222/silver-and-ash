namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// The limits of the coat in the hunter's frame (issue #1135; the probe's <c>zwang</c> and <c>ecken_raus</c>): links keep
/// their length and lean at most their cone from where they hang at rest, neighbouring lanes keep their distance, links
/// and corners stay out of legs and body.
/// </summary>
internal static class CoatLimits
{
    /// <summary>
    /// All passes of the link limits over <paramref name="points"/> (lane * 5 + level, body frame); without
    /// <paramref name="body"/> the links keep length, cone and neighbours but may enter legs and body.
    /// </summary>
    public static void Apply(CoatRig rig, Point3d[] points, bool body = true)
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

            for (var p = 0; body && p < CoatRig.Points; p++)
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
    /// values; what a support point is pushed is spread back onto its triangle's corners. Each pass looks again only at the
    /// corners that moved and at the triangles they belong to: the rest lie where the last pass left them.
    /// </summary>
    public static void PushCornersOut(CoatRig rig, Point3d[] corners, CornerScratch scratch)
    {
        scratch.Begin(corners.Length);
        for (var pass = 0; pass < rig.Values.CornerPasses; pass++)
        {
            PushMarked(rig, corners, scratch);
            if (!PushSupport(rig, corners, scratch))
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
                    scratch.Spread[c] += scratch.Support[s] * rig.SupportWeight[i];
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

    // Writes how far each support point of the marked corners' triangles had to be pushed; false when none moved.
    private static bool PushSupport(CoatRig rig, Point3d[] corners, CornerScratch scratch)
    {
        scratch.MovedSupports.Clear();
        scratch.NextRound();
        foreach (var c in scratch.Marked)
        {
            for (var k = rig.CornerTriangleStart[c]; k < rig.CornerTriangleStart[c + 1]; k++)
            {
                var t = rig.CornerTriangle[k];
                if (!scratch.Visit(t))
                {
                    continue;
                }

                for (var s = t * CoatRig.SupportsPerTriangle; s < (t + 1) * CoatRig.SupportsPerTriangle; s++)
                {
                    var at = rig.Support(corners, s);
                    var d = rig.PushOut(at, rig.SupportLimits[s]) - at;
                    if (d.MaxAbs > 1e-9)
                    {
                        scratch.Support[s] = d;
                        scratch.MovedSupports.Add(s);
                    }
                }
            }
        }

        return scratch.MovedSupports.Count > 0;
    }
}

/// <summary>Working memory of <see cref="CoatLimits.PushCornersOut"/>: one per coat, so nothing is allocated per frame.</summary>
internal sealed class CornerScratch(int corners, int triangles, int supports)
{
    private readonly bool[] _marked = new bool[corners];
    private readonly int[] _visited = new int[triangles];
    private int _round;

    public Point3d[] Support { get; } = new Point3d[supports];

    public Point3d[] Spread { get; } = new Point3d[corners];

    public List<int> Marked { get; } = new(corners);

    public List<int> MovedSupports { get; } = new(supports);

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

    /// <summary>True the first time <paramref name="triangle"/> is asked for in this round.</summary>
    public bool Visit(int triangle)
    {
        if (_visited[triangle] == _round)
        {
            return false;
        }

        _visited[triangle] = _round;
        return true;
    }
}
