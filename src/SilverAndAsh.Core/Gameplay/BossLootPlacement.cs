using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where the pieces of Gorm's loot lie once he is dead (decision record 0007): pure geometry over the level and the
/// boss room's cells - no state, no events, no random numbers. Moved out of <see cref="GameWorld"/> (issue #696).
/// He falls onto his back and stays there (<see cref="GormCorpse"/>), so his loot lies in a row before his feet, where
/// his body never comes to lie (issue #833): the piece of equipment to his right, the blood vial in the middle
/// (<see cref="GormBalance.VialDistance"/>), the silver to his left.
/// </summary>
public static class BossLootPlacement
{
    /// <summary>
    /// The last resort for his equipment (metres behind where he stood): less than his body's radius, so never in a
    /// wall - but under his body. Only where no place next to him is free (a boss room too small).
    /// </summary>
    public const float UnderGormDistance = BodySizes.Gorm.Radius * 0.7f;

    /// <summary>The gap (metres) between a piece of Gorm's loot before his feet and the body he sinks down from.</summary>
    public const float CorpseClearance = 0.1f;

    /// <summary>
    /// How far before where he stood the piece and the silver lie, in metres: beyond his standing body (he sinks back
    /// from there, so it never falls through them), by the piece's box and <see cref="CorpseClearance"/>.
    /// </summary>
    public const float BeforeHisFeet = BodySizes.Gorm.Radius + EquipmentDrop.BoxRadius + CorpseClearance;

    /// <summary>How far the box of a piece of equipment reaches from its middle, in metres: to its corners.</summary>
    public static float EquipmentReach => EquipmentDrop.BoxRadius * MathF.Sqrt(2f);

    /// <summary>How far to his side they lie, in metres: his body's radius - clear of the vial in the middle.</summary>
    public const float ToHisSide = BodySizes.Gorm.Radius;

    /// <summary>
    /// The place <see cref="BeforeHisFeet"/> before Gorm and <see cref="ToHisSide"/> to his right
    /// (<paramref name="side"/> 1) or his left (-1), at his floor's height. Right is what a player facing as he does
    /// would call right.
    /// </summary>
    public static Vector3 BesideHisFeet(Vector3 gormPosition, Vector3 gormFacing, float side)
    {
        var right = new Vector3(-gormFacing.Z, 0f, gormFacing.X);
        return gormPosition + (gormFacing * BeforeHisFeet) + (right * (side * ToHisSide));
    }

    /// <summary>
    /// Where Gorm's piece of equipment lies: before his feet, to his right - outside the staircase's box
    /// (<see cref="OutsideTheStairs"/>), then on the first free place round him (<see cref="FreePlace"/>). If none is
    /// free it stays there, under his body, as long as that is open floor clear of columns and stairs; and if not even
    /// that, it lies <see cref="UnderGormDistance"/> behind where he stood, where his own body kept the walls away.
    /// </summary>
    public static Vector3 EquipmentPlace(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 gormPosition, Vector3 gormFacing)
    {
        var wanted = BesideHisFeet(gormPosition, gormFacing, 1f);
        var outside = OutsideTheStairs(level, bossCells, wanted, gormPosition, Vector3.Normalize(wanted - gormPosition));
        var place = FreePlace(level, bossCells, outside, EquipmentDrop.BoxRadius, EquipmentReach, gormPosition, gormFacing);
        return IsFreeFor(level, bossCells, place, EquipmentDrop.BoxRadius, gormPosition.Y)
            ? place
            : gormPosition - (gormFacing * UnderGormDistance);
    }

    /// <summary>
    /// Where Gorm's silver lies: before his feet, to his left, or on the first free place round him
    /// (<see cref="FreePlace"/>). If none is free, it lies where he stood - open floor for sure.
    /// </summary>
    public static Vector3 SilverPlace(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 gormPosition, Vector3 gormFacing)
    {
        var wanted = BesideHisFeet(gormPosition, gormFacing, -1f);
        var place = FreePlace(level, bossCells, wanted, BodySizes.Pickup.Radius, BodySizes.Pickup.Radius, gormPosition, gormFacing);
        return IsFreeFor(level, bossCells, place, BodySizes.Pickup.Radius, gormPosition.Y) ? place : gormPosition;
    }

    /// <summary>
    /// The gap (metres) between the box of Gorm's piece and the box of the staircase, when he died next to where it
    /// rises. With it, F never finds the stairs nearer than the piece for a player looking at it from outside.
    /// </summary>
    public const float StairsClearance = 0.1f;

    /// <summary>
    /// The gap (metres) between a piece of Gorm's loot and a standing column (issue #608): a piece never touches one, so
    /// a player walking round the column reaches it and F finds it.
    /// </summary>
    public const float ColumnClearance = 0.1f;

