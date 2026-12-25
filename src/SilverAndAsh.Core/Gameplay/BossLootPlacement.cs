using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where the pieces of Gorm's loot lie once he is dead (decision record 0007): pure geometry over the level and the
/// boss room's cells - no state, no events, no random numbers. Moved out of <see cref="GameWorld"/> (issue #696).
/// He pitches forward onto his face and stays there (<see cref="GormCorpse"/>), so his loot lies round where his feet
/// stood, where his body never comes to lie (issues #833, #1530): the piece of equipment to his right, the silver to his
/// left, far enough to be seen past his outstretched arms; the blood vial behind the silver
/// (<see cref="GormBalance.VialDistance"/>), a second piece behind the first. All get their places together
/// (<see cref="Places"/>), by one rule for what a free place is.
/// </summary>
public static class BossLootPlacement
{
    /// <summary>
    /// The last resort for his equipment (metres behind where he stood): less than his body's radius, so never in a
    /// wall. Only where no place round him is free (a boss room too small).
    /// </summary>
    public const float UnderGormDistance = BodySizes.Gorm.Radius * 0.7f;

    /// <summary>How far the box of a piece of equipment reaches from its middle, in metres: to its corners.</summary>
    public static float EquipmentReach => EquipmentDrop.BoxRadius * MathF.Sqrt(2f);

    /// <summary>
    /// How far to the sides of where he stood the loot lies, in metres. Beyond his standing body, so he never drops
    /// through it, and beyond the floor his fallen body covers (issue #1530).
    /// </summary>
    public const float ToHisSide = 3.25f;

    /// <summary>
    /// How much farther out than <see cref="ToHisSide"/> the piece of equipment lies where there is floor for it: on
    /// his right his arm and hook lie, and would hide the flat piece from a player before the body (issue #1530,
    /// measured on the model).
    /// </summary>
    public const float ClearOfHisArm = 0.25f;

    /// <summary>
    /// The gap (metres) between the box of a piece of Gorm's loot and the box of the staircase, when he died next to
    /// where it rises. With it, F never finds the stairs nearer than the piece for a player looking at it from outside.
    /// </summary>
    public const float StairsClearance = 0.1f;

    /// <summary>
    /// The gap (metres) between a piece of Gorm's loot and a standing column (issue #608) or any other solid figures walk
    /// round (<see cref="ILevelSolid.WayRound"/>): a piece never touches one, so a player walking round it reaches the
    /// piece and F finds it.
    /// </summary>
    public const float ColumnClearance = 0.1f;

    /// <summary>The gap (metres) between two pieces of Gorm's loot: none lies on another or hides it.</summary>
    public const float PieceClearance = 0.05f;

    /// <summary>How much farther from Gorm each next round of the search for a free place lies, in metres.</summary>
    public const float RingStep = 0.5f;

    /// <summary>How many rounds farther out than the wanted distance the search goes before it gives up.</summary>
    public const int FartherRings = 6;

    /// <summary>Where the three pieces of Gorm's loot lie (<see cref="Places"/>).</summary>
    public readonly record struct GormLootPlaces(Vector3 Equipment, Vector3 Vial, Vector3 Silver, Vector3 SecondEquipment);

    /// <summary>A piece of loot that has its place already: the next ones keep clear of it.</summary>
    public readonly record struct LyingPiece(Vector3 Position, float HalfWidth);

    /// <summary>
    /// The place <see cref="ToHisSide"/> beside where Gorm's feet stood, to his right
    /// (<paramref name="side"/> 1) or his left (-1), at his floor's height. Right is what a player facing as he does
    /// would call right.
    /// </summary>
    public static Vector3 BesideHisFeet(Vector3 gormPosition, Vector3 gormFacing, float side)
    {
        var right = new Vector3(-gormFacing.Z, 0f, gormFacing.X);
        return gormPosition + (right * (side * ToHisSide));
    }

    /// <summary>Where the blood vial is wanted: <paramref name="vialDistance"/> behind the silver.</summary>
    public static Vector3 BehindTheSilver(Vector3 gormPosition, Vector3 gormFacing, float vialDistance) =>
        BesideHisFeet(gormPosition, gormFacing, -1f) - (gormFacing * vialDistance);

