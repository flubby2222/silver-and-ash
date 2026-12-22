using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// Everything about the hunter's coat that does not change while it swings (issue #1135): twelve lanes around the hips,
/// each a chain of a root at the belt and four free links; how much each corner of the coat follows which link; and how
/// close each point may come to legs and body. Built once from the model and the values; a port of the probe's
/// <c>Rig</c> (<c>tools/models/mantel_lib.py</c>, issue #1074) with the legs standing. Model coordinates, front +z.
/// </summary>
public sealed class CoatRig
{
    /// <summary>Lanes around the hips.</summary>
    internal const int Lanes = 12;

    /// <summary>Free links per lane under its root.</summary>
    internal const int Links = 4;

    /// <summary>Points per lane: the root and the links.</summary>
    internal const int PerLane = Links + 1;

    /// <summary>Points of all lanes; point = lane * <see cref="PerLane"/> + level.</summary>
    internal const int Points = Lanes * PerLane;

    private const double Push = 1e-7;

    private static readonly double[] LevelHeights = [1.03, 0.86, 0.68, 0.52, 0.36];

    private CoatRig(CoatShape shape, CoatBalance values)
    {
        Values = values;
        Triangles = shape.Triangles;
        LeftCount = shape.LeftCount;
        Corners = [.. shape.Corners.Select(Point3d.From)];
        Capsules = CoatBody.Capsules();
        Legs = [new LegProfile(shape.LeftLeg, CoatBody.Leg(0)), new LegProfile(shape.RightLeg, CoatBody.Leg(1))];
        (WeightStart, WeightPoint, WeightValue) = SkinWeights(Corners);
        RestPoints = RestOfPoints(Corners, WeightStart, WeightPoint, WeightValue);
        (LinkLengths, RestWays) = LinksAtRest(RestPoints);
        LaneNormals = [.. Enumerable.Range(0, Lanes).Select(j => new Point3d(Math.Sin(LaneMiddle(j)), 0, Math.Cos(LaneMiddle(j))))];
        Cross = [.. CrossPairs(RestPoints)];
        PointNeeds = [.. Enumerable.Range(0, Points).SelectMany(p => Capsules.Select(c => c.Need(RestPoints[p], values.PointMargin)))];
        var levels = Enumerable.Range(0, Points).Select(p => Level(values, p % PerLane)).ToArray();
        Omega = [.. levels.Select(l => (double)l.Frequency)];
        Damp = [.. Omega.Select(w => 1.0 - Math.Exp(-2.0 * values.Damping * w * CoatSway.TickSeconds))];
        CosCone = [.. levels.Select(l => Math.Cos(l.ConeDegrees * Math.PI / 180.0))];
        SinCone = [.. levels.Select(l => Math.Sin(l.ConeDegrees * Math.PI / 180.0))];
        CornerLimits = [.. Corners.Select(Limits)];
        Free = [.. Corners.Select(c => Freedom(c, shape.Holding, values))];
        (SupportCorner, SupportWeight, CornerShare) = SupportPoints(Triangles, Corners.Length);
        SupportLimits = [.. Enumerable.Range(0, SupportWeight.Length / 3).Select(s => Limits(Support(Corners, s)))];
        (CornerTriangleStart, CornerTriangle) = TrianglesOfCorners(Triangles, Corners.Length);
        Hanging = [.. Corners];
        CoatLimits.PushCornersOut(this, Hanging, new CornerScratch(Corners.Length, Triangles.Count / 3, SupportWeight.Length / 3));
    }

    /// <summary>Three corner numbers per triangle (both halves, left first).</summary>
    public IReadOnlyList<int> Triangles { get; }

    /// <summary>How many corners belong to the left half; the right half follows.</summary>
    public int LeftCount { get; }

    /// <summary>All corners of the coat.</summary>
    public int CornerCount => Corners.Length;

    internal CoatBalance Values { get; }

    internal Point3d[] Corners { get; }

