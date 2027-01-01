using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A point on the drawn skin of a figure, found from a line: in which <paramref name="Part"/>, where
/// (<paramref name="Point"/>), which way leads into the figure there (<paramref name="Inward"/>, length 1) and how far
/// beside the line it is (<paramref name="Beside"/>, metres; 0 if the line goes through it).
/// </summary>
public readonly record struct SkinPoint(int Part, Vector3 Point, Vector3 Inward, float Beside);

/// <summary>
/// The drawn surface of a figure made of rigid parts (issue #1875): the triangles of its model, asked with the frames the
/// parts are drawn with (corner relative to the pivot -> world, as <see cref="Rig.Pose"/> gives them; a part may be scaled,
/// but evenly). Built once per model; asking allocates nothing.
/// </summary>
public sealed class FigureSkin
{
    // The corners of a box are numbered by their bits: 1 = right, 2 = up, 4 = forward.
    private static readonly ushort[] BoxTriangles =
    [
        0, 2, 6, 0, 6, 4, 1, 3, 7, 1, 7, 5, 0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6, 0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6,
    ];

    private readonly Part[] _parts;

    /// <summary>
    /// The skin of <paramref name="parts"/>: each with its corners relative to its pivot and three corner numbers per
    /// triangle. A part without triangles is never found (the bolt of a crossbow, which is not always there).
    /// </summary>
    public FigureSkin(IEnumerable<(IReadOnlyList<Vector3> Corners, IReadOnlyList<ushort> Triangles)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        _parts = [.. parts.Select(part => new Part(part.Corners, part.Triangles))];
    }

    /// <summary>How many parts it has: as many frames it is asked with.</summary>
    public int PartCount => _parts.Length;

    /// <summary>A figure of boxes that all stand in one frame: one part.</summary>
    public static FigureSkin OfBoxes(IEnumerable<(Vector3 Size, Vector3 Centre)> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        var corners = new List<Vector3>();
        var triangles = new List<ushort>();
        foreach (var (size, centre) in boxes)
        {
            var first = corners.Count;
            for (var bits = 0; bits < 8; bits++)
            {
                corners.Add(centre + (size / 2f * new Vector3(Side(bits & 1), Side(bits & 2), Side(bits & 4))));
            }

            triangles.AddRange(BoxTriangles.Select(corner => (ushort)(first + corner)));
        }

        return new FigureSkin([(corners, triangles)]);

        static float Side(int bit) => bit == 0 ? -1f : 1f;
    }

    /// <summary>Where the line <paramref name="from"/> - <paramref name="to"/> first goes through the skin, or null if it goes past it.</summary>
    public SkinPoint? Crossed(ReadOnlySpan<Matrix4x4> frames, Vector3 from, Vector3 to)
    {
        var first = float.PositiveInfinity;
        var (part, edgeOne, edgeTwo) = (-1, Vector3.Zero, Vector3.Zero);
        for (var index = 0; index < _parts.Length; index++)
        {
            if (_parts[index].Line(frames[index], from, to) is not { } line || !_parts[index].MayBeWithin(line, 0f))
            {
                continue;
            }

            var (corners, triangles) = (_parts[index].Corners, _parts[index].Triangles);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var a = corners[triangles[i]];
                var (one, two) = (corners[triangles[i + 1]] - a, corners[triangles[i + 2]] - a);
                if (ShareAt(line, a, one, two) is { } share && share < first)
                {
                    (first, part, edgeOne, edgeTwo) = (share, index, one, two);
                }
            }
        }

        if (part < 0)
        {
            return null;
        }