    /// <summary>
    /// The places of all three pieces, given out together so none lies on another: first the piece of equipment (beside
    /// his feet, to his right), then the vial (<paramref name="vialDistance"/> behind the silver), then the silver
    /// (beside his feet, to his left). Each takes the first free place of its own search (<see cref="FreePlace"/>), and a place is
    /// free only if no piece placed before lies there. The last resorts, where a search finds nothing (a boss room too
    /// small): within his body's radius, where his own body kept the walls away - the piece
    /// <see cref="UnderGormDistance"/> behind where he stood, the vial as far before it (under him), the silver right
    /// on it. <paramref name="slide"/>: how far his body lies from where he stood (<see cref="Gorm.CorpseSlide"/>);
    /// without it, it is worked out from <paramref name="level"/>.
    /// </summary>
    public static GormLootPlaces Places(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 gormPosition, Vector3 gormFacing, float vialDistance,
        Vector3? slide = null)
    {
        var equipment = BesideHisFeetClearOfTheArm(level, bossCells, gormPosition, gormFacing);
        (Vector3 Wanted, float HalfWidth, float Reach, Vector3 LastResort)[] pieces =
        [
            (equipment, EquipmentDrop.BoxRadius, EquipmentReach, gormPosition - (gormFacing * UnderGormDistance)),
            (BehindTheSilver(gormPosition, gormFacing, vialDistance), BodySizes.Pickup.Radius, BodySizes.Pickup.Radius, gormPosition + (gormFacing * UnderGormDistance)),
            (BesideHisFeet(gormPosition, gormFacing, -1f), BodySizes.Pickup.Radius, BodySizes.Pickup.Radius, gormPosition),
            // Issue #1042: the second piece of equipment, only used if Gorm must give both kinds; it never moves the others.
            (equipment - (gormFacing * ((2f * EquipmentReach) + PieceClearance)), EquipmentDrop.BoxRadius, EquipmentReach, gormPosition - (gormFacing * UnderGormDistance * 0.5f)),
        ];
        var lies = gormPosition + (slide ?? GormCorpse.Slide(level, bossCells, gormPosition, gormFacing));
        var lying = new List<LyingPiece>();
        foreach (var (wanted, halfWidth, reach, lastResort) in pieces)
        {
            var place = FirstFree(level, bossCells, wanted, halfWidth, reach, gormPosition, lies, gormFacing, lying) ?? lastResort;
            lying.Add(new LyingPiece(place, halfWidth));
        }

        return new GormLootPlaces(lying[0].Position, lying[1].Position, lying[2].Position, lying[3].Position);
    }

    // Where the equipment is wanted: ClearOfHisArm farther out than beside his feet, if there is floor both there and
    // beside his feet; else beside his feet, from where its search goes round him.
    private static Vector3 BesideHisFeetClearOfTheArm(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 gormPosition, Vector3 gormFacing)
    {
        var beside = BesideHisFeet(gormPosition, gormFacing, 1f);
        var farther = beside + (Vector3.Normalize(beside - gormPosition) * ClearOfHisArm);
        return IsFreeFor(level, bossCells, beside, EquipmentDrop.BoxRadius, gormPosition.Y)
            && IsFreeFor(level, bossCells, farther, EquipmentDrop.BoxRadius, gormPosition.Y)
            ? farther
            : beside;
    }

    /// <summary>
    /// A piece of Gorm's loot (a square of half-width <paramref name="halfWidth"/>) must lie where it can be seen and
    /// taken: on open floor at his height, clear of every standing column and of the staircase (issue #608), not on
    /// the floor his fallen body covers (<see cref="GormCorpse.Covers"/> with <paramref name="reach"/>, how far the
    /// piece reaches from its middle; issue #833) and not on a piece that lies already (<paramref name="lying"/>).
    /// Where <paramref name="place"/> is no such place, the piece takes the first of <see cref="Candidates"/> that is.
    /// If none is, it stays where it would have lain; <see cref="Places"/> takes a last resort instead.
    /// </summary>
    public static Vector3 FreePlace(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, float halfWidth, float reach,
        Vector3 gormPosition, Vector3 gormFacing, IReadOnlyList<LyingPiece>? lying = null) =>
        FirstFree(
            level, bossCells, place, halfWidth, reach, gormPosition,
            gormPosition + GormCorpse.Slide(level, bossCells, gormPosition, gormFacing), gormFacing, lying ?? []) ?? place;

