using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The stone of a model as it is drawn, in the space of the model (issue #1532): what a shot meets of a piece whose
/// upright body (<see cref="FittedBody"/>) is wider than its shaft. No measures of any piece in here, only its triangles.
/// They have to close the stone on all sides and look out of it, as every model of the game does; parts may reach into
/// each other.
/// </summary>
public sealed class DrawnStone
{
    // Two triangles are as near as each other within this, in metres: a point on their common edge.
    private const float SamePlace = 1e-5f;

    private readonly Triangle[] _triangles;

    /// <summary>The stone of these triangles.</summary>
    /// <param name="corners">The corners in the space of the model.</param>
    /// <param name="indices">Three corner numbers per triangle.</param>
    /// <exception cref="ArgumentException">If there is no triangle.</exception>
    public DrawnStone(IReadOnlyList<Vector3> corners, IReadOnlyList<int> indices)
    {
        ArgumentNullException.ThrowIfNull(corners);
        ArgumentNullException.ThrowIfNull(indices);
        if (indices.Count < 3)
        {
            throw new ArgumentException("A stone without a triangle.", nameof(indices));
        }

        _triangles = [.. indices.Chunk(3).Select(three => new Triangle(corners[three[0]], corners[three[1]], corners[three[2]]))];
        Min = _triangles.Select(triangle => triangle.Min).Aggregate(Vector3.Min);
        Max = _triangles.Select(triangle => triangle.Max).Aggregate(Vector3.Max);
    }

    /// <summary>The smallest corner of the box around it.</summary>
    public Vector3 Min { get; }

    /// <summary>The largest corner of the box around it.</summary>
    public Vector3 Max { get; }

    /// <summary>All parts of the .glb file <paramref name="file"/> as one stone.</summary>
    /// <exception cref="InvalidDataException">Not a .glb file the game understands.</exception>
    public static DrawnStone Read(ReadOnlySpan<byte> file)
    {
        var corners = new List<Vector3>();
        var indices = new List<int>();
        foreach (var part in GlbMeshes.Read(file).Values)
        {
            var before = corners.Count;
            corners.AddRange(part.Corners);
            indices.AddRange(part.Triangles.Select(corner => corner + before));
        }

        return new DrawnStone(corners, indices);
    }

    /// <summary>True if <paramref name="point"/> lies in the stone.</summary>
    public bool Contains(Vector3 point)
    {
        if (Vector3.Clamp(point, Min, Max) != point)
        {
            return false;
        }

        // Straight up from the point: the stone is left as often as it is entered, unless the point lies in it. A face
        // that looks up counts one way, one that looks down the other, so parts that reach into each other do no harm.
        var turns = 0;
        foreach (ref readonly var triangle in _triangles.AsSpan())
        {
            if (triangle.MayLieAbove(point))
            {
                turns += triangle.CrossedAbove(point);
            }
        }

        return turns != 0;
    }

    /// <summary>The direction (length 1) out of the stone at the place of its surface nearest to <paramref name="point"/>.</summary>
    public Vector3 NormalAt(Vector3 point) => Nearest(point).Normal;

    /// <summary>How far <paramref name="point"/> lies from the surface of the stone, in metres - inside as well as outside.</summary>
    public float DistanceTo(Vector3 point) => Nearest(point).Distance;

    private (float Distance, Vector3 Normal) Nearest(Vector3 point)
    {
        var (nearest, normal) = (float.PositiveInfinity, Vector3.UnitY);
        foreach (ref readonly var triangle in _triangles.AsSpan())
        {
            if (triangle.DistanceTo(point) is var distance && distance < nearest - SamePlace)
            {
                (nearest, normal) = (distance, triangle.Normal);
            }
        }

        return (nearest, normal);
    }

    private readonly struct Triangle
    {
        // Below this a normal lies level, and the face stands upright.
        private const float Upright = 1e-6f;

        private readonly Vector3 _a;
        private readonly Vector3 _b;
        private readonly Vector3 _c;

        public Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            (_a, _b, _c) = (a, b, c);
            Min = Vector3.Min(a, Vector3.Min(b, c));
            Max = Vector3.Max(a, Vector3.Max(b, c));
            var across = Vector3.Cross(b - a, c - a);
            Normal = across == Vector3.Zero ? Vector3.UnitY : Vector3.Normalize(across);
        }

        public Vector3 Min { get; }

        public Vector3 Max { get; }

        public Vector3 Normal { get; }

        public bool MayLieAbove(Vector3 point) =>
            Max.Y > point.Y && Min.X <= point.X && Max.X >= point.X && Min.Z <= point.Z && Max.Z >= point.Z;

        // Seen from above: +1 or -1 if the point lies in the triangle and the triangle higher than the point, else 0.
        public int CrossedAbove(Vector3 point)
        {
            var turn = Crossed(_a, _b, point) + Crossed(_b, _c, point) + Crossed(_c, _a, point);
            return turn != 0 && HeightOver(point) > point.Y ? turn : 0;
        }

        public float DistanceTo(Vector3 point)
        {
            // Over the face: straight down to its plane. Else the nearest place lies on an edge.
            var over = Vector3.Dot(Vector3.Cross(_b - _a, point - _a), Normal) >= 0f
                && Vector3.Dot(Vector3.Cross(_c - _b, point - _b), Normal) >= 0f
                && Vector3.Dot(Vector3.Cross(_a - _c, point - _c), Normal) >= 0f;
            return over
                ? MathF.Abs(Vector3.Dot(point - _a, Normal))
                : MathF.Min(ToEdge(_a, _b, point), MathF.Min(ToEdge(_b, _c, point), ToEdge(_c, _a, point)));
        }

        // The height of the triangle's plane over the place, held within its corners. An upright face is a line from above:
        // only a point on that line gets here, and one height is as good as another.
        private float HeightOver(Vector3 point) => MathF.Abs(Normal.Y) < Upright
            ? Max.Y
            : Math.Clamp(_a.Y - (((Normal.X * (point.X - _a.X)) + (Normal.Z * (point.Z - _a.Z))) / Normal.Y), Min.Y, Max.Y);

        // Whether the edge, seen from above, passes the point on its +X side, and which way. The two triangles of an edge
        // ask in opposite directions and must agree to the last bit: it is always reckoned from the same end.
        private static int Crossed(Vector3 from, Vector3 to, Vector3 point)
        {
            if ((from.Z <= point.Z) == (to.Z <= point.Z))
            {
                return 0;
            }

            var (low, high) = from.Z < to.Z ? (from, to) : (to, from);
            var beside = ((high.X - low.X) * (point.Z - low.Z)) - ((high.Z - low.Z) * (point.X - low.X));
            return beside <= 0f ? 0 : from.Z < to.Z ? 1 : -1;
        }

        private static float ToEdge(Vector3 from, Vector3 to, Vector3 point)
        {
            var way = to - from;
            var length = way.LengthSquared();
            var part = length > 0f ? Math.Clamp(Vector3.Dot(point - from, way) / length, 0f, 1f) : 0f;
            return Vector3.Distance(point, from + (way * part));
        }
    }
}