        var across = Vector3.Normalize(Vector3.Cross(Vector3.TransformNormal(edgeOne, frames[part]), Vector3.TransformNormal(edgeTwo, frames[part])));
        return new SkinPoint(part, Vector3.Lerp(from, to, first), Vector3.Dot(across, to - from) < 0f ? -across : across, 0f);
    }

    /// <summary>
    /// The point of the skin nearest to the line <paramref name="from"/> - <paramref name="to"/> that goes past it; its
    /// <see cref="SkinPoint.Inward"/> leads from the line to it. Ask <see cref="Crossed"/> first. Null for a figure without triangles.
    /// </summary>
    public SkinPoint? Nearest(ReadOnlySpan<Matrix4x4> frames, Vector3 from, Vector3 to)
    {
        var nearest = float.PositiveInfinity;
        var (part, onLine, onSkin) = (-1, Vector3.Zero, Vector3.Zero);
        for (var index = 0; index < _parts.Length; index++)
        {
            if (_parts[index].Line(frames[index], from, to) is not { } line || !_parts[index].MayBeWithin(line, nearest / line.Size))
            {
                continue;
            }

            // Where a line that crosses no triangle is nearest to one: at an edge of it, or with one of its own ends over its face.
            var (corners, triangles) = (_parts[index].Corners, _parts[index].Triangles);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var (a, b, c) = (corners[triangles[i]], corners[triangles[i + 1]], corners[triangles[i + 2]]);
                Take(Closest(line.From, line.To, a, b));
                Take(Closest(line.From, line.To, b, c));
                Take(Closest(line.From, line.To, c, a));
                Take((line.From, OnFace(line.From, a, b - a, c - a)));
                Take((line.To, OnFace(line.To, a, b - a, c - a)));
            }

            void Take((Vector3 OfLine, Vector3? OfSkin) pair)
            {
                if (pair.OfSkin is { } ofSkin && Vector3.Distance(pair.OfLine, ofSkin) * line.Size is var distance && distance < nearest)
                {
                    (nearest, part, onLine, onSkin) = (distance, index, pair.OfLine, ofSkin);
                }
            }
        }

        if (part < 0)
        {
            return null;
        }

        var point = Vector3.Transform(onSkin, frames[part]);
        var way = point - Vector3.Transform(onLine, frames[part]);
        return new SkinPoint(part, point, nearest > 1e-5f ? Vector3.Normalize(way) : Vector3.Normalize(to - from), nearest);
    }

    // At which share of `line` it goes through the triangle at `a` with the edges `one` and `two`, from either side; null if it does not.
    private static float? ShareAt(PartLine line, Vector3 a, Vector3 one, Vector3 two)
    {
        var along = line.To - line.From;
        var p = Vector3.Cross(along, two);
        var volume = Vector3.Dot(one, p);
        if (MathF.Abs(volume) < 1e-12f)
        {
            return null;
        }

        var toStart = line.From - a;
        var u = Vector3.Dot(toStart, p) / volume;
        var q = Vector3.Cross(toStart, one);
        var v = Vector3.Dot(along, q) / volume;
        var share = Vector3.Dot(two, q) / volume;
        return u >= 0f && v >= 0f && u + v <= 1f && share is >= 0f and <= 1f ? share : null;
    }

    // The foot of `point` on the triangle at `a` with the edges `one` and `two`; null if it is beside the triangle.
    private static Vector3? OnFace(Vector3 point, Vector3 a, Vector3 one, Vector3 two)
    {
        var normal = Vector3.Cross(one, two);
        if (normal.LengthSquared() < 1e-16f)
        {
            return null;
        }

        var foot = point - (normal * (Vector3.Dot(point - a, normal) / normal.LengthSquared()));
        var u = Vector3.Dot(Vector3.Cross(foot - a, two), normal) / normal.LengthSquared();
        var v = Vector3.Dot(Vector3.Cross(one, foot - a), normal) / normal.LengthSquared();
        return u >= 0f && v >= 0f && u + v <= 1f ? foot : null;
    }

    // The points of the stretches a-b and c-d that are nearest to each other.
    private static (Vector3 First, Vector3 Second) Closest(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var (one, two, apart) = (b - a, d - c, a - c);
        var (oneOne, twoTwo, oneTwo) = (one.LengthSquared(), two.LengthSquared(), Vector3.Dot(one, two));
        var (oneApart, twoApart) = (Vector3.Dot(one, apart), Vector3.Dot(two, apart));
        var crossing = (oneOne * twoTwo) - (oneTwo * oneTwo);
        var s = crossing > 1e-12f ? Math.Clamp(((oneTwo * twoApart) - (oneApart * twoTwo)) / crossing, 0f, 1f) : 0f;
        var t = twoTwo > 1e-12f ? Math.Clamp(((oneTwo * s) + twoApart) / twoTwo, 0f, 1f) : 0f;
        s = oneOne > 1e-12f ? Math.Clamp(((oneTwo * t) - oneApart) / oneOne, 0f, 1f) : 0f;
        return (a + (one * s), c + (two * t));
    }

    // A line of the world in the space of a part, which is drawn `Size` times as large as its file.
    private readonly record struct PartLine(Vector3 From, Vector3 To, float Size);

    private sealed class Part
    {
        private readonly Vector3 _middle;
        private readonly float _radius;

        public Part(IReadOnlyList<Vector3> corners, IReadOnlyList<ushort> triangles)
        {
            Corners = [.. corners];
            Triangles = [.. triangles];
            if (Triangles.Length > 0)
            {
                var (low, high) = (Corners.Aggregate(Vector3.Min), Corners.Aggregate(Vector3.Max));
                _middle = (low + high) / 2f;
                _radius = Corners.Max(corner => Vector3.Distance(corner, _middle));
            }
        }

        public Vector3[] Corners { get; }

        public ushort[] Triangles { get; }

        // Null: nothing to find - no triangles, or a part that is not there (BonePlacement.Absent).
        public PartLine? Line(Matrix4x4 frame, Vector3 from, Vector3 to) =>
            Triangles.Length > 0 && Matrix4x4.Invert(frame, out var back)
                ? new PartLine(Vector3.Transform(from, back), Vector3.Transform(to, back), Vector3.TransformNormal(Vector3.UnitX, frame).Length())
                : null;

        // False if no corner can be as near to `line` as `reach` (both in the space of the part).
        public bool MayBeWithin(PartLine line, float reach)
        {
            var along = line.To - line.From;
            var share = along.LengthSquared() > 0f ? Math.Clamp(Vector3.Dot(_middle - line.From, along) / along.LengthSquared(), 0f, 1f) : 0f;
            return Vector3.Distance(line.From + (along * share), _middle) <= _radius + reach;
        }
    }
}
