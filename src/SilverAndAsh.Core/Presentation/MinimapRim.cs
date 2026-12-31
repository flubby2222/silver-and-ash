using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The rim of the minimap taken as one closed line, and the signs spread along it so that none lies on another
/// (issue #1806). Nothing is kept from picture to picture, and where a sign stands follows the true directions without a
/// jump: two signs change places only when their true directions cross.
/// </summary>
/// <remarks>
/// The line is measured in the larger of the two axes, on the cut sides too: two points that far apart along it (and no
/// further than one cut side) lie that far apart across or down, so signs of that width do not overlap, corners included.
/// </remarks>
internal sealed class MinimapRim
{
    // Two true directions closer than this (radians) count as one: the signs then keep the order of the data, else the
    // last bit of a number would swap two that lie in a line with the player from picture to picture.
    private const double OneDirection = 1e-6;

    private readonly float _diagonal;
    private readonly Vector2[] _corners;

    /// <summary>
    /// The edge of the octagon whose straight sides are <paramref name="half"/> from the middle and whose cut sides hold
    /// |x| + |y| = <paramref name="diagonal"/> (see <see cref="MinimapLayout.Inside"/>). In a window too small to leave
    /// room there is no line: nothing is spread and every point of it is the middle.
    /// </summary>
    public MinimapRim(float half, float diagonal)
    {
        _diagonal = diagonal > 0f ? diagonal : 0f;

        // Where the cut sides lie inside the straight ones, only they are left: a square on its corner.
        var h = MathF.Min(half > 0f ? half : 0f, _diagonal);
        var cut = _diagonal - h;
        _corners =
        [
            new(h, -cut), new(h, cut), new(cut, h), new(-cut, h),
            new(-h, cut), new(-h, -cut), new(-cut, -h), new(cut, -h),
        ];
    }

    /// <summary>One sign that wants a place on the line.</summary>
    /// <param name="Direction">Its true direction from the player in the level, radians.</param>
    /// <param name="Along">Where it would stand alone, see <see cref="Along"/>.</param>
    /// <param name="Width">The room it takes along the line.</param>
    /// <param name="Weight">How firmly it holds its place against the others.</param>
    /// <param name="Stays">
    /// A thing that is drawn in its place anyway: the signs make way for it, two such things not for each other.
    /// </param>
    public readonly record struct Item(double Direction, float Along, float Width, float Weight, bool Stays);

    private float Length => 4f * _diagonal;

    /// <summary>How far along the line <paramref name="onRim"/>, a point of the octagon's edge, lies.</summary>
    public float Along(Vector2 onRim)
    {
        var (start, along, nearest) = (0f, 0f, float.MaxValue);
        for (var i = 0; i < _corners.Length; i++)
        {
            var (from, to) = (_corners[i], _corners[(i + 1) % _corners.Length]);
            var side = to - from;
            var share = Math.Clamp(Vector2.Dot(onRim - from, side) / MathF.Max(side.LengthSquared(), 1e-9f), 0f, 1f);
            var distance = Vector2.DistanceSquared(onRim, from + (side * share));
            if (distance < nearest)
            {
                (nearest, along) = (distance, start + (share * Size(side)));
            }

            start += Size(side);
        }

        return along;
    }

    /// <summary>The point of the edge <paramref name="along"/> the line.</summary>
    public Vector2 At(float along)
    {
        if (Length <= 0f)
        {
            return Vector2.Zero;
        }

        var rest = Wrap(along, Length);
        for (var i = 0; i < _corners.Length; i++)
        {
            var (from, to) = (_corners[i], _corners[(i + 1) % _corners.Length]);
            var length = Size(to - from);
            if (rest <= length)
            {
                return Vector2.Lerp(from, to, length > 0f ? rest / length : 0f);
            }

            rest -= length;
        }

        return _corners[0];
    }

    /// <summary>
    /// Where the <paramref name="items"/> stand: in the order of their true directions, neighbours at least half their two
    /// widths apart, and all together as little as that allows from where each would stand alone (least squares, by
    /// weight). Signs that touch so share their places around the middle of their true ones. Where more of them are than
    /// the line holds, all move closer by the same measure.
    /// </summary>
    public float[] Spread(IReadOnlyList<Item> items)
    {
        var places = new float[items.Count];
        if (items.Count == 0 || Length <= 0f)
        {
            return places;
        }

        var order = InOrder(items);

        // The share of the room they want that there is, once around the line.
        double wanted = Gap(items[order[^1]], items[order[0]]);
        for (var k = 1; k < order.Length; k++)
        {
            wanted += Gap(items[order[k - 1]], items[order[k]]);
        }

        var room = wanted > Length ? Length / wanted : 1d;

        // The room the order demands before each one; without it, what is left only has to rise along the line.
        var taken = new double[order.Length];
        var alone = new double[order.Length];
        alone[0] = items[order[0]].Along;
        for (var k = 1; k < order.Length; k++)
        {
            var (before, item) = (items[order[k - 1]], items[order[k]]);
            var slack = Length / 16f;
            taken[k] = taken[k - 1] + (Gap(before, item) * room);
            alone[k] = alone[k - 1] + Wrap(item.Along - before.Along + slack, Length) - slack;
        }

        // Pool the neighbours that are in each other's way (isotonic regression).
        var pools = new List<(double Weight, double Sum, int Count)>(order.Length);
        for (var k = 0; k < order.Length; k++)
        {
            double weight = items[order[k]].Weight;
            var pool = (Weight: weight, Sum: weight * (alone[k] - taken[k]), Count: 1);
            while (pools.Count > 0 && pools[^1].Sum / pools[^1].Weight >= pool.Sum / pool.Weight)
            {
                var last = pools[^1];
                pools.RemoveAt(pools.Count - 1);
                pool = (pool.Weight + last.Weight, pool.Sum + last.Sum, pool.Count + last.Count);
            }

            pools.Add(pool);
        }

        var next = 0;
        foreach (var (weight, sum, count) in pools)
        {
            for (var k = 0; k < count; k++, next++)
            {
                places[order[next]] = (float)((sum / weight) + taken[next]);
            }
        }

        return places;
    }

    // The indices of the items around the player, begun after the widest gap between two true directions: no two signs
    // there are near enough to meet across it.
    private static int[] InOrder(IReadOnlyList<Item> items)
    {
        var sorted = items.Select(item => item.Direction).Order().ToArray();
        var (first, widest) = (sorted[0], sorted[0] + Math.Tau - sorted[^1]);
        for (var k = 1; k < sorted.Length; k++)
        {
            if (sorted[k] - sorted[k - 1] > widest)
            {
                (first, widest) = (sorted[k], sorted[k] - sorted[k - 1]);
            }
        }

        var turned = items.Select(item => (item.Direction - first + OneDirection + Math.Tau) % Math.Tau).ToArray();
        var order = Enumerable.Range(0, items.Count).ToArray();

        // By insertion: "one direction" is no order a library sort could be given.
        for (var i = 1; i < order.Length; i++)
        {
            for (var j = i; j > 0 && turned[order[j]] < turned[order[j - 1]] - OneDirection; j--)
            {
                (order[j], order[j - 1]) = (order[j - 1], order[j]);
            }
        }

        return order;
    }

    // How far apart two neighbours stand at least.
    private static float Gap(Item before, Item item) =>
        before.Stays && item.Stays ? 0f : (before.Width + item.Width) / 2f;

    private static float Size(Vector2 side) => MathF.Max(MathF.Abs(side.X), MathF.Abs(side.Y));

    private static float Wrap(float value, float length)
    {
        var rest = value % length;
        return rest < 0f ? rest + length : rest;
    }
}
