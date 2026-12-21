using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>An edge of a split shell: the two ends and the groups on its two sides (<see cref="GroupB"/> is -1 where the shell is open).</summary>
public readonly record struct ShellEdge(Vector3 From, Vector3 To, int GroupA, int GroupB);

/// <summary>
/// The black shell of a piece found for the first time, cut into nine fragments (issue #1312, round 3): the triangles of the
/// piece's model are sorted into <see cref="ChestShatter.ShardCount"/> groups by where they lie, so the fragments together are
/// exactly the silhouette of the piece. Every function is pure (the same arguments give the same result); the game works it
/// out once per model, not per picture.
/// </summary>
public static class ShellSplit
{
    // Corners closer than this (in metres) count as one corner when edges are matched.
    private const float Weld = 0.0001f;

    /// <summary>
    /// The group (0 to 8) of every triangle. <paramref name="corners"/> holds three corners per triangle. The nine seeds are triangle
    /// centres as far apart as they can be (the first one chosen by <paramref name="seed"/>), every triangle goes to the nearest
    /// seed (a Voronoi cut of the model's box), so every group has at least its own seed triangle.
    /// </summary>
    public static int[] Assign(IReadOnlyList<Vector3> corners, int seed)
    {
        ArgumentNullException.ThrowIfNull(corners);
        var count = corners.Count / 3;
        if (corners.Count % 3 != 0 || count < ChestShatter.ShardCount)
        {
            throw new ArgumentException($"A shell needs at least {ChestShatter.ShardCount} triangles (three corners each).", nameof(corners));
        }

        var centres = new Vector3[count];
        for (var triangle = 0; triangle < count; triangle++)
        {
            centres[triangle] = (corners[triangle * 3] + corners[(triangle * 3) + 1] + corners[(triangle * 3) + 2]) / 3f;
        }

        var seeds = FarthestSeeds(centres, seed);
        var groups = new int[count];
        for (var triangle = 0; triangle < count; triangle++)
        {
            groups[triangle] = Nearest(centres[triangle], centres, seeds);
        }

        for (var group = 0; group < seeds.Length; group++)
        {
            groups[seeds[group]] = group;
        }

        return groups;
    }

    /// <summary>
    /// The edges where the groups meet or the shell is open - the borders of the fragments. An edge inside one group is not listed.
    /// <paramref name="corners"/> and <paramref name="groups"/> as for <see cref="Assign"/>.
    /// </summary>
    public static IReadOnlyList<ShellEdge> Edges(IReadOnlyList<Vector3> corners, IReadOnlyList<int> groups)
    {
        ArgumentNullException.ThrowIfNull(corners);
        ArgumentNullException.ThrowIfNull(groups);
        var seen = new Dictionary<(long, long, long, long, long, long), int>();
        var edges = new List<(Vector3 From, Vector3 To, List<int> Groups)>();
        for (var triangle = 0; triangle < corners.Count / 3; triangle++)
        {
            for (var side = 0; side < 3; side++)
            {
                var from = corners[(triangle * 3) + side];
                var to = corners[(triangle * 3) + ((side + 1) % 3)];
                if (Vector3.DistanceSquared(from, to) < Weld * Weld)
                {
                    continue;
                }

                var key = KeyOf(from, to);
                if (!seen.TryGetValue(key, out var slot))
                {
                    slot = edges.Count;
                    seen[key] = slot;
                    edges.Add((from, to, []));
                }

                edges[slot].Groups.Add(groups[triangle]);
            }
        }

        var borders = new List<ShellEdge>();
        foreach (var (from, to, around) in edges)
        {
            var first = around[0];
            var other = around.FirstOrDefault(group => group != first, -1);
            if (around.Count == 1 || other >= 0)
            {
                borders.Add(new ShellEdge(from, to, first, around.Count == 1 ? -1 : other));
            }
        }

        return borders;
    }

    /// <summary>
    /// The triangles (three corners each) of a box of <paramref name="size"/> centred at the origin, every face cut into
    /// <paramref name="cells"/> x <paramref name="cells"/> squares: the shell of a piece that has no model, so that it too breaks into nine.
    /// </summary>
    public static IReadOnlyList<Vector3> BoxCorners(Vector3 size, int cells)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 1);
        var result = new List<Vector3>();
        var half = size / 2f;
        (Vector3 Normal, Vector3 U, Vector3 V)[] faces =
        [
            (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX), (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
            (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX),
        ];
        foreach (var (normal, u, v) in faces)
        {
            Vector3 At(int i, int j) => (normal * half) + (u * half * ((2f * i / cells) - 1f)) + (v * half * ((2f * j / cells) - 1f));
            for (var i = 0; i < cells; i++)
            {
                for (var j = 0; j < cells; j++)
                {
                    result.AddRange([At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j), At(i + 1, j + 1), At(i, j + 1)]);
                }
            }
        }

        return result;
    }

    private static int[] FarthestSeeds(Vector3[] centres, int seed)
    {
        var seeds = new List<int> { Math.Min((int)(ChestReveal.Hash(0, seed) * centres.Length), centres.Length - 1) };
        var nearest = centres.Select(centre => Vector3.DistanceSquared(centre, centres[seeds[0]])).ToArray();
        while (seeds.Count < ChestShatter.ShardCount)
        {
            var best = -1;
            for (var triangle = 0; triangle < centres.Length; triangle++)
            {
                if (!seeds.Contains(triangle) && (best < 0 || nearest[triangle] > nearest[best]))
                {
                    best = triangle;
                }
            }

            seeds.Add(best);
            for (var triangle = 0; triangle < centres.Length; triangle++)
            {
                nearest[triangle] = Math.Min(nearest[triangle], Vector3.DistanceSquared(centres[triangle], centres[best]));
            }
        }

        return [.. seeds];
    }

    private static int Nearest(Vector3 centre, Vector3[] centres, int[] seeds)
    {
        var best = 0;
        for (var group = 1; group < seeds.Length; group++)
        {
            if (Vector3.DistanceSquared(centre, centres[seeds[group]]) < Vector3.DistanceSquared(centre, centres[seeds[best]]))
            {
                best = group;
            }
        }

        return best;
    }

    private static (long, long, long, long, long, long) KeyOf(Vector3 from, Vector3 to)
    {
        var a = Quantise(from);
        var b = Quantise(to);
        return a.CompareTo(b) <= 0 ? (a.Item1, a.Item2, a.Item3, b.Item1, b.Item2, b.Item3) : (b.Item1, b.Item2, b.Item3, a.Item1, a.Item2, a.Item3);
    }

    private static (long, long, long) Quantise(Vector3 corner) =>
        ((long)MathF.Round(corner.X / Weld), (long)MathF.Round(corner.Y / Weld), (long)MathF.Round(corner.Z / Weld));
}
