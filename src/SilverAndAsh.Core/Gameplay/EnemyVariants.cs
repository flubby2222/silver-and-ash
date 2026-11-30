using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The rules for the stronger variants of the enemy kinds (issue #336): how likely one is on a level, and what a
/// variant's figures are. The values come from <see cref="VariantBalance"/> (balance.json, section "variants"); this
/// class holds no state. A new kind with a variant needs one more property in <see cref="VariantsBalance"/> and one
/// <see cref="Roll"/> in the world - no new rule.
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
    /// </summary>
    public static bool Roll(VariantBalance variant, int distance, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return random.NextDouble() < ChanceAt(variant, distance);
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
