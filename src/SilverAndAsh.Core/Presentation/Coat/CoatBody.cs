namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>A capsule of the body the coat must stay outside of: a segment from A to B with a radius (issue #1135).</summary>
internal readonly record struct Capsule(Point3d A, Point3d B, double Radius)
{
    /// <summary>The point of the segment closest to <paramref name="p"/>.</summary>
    public Point3d Closest(Point3d p)
    {
        var ab = B - A;
        var l2 = Point3d.Dot(ab, ab);
        var t = l2 > 1e-12 ? Math.Clamp(Point3d.Dot(p - A, ab) / l2, 0.0, 1.0) : 0.0;
        return A + (ab * t);
    }

    /// <summary>Distance of <paramref name="p"/> from the segment.</summary>
    public double Distance(Point3d p) => (p - Closest(p)).Length;

    /// <summary>The box outside of which no point is closer to the axis than <paramref name="need"/>.</summary>
    public Bounds Near(double need) => Bounds.Around(Point3d.Min(A, B), Point3d.Max(A, B), need);

    /// <summary>The closest a point may come to the axis: never closer than at rest, else <paramref name="margin"/> off the surface.</summary>
    public double Need(Point3d rest, double margin) => Radius + Math.Min(margin, Distance(rest) - Radius);

    /// <summary><paramref name="p"/> moved straight out to <paramref name="need"/> from the axis, if it is closer.</summary>
    public Point3d PushOut(Point3d p, double need)
    {
        var q = Closest(p);
        var d = p - q;
        var distance = d.Length;
        if (distance >= need)
        {
            return p;
        }

        return distance < 1e-9 ? q + new Point3d(0, 0, need) : q + (d / distance * need);
    }
}

/// <summary>An axis-aligned box with a margin, for the flat dagger sheath and the left hand (issue #1135).</summary>
internal readonly record struct Box(Point3d Low, Point3d High)
{
    private Point3d Centre => (Low + High) / 2;

    private Point3d Half => (High - Low) / 2;

    /// <summary>The box outside of which no point is closer to this box than <paramref name="need"/>.</summary>
    public Bounds Near(double need) => Bounds.Around(Low, High, need);

    /// <summary>Signed distance from the box: negative inside.</summary>
    public double Distance(Point3d p)
    {
        var q = Outside(p);
        var outside = new Point3d(Math.Max(q.X, 0), Math.Max(q.Y, 0), Math.Max(q.Z, 0)).Length;
        return outside + Math.Min(Math.Max(q.X, Math.Max(q.Y, q.Z)), 0);
    }

    /// <summary><paramref name="p"/> moved out to <paramref name="need"/> from the box: from outside away from its closest point, from inside through the nearest face.</summary>
    public Point3d PushOut(Point3d p, double need)
    {
        if (Distance(p) >= need)
        {
            return p;
        }

        var q = Outside(p);
        var past = new Point3d(Math.Max(q.X, 0), Math.Max(q.Y, 0), Math.Max(q.Z, 0)).Length;
        return past > 1e-9 ? FromOutside(p, past, need) : ThroughNearestFace(p, q, need);
    }

    private Point3d Outside(Point3d p)
    {
        var rel = p - Centre;
        return new Point3d(Math.Abs(rel.X) - Half.X, Math.Abs(rel.Y) - Half.Y, Math.Abs(rel.Z) - Half.Z);
    }

    private Point3d FromOutside(Point3d p, double past, double need)
    {
        var closest = new Point3d(Math.Clamp(p.X, Low.X, High.X), Math.Clamp(p.Y, Low.Y, High.Y), Math.Clamp(p.Z, Low.Z, High.Z));
        return closest + ((p - closest) / past * need);
    }

    private Point3d ThroughNearestFace(Point3d p, Point3d q, double need)
    {
        var rel = p - Centre;
        if (q.X >= q.Y && q.X >= q.Z)
        {
            return p with { X = Centre.X + (Sign(rel.X) * (Half.X + need)) };
        }

        return q.Y >= q.Z ? p with { Y = Centre.Y + (Sign(rel.Y) * (Half.Y + need)) } : p with { Z = Centre.Z + (Sign(rel.Z) * (Half.Z + need)) };
    }

    private static double Sign(double v) => v >= 0 ? 1.0 : -1.0;
}

/// <summary>
/// The hunter's body as the coat sees it, at rest (issue #1135; measures of <c>tools/models/mantel_lib.py</c>, taken from
/// hunter.glb): hip, knee and ankle of each leg, the capsules of legs, hips, back, sheath and left arm, and the boxes of
/// sheath and left hand. The game has no walking legs yet, so the legs always stand.
/// </summary>
internal static class CoatBody
{
    /// <summary>Lower edge of the belt: above it the belt holds the coat.</summary>
    public const double BeltY = 0.96;

    /// <summary>The coat's corners meet the legs only below this rest height (above lies the belt).</summary>
    public const double LegTopY = 0.97;

    /// <summary>Index of the left leg (0) and the right leg (1).</summary>
    public static Joints Leg(int side) => side == 0
        ? new Joints(new Point3d(-0.090, 0.98, 0.0), new Point3d(-0.122, 0.545, 0.055), new Point3d(-0.155, 0.09, 0.015))
        : new Joints(new Point3d(0.090, 0.98, 0.0), new Point3d(0.103, 0.545, 0.012), new Point3d(0.111, 0.09, -0.020));

    /// <summary>
    /// All capsules: thigh, shin and foot of the left leg, the same of the right, then hips, back, sheath and left arm.
    /// </summary>
    public static Capsule[] Capsules()
    {
        var capsules = new List<Capsule>();
        for (var side = 0; side < 2; side++)
        {
            var leg = Leg(side);
            var heel = leg.Ankle + new Point3d(0, -0.02, 0);
            capsules.Add(new Capsule(leg.Hip, leg.Knee, 0.115));
            capsules.Add(new Capsule(leg.Knee, leg.Ankle, 0.090));
            capsules.Add(new Capsule(heel, heel + new Point3d(0, 0, 0.13), 0.080));
        }

        capsules.Add(new Capsule(new Point3d(-0.06, 0.99, 0.0), new Point3d(0.06, 0.99, 0.0), 0.115));
        capsules.Add(new Capsule(new Point3d(0.0, 0.97, -0.02), new Point3d(0.0, 1.10, -0.02), 0.110));
        capsules.Add(new Capsule(new Point3d(-0.10, 1.02, -0.148), new Point3d(0.08, 1.02, -0.148), 0.030));
        capsules.Add(new Capsule(new Point3d(-0.255, 0.74, 0.025), new Point3d(-0.265, 0.93, 0.015), 0.070));
        return [.. capsules];
    }

    /// <summary>The capsules the coat's corners are kept out of (the legs go by their profile): hips, back, left arm.</summary>
    public static int[] CornerCapsules => [6, 7, 9];

    /// <summary>The flat dagger sheath.</summary>
    public static Box Sheath => new(new Point3d(-0.135, 0.935, -0.172), new Point3d(0.125, 1.105, -0.125));

    /// <summary>The left hand with cuff and ruffles.</summary>
    public static Box Hand => new(new Point3d(-0.338, 0.706, -0.082), new Point3d(-0.19, 1.05, 0.099));
}

/// <summary>Hip, knee and ankle of one leg.</summary>
internal readonly record struct Joints(Point3d Hip, Point3d Knee, Point3d Ankle);

/// <summary>
/// An axis-aligned box around a part of the body: outside it the part pushes nothing (issue #1135). A few comparisons
/// spare the coat's corners and support points the exact test of parts they are far from.
/// </summary>
internal readonly record struct Bounds(double LowX, double LowY, double LowZ, double HighX, double HighY, double HighZ)
{
    /// <summary>The box from <paramref name="low"/> to <paramref name="high"/>, widened by <paramref name="by"/> (never narrowed).</summary>
    public static Bounds Around(Point3d low, Point3d high, double by)
    {
        var w = Math.Max(by, 0.0);
        return new Bounds(low.X - w, low.Y - w, low.Z - w, high.X + w, high.Y + w, high.Z + w);
    }

    /// <summary>The smallest box holding both.</summary>
    public static Bounds Union(Bounds a, Bounds b) => new(
        Math.Min(a.LowX, b.LowX), Math.Min(a.LowY, b.LowY), Math.Min(a.LowZ, b.LowZ),
        Math.Max(a.HighX, b.HighX), Math.Max(a.HighY, b.HighY), Math.Max(a.HighZ, b.HighZ));

    /// <summary>Whether <paramref name="p"/> lies in the box (its faces included).</summary>
    public bool Holds(Point3d p) =>
        p.X >= LowX && p.X <= HighX && p.Y >= LowY && p.Y <= HighY && p.Z >= LowZ && p.Z <= HighZ;
}
