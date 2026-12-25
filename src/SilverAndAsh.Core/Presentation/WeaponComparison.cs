using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One value of a weapon as a player wields it: what a card writes (<paramref name="Value"/>), the number two weapons
/// are compared by, its unit and whether less of it is the better thing.
/// </summary>
public readonly record struct WeaponStat(string Label, string Value, float Number, string Unit, bool LowerIsBetter);

/// <summary>
/// A value of a weapon beside the worn one: <paramref name="Delta"/> is empty where there is no difference to show, and
/// <paramref name="Better"/> is null then.
/// </summary>
public readonly record struct ComparisonRow(string Label, string Value, string Delta, bool? Better);

/// <summary>
/// The values of weapons and their differences (issue #1632): read from balance.json, the damage through the world's
/// damage rules with the player's boons, as a real hit would.
/// </summary>
public static class WeaponComparison
{
    /// <summary>The values of <paramref name="kind"/>, the same ones in the same order for every weapon of its hand.</summary>
    public static IReadOnlyList<WeaponStat> Stats(GameWorld world, Player player, WeaponKind kind)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        return Weapons.Info(kind).Hand == WeaponHand.Melee ? Melee(world, player, kind) : Ranged(world, player, kind);
    }

    /// <summary>
    /// The rows of <paramref name="offered"/> beside <paramref name="worn"/> (null: nothing to compare with). The two
    /// weapons belong to the same hand, else there is nothing to compare either.
    /// </summary>
    public static IReadOnlyList<ComparisonRow> Rows(GameWorld world, Player player, WeaponKind offered, WeaponKind? worn)
    {
        var stats = Stats(world, player, offered);
        var others = worn is { } other && Weapons.Info(other).Hand == Weapons.Info(offered).Hand ? Stats(world, player, other) : null;
        return stats.Select((stat, i) => Row(stat, others?[i])).ToList();
    }

    private static ComparisonRow Row(WeaponStat stat, WeaponStat? worn)
    {
        var difference = worn is { } other ? MathF.Round(stat.Number - other.Number, 2) : 0f;
        if (difference == 0f)
        {
            return new ComparisonRow(stat.Label, stat.Value, string.Empty, null);
        }

        var delta = string.Create(CultureInfo.InvariantCulture, $"{(difference > 0f ? "+" : "-")}{MathF.Abs(difference):0.##}{stat.Unit}");
        return new ComparisonRow(stat.Label, stat.Value, delta, difference < 0f == stat.LowerIsBetter);
    }

    private static IReadOnlyList<WeaponStat> Melee(GameWorld world, Player player, WeaponKind kind)
    {
        var values = world.Balance.Melee(kind);
        var damage = CharacterSheet.HitDamage(world, Weapons.ForDamage(kind), values.Damage, player.BoonCount(Boon.Damage));
        return
        [
            new("Damage", Text($"{damage}"), damage, string.Empty, false),
            new("Swing", Text($"{values.Cooldown:0.##} s"), values.Cooldown, " s", true),
            new("Reach", Text($"{values.Range:0.#} m"), values.Range, " m", false),
            new("Arc", Text($"{values.Angle:0} deg"), values.Angle, " deg", false),
        ];
    }

    private static IReadOnlyList<WeaponStat> Ranged(GameWorld world, Player player, WeaponKind kind)
    {
        var values = world.Balance.Ranged(kind);
        var damage = CharacterSheet.HitDamage(world, Weapons.ForDamage(kind), values.Damage, player.BoonCount(Boon.Damage));
        var critical = CharacterSheet.HeadHitDamage(world, player, Weapons.ForDamage(kind), values.Damage);
        return
        [
            // Compared by the damage of a whole shot: all pellets.
            new("Damage", PerShot(damage, values.Pellets), damage * values.Pellets, string.Empty, false),
            new("Critical", PerShot(critical, values.Pellets), critical * values.Pellets, string.Empty, false),
            new("Shot", Text($"{values.Cooldown:0.##} s"), values.Cooldown, " s", true),
            new("Magazine", Text($"{values.MagazineSize}"), values.MagazineSize, string.Empty, false),
            new("Range", Text($"{values.Range:0.#} m"), values.Range, " m", false),
        ];
    }

    // "53", or "18 x 9" for a weapon with pellets. Only ranged weapons have a "Critical" row: a melee swing hits no head.
    private static string PerShot(int damage, int pellets) => pellets > 1 ? Text($"{damage} x {pellets}") : Text($"{damage}");

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
