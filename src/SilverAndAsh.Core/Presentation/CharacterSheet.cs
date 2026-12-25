using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One line of the map page: a name on the left, its value on the right.</summary>
public readonly record struct SheetLine(string Label, string Value)
{
    /// <summary>The effect the value names (issue #1580): it is marked in its colour. Null for every other line.</summary>
    public StatusKind? Effect { get; init; }
}

/// <summary>
/// The lines of the frame of values at the right of the map page (issues #347, #1261): a player's values and the boons they chose. Everything is read
/// from the game state - the damage through the world's own damage rules - so the page shows what really happens.
/// Pure text - the Game project draws it.
/// </summary>
public static class CharacterSheet
{
    /// <summary>
    /// The values of <paramref name="player"/> in <paramref name="world"/>: level, health and stamina (now / most - the HUD
    /// shows no numbers for them), stamina regen, the damage of the
    /// melee weapon and of the ranged weapon in hand (one body hit, uncharged), walking speed and the experience bonus.
    /// </summary>
    public static IReadOnlyList<SheetLine> Stats(GameWorld world, Player player)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var melee = world.Balance.Melee(player.Melee);
        var ranged = world.Balance.Ranged(player.Ranged.Kind);
        var meleeDamage = Damage(world, player, Weapons.ForDamage(player.Melee), melee.Damage);
        var rangedDamage = Damage(world, player, Weapons.ForDamage(player.Ranged.Kind), ranged.Damage);
        var perShot = ranged.Pellets > 1 ? Text($"{rangedDamage} x {ranged.Pellets}") : Text($"{rangedDamage}");

        return
        [
            new("Level", Text($"{player.Level}")),
            new("Health", Text($"{player.Health} / {player.MaxHealth}")),
            new("Stamina", StaminaBars(player.Stamina)),
            new("Stamina regen", Percent(player.Stamina.RegenMultiplier)),
            .. WeaponLines(world, new("Melee", Text($"{meleeDamage}  {Weapons.Info(player.Melee).Name}")), player.Melee),
            .. WeaponLines(world, new("Ranged", Text($"{perShot}  {player.Ranged.Info.Name}")), player.Ranged.Kind),
            new("Crit damage", Percent(player.CritDamage)),
            new("Speed", Text($"{player.WalkSpeed:0.#} m/s")),
            new("Experience", Percent(player.ExperienceMultiplier)),
        ];
    }

    /// <summary>
    /// The boons <paramref name="player"/> chose, in the order of <see cref="Boon"/>, each with how often and what they
    /// give together, e.g. "STRENGTH x2" / "+10 % damage". Empty while none is chosen.
    /// </summary>
    public static IReadOnlyList<SheetLine> Boons(Player player, BoonBalance boons)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(boons);
        return Enum.GetValues<Boon>()
            .Where(boon => player.BoonCount(boon) > 0)
            .Select(boon => new SheetLine(
                Text($"{BoonTexts.Name(boon)} x{player.BoonCount(boon)}"),
                $"{BoonTexts.Amount(boon, boons, player.BoonCount(boon))} {BoonTexts.What(boon)}"))
            .ToList();
    }

    // The line of a weapon in hand; an effect it carries stands in a line of its own under its name - beside the name it
    // would not fit into the frame (issue #1580).
    private static IEnumerable<SheetLine> WeaponLines(GameWorld world, SheetLine line, WeaponKind kind) =>
        world.WeaponEffects.Of(kind) is { } effect
            ? [line, new SheetLine(string.Empty, WeaponEffects.NameOf(effect)) { Effect = effect }]
            : [line];

    // One body hit, uncharged, with the player's damage boons - through the same rules as a real hit.
    private static int Damage(GameWorld world, Player player, Weapon weapon, int baseDamage) =>
        HitDamage(world, weapon, baseDamage, player.BoonCount(Boon.Damage));

    // In bars, as the HUD draws it (one bar = one jump or dash): rounded down to a tenth, so "1" never shows while a
    // jump cannot be paid yet - e.g. "2.4 / 5 bars".
    private static string StaminaBars(Stamina stamina) => Text($"{StaminaOfBars(stamina)} bars");

    /// <summary>The stamina as "now / most" in bars, rounded down to a tenth - shared with the level up window.</summary>
    internal static string StaminaOfBars(Stamina stamina)
    {
        var bars = MathF.Floor(stamina.Amount * 10f / stamina.CostPerSegment) / 10f;
        return Text($"{bars:0.#} / {stamina.Segments}");
    }

    /// <summary>One body hit, uncharged, of <paramref name="weapon"/> with <paramref name="damageBoons"/> damage boons.</summary>
    internal static int HitDamage(GameWorld world, Weapon weapon, int baseDamage, int damageBoons) =>
        world.DamageRules.Calculate(new Hit(weapon, HitZone.Body, baseDamage, DamageBoons: damageBoons)).Amount;

    /// <summary>
    /// What one head hit, uncharged, of <paramref name="weapon"/> does for <paramref name="player"/> (issue #1551) - with
    /// their damage boons and critical damage, through the same rules as a real hit.
    /// </summary>
    internal static int HeadHitDamage(GameWorld world, Player player, Weapon weapon, int baseDamage) =>
        world.DamageRules.Calculate(new Hit(
            weapon, HitZone.Head, baseDamage, DamageBoons: player.BoonCount(Boon.Damage), CritDamage: player.CritDamage)).Amount;

    internal static string Percent(float multiplier) => Text($"{multiplier * 100f:0.#} %");

    internal static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
