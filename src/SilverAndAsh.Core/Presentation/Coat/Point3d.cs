namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>A point or direction in double precision: the coat is integrated like the probe (issue #1074) in 64 bits.</summary>
internal readonly record struct Point3d(double X, double Y, double Z)
{
    public static Point3d Zero => default;

    /// <summary>The smaller of each coordinate.</summary>
    public static Point3d Min(Point3d a, Point3d b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));

    /// <summary>The larger of each coordinate.</summary>
    public static Point3d Max(Point3d a, Point3d b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

    public double Length => Math.Sqrt((X * X) + (Y * Y) + (Z * Z));

    public static Point3d operator +(Point3d a, Point3d b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Point3d operator -(Point3d a, Point3d b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Point3d operator *(Point3d a, double s) => new(a.X * s, a.Y * s, a.Z * s);

    public static Point3d operator *(double s, Point3d a) => new(a.X * s, a.Y * s, a.Z * s);

    public static Point3d operator /(Point3d a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public static double Dot(Point3d a, Point3d b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    /// <summary>The largest of the three coordinates by amount.</summary>
    public double MaxAbs => Math.Max(Math.Abs(X), Math.Max(Math.Abs(Y), Math.Abs(Z)));

    public static Point3d From(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    public System.Numerics.Vector3 ToVector3() => new((float)X, (float)Y, (float)Z);
}
