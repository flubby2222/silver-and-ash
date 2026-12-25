using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the card of a piece of equipment says (issue #1311): its name, its tier line, a few value rows, a short
/// description and the line with the key. Pure text - the Game project draws it in the look C1.
/// </summary>
/// <param name="Piece">The piece the card is about.</param>
/// <param name="Name">Its name, with the status effect if it carries one ("Club - Marked").</param>
/// <param name="TierLine">E.g. "Epic melee" or "Vampiric item".</param>
/// <param name="Values">The value rows (empty for an item).</param>
/// <param name="Description">What it does.</param>
/// <param name="Note">The note of an item whose effect comes later, else null.</param>
/// <param name="Offer">The line at the bottom: "[F] Take" or "[F] Swap", or why F does nothing; empty after taking and in the inventory.</param>
public sealed record GearCard(
    Equipment Piece,
    string Name,
    string TierLine,
    IReadOnlyList<SheetLine> Values,
    string Description,
    string? Note,
    string Offer)
{
    /// <summary>The status effect of a weapon that carries one (issue #1580), else null.</summary>
    public GearEffect? Effect { get; init; }
}

/// <summary>What the card says about the status effect of a weapon: its name, the chance and what it does.</summary>
public sealed record GearEffect(StatusKind Kind, string Name, string Chance, string Summary);

/// <summary>Builds the <see cref="GearCard"/> of a piece of equipment.</summary>
public static class GearCards
{
    /// <summary>The line with the key on a card that can be taken.</summary>
    public const string TakeLine = "[F] Take";

    /// <summary>The line with the key on a card of a weapon that swaps with the one in the hand (issue #1576).</summary>
    public const string SwapLine = "[F] Swap";

    /// <summary>
    /// The card of <paramref name="piece"/> as <paramref name="player"/> sees it: a weapon's damage goes through the
    /// world's damage rules with the player's boons, as a real hit would.
    /// </summary>
    /// <param name="offer">What F does for the player, or null for the card after taking (no line with the key).</param>
    /// <param name="name">Another name than the piece's own, or null: then the name with the status effect of the weapon, if it has one.</param>
    public static GearCard Of(GameWorld world, Player player, Equipment piece, InteractionOffer? offer = null, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(piece);
        var line = offer is null ? string.Empty : !offer.IsPossible ? offer.Text : offer.Swaps ? SwapLine : TakeLine;
        var values = piece.Weapon is { } weapon ? ValuesOf(world, player, weapon) : [];
        var description = piece.Weapon is { } kind ? WeaponDescription(kind) : Items.Info(piece.Item!.Value, world.Balance.Items).Effect;
        var effect = piece.Weapon is { } held ? EffectOf(world, held) : null;
        var named = name ?? WeaponEffects.Label(piece.Name, effect?.Kind);
        return new GearCard(piece, named, TierLineOf(piece), values, description, EquipmentCardText.Note(piece), line) { Effect = effect };
    }

    // The chance is the number the hit rolls against (WeaponEffects.HitChance), never worked out a second time.
    private static GearEffect? EffectOf(GameWorld world, WeaponKind kind)
    {
        if (world.WeaponEffects.Of(kind) is not { } effect)
        {
            return null;
        }

        var pellets = Weapons.Info(kind).Hand == WeaponHand.Ranged ? world.Balance.Ranged(kind).Pellets : 1;
        var chance = WeaponEffectLooks.ChanceText(world.WeaponEffects.HitChance(kind), pellets);
        return new GearEffect(effect, WeaponEffects.NameOf(effect), chance, WeaponEffectLooks.Of(effect).Summary(world.Balance.StatusEffects));
    }

    /// <summary>"Epic melee", "Rare ranged", "Vampiric item".</summary>
    public static string TierLineOf(Equipment piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        var what = piece.Weapon is { } weapon ? (Weapons.Info(weapon).Hand == WeaponHand.Melee ? "melee" : "ranged") : "item";
        return $"{piece.Tier} {what}";
    }

    private static IReadOnlyList<SheetLine> ValuesOf(GameWorld world, Player player, WeaponKind kind) =>
        Weapons.Info(kind).Hand == WeaponHand.Melee ? MeleeValues(world, player, kind) : RangedValues(world, player, kind);

    private static IReadOnlyList<SheetLine> MeleeValues(GameWorld world, Player player, WeaponKind kind)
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

    private static IReadOnlyList<SheetLine> RangedValues(GameWorld world, Player player, WeaponKind kind)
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

    // "53", or "18 x 9" for a weapon with pellets. Only ranged weapons have a "Critical" row: a melee swing hits no head.
    private static string PerShot(int damage, int pellets) => pellets > 1 ? Text($"{damage} x {pellets}") : Text($"{damage}");

    /// <summary>One short line per weapon (provisional wording, until the lexicon of #1312 brings the real texts).</summary>
    private static readonly Dictionary<WeaponKind, string> Descriptions = new()
    {
        [WeaponKind.SilverBlade] = "A blade of silver. Quick and true.",
        [WeaponKind.Club] = "A heavy club. Hits hard, swings slow.",
        [WeaponKind.HuntersAxe] = "A wide swing that hits several enemies.",
        [WeaponKind.Whip] = "Long reach. Pulls small prey close.",
        [WeaponKind.Pistol] = "A reliable sidearm.",
        [WeaponKind.Rifle] = "Long range, one careful shot at a time.",
        [WeaponKind.Blunderbuss] = "A spray of shot. Best up close.",
        [WeaponKind.StakeCrossbow] = "One stake that runs through a whole row.",
        [WeaponKind.ThrowingKnives] = "Fast and straight. Lead your target.",
    };

    private static string WeaponDescription(WeaponKind kind) => Descriptions.TryGetValue(kind, out var text) ? text : string.Empty;

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
