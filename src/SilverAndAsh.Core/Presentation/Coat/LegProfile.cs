using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// How far the trousers and boot of one leg reach out from the leg's axis, per height and angle (issue #1135, from the
/// mesh; <c>BeinProfil</c> of the probe). The axis runs ankle - knee - hip; the angle is atan2(dx, dz) around it.
/// </summary>
internal sealed class LegProfile
{
    private const double Low = 0.30;
    private const double High = 1.06;
    private const double Band = 0.03;
    private const int Angles = 24;
    private const double AngleStep = 2 * Math.PI / Angles;
    private const double Reach = 0.35;

    private readonly Joints _joints;
    private readonly double[,] _table;
    private readonly int _bands;
    private readonly double[] _bandWidest;
    private readonly double _kneeX;
    private readonly double _kneeY;
    private readonly double _kneeZ;
    private readonly double _upperX;
    private readonly double _upperZ;
    private readonly double _lowerX;
    private readonly double _lowerZ;

    public LegProfile(IEnumerable<Vector3> mesh, Joints joints)
    {
        _joints = joints;
        var (hip, knee, ankle) = (joints.Hip, joints.Knee, joints.Ankle);
        (_kneeX, _kneeY, _kneeZ) = (knee.X, knee.Y, knee.Z);
        (_upperX, _upperZ) = ((hip.X - knee.X) / (hip.Y - knee.Y), (hip.Z - knee.Z) / (hip.Y - knee.Y));
        (_lowerX, _lowerZ) = ((ankle.X - knee.X) / (ankle.Y - knee.Y), (ankle.Z - knee.Z) / (ankle.Y - knee.Y));
        _bands = (int)Math.Round((High - Low) / Band);
        var table = new double[_bands, Angles];
        Fill(table, double.NaN);
        foreach (var corner in mesh.Select(Point3d.From).Where(p => p.Y >= Low && p.Y < High))
        {
            var (dx, dz, r) = Around(corner);
            ref var cell = ref table[Math.Min(BandOf(corner.Y), _bands - 1), AngleOf(dx, dz)];
            if (!(cell >= r))
            {
                cell = r;
            }
        }

        FillGaps(table);
        _table = Widen(table);
        Widest = _table.Cast<double>().Max();
        _bandWidest = [.. Enumerable.Range(0, _bands).Select(b => Enumerable.Range(0, Angles).Max(a => _table[b, a]))];
    }

    /// <summary>The widest reach of the profile.</summary>
    public double Widest { get; }

    /// <summary>
    /// The box outside of which <see cref="PushOut"/> moves nothing for any margin up to <paramref name="margin"/>: the
    /// profile's heights, and around the axis (straight from knee to hip and to ankle) as far as it reaches.
    /// </summary>
    public Bounds Near(double margin)
    {
        var reach = Math.Min(Reach, Widest + Math.Max(margin, 0.0));
        var (lowX, lowZ) = Axis(Low);
        var (kneeX, kneeZ) = Axis(_joints.Knee.Y);
        var (highX, highZ) = Axis(High);
        return new Bounds(
            Math.Min(lowX, Math.Min(kneeX, highX)) - reach, Low, Math.Min(lowZ, Math.Min(kneeZ, highZ)) - reach,
            Math.Max(lowX, Math.Max(kneeX, highX)) + reach, High, Math.Max(lowZ, Math.Max(kneeZ, highZ)) + reach);
    }

    /// <summary>Where the profile has something to say about <paramref name="p"/>: its height lies in the profile.</summary>
    public static bool Covers(Point3d p) => p.Y >= Low && p.Y < High;

    /// <summary>The axis at the height of <paramref name="p"/> and the way from it to <paramref name="p"/>: (dx, dz, distance).</summary>
    public (double Dx, double Dz, double R) Around(Point3d p)
    {
        var (cx, cz) = Axis(p.Y);
        var dx = p.X - cx;
        var dz = p.Z - cz;
        return (dx, dz, Math.Sqrt((dx * dx) + (dz * dz)));
    }

    /// <summary>The profile's reach at the height of <paramref name="p"/> in the direction (dx, dz).</summary>
    public double ReachAt(double y, double dx, double dz) => _table[Math.Clamp(BandOf(y), 0, _bands - 1), AngleOf(dx, dz)];