    /// <summary>
    /// Interaction picks the nearest box a player looks at, and inside the staircase's box that is the stairs (issue
    /// #338). So a piece whose box would touch the staircase's box moves out: away from the stairs' middle (along
    /// <paramref name="fromGorm"/> if it lies right on it), just far enough, and only onto the boss room's own floor at
    /// Gorm's height - every corner of its box on such a cell, so never in a wall. Where that way has no floor, the
    /// sixteen compass directions follow (every 22.5° from the level's axes, so the staircase's sides and corners are
    /// among them), the nearest to "away" first. If no direction fits (a room too small), it stays.
    /// <paramref name="bossCells"/> are the boss room's cells, or null in a level without a boss room.
    /// </summary>
    public static Vector3 OutsideTheStairs(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, Vector3 gormPosition, Vector3 fromGorm)
    {
        if (bossCells is null)
        {
            return place;
        }

        var (stairsX, stairsZ) = Stairs.CellIn(bossCells);
        var stairs = level.CellCenter(stairsX, stairsZ);
        var reach = Stairs.Radius + EquipmentDrop.BoxRadius + StairsClearance;
        if (MathF.Max(MathF.Abs(place.X - stairs.X), MathF.Abs(place.Z - stairs.Z)) >= reach)
        {
            return place;
        }

        var away = new Vector2(place.X - stairs.X, place.Z - stairs.Z);
        if (away.LengthSquared() < 1e-6f)
        {
            away = new Vector2(fromGorm.X, fromGorm.Z);
        }

        var start = MathF.Atan2(away.X, away.Y);
        var compass = Enumerable.Range(0, 16)
            .Select(step => step * MathF.PI / 8f)
            .OrderBy(angle => MathF.Abs(MathF.IEEERemainder(angle - start, MathF.Tau)))
            .ThenBy(angle => angle);
        foreach (var angle in compass.Prepend(start))
        {
            var direction = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
            var distance = reach / MathF.Max(MathF.Abs(direction.X), MathF.Abs(direction.Y));
            var candidate = new Vector3(stairs.X + (direction.X * distance), gormPosition.Y, stairs.Z + (direction.Y * distance));
            if (OnFloorOf(level, bossCells, candidate, EquipmentDrop.BoxRadius, gormPosition.Y))
            {
                return candidate;
            }
        }

        return place;
    }

    /// <summary>
    /// A piece of Gorm's loot (a square of half-width <paramref name="halfWidth"/>) must lie where it can be seen and
    /// taken: on open floor at his height, clear of every standing column and of the staircase (issue #608), and not on
    /// the floor his fallen body covers (<see cref="GormCorpse.Covers"/> with <paramref name="reach"/>, how far the
    /// piece reaches from its middle; issue #833). Where it would not, it turns
    /// round him at the same distance - the nearest directions first - to the first place that is free. If no direction
    /// is free, the piece stays where it would have lain, even in a column or under him (in generated boss rooms this
    /// never happened: review of PR #613).
    /// </summary>
    public static Vector3 FreePlace(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, float halfWidth, float reach,
        Vector3 gormPosition, Vector3 gormFacing)
    {
        bool Free(Vector3 at) =>
            !GormCorpse.Covers(gormPosition, gormFacing, at, reach)
            && IsFreeFor(level, bossCells, at, halfWidth, gormPosition.Y);

        if (Free(place))
        {
            return place;
        }

        var offset = new Vector2(place.X - gormPosition.X, place.Z - gormPosition.Z);
        var distance = offset.Length();
        if (distance < 1e-4f)
        {
            return place;
        }

        var start = MathF.Atan2(offset.X, offset.Y);
        for (var step = 1; step < 16; step++)
        {
            // +22.5°, -22.5°, +45°, ... - the nearest directions to where it should have lain first.
            var angle = start + ((step + 1) / 2 * (step % 2 == 1 ? 1 : -1) * MathF.PI / 8f);
            var candidate = new Vector3(
                gormPosition.X + (MathF.Sin(angle) * distance), place.Y, gormPosition.Z + (MathF.Cos(angle) * distance));
            if (Free(candidate))
            {
                return candidate;
            }
        }

        return place;
    }

    // True if a square of half-width halfWidth around position lies on open floor at floorHeight (in the boss room, if
    // there is one), keeps ColumnClearance from every standing column and does not reach the staircase's box.
    private static bool IsFreeFor(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 position, float halfWidth, float floorHeight)
    {
        var flat = new Vector2(position.X, position.Z);
        foreach (var column in level.Columns)
        {
            var nearest = Vector2.Clamp(column.Centre, flat - new Vector2(halfWidth), flat + new Vector2(halfWidth));
            if (Vector2.Distance(nearest, column.Centre) < Column.Radius + ColumnClearance)
            {
                return false;
            }
        }

        if (InPortalStone(level, flat, halfWidth))
        {
            return false;
        }

        if (bossCells is null)
        {
            return OnFloorOf(level, null, position, halfWidth, floorHeight);
        }

        var (stairsX, stairsZ) = Stairs.CellIn(bossCells);
        var stairs = level.CellCenter(stairsX, stairsZ);
        // A place OutsideTheStairs put exactly at that distance may come out a rounding error short of it (at 135° it
        // did, issue #833), so a thousandth of the gap is allowed for.
        var reach = Stairs.Radius + halfWidth + (StairsClearance * 0.999f);
        return MathF.Max(MathF.Abs(position.X - stairs.X), MathF.Abs(position.Z - stairs.Z)) >= reach
            && OnFloorOf(level, bossCells, position, halfWidth, floorHeight);
    }

    // True if the square of half-width halfWidth around flat reaches into the stone of a boss door's portal: loot there
    // would lie in the jamb or on the plinth (issue #627).
    private static bool InPortalStone(Level level, Vector2 flat, float halfWidth) =>
        level.Portals.Any(portal => portal.Covers(flat, halfWidth));

    // True if every corner of the square of half-width radius around position lies on an open cell whose floor is at
    // floorHeight - a cell of the room, or in a level without a boss room (roomCells null) any cell of the level.
    private static bool OnFloorOf(
        Level level, IReadOnlySet<(int X, int Z)>? roomCells, Vector3 position, float radius, float floorHeight)
    {
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var cell = Level.ToGrid(position.X + (dx * radius), position.Z + (dz * radius));
            var inside = roomCells?.Contains(cell) ?? level.IsInside(cell.X, cell.Z);
            if (!inside || level[cell.X, cell.Z].IsSolid
                || MathF.Abs(level[cell.X, cell.Z].FloorHeight - floorHeight) > 0.01f)
            {
                return false;
            }
        }

        return true;
    }
}