    /// <summary>
    /// The corners as the coat hangs at rest: the model's corners with its triangles pushed out of legs and body, as every
    /// swinging frame is (the model lets a few of them reach up to 2.5 cm into the legs). Computed once, drawn while it hangs still.
    /// </summary>
    internal Point3d[] Hanging { get; }

    internal Capsule[] Capsules { get; }

    internal LegProfile[] Legs { get; }

    internal int[] WeightStart { get; }

    internal int[] WeightPoint { get; }

    internal double[] WeightValue { get; }

    internal Point3d[] RestPoints { get; }

    internal double[] LinkLengths { get; }

    internal Point3d[] RestWays { get; }

    internal Point3d[] LaneNormals { get; }

    internal (int A, int B, double Length)[] Cross { get; }

    internal double[] PointNeeds { get; }

    internal double[] Omega { get; }

    internal double[] Damp { get; }

    internal double[] CosCone { get; }

    internal double[] SinCone { get; }

    internal CornerLimits[] CornerLimits { get; }

    internal double[] Free { get; }

    internal int[] SupportCorner { get; }

    internal double[] SupportWeight { get; }

    internal double[] CornerShare { get; }

    internal CornerLimits[] SupportLimits { get; }

    /// <summary>Where the triangles of each corner start in <see cref="CornerTriangle"/> (one more than corners).</summary>
    internal int[] CornerTriangleStart { get; }

    /// <summary>The triangles of every corner, corner after corner; triangle t has the support points 4t to 4t + 3.</summary>
    internal int[] CornerTriangle { get; }

    /// <summary>Support points per triangle: the centre and the three edge middles.</summary>
    internal const int SupportsPerTriangle = 4;

    /// <summary>The rig of <paramref name="shape"/> with <paramref name="values"/>.</summary>
    public static CoatRig Build(CoatShape shape, CoatBalance values) => new(shape, values);

    /// <summary>Rest height of a level (0 = the root at the belt, 4 = the hem).</summary>
    internal static double LevelY(int level) => LevelHeights[level];

    /// <summary>Middle of a lane: angle around the hips, 0 = front (+z), 90 degrees = +x.</summary>
    internal static double LaneMiddle(int lane) => (lane + 0.5) * 2 * Math.PI / Lanes;

    /// <summary>
    /// <paramref name="p"/> moved out of legs, hips, back, left arm, sheath and hand as far as <paramref name="limits"/>
    /// allows (the probe's <c>punkte_raus</c> with standing legs).
    /// </summary>
    internal Point3d PushOut(Point3d p, in CornerLimits limits)
    {
        p = PushOutOfLeg(0, p, limits.Left);
        p = PushOutOfLeg(1, p, limits.Right);
        p = Capsules[6].PushOut(p, limits.Hips);
        p = Capsules[7].PushOut(p, limits.Back);
        p = Capsules[9].PushOut(p, limits.Arm);
        p = CoatBody.Sheath.PushOut(p, limits.Sheath);
        return CoatBody.Hand.PushOut(p, limits.Hand);
    }

    /// <summary>The support point <paramref name="s"/> (centre or edge middle of a triangle) of <paramref name="corners"/>.</summary>
    internal Point3d Support(ReadOnlySpan<Point3d> corners, int s) =>
        (corners[SupportCorner[3 * s]] * SupportWeight[3 * s]) + (corners[SupportCorner[(3 * s) + 1]] * SupportWeight[(3 * s) + 1])
        + (corners[SupportCorner[(3 * s) + 2]] * SupportWeight[(3 * s) + 2]);

    private Point3d PushOutOfLeg(int side, Point3d p, LegLimit limit) =>
        limit.Tested ? Legs[side].PushOut(p, limit.Margin, limit.WayX, limit.WayZ) : p;

    private static CoatLinkBalance Level(CoatBalance values, int level) => level switch
    {
        1 => values.Upper,
        2 => values.Thigh,
        3 => values.Knee,
        4 => values.Hem,
        _ => new CoatLinkBalance(),
    };