    // The first of the candidates for place that is free, or null if none is. lies: where his body comes to lie.
    private static Vector3? FirstFree(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, float halfWidth, float reach,
        Vector3 gormPosition, Vector3 lies, Vector3 gormFacing, IReadOnlyList<LyingPiece> lying)
    {
        foreach (var candidate in Candidates(level, bossCells, place, halfWidth, gormPosition))
        {
            if (!GormCorpse.Covers(lies, gormFacing, candidate, reach)
                && ClearOf(lying, candidate, halfWidth)
                && IsFreeFor(level, bossCells, candidate, halfWidth, gormPosition.Y))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Where a piece may lie, the best place first: where it is wanted; if that touches the staircase's box, the places
    /// at the box's edge (<see cref="AtTheStairsEdge"/>); then round Gorm at the wanted distance, and round him again
    /// <see cref="RingStep"/> farther out each time (<see cref="FartherRings"/> times) - in every round the sixteen
    /// directions from him, the nearest to the wanted one first. So next to the staircase or before a wall a piece
    /// that finds no place near him lies farther from him, not under him.
    /// </summary>
    public static IEnumerable<Vector3> Candidates(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, float halfWidth, Vector3 gormPosition)
    {
        yield return place;
        foreach (var candidate in AtTheStairsEdge(level, bossCells, place, halfWidth, gormPosition))
        {
            yield return candidate;
        }

        var offset = new Vector2(place.X - gormPosition.X, place.Z - gormPosition.Z);
        var wanted = offset.Length();
        if (wanted < 1e-4f)
        {
            yield break;
        }

        var start = MathF.Atan2(offset.X, offset.Y);
        for (var ring = 0; ring <= FartherRings; ring++)
        {
            var distance = wanted + (ring * RingStep);
            for (var step = ring == 0 ? 1 : 0; step < 16; step++)
            {
                // +22.5°, -22.5°, +45°, ... - the nearest directions to where it should have lain first.
                var angle = start + ((step + 1) / 2 * (step % 2 == 1 ? 1 : -1) * MathF.PI / 8f);
                yield return new Vector3(
                    gormPosition.X + (MathF.Sin(angle) * distance), place.Y, gormPosition.Z + (MathF.Cos(angle) * distance));
            }
        }
    }

    /// <summary>
    /// Interaction picks the nearest box a player looks at, and inside the staircase's box that is the stairs (issue
    /// #338). So for a piece whose box would touch the staircase's box, the places just outside it
    /// (<see cref="StairsClearance"/> away): first away from the stairs' middle (away from Gorm if it lies right on
    /// it), then the sixteen compass directions (every 22.5° from the level's axes, so the staircase's sides and
    /// corners are among them), the nearest to "away" first. None for a place clear of the staircase, or in a level
    /// without a boss room (<paramref name="bossCells"/> null).
    /// </summary>
    public static IEnumerable<Vector3> AtTheStairsEdge(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 place, float halfWidth, Vector3 gormPosition)
    {
        if (bossCells is null)
        {
            yield break;
        }

        var (stairsX, stairsZ) = Stairs.CellIn(bossCells);
        var stairs = level.CellCenter(stairsX, stairsZ);
        var reach = Stairs.Radius + halfWidth + StairsClearance;
        if (MathF.Max(MathF.Abs(place.X - stairs.X), MathF.Abs(place.Z - stairs.Z)) >= reach)
        {
            yield break;
        }

        var away = new Vector2(place.X - stairs.X, place.Z - stairs.Z);
        if (away.LengthSquared() < 1e-6f)
        {
            away = new Vector2(place.X - gormPosition.X, place.Z - gormPosition.Z);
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
            yield return new Vector3(stairs.X + (direction.X * distance), gormPosition.Y, stairs.Z + (direction.Y * distance));
        }
    }

    // True if a piece of half-width halfWidth at position keeps PieceClearance from every piece that lies already.
    private static bool ClearOf(IReadOnlyList<LyingPiece> lying, Vector3 position, float halfWidth)
    {
        foreach (var piece in lying)
        {
            if (Vector3.Distance(piece.Position, position) < piece.HalfWidth + halfWidth + PieceClearance)
            {
                return false;
            }
        }

        return true;
    }

    // True if a square of half-width halfWidth around position lies on open floor at floorHeight (in the boss room, if
    // there is one), clear of every solid of the level, and keeps StairsClearance from the staircase's box.
    private static bool IsFreeFor(
        Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 position, float halfWidth, float floorHeight)
    {
        var flat = new Vector2(position.X, position.Z);
        if (TouchesSolid(level, flat, halfWidth))
        {
            return false;
        }

        if (bossCells is null)
        {
            return OnFloorOf(level, null, position, halfWidth, floorHeight);
        }

        var (stairsX, stairsZ) = Stairs.CellIn(bossCells);
        var stairs = level.CellCenter(stairsX, stairsZ);
        // A place AtTheStairsEdge put exactly at that distance may come out a rounding error short of it (at 135° it
        // did, issue #833), so a thousandth of the gap is allowed for.
        var reach = Stairs.Radius + halfWidth + (StairsClearance * 0.999f);
        return MathF.Max(MathF.Abs(position.X - stairs.X), MathF.Abs(position.Z - stairs.Z)) >= reach
            && OnFloorOf(level, bossCells, position, halfWidth, floorHeight);
    }

    // True if the square of half-width halfWidth around flat reaches into a solid of the level, or lies closer than
    // ColumnClearance to one that figures walk round. The stone of a boss portal is like a wall: loot may touch it, but
    // not lie in the jamb or in the buttress (issue #627).
    internal static bool TouchesSolid(Level level, Vector2 flat, float halfWidth)
    {
        foreach (var solid in level.Solids)
        {
            if (solid.Covers(flat, halfWidth, solid.WayRound is null ? 0f : ColumnClearance))
            {
                return true;
            }
        }

        return false;
    }

    // True if every corner of the square of half-width radius around position lies on an open cell whose floor is at
    // floorHeight - a cell of the room, or in a level without a boss room (roomCells null) any cell of the level.
    internal static bool OnFloorOf(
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
