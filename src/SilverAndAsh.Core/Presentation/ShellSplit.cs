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

    /// <summary>The largest share of the whole surface a triangle may keep after <see cref="Prepare"/>.</summary>
    public const float FineArea = 1f / 150f;

    /// <summary>The largest share of the whole surface one group keeps - a little below a quarter, so that no fragment is most of the piece.</summary>
    public const float LargestShare = 0.245f;

    private const int MaxDepth = 6;

    // How often the points of the groups move to the middle of their triangles.
    private const int Relaxations = 6;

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
        var points = seeds.Select(triangle => centres[triangle]).ToArray();
        var weights = Enumerable.Range(0, count).Select(triangle => AreaOf(corners[triangle * 3], corners[(triangle * 3) + 1], corners[(triangle * 3) + 2])).ToArray();
        var groups = new int[count];
        for (var round = 0; round <= Relaxations; round++)
        {
            for (var triangle = 0; triangle < count; triangle++)
            {
                groups[triangle] = Nearest(centres[triangle], points);
            }

            if (round < Relaxations)
            {
                points = Centroids(centres, weights, groups, points);
            }
        }

        return Even(FillEmpty(groups, centres, points), centres, weights, points);
    }

    /// <summary>
    /// The shell as the game cuts it: every triangle larger than <see cref="FineArea"/> of the whole surface is split into four, again and
    /// again, so that no fragment can be one big flat face (a crystal facet is a single large triangle in the model). The shape stays
    /// exactly the same, only finer.
    /// </summary>
    public static IReadOnlyList<Vector3> Prepare(IReadOnlyList<Vector3> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        var limit = Area(corners) * FineArea;
        var result = new List<Vector3>(corners.Count);
        for (var triangle = 0; triangle < corners.Count / 3; triangle++)
        {
            Split(corners[triangle * 3], corners[(triangle * 3) + 1], corners[(triangle * 3) + 2], limit, 0, result);
        }

        return result;
    }

    /// <summary>The surface of the triangles (three corners each), in square metres.</summary>
    public static float Area(IReadOnlyList<Vector3> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        var sum = 0f;
        for (var triangle = 0; triangle < corners.Count / 3; triangle++)
        {
            sum += AreaOf(corners[triangle * 3], corners[(triangle * 3) + 1], corners[(triangle * 3) + 2]);
        }

        return sum;
    }

    /// <summary>The surface of each of the nine groups, in square metres.</summary>
    public static float[] GroupAreas(IReadOnlyList<Vector3> corners, IReadOnlyList<int> groups)
    {
        ArgumentNullException.ThrowIfNull(corners);
        ArgumentNullException.ThrowIfNull(groups);
        var areas = new float[ChestShatter.ShardCount];
        for (var triangle = 0; triangle < groups.Count; triangle++)
        {
            areas[groups[triangle]] += AreaOf(corners[triangle * 3], corners[(triangle * 3) + 1], corners[(triangle * 3) + 2]);
        }

        return areas;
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

    private static float AreaOf(Vector3 a, Vector3 b, Vector3 c) => Vector3.Cross(b - a, c - a).Length() / 2f;

    private static void Split(Vector3 a, Vector3 b, Vector3 c, float limit, int depth, List<Vector3> into)
    {
        if (depth >= MaxDepth || AreaOf(a, b, c) <= limit)
        {
            into.AddRange([a, b, c]);
            return;
        }

        var ab = (a + b) / 2f;
        var bc = (b + c) / 2f;
        var ca = (c + a) / 2f;
        Split(a, ab, ca, limit, depth + 1, into);
        Split(ab, b, bc, limit, depth + 1, into);
        Split(ca, bc, c, limit, depth + 1, into);
        Split(ab, bc, ca, limit, depth + 1, into);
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

    // Every group's point moves to the middle of its triangles (weighted by surface), so the groups even out; an empty group keeps its point.
    private static Vector3[] Centroids(Vector3[] centres, float[] weights, int[] groups, Vector3[] points)
    {
        var sums = new Vector3[points.Length];
        var totals = new float[points.Length];
        for (var triangle = 0; triangle < groups.Length; triangle++)
        {
            sums[groups[triangle]] += centres[triangle] * weights[triangle];
            totals[groups[triangle]] += weights[triangle];
        }

        return [.. points.Select((point, group) => totals[group] > 0f ? sums[group] / totals[group] : point)];
    }

    // A group that lost all its triangles takes the one nearest to its point from the group with the most triangles.
    private static int[] FillEmpty(int[] groups, Vector3[] centres, Vector3[] points)
    {
        for (var group = 0; group < points.Length; group++)
        {
            if (groups.Contains(group))
            {
                continue;
            }

            var biggest = Enumerable.Range(0, points.Length).MaxBy(candidate => groups.Count(taken => taken == candidate));
            var pick = Enumerable.Range(0, groups.Length).Where(triangle => groups[triangle] == biggest)
                .MinBy(triangle => Vector3.DistanceSquared(centres[triangle], points[group]));
            groups[pick] = group;
        }

        return groups;
    }

    // A tight coil like the whip's (issue #999) packs so much surface into one spot that a group holds far more than the
    // others: it hands its triangles at the border, one by one, to the neighbouring group, until it is below the limit. A
    // group never grows past the limit this way, so this ends; a cut that is below it already stays as it is. Only the
    // small triangles of a prepared shell (<see cref="Prepare"/>) are handed over.
    private static int[] Even(int[] groups, Vector3[] centres, float[] weights, Vector3[] points)
    {
        var areas = new float[points.Length];
        for (var triangle = 0; triangle < groups.Length; triangle++)
        {
            areas[groups[triangle]] += weights[triangle];
        }

        var total = areas.Sum();
        var limit = total * LargestShare;
        var fine = total * FineArea * 1.001f;
        for (var heavy = Array.IndexOf(areas, areas.Max()); areas[heavy] > limit; heavy = Array.IndexOf(areas, areas.Max()))
        {
            var (pick, into) = CheapestMove(groups, heavy, centres, weights, points, areas, limit, fine);
            if (pick < 0)
            {
                break;
            }

            groups[pick] = into;
            areas[heavy] -= weights[pick];
            areas[into] += weights[pick];
        }

        return groups;
    }

    // The small triangle of the heavy group that loses least by going to another group with room for it, or (-1, -1) if
    // none can go.
    private static (int Triangle, int Group) CheapestMove(int[] groups, int heavy, Vector3[] centres, float[] weights, Vector3[] points, float[] areas, float limit, float fine)
    {
        var best = (Triangle: -1, Group: -1);
        var bestCost = float.PositiveInfinity;
        for (var triangle = 0; triangle < groups.Length; triangle++)
        {
            if (groups[triangle] != heavy || weights[triangle] > fine)
            {
                continue;
            }

            var own = Vector3.Distance(centres[triangle], points[heavy]);
            for (var group = 0; group < points.Length; group++)
            {
                var cost = Vector3.Distance(centres[triangle], points[group]) - own;
                if (group != heavy && areas[group] + weights[triangle] <= limit && cost < bestCost)
                {
                    (best, bestCost) = ((triangle, group), cost);
                }
            }
        }

        return best;
    }

    private static int Nearest(Vector3 centre, Vector3[] points)
    {
        var best = 0;
        for (var group = 1; group < points.Length; group++)
        {
            if (Vector3.DistanceSquared(centre, points[group]) < Vector3.DistanceSquared(centre, points[best]))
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
