using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// Where the model's coat already passes through the hunter at rest (issue #1135; the probe's <c>rig_bauen</c>): the left
/// hand with cuff and ruffles and the belt hang in it. Those coat triangles and two rings of their neighbours stay at the
/// body - the coat cannot swing out of a hand that holds it.
/// </summary>
internal static class HandZone
{
    private const int Rings = 2;

    /// <summary>The corners of the coat triangles that cut <paramref name="body"/> at rest, widened by two rings of neighbours.</summary>
    public static IReadOnlyList<int> Corners(IReadOnlyList<Vector3> coat, IReadOnlyList<int> triangles, IEnumerable<GlbMesh> body)
    {
        var count = triangles.Count / 3;
        var zone = new bool[count];
        foreach (var t in Cutting(coat, triangles, body))
        {
            zone[t] = true;
        }

        for (var ring = 0; ring < Rings; ring++)
        {
            var touched = new HashSet<int>(Enumerable.Range(0, count).Where(t => zone[t]).SelectMany(t => Of(triangles, t)));
            for (var t = 0; t < count; t++)
            {
                zone[t] |= Of(triangles, t).Any(touched.Contains);
            }
        }

        return [.. Enumerable.Range(0, count).Where(t => zone[t]).SelectMany(t => Of(triangles, t))];
    }

    /// <summary>The coat triangles (numbers into <paramref name="triangles"/> / 3) that cut a triangle of <paramref name="body"/>.</summary>
    internal static IEnumerable<int> Cutting(IReadOnlyList<Vector3> coat, IReadOnlyList<int> triangles, IEnumerable<GlbMesh> body)
    {
        var others = new Grid(body.SelectMany(Triangles));
        for (var t = 0; t < triangles.Count / 3; t++)
        {
            var mine = Triangle(coat, triangles, t);
            if (others.Near(mine).Any(other => Cut(mine, other)))
            {
                yield return t;
            }
        }
    }

    /// <summary>
    /// Whether two triangles share a point (touching counts): no axis among the two normals, the nine crosses of their
    /// edges and the six edge normals in their planes keeps them apart.
    /// </summary>
    internal static bool Cut(in Tri a, in Tri b)
    {
        if (Vector3.Max(a.Min, b.Min) is var low && Vector3.Min(a.Max, b.Max) is var high
            && (low.X > high.X || low.Y > high.Y || low.Z > high.Z))
        {
            return false;
        }

        Span<Vector3> ea = [a.Q - a.P, a.R - a.Q, a.P - a.R];
        Span<Vector3> eb = [b.Q - b.P, b.R - b.Q, b.P - b.R];
        var na = Vector3.Cross(ea[0], ea[1]);
        var nb = Vector3.Cross(eb[0], eb[1]);
        if (Apart(a, b, na) || Apart(a, b, nb))
        {
            return false;
        }

        for (var i = 0; i < 3; i++)
        {
            if (Apart(a, b, Vector3.Cross(na, ea[i])) || Apart(a, b, Vector3.Cross(nb, eb[i])))
            {
                return false;
            }

            for (var j = 0; j < 3; j++)
            {
                if (Apart(a, b, Vector3.Cross(ea[i], eb[j])))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool Apart(in Tri a, in Tri b, Vector3 axis)
    {
        if (axis.LengthSquared() < 1e-20f)
        {
            return false;
        }

        var (a0, a1) = a.Along(axis);
        var (b0, b1) = b.Along(axis);
        return a1 < b0 || b1 < a0;
    }

    private static IEnumerable<int> Of(IReadOnlyList<int> triangles, int t) => [triangles[3 * t], triangles[(3 * t) + 1], triangles[(3 * t) + 2]];

    private static Tri Triangle(IReadOnlyList<Vector3> corners, IReadOnlyList<int> triangles, int t) =>
        new(corners[triangles[3 * t]], corners[triangles[(3 * t) + 1]], corners[triangles[(3 * t) + 2]]);

    private static IEnumerable<Tri> Triangles(GlbMesh mesh) =>
        Enumerable.Range(0, mesh.Triangles.Count / 3).Select(t => Triangle(mesh.Corners, mesh.Triangles, t));

    // The body's triangles sorted into cubes of 5 cm by their bounding boxes, so a coat triangle meets only those near it.
    private sealed class Grid
    {
        private const float Cell = 0.05f;
        private readonly Dictionary<(int, int, int), List<int>> _cells = [];
        private readonly Tri[] _triangles;

        public Grid(IEnumerable<Tri> triangles)
        {
            _triangles = [.. triangles];
            for (var i = 0; i < _triangles.Length; i++)
            {
                foreach (var key in Keys(_triangles[i]))
                {
                    if (!_cells.TryGetValue(key, out var list))
                    {
                        _cells[key] = list = [];
                    }

                    list.Add(i);
                }
            }
        }

        public IEnumerable<Tri> Near(Tri triangle) =>
            Keys(triangle).SelectMany(key => _cells.TryGetValue(key, out var list) ? list : []).Distinct().Select(i => _triangles[i]);

        private static IEnumerable<(int, int, int)> Keys(Tri t)
        {
            var (lx, ly, lz) = (Index(t.Min.X), Index(t.Min.Y), Index(t.Min.Z));
            var (hx, hy, hz) = (Index(t.Max.X), Index(t.Max.Y), Index(t.Max.Z));
            for (var x = lx; x <= hx; x++)
            {
                for (var y = ly; y <= hy; y++)
                {
                    for (var z = lz; z <= hz; z++)
                    {
                        yield return (x, y, z);
                    }
                }
            }
        }

        private static int Index(float v) => (int)MathF.Floor(v / Cell);
    }

    /// <summary>A triangle with its bounding box.</summary>
    internal readonly record struct Tri(Vector3 P, Vector3 Q, Vector3 R)
    {
        public Vector3 Min { get; } = Vector3.Min(P, Vector3.Min(Q, R));

        public Vector3 Max { get; } = Vector3.Max(P, Vector3.Max(Q, R));

        public (float Low, float High) Along(Vector3 axis)
        {
            var p = Vector3.Dot(P, axis);
            var q = Vector3.Dot(Q, axis);
            var r = Vector3.Dot(R, axis);
            return (MathF.Min(p, MathF.Min(q, r)), MathF.Max(p, MathF.Max(q, r)));
        }
    }
}
