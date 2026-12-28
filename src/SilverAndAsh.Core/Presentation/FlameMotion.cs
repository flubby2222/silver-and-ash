using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How modelled flames move (issue #1585): each flame of a model takes the poses of a candle flame
/// (<see cref="CandleFlame"/>, accepted trial piece #1419) by being stretched and bent over its foot. The strengths are
/// read off the painted poses of that piece: how many texels taller, wider or further aside each one is.
/// </summary>
public static class FlameMotion
{
    // Pose -> how tall and how wide against the flame at rest, and how far the tip moves aside for each metre of height.
    private static readonly (CandlePose Pose, float Height, float Width, float Lean)[] Shapes =
    [
        (CandlePose.Rest, 1f, 1f, 0f),
        (CandlePose.High, 1.1f, 0.95f, 0f),
        (CandlePose.Wide, 0.9f, 1.15f, 0f),
        (CandlePose.Left, 1f, 1f, -0.11f),
        (CandlePose.Right, 1f, 1f, 0.11f),
        (CandlePose.Draft, 0.95f, 1f, 0.24f),
    ];

    /// <summary>
    /// Moves the corners of flame <paramref name="flame"/> of a model, standing on <paramref name="foot"/>, into its pose at
    /// <paramref name="tick"/> - in the space of the model. The foot never moves.
    /// </summary>
    /// <param name="flame">The number of the flame in its model; the fourth runs with the first.</param>
    /// <param name="foot">The point it burns on.</param>
    /// <param name="tick">The tick of the world.</param>
    /// <param name="seed">The number of the model: every one runs the loop from its own point.</param>
    public static Matrix4x4 At(int flame, Vector3 foot, long tick, int seed)
    {
        var pose = CandleFlame.PoseAt(flame % CandleFlame.PerStand, LightFlicker.CandleTick(tick, seed));
        var (_, height, width, lean) = Shapes[(int)pose];
        var shape = new Matrix4x4(
            width, 0f, 0f, 0f,
            lean, height, 0f, 0f,
            0f, 0f, width, 0f,
            0f, 0f, 0f, 1f);
        return Matrix4x4.CreateTranslation(-foot) * shape * Matrix4x4.CreateTranslation(foot);
    }

    /// <summary>
    /// The single flames of a mesh that holds several: which triangles (their first index in <paramref name="indices"/>)
    /// hang together by corners in the same place, and the foot of each - the middle of its lowest corners.
    /// </summary>
    public static IReadOnlyList<(Vector3 Foot, IReadOnlyList<int> Triangles)> Split(
        IReadOnlyList<Vector3> positions, IReadOnlyList<ushort> indices)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(indices);

        // Corners in the same place count as one: a model has one for each side of a hard edge.
        var places = new Dictionary<(int X, int Y, int Z), int>();
        var place = positions.Select(at => (X: Texel(at.X), Y: Texel(at.Y), Z: Texel(at.Z)))
            .Select(key => places.TryGetValue(key, out var known) ? known : places[key] = places.Count).ToArray();
        var parent = Enumerable.Range(0, places.Count).ToArray();
        for (var t = 0; t < indices.Count; t += 3)
        {
            parent[Root(place[indices[t + 1]])] = Root(place[indices[t]]);
            parent[Root(place[indices[t + 2]])] = Root(place[indices[t]]);
        }

        return Enumerable.Range(0, indices.Count / 3).Select(t => t * 3)
            .GroupBy(t => Root(place[indices[t]]))
            .Select(flame => (FootOf(flame), (IReadOnlyList<int>)[.. flame]))
            .ToList();

        int Root(int at)
        {
            while (parent[at] != at)
            {
                at = parent[at];
            }

            return at;
        }

        Vector3 FootOf(IEnumerable<int> triangles)
        {
            // A hard edge has its corners twice; the foot counts each place once.
            var corners = triangles.SelectMany(t => new[] { indices[t], indices[t + 1], indices[t + 2] })
                .DistinctBy(corner => place[corner])
                .Select(corner => positions[corner]).ToList();
            var lowest = corners.Min(corner => corner.Y);
            var feet = corners.Where(corner => corner.Y <= lowest + 0.001f).ToList();
            return feet.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / feet.Count;
        }

        static int Texel(float metres) => (int)MathF.Round(metres * 10_000f);
    }
}
