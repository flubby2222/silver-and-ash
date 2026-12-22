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

    private readonly Box _sheath = CoatBody.Sheath;
    private readonly Box _hand = CoatBody.Hand;

    // Boxes of left leg, right leg, hips, back, left arm, sheath and hand (in the order PushOut asks them), and of all.
    private readonly Bounds[] _near;
    private readonly Bounds _nearAny;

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
        (SupportCorner, SupportWeight, SupportSpread) = SupportPoints(Triangles);
        SupportLimits = [.. Enumerable.Range(0, SupportCount).Select(s => Limits(Support(Corners, s)))];
        (CornerShare, CornerSupportStart, CornerSupport) = SupportsOfCorners(SupportCorner, SupportSpread, Corners.Length);
        _near = NearParts([.. CornerLimits, .. SupportLimits]);
        _nearAny = _near.Aggregate(Bounds.Union);
        Hanging = [.. Corners];
        CoatLimits.PushCornersOut(this, Hanging, new CornerScratch(Corners.Length, SupportCount));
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

    /// <summary>
    /// How much of a support point's push goes onto each of its corners: its weight, twice for the middle of an edge two
    /// triangles share (each triangle has a middle there, both at the same place).
    /// </summary>
    internal double[] SupportSpread { get; }

    /// <summary>How many support points the triangles have together (a shared edge has one middle).</summary>
    internal int SupportCount => SupportWeight.Length / 3;

    internal CornerLimits[] SupportLimits { get; }

    /// <summary>The weights of all support points on each corner together: what is spread onto a corner is divided by it.</summary>
    internal double[] CornerShare { get; }

    /// <summary>Where the support points of each corner start in <see cref="CornerSupport"/> (one more than corners).</summary>
    internal int[] CornerSupportStart { get; }

    /// <summary>The support points that weigh on each corner, corner after corner.</summary>
    internal int[] CornerSupport { get; }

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
        // A part is only asked when p lies in its box: outside it the part would leave p where it is.
        if (!_nearAny.Holds(p))
        {
            return p;
        }

        p = _near[0].Holds(p) ? PushOutOfLeg(0, p, limits.Left) : p;
        p = _near[1].Holds(p) ? PushOutOfLeg(1, p, limits.Right) : p;
        p = _near[2].Holds(p) ? Capsules[6].PushOut(p, limits.Hips) : p;
        p = _near[3].Holds(p) ? Capsules[7].PushOut(p, limits.Back) : p;
        p = _near[4].Holds(p) ? Capsules[9].PushOut(p, limits.Arm) : p;
        p = _near[5].Holds(p) ? _sheath.PushOut(p, limits.Sheath) : p;
        return _near[6].Holds(p) ? _hand.PushOut(p, limits.Hand) : p;
    }

    /// <summary>The support point <paramref name="s"/> (centre or edge middle of a triangle) of <paramref name="corners"/>.</summary>
    internal Point3d Support(Point3d[] corners, int s)
    {
        // Written out coordinate by coordinate: called thousands of times a frame, also in Debug builds.
        var i = 3 * s;
        var (a, b, c) = (corners[SupportCorner[i]], corners[SupportCorner[i + 1]], corners[SupportCorner[i + 2]]);
        var (wa, wb, wc) = (SupportWeight[i], SupportWeight[i + 1], SupportWeight[i + 2]);
        return new Point3d((a.X * wa) + (b.X * wb) + (c.X * wc), (a.Y * wa) + (b.Y * wb) + (c.Y * wc), (a.Z * wa) + (b.Z * wb) + (c.Z * wc));
    }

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

    // The box of each part in PushOut, wide enough for the largest limit any corner or support point has for it.
    private Bounds[] NearParts(CornerLimits[] limits) =>
    [
        Legs[0].Near(limits.Max(l => l.Left.Margin)),
        Legs[1].Near(limits.Max(l => l.Right.Margin)),
        Capsules[6].Near(limits.Max(l => l.Hips)),
        Capsules[7].Near(limits.Max(l => l.Back)),
        Capsules[9].Near(limits.Max(l => l.Arm)),
        _sheath.Near(limits.Max(l => l.Sheath)),
        _hand.Near(limits.Max(l => l.Hand)),
    ];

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

    // For every corner: the weights of the support points on it together, and the support points that weigh on it.
    private static (double[] Share, int[] Start, int[] Support) SupportsOfCorners(int[] corner, double[] weight, int cornerCount)
    {
        var share = new double[cornerCount];
        var of = Enumerable.Range(0, cornerCount).Select(_ => new List<int>()).ToArray();
        for (var i = 0; i < corner.Length; i++)
        {
            share[corner[i]] += weight[i];
            if (weight[i] > 0.0)
            {
                of[corner[i]].Add(i / 3);
            }
        }

        var start = new int[cornerCount + 1];
        for (var c = 0; c < cornerCount; c++)
        {
            start[c + 1] = start[c] + of[c].Count;
        }

        return (share, start, [.. of.SelectMany(supports => supports)]);
    }

    // The centre and the three edge middles of every triangle: the triangles span over legs and sheath between their
    // corners. Three corners and weights per support point (an edge middle: its two corners at one half each and the first
    // again at nothing). An edge shared by two triangles has one middle, tested once, but it pushes its corners for both
    // triangles: pushing them only once, the corners at the legs weighed less, and the coat cut the legs at tick 221 of the
    // showroom's loop.
    private static (int[] Corner, double[] Weight, double[] Spread) SupportPoints(IReadOnlyList<int> triangles)
    {
        var corner = new List<int>();
        var weight = new List<double>();
        var spread = new List<double>();
        var edges = new Dictionary<(int, int), int>();
        for (var t = 0; t < triangles.Count; t += 3)
        {
            var (a, b, c) = (triangles[t], triangles[t + 1], triangles[t + 2]);
            Add([a, b, c], [1 / 3.0, 1 / 3.0, 1 / 3.0]);
            Edge(a, b);
            Edge(b, c);
            Edge(c, a);
        }

        return ([.. corner], [.. weight], [.. spread]);

        void Add(int[] corners, double[] weights)
        {
            corner.AddRange(corners);
            weight.AddRange(weights);
            spread.AddRange(weights);
        }

        void Edge(int a, int b)
        {
            if (edges.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out var s))
            {
                for (var j = 0; j < 3; j++)
                {
                    spread[(3 * s) + j] += weight[(3 * s) + j];
                }

                return;
            }

            edges[(Math.Min(a, b), Math.Max(a, b))] = corner.Count / 3;
            Add([a, b, a], [0.5, 0.5, 0.0]);
        }
    }
}

/// <summary>How close one point of the coat may come to each part of the body (issue #1135).</summary>
internal readonly record struct CornerLimits(double Hips, double Back, double Arm, double Sheath, double Hand, LegLimit Left, LegLimit Right);

/// <summary>Whether a point meets a leg, its margin beyond the leg's profile, and its way out of the leg at rest.</summary>
internal readonly record struct LegLimit(bool Tested, double Margin, double WayX, double WayZ);
