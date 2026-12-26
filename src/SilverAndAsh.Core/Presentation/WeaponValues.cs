using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The values of a weapon as a player wields it (issue #1632), for its card and the window of the inventory: read from
/// balance.json, the damage through the world's damage rules with the player's boons, as a real hit would.
/// </summary>
public static class WeaponValues
{
    /// <summary>The values of <paramref name="kind"/>, the same ones in the same order for every weapon of its hand.</summary>
    public static IReadOnlyList<SheetLine> Of(GameWorld world, Player player, WeaponKind kind)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        return Weapons.Info(kind).Hand == WeaponHand.Melee ? Melee(world, player, kind) : Ranged(world, player, kind);
    }

    private static IReadOnlyList<SheetLine> Melee(GameWorld world, Player player, WeaponKind kind)
    {
        var values = world.Balance.Melee(kind);
        var damage = CharacterSheet.HitDamage(world, Weapons.ForDamage(kind), values.Damage, player.BoonCount(Boon.Damage));
        return
        [
            new("Damage", Text($"{damage}")),
            new("Swing", Text($"{values.Cooldown:0.##} s")),
            new("Reach", Text($"{values.Range:0.#} m")),
            new("Arc", Text($"{values.Angle:0} deg")),
        ];
    }

    // Only ranged weapons have a "Critical" row: a melee swing hits no head.
    private static IReadOnlyList<SheetLine> Ranged(GameWorld world, Player player, WeaponKind kind)
    {
        var values = world.Balance.Ranged(kind);
        var damage = CharacterSheet.HitDamage(world, Weapons.ForDamage(kind), values.Damage, player.BoonCount(Boon.Damage));
        var critical = CharacterSheet.HeadHitDamage(world, player, Weapons.ForDamage(kind), values.Damage);
        return
        [
            new("Damage", PerShot(damage, values.Pellets)),
            new("Critical", PerShot(critical, values.Pellets)),
            new("Shot", Text($"{values.Cooldown:0.##} s")),
            new("Magazine", Text($"{values.MagazineSize}")),
            new("Range", Text($"{values.Range:0.#} m")),
        ];
    }

    // "53", or "18 x 9" for a weapon with pellets.
    private static string PerShot(int damage, int pellets) => pellets > 1 ? Text($"{damage} x {pellets}") : Text($"{damage}");

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
