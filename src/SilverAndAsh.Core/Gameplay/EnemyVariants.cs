using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The rules for the stronger variants of the enemy kinds (issue #336): how likely one is on a level, and what a
/// variant's figures are. The values come from <see cref="VariantBalance"/> (balance.json, section "variants"); this
/// class holds no state. A new kind with a variant needs one more property in <see cref="VariantsBalance"/> and one
/// <see cref="Roll"/> in the world. To fall under the limit of a room as well it has to join <c>RollGhouls</c> and
/// <c>GhoulsByRoom</c>, which know ghouls only.
/// <para>
/// A room holds at most <see cref="DifficultyBalance.MaxElitesPerRoom"/> elite enemies (issue #1812). The set ones - the
/// crossbow skeletons and the crypt warden, placed with the level - count first and stay. A ghoul is only rolled, so
/// only ghouls step back: of those rolled as the variant in one room, the ones with the lowest draws stay strong, the
/// others are ordinary ghouls. The draw alone decides, so neither the place nor the order of the ghouls counts. The
/// ghouls a warden calls are never the variant. Outside of a room (hand-made levels) there is no limit.
/// </para>
/// </summary>
public static class EnemyVariants
{
    /// <summary>
    /// The chance that an enemy of this kind is the variant in a room <paramref name="distance"/> rooms from the start
    /// room (<c>PlacedRoom.DistanceFromStart</c>): 0 nearer than <see cref="VariantBalance.MinDistance"/>, then
    /// <see cref="VariantBalance.Chance"/> plus <see cref="VariantBalance.ChancePerStep"/> for every room further away,
    /// at most <see cref="VariantBalance.MaxChance"/>.
    /// </summary>
    public static float ChanceAt(VariantBalance variant, int distance)
    {
        ArgumentNullException.ThrowIfNull(variant);
        if (distance < variant.MinDistance)
        {
            return 0f;
        }

        return Math.Min(variant.MaxChance, variant.Chance + (variant.ChancePerStep * (distance - variant.MinDistance)));
    }

    /// <summary>
    /// Decides for one enemy whether it is the variant: draws exactly one number from <paramref name="random"/> (also
    /// where the chance is 0, so the draws never depend on the distance) and compares it with <see cref="ChanceAt"/>.
    /// <paramref name="draw"/> is that number, for the limit of a room.
    /// </summary>
    public static bool Roll(VariantBalance variant, int distance, Random random, out double draw)
    {
        ArgumentNullException.ThrowIfNull(random);
        draw = random.NextDouble();
        return draw < ChanceAt(variant, distance);
    }

    /// <summary>
    /// Which ghouls of <paramref name="level"/> are the variant, in the order of <see cref="Level.GhoulPositions"/>: one
    /// <see cref="Roll"/> each from <paramref name="random"/>, then the limit of every room (<see cref="GhoulsByRoom"/>).
    /// </summary>
    internal static bool[] RollGhouls(Level level, IReadOnlyList<PlacedRoom> rooms, Balance balance, Random random)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(balance);
        var positions = level.GhoulPositions;
        var draws = new double[positions.Count];
        var strong = new bool[positions.Count];
        for (var index = 0; index < positions.Count; index++)
        {
            var distance = DistanceOf(Level.ToGrid(positions[index].X, positions[index].Z), rooms);
            strong[index] = Roll(balance.Variants.Ghoul, distance, random, out draws[index]);
        }

        foreach (var room in GhoulsByRoom(level, rooms, balance.Difficulty.MaxElitesPerRoom))
        {
            foreach (var index in room.Ghouls.Where(ghoul => strong[ghoul]).OrderBy(ghoul => draws[ghoul]).Skip(room.MayBeStrong))
            {
                strong[index] = false;
            }
        }

        return strong;
    }

    /// <summary>
    /// The ghouls of every room that has some, and how many of them may be the variant: what
    /// <paramref name="maxElites"/> leaves beside the set elites of the room (<see cref="RoomGhouls"/>). The world and the
    /// balance report take the limit from here. Ghouls outside of every room are not listed: they have no limit.
    /// </summary>
    internal static IReadOnlyList<RoomGhouls> GhoulsByRoom(Level level, IReadOnlyList<PlacedRoom> rooms, int maxElites)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(rooms);
        var ghouls = level.GhoulPositions.Select(position => Level.ToGrid(position.X, position.Z)).ToList();
        var setElites = level.SkeletonPositions.Concat(level.WardenPositions).Select(position => Level.ToGrid(position.X, position.Z)).ToList();
        return rooms
            .Select(room =>
            {
                var here = Enumerable.Range(0, ghouls.Count).Where(index => room.FloorCells.Contains(ghouls[index])).ToList();
                var left = maxElites - setElites.Count(room.FloorCells.Contains);
                return new RoomGhouls(here, Math.Clamp(left, 0, here.Count));
            })
            .Where(room => room.Ghouls.Count > 0)
            .ToList();
    }

    /// <summary>
    /// How many rooms the room that holds <paramref name="cell"/> is from the start room; 0 where no room holds it
    /// (a level without rooms, so tests and the training hall have no variants).
    /// </summary>
    public static int DistanceOf((int X, int Z) cell, IReadOnlyList<PlacedRoom> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        return rooms.FirstOrDefault(room => room.FloorCells.Contains(cell))?.DistanceFromStart ?? 0;
    }

    /// <summary>A whole number of points times <paramref name="factor"/>, rounded half up and at least 1.</summary>
    public static int Scaled(int points, float factor) =>
        Math.Max(1, (int)MathF.Round(points * factor, MidpointRounding.AwayFromZero));
}

/// <summary>The ghouls of one room, by their place in <see cref="Level.GhoulPositions"/>, and how many may be the variant.</summary>
internal sealed record RoomGhouls(IReadOnlyList<int> Ghouls, int MayBeStrong);
