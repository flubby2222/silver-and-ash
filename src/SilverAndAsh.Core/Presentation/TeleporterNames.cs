using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A teleporter's mark that needs a name (issue #1606): its middle, the width of the name with its shadow in pixels, and
/// whether it carries the arrowhead of the one the player stands on.
/// </summary>
public readonly record struct TeleporterNameRequest(Vector2 Centre, int Width, bool Arrow);

/// <summary>
/// Where the names of the teleporters stand beside their marks (issue #1606), for the travel window and the map page
/// alike. A name stays inside the area of the map, covers neither a mark nor another name, and is nearer to its own mark
/// than to any other, so it is read with that one. Each mark tries its places in a fixed order - right of the mark
/// first - and an earlier name gives way if a later one would find no room. Pure arithmetic.
/// </summary>
public static class TeleporterNames
{
    /// <summary>How far a mark reaches from its middle: the diamond in the gold corners of the chosen one.</summary>
    public const float MarkHalf = 10f;

    /// <summary>How far the arrowhead over the teleporter a player stands on reaches above its middle.</summary>
    public const float ArrowTop = 16f;

    /// <summary>Half the width of that arrowhead.</summary>
    public const float ArrowHalf = 5f;

    // Below the capitals: two rows of descenders and one of shadow.
    private const int DescendersAndShadow = 3;

    // Between a name and its mark.
    private const float Gap = 2f;

    // How much nearer to its own mark than to any other a name has to be.
    private const float Lead = 2f;

    // Places tried in all before the search gives up; three marks need a few dozen.
    private const int Budget = 20_000;

    /// <summary>
    /// The top left corner of each name (the text's <c>X</c> and <c>Top</c>, whole pixels), in the order of
    /// <paramref name="marks"/>, with capitals <paramref name="capHeight"/> high. If there is no way to give every name a
    /// place of its own (more marks than the area has room for), the names are placed one after the other: each takes its
    /// first place clear of the earlier ones, else its first place, else its first candidate pushed into the area.
    /// </summary>
    public static IReadOnlyList<Vector2> Place(IReadOnlyList<TeleporterNameRequest> marks, MenuRect area, int capHeight) =>
        Place(marks, area, capHeight, out _);

    /// <summary>
    /// The same; <paramref name="allClear"/> tells whether every name got a place of its own.
    /// </summary>
    public static IReadOnlyList<Vector2> Place(
        IReadOnlyList<TeleporterNameRequest> marks, MenuRect area, int capHeight, out bool allClear)
    {
        ArgumentNullException.ThrowIfNull(marks);
        // The room a name takes: the capitals, two rows of descenders and the shadow.
        var height = capHeight + DescendersAndShadow;
        var places = marks.Select((_, i) => Free(marks, i, area, height)).ToList();
        var chosen = new MenuRect[marks.Count];
        var budget = Budget;
        allClear = Search(places, chosen, 0, ref budget);
        if (!allClear)
        {
            for (var i = 0; i < marks.Count; i++)
            {
                chosen[i] = places[i].Count > 0
                    ? places[i].FirstOrDefault(box => !chosen.Take(i).Any(other => Overlap(box, other)), places[i][0])
                    : Inside(Candidates(marks[i], height).First(), area);
            }
        }

        return chosen.Select(box => new Vector2(box.X, box.Y)).ToList();
    }

    // The places of mark `index` that stay in the area, cover no mark and are clearly its own.
    // Those cut off by the edge come last, slid along it into the area (issue #1443).
    private static List<MenuRect> Free(IReadOnlyList<TeleporterNameRequest> marks, int index, MenuRect area, int height) =>
        Candidates(marks[index], height)
            .Concat(Candidates(marks[index], height).Select(box => Inside(box, area)))
            .Where(box => box.X >= area.X && box.Y >= area.Y && box.Right <= area.Right && box.Bottom <= area.Bottom)
            .Where(box => !marks.Any(mark => CoversMark(box, mark)))
            .Where(box => marks.Where((_, other) => other != index)
                .All(other => Distance(marks[index].Centre, box) + Lead <= Distance(other.Centre, box)))
            .ToList();

    // Right, left, below, above; then the same a little up or down; then further off.
    private static IEnumerable<MenuRect> Candidates(TeleporterNameRequest mark, int height)
    {
        var (cx, cy) = (mark.Centre.X, mark.Centre.Y);
        var width = mark.Width;
        var side = MarkHalf + Gap;
        var right = cx + side;
        var left = cx - side - width;
        var middle = cx - (width / 2f);
        var level = cy - ((height - DescendersAndShadow) / 2f);   // the capitals level with the mark
        var below = cy + MarkHalf + Gap;
        var above = cy - (mark.Arrow ? ArrowTop : MarkHalf) - Gap - height;

        yield return Box(right, level, width, height);
        yield return Box(left, level, width, height);
        yield return Box(middle, below, width, height);
        yield return Box(middle, above, width, height);
        foreach (var shift in new[] { height / 2f + 1f, -(height / 2f) - 1f })
        {
            yield return Box(right, level + shift, width, height);
            yield return Box(left, level + shift, width, height);
        }

        foreach (var x in new[] { cx - MarkHalf, cx + MarkHalf - width, right, left })
        {
            yield return Box(x, below, width, height);
            yield return Box(x, above, width, height);
        }

        foreach (var further in new[] { height + 1f, 2f * (height + 1f) })
        {
            yield return Box(middle, below + further, width, height);
            yield return Box(middle, above - further, width, height);
            yield return Box(right, level + further, width, height);
            yield return Box(right, level - further, width, height);
            yield return Box(left, level + further, width, height);
            yield return Box(left, level - further, width, height);
        }
    }

    private static bool Search(IReadOnlyList<List<MenuRect>> places, MenuRect[] chosen, int index, ref int budget)
    {
        if (index == places.Count)
        {
            return true;
        }

        foreach (var box in places[index])
        {
            if (--budget < 0)
            {
                return false;
            }

            if (chosen.Take(index).Any(other => Overlap(box, other)))
            {
                continue;
            }

            chosen[index] = box;
            if (Search(places, chosen, index + 1, ref budget))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CoversMark(MenuRect box, TeleporterNameRequest mark) =>
        Overlap(box, new MenuRect(mark.Centre.X - MarkHalf, mark.Centre.Y - MarkHalf, 2 * MarkHalf, 2 * MarkHalf))
        || (mark.Arrow && Overlap(box, new MenuRect(mark.Centre.X - ArrowHalf, mark.Centre.Y - ArrowTop, 2 * ArrowHalf, ArrowTop - MarkHalf)));

    private static MenuRect Box(float x, float y, int width, int height) => new(MathF.Round(x), MathF.Round(y), width, height);

    private static MenuRect Inside(MenuRect box, MenuRect area) => box with
    {
        X = MathF.Max(area.X, MathF.Min(box.X, area.Right - box.Width)),
        Y = MathF.Max(area.Y, MathF.Min(box.Y, area.Bottom - box.Height)),
    };

    private static bool Overlap(MenuRect a, MenuRect b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static float Distance(Vector2 point, MenuRect box) => Vector2.Distance(
        point, Vector2.Clamp(point, new Vector2(box.X, box.Y), new Vector2(box.Right, box.Bottom)));
}
