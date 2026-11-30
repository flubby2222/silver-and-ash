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
    /// The chance that an enemy of this kind is the variant on level <paramref name="level"/> (counted from 0): 0 before
    /// <see cref="VariantBalance.FirstLevel"/>, then <see cref="VariantBalance.Chance"/> plus
    /// <see cref="VariantBalance.ChancePerLevel"/> for every level after the first, at most
    /// <see cref="VariantBalance.MaxChance"/>.
    /// </summary>
    public static float ChanceAt(VariantBalance variant, int level)
    {
        ArgumentNullException.ThrowIfNull(variant);
        if (level < variant.FirstLevel)
        {
            return 0f;
        }

        return Math.Min(variant.MaxChance, variant.Chance + (variant.ChancePerLevel * (level - variant.FirstLevel)));
    }

    /// <summary>
    /// Decides for one enemy whether it is the variant: draws exactly one number from <paramref name="random"/> (also
    /// where the chance is 0, so the draws never depend on the level) and compares it with <see cref="ChanceAt"/>.
    /// </summary>
    public static bool Roll(VariantBalance variant, int level, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return random.NextDouble() < ChanceAt(variant, level);
    }

    /// <summary>A whole number of points times <paramref name="factor"/>, rounded half up and at least 1.</summary>
    public static int Scaled(int points, float factor) =>
        Math.Max(1, (int)MathF.Round(points * factor, MidpointRounding.AwayFromZero));
}