    // Every corner hangs on the two lanes beside it (a hat function between their middles) and the two levels above and below.
    private static (int[] Start, int[] Point, double[] Value) SkinWeights(Point3d[] corners)
    {
        var start = new int[corners.Length + 1];
        var point = new List<int>();
        var value = new List<double>();
        for (var c = 0; c < corners.Length; c++)
        {
            start[c] = point.Count;
            var phi = Math.Atan2(corners[c].X, corners[c].Z);
            for (var j = 0; j < Lanes; j++)
            {
                var lane = LaneWeight(phi, j);
                for (var k = 0; k < PerLane && lane > 0; k++)
                {
                    var w = lane * LevelWeight(corners[c].Y, k);
                    if (w > 0)
                    {
                        point.Add((j * PerLane) + k);
                        value.Add(w);
                    }
                }
            }
        }

        start[corners.Length] = point.Count;
        return (start, [.. point], [.. value]);
    }

    private static double LaneWeight(double phi, int lane)
    {
        var f = Wrap(phi - LaneMiddle(lane));
        return Math.Clamp(1.0 - (Math.Abs(f) / (2 * Math.PI / Lanes)), 0.0, 1.0);
    }

    // The angle in [-pi, pi), as Python's modulo puts it.
    private static double Wrap(double a)
    {
        var turn = 2 * Math.PI;
        var m = (a + Math.PI) % turn;
        return (m < 0 ? m + turn : m) - Math.PI;
    }

    // Linear between the rest heights of the levels, held at the end ones beyond (np.interp).
    private static double LevelWeight(double y, int level)
    {
        if (y >= LevelHeights[0])
        {
            return level == 0 ? 1 : 0;
        }

        if (y <= LevelHeights[Links])
        {
            return level == Links ? 1 : 0;
        }

        var above = LevelHeights.Count(h => h > y) - 1;
        var t = (LevelHeights[above] - y) / (LevelHeights[above] - LevelHeights[above + 1]);
        return level == above ? 1 - t : level == above + 1 ? t : 0;
    }

    private static Point3d[] RestOfPoints(Point3d[] corners, int[] start, int[] point, double[] value)
    {
        var sum = new Point3d[Points];
        var weight = new double[Points];
        for (var c = 0; c < corners.Length; c++)
        {
            for (var i = start[c]; i < start[c + 1]; i++)
            {
                sum[point[i]] += corners[c] * value[i];
                weight[point[i]] += value[i];
            }
        }

        // A cell without corners lies on the lane's axis.
        return [.. Enumerable.Range(0, Points).Select(p => weight[p] > 1e-6
            ? sum[p] / weight[p]
            : new Point3d(0.14 * Math.Sin(LaneMiddle(p / PerLane)), LevelY(p % PerLane), 0.14 * Math.Cos(LaneMiddle(p / PerLane))))];
    }

    private static (double[] Lengths, Point3d[] Ways) LinksAtRest(Point3d[] rest)
    {
        var lengths = new double[Points];
        var ways = new Point3d[Points];
        for (var p = 0; p < Points; p++)
        {
            var d = rest[p] - rest[Math.Max(p - 1, 0)];
            lengths[p] = d.Length;
            ways[p] = d / Math.Max(lengths[p], 1e-9);
        }

        return (lengths, ways);
    }

    private static IEnumerable<(int A, int B, double Length)> CrossPairs(Point3d[] rest)
    {
        for (var j = 0; j < Lanes; j++)
        {
            for (var k = 1; k <= Links; k++)
            {
                var a = (j * PerLane) + k;
                var b = (((j + 1) % Lanes) * PerLane) + k;
                yield return (a, b, (rest[a] - rest[b]).Length);
            }
        }
    }

