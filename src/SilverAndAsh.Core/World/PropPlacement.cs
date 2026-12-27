using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts a <see cref="PropSet"/> into a cell of a level (issue #1007): a cell is a zone of 2 x 2 m. A free one stands in the
/// middle and faces +Z. One that belongs to a wall turns its back to the first wall beside its cell - north, west, south,
/// east - and stands right at it, so no gap is left that a body could get stuck in; one for a corner also moves beside a
/// second wall that meets the first. Without a wall it stands like a free one - and in a corridor one cell wide a free one
/// stands at the wall, because in the middle it would leave no way past it on either side. One for a passage stands across it
/// in the middle, with the walls at its sides, and a hanging one hangs from the cell's ceiling (issue #1475).
/// </summary>
public static class PropPlacement
{
    /// <summary>How far from the wall it stands, in metres: a hair, so that no face of it lies in the wall's.</summary>
    public const float WallGap = 0.02f;

    /// <summary>The props of <paramref name="set"/> in cell (<paramref name="x"/>, <paramref name="z"/>) of <paramref name="level"/>.</summary>
    public static IEnumerable<Prop> InCell(Level level, PropSet set, int x, int z)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(set);
        var middle = level.CellCenter(x, z);
        var ceiling = level[x, z].CeilingHeight;
        if (set.Alignment == PropAlignment.Passage)
        {
            return PropsAt(set, new Vector2(middle.X, middle.Z), middle.Y, ceiling, TurnsAcross(level, x, z));
        }

        var staysInTheMiddle = set.Alignment == PropAlignment.Free
            && (!IsCorridor(level, x, z) || !set.Parts.Any(part => part.Kind.BlocksWay));
        var turns = staysInTheMiddle ? null : TurnsFromWall(level, x, z);
        var props = PropsAt(set, new Vector2(middle.X, middle.Z), middle.Y, ceiling, turns ?? 0);
        if (turns is null)
        {
            return props;
        }

        // Moved until its outline stands at the wall behind it - and, in a corner, at the one beside it.
        var outline = props.Select(prop => prop.Ground).Aggregate((a, b) => a.Around(b));
        var back = Prop.Turn(-Vector2.UnitY, turns.Value);
        var shift = ToWall(outline, middle, back);
        if (set.Alignment == PropAlignment.Corner)
        {
            var side = new[] { new Vector2(back.Y, back.X), -new Vector2(back.Y, back.X) }
                .FirstOrDefault(side => IsWall(level, x, z, side));
            shift += ToWall(outline, middle, side);
        }

        return PropsAt(set, new Vector2(middle.X, middle.Z) + shift, middle.Y, ceiling, turns.Value);
    }

    private static List<Prop> PropsAt(PropSet set, Vector2 middle, float floor, float ceiling, int turns) => set.Parts
        .Select(part => (part, at: middle + Prop.Turn(new Vector2(part.X, part.Z), turns)))
        .Select(place => new Prop(place.part.Kind, place.at.X, place.at.Y, FootOf(place.part, floor, ceiling), turns))
        .ToList();

    private static float FootOf(PropPart part, float floor, float ceiling) =>
        part.Kind.Hangs ? ceiling - part.Kind.Body.Height : floor + part.Up;

    // The quarter turns at which the walls of a passage are at the sides of a prop that faces along it.
    private static int TurnsAcross(Level level, int x, int z) =>
        IsWall(level, x, z, Vector2.UnitY) && IsWall(level, x, z, -Vector2.UnitY) ? 1 : 0;

    // The quarter turns at which a wall is behind a prop in this cell, or null without a wall beside it.
    private static int? TurnsFromWall(Level level, int x, int z)
    {
        for (var turns = 0; turns < 4; turns++)
        {
            if (IsWall(level, x, z, Prop.Turn(-Vector2.UnitY, turns)))
            {
                return turns;
            }
        }

        return null;
    }

    // Whether walls on two opposite sides leave only the width of this one cell.
    private static bool IsCorridor(Level level, int x, int z) =>
        (IsWall(level, x, z, Vector2.UnitX) && IsWall(level, x, z, -Vector2.UnitX))
        || (IsWall(level, x, z, Vector2.UnitY) && IsWall(level, x, z, -Vector2.UnitY));

    private static bool IsWall(Level level, int x, int z, Vector2 direction) =>
        level[x + (int)direction.X, z + (int)direction.Y].IsSolid;

    // How far the outline has to move in the direction (one step along an axis, or none) to stand at the cell's edge there.
    private static Vector2 ToWall(GroundBox outline, Vector3 middle, Vector2 direction)
    {
        var centre = new Vector2(middle.X, middle.Z);
        var farthest = MathF.Max(Vector2.Dot(outline.Min - centre, direction), Vector2.Dot(outline.Max - centre, direction));
        return direction * ((Level.CellSize / 2f) - WallGap - farthest);
    }
}