    /// <summary>
    /// <paramref name="p"/> moved out of the leg to <paramref name="margin"/> beyond the profile (if it is closer and within
    /// 0.35 m of the axis). Deep in the leg the radial way out is chance, so it blends with depth into <paramref name="restWay"/>,
    /// the way out the point had at rest (round 5 of the probe).
    /// </summary>
    public Point3d PushOut(Point3d p, double margin, double restWayX, double restWayZ)
    {
        if (!Covers(p))
        {
            return p;
        }

        var (dx, dz, r) = Around(p);
        var band = Math.Clamp(BandOf(p.Y), 0, _bands - 1);
        if (r >= Reach || r >= _bandWidest[band] + margin)
        {
            return p;
        }

        var need = _table[band, AngleOf(dx, dz)] + margin;
        if (r >= need)
        {
            return p;
        }

        var (ux, uz) = r < 1e-9 ? (1.0, 0.0) : (dx / r, dz / r);
        var g = Math.Clamp(1.0 - (r / Math.Max(need, 1e-9)), 0.0, 1.0);
        ux = ((1 - g) * ux) + (g * restWayX);
        uz = ((1 - g) * uz) + (g * restWayZ);
        var n = Math.Sqrt((ux * ux) + (uz * uz));
        (ux, uz) = n < 1e-6 ? (restWayX, restWayZ) : (ux / n, uz / n);
        var (cx, cz) = Axis(p.Y);
        return p with { X = cx + (ux * need), Z = cz + (uz * need) };
    }

    // The axis at height y: straight from the knee up to the hip and down to the ankle (slopes worked out once).
    private (double X, double Z) Axis(double y)
    {
        var up = y - _kneeY;
        return up >= 0 ? (_kneeX + (up * _upperX), _kneeZ + (up * _upperZ)) : (_kneeX + (up * _lowerX), _kneeZ + (up * _lowerZ));
    }

    private static int BandOf(double y) => (int)((y - Low) / Band);

    private static int AngleOf(double dx, double dz)
    {
        var a = (int)Math.Round(Math.Atan2(dx, dz) / AngleStep);
        return ((a % Angles) + Angles) % Angles;
    }

    private static void Fill(double[,] table, double value)
    {
        for (var b = 0; b < table.GetLength(0); b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                table[b, a] = value;
            }
        }
    }

    // Empty cells: the widest neighbour in the same band or the bands beside, four rounds; what is still empty gets the mean.
    private static void FillGaps(double[,] table)
    {
        for (var round = 0; round < 4 && table.Cast<double>().Any(double.IsNaN); round++)
        {
            var old = (double[,])table.Clone();
            for (var b = 0; b < table.GetLength(0); b++)
            {
                for (var a = 0; a < Angles; a++)
                {
                    if (double.IsNaN(old[b, a]))
                    {
                        table[b, a] = WidestNeighbour(old, b, a);
                    }
                }
            }
        }

        var known = table.Cast<double>().Where(v => !double.IsNaN(v)).ToArray();
        var mean = known.Length > 0 ? known.Average() : 0.0;
        for (var b = 0; b < table.GetLength(0); b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                if (double.IsNaN(table[b, a]))
                {
                    table[b, a] = mean;
                }
            }
        }
    }

    private static double WidestNeighbour(double[,] old, int b, int a)
    {
        var bands = old.GetLength(0);
        double[] around =
        [
            old[b, (a + Angles - 1) % Angles],
            old[b, (a + 1) % Angles],
            b > 0 ? old[b - 1, a] : double.NaN,
            b < bands - 1 ? old[b + 1, a] : double.NaN,
        ];
        var known = around.Where(v => !double.IsNaN(v)).ToArray();
        return known.Length > 0 ? known.Max() : double.NaN;
    }

    // The widest of each cell and its neighbours one angle and one band away: on the safe side.
    private static double[,] Widen(double[,] table)
    {
        var bands = table.GetLength(0);
        var byAngle = new double[bands, Angles];
        for (var b = 0; b < bands; b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                byAngle[b, a] = Math.Max(table[b, a], Math.Max(table[b, (a + Angles - 1) % Angles], table[b, (a + 1) % Angles]));
            }
        }

        var widened = new double[bands, Angles];
        for (var b = 0; b < bands; b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                var below = b > 0 ? byAngle[b - 1, a] : byAngle[b, a];
                var above = b < bands - 1 ? byAngle[b + 1, a] : byAngle[b, a];
                widened[b, a] = Math.Max(byAngle[b, a], Math.Max(below, above));
            }
        }

        return widened;
    }
}