    // How close a corner may come to each body: never closer than at rest, else the corner margin off the surface.
    private CornerLimits Limits(Point3d p)
    {
        var margin = (double)Values.CornerMargin;
        return new CornerLimits(
            Capsules[6].Need(p, margin), Capsules[7].Need(p, margin), Capsules[9].Need(p, margin),
            Math.Min(margin, CoatBody.Sheath.Distance(p)) - Push, Math.Min(margin, CoatBody.Hand.Distance(p)) - Push,
            LegLimitAt(Legs[0], p, margin), LegLimitAt(Legs[1], p, margin));
    }

    private static LegLimit LegLimitAt(LegProfile leg, Point3d p, double margin)
    {
        var (dx, dz, r) = leg.Around(p);
        var rr = Math.Max(r, 1e-9);
        if (!LegProfile.Covers(p) || p.Y >= CoatBody.LegTopY)
        {
            return new LegLimit(false, 0, dx / rr, dz / rr);
        }

        // Standing legs: a corner that lies in the leg at rest is still pushed out to the leg's surface (never a negative margin).
        var atRest = Math.Min(r - leg.ReachAt(p.Y, dx, dz), margin) - Push;
        return new LegLimit(true, Math.Max(atRest, 0.0), dx / rr, dz / rr);
    }

    // Sheath, belt and the left hand hold the coat: their corners follow the links less, the closer they lie.
    private static double Freedom(Point3d corner, IReadOnlyList<Vector3> holding, CoatBalance values)
    {
        var sheath = Math.Clamp(CoatBody.Sheath.Distance(corner) / values.SheathBlend, 0.0, 1.0);
        var belt = Math.Clamp((CoatBody.BeltY - corner.Y) / values.BeltBlend, 0.0, 1.0);
        var near = double.MaxValue;
        foreach (var h in holding)
        {
            near = Math.Min(near, (Point3d.From(h) - corner).Length);
        }

        return Math.Min(Math.Min(sheath, belt), Math.Clamp(near / values.HandBlend, 0.0, 1.0));
    }

    // The centre and the three edge middles of every triangle: the triangles span over legs and sheath between their corners.
    private static (int[] Corner, double[] Weight, double[] Share) SupportPoints(IReadOnlyList<int> triangles, int cornerCount)
    {
        double[][] mix = [[1 / 3.0, 1 / 3.0, 1 / 3.0], [0.5, 0.5, 0], [0, 0.5, 0.5], [0.5, 0, 0.5]];
        var corner = new int[triangles.Count / 3 * mix.Length * 3];
        var weight = new double[corner.Length];
        var share = new double[cornerCount];
        var i = 0;
        for (var t = 0; t < triangles.Count; t += 3)
        {
            foreach (var m in mix)
            {
                for (var j = 0; j < 3; j++, i++)
                {
                    corner[i] = triangles[t + j];
                    weight[i] = m[j];
                    share[corner[i]] += m[j];
                }
            }
        }

        return (corner, weight, share);
    }

    private static (int[] Start, int[] Triangle) TrianglesOfCorners(IReadOnlyList<int> triangles, int cornerCount)
    {
        var start = new int[cornerCount + 1];
        foreach (var c in triangles)
        {
            start[c + 1]++;
        }

        for (var c = 0; c < cornerCount; c++)
        {
            start[c + 1] += start[c];
        }

        var at = start[..^1];
        var triangle = new int[triangles.Count];
        for (var i = 0; i < triangles.Count; i++)
        {
            triangle[at[triangles[i]]++] = i / 3;
        }

        return (start, triangle);
    }
}

/// <summary>How close one point of the coat may come to each part of the body (issue #1135).</summary>
internal readonly record struct CornerLimits(double Hips, double Back, double Arm, double Sheath, double Hand, LegLimit Left, LegLimit Right);

/// <summary>Whether a point meets a leg, its margin beyond the leg's profile, and its way out of the leg at rest.</summary>
internal readonly record struct LegLimit(bool Tested, double Margin, double WayX, double WayZ);
