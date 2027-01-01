namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The tier (rarity) of an item or weapon (decision records 0006 and 0008, five tiers since issue #1305): each has a
/// colour of its own, so loot can be read at a glance - green, blue, purple, orange and blood red. A tier may have no
/// equipment; a draw then passes over it (<see cref="ItemTiers"/>).
/// </summary>
public enum ItemTier
{
    /// <summary>Green - the plainest finds.</summary>
    Common,

    /// <summary>Blue.</summary>
    Rare,

    /// <summary>Purple.</summary>
    Epic,

    /// <summary>Orange - new with issue #1305; the whip is its first piece (issue #1799).</summary>
    Legendary,

    /// <summary>Blood red, pulsing - the highest tier.</summary>
    Vampiric,
}

/// <summary>Which tiers hold equipment in the game, and which is the next one up that does (issue #1305).</summary>
public static class ItemTiers
{
    /// <summary>
    /// The tiers that hold at least one weapon or item of the game, from the lowest up. A tier outside this list is empty:
    /// no draw ever stops at it. Since issue #1799 every tier is in it.
    /// </summary>
    public static IReadOnlyList<ItemTier> Filled { get; } =
        [.. Enum.GetValues<ItemTier>().Where(tier => Equipment.All.Any(piece => piece.Tier == tier))];

    /// <summary>
    /// The lowest tier above <paramref name="tier"/> that holds equipment in the game - an empty tier in between is passed
    /// over. Null above the highest filled tier.
    /// </summary>
    public static ItemTier? NextFilledAbove(ItemTier tier) => NextFilledAbove(tier, Filled);

    // The same over any list of filled tiers, so a test can hand it one with a gap: the game itself has none since
    // issue #1799.
    internal static ItemTier? NextFilledAbove(ItemTier tier, IReadOnlyList<ItemTier> filledTiers)
    {
        foreach (var filled in filledTiers)
        {
            if (filled > tier)
            {
                return filled;
            }
        }

        return null;
    }
}

/// <summary>Which hand a weapon is for: the left mouse button (one melee weapon) or the right one (up to three ranged).</summary>
public enum WeaponHand
{
    Melee,
    Ranged,
}

/// <summary>Every weapon of the game (decision record 0008). More come with v0.11 and v0.12.</summary>
public enum WeaponKind
{
    SilverBlade,
    Pistol,
    Club,
    Rifle,
    Blunderbuss,

    /// <summary>
    /// The hunter's axe (Epic, issue #201): slow, a wide swing that hits several enemies, heavy damage. Shown as
    /// "Hunting Axe" - "Hunter's Axe" is 2 pixels too wide for the equipment box and the pickup toast (provisional).
    /// </summary>
    HuntersAxe,

    /// <summary>
    /// The whip (Legendary since issue #1799, built with issue #202): long reach, medium damage, and it pulls ghouls and bats in towards the one who
    /// swings it (Gorm stands firm).
    /// </summary>
    Whip,

    /// <summary>
    /// The stake crossbow (Vampiric, issue #203): one heavy stake per load that runs through every enemy in a row until
    /// a wall or a column stops it, and a slow reload. Shown as "Crossbow" - "Stake Crossbow" is too wide for the name in
    /// the equipment box and 3 pixels too wide for the pickup toast with an effect (provisional, as for the axe).
    /// </summary>
    StakeCrossbow,

    /// <summary>
    /// The throwing knives (Vampiric, issue #204): heavy damage at a low rate of fire. Unlike every other ranged weapon a
    /// knife really flies (<see cref="ThrownKnife"/>): fast and straight, so a moving target must be led, and it sticks in
    /// what it hits (<see cref="StuckKnife"/>). Shown as "Knives" - "Throwing Knives" is wider than "Stake Crossbow",
    /// which was already too wide for the equipment box (provisional, as for the crossbow).
    /// </summary>
    ThrowingKnives,
}

/// <summary>What a weapon is: its name (shown in the game), its hand and its tier.</summary>
public readonly record struct WeaponInfo(string Name, WeaponHand Hand, ItemTier Tier);

/// <summary>The fixed facts about each weapon. Its numbers (damage, speed ...) are in balance.json.</summary>
public static class Weapons
{
    /// <summary>The facts about <paramref name="kind"/>.</summary>
    public static WeaponInfo Info(WeaponKind kind) => kind switch
    {
        WeaponKind.SilverBlade => new("Silver Blade", WeaponHand.Melee, ItemTier.Common),
        WeaponKind.Pistol => new("Pistol", WeaponHand.Ranged, ItemTier.Common),
        WeaponKind.Club => new("Club", WeaponHand.Melee, ItemTier.Common),
        WeaponKind.Rifle => new("Rifle", WeaponHand.Ranged, ItemTier.Rare),
        WeaponKind.Blunderbuss => new("Blunderbuss", WeaponHand.Ranged, ItemTier.Rare),
        WeaponKind.HuntersAxe => new("Hunting Axe", WeaponHand.Melee, ItemTier.Epic),
        WeaponKind.Whip => new("Whip", WeaponHand.Melee, ItemTier.Legendary),
        WeaponKind.StakeCrossbow => new("Crossbow", WeaponHand.Ranged, ItemTier.Vampiric),
        WeaponKind.ThrowingKnives => new("Knives", WeaponHand.Ranged, ItemTier.Vampiric),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown weapon."),
    };

    /// <summary>How the damage rules tell <paramref name="kind"/> apart (one table for every hit and the character sheet).</summary>
    public static Weapon ForDamage(WeaponKind kind) => kind switch
    {
        WeaponKind.SilverBlade => Weapon.Blade,
        WeaponKind.Club => Weapon.Club,
        WeaponKind.Pistol => Weapon.Pistol,
        WeaponKind.Rifle => Weapon.Rifle,
        WeaponKind.Blunderbuss => Weapon.Blunderbuss,
        WeaponKind.HuntersAxe => Weapon.HuntersAxe,
        WeaponKind.Whip => Weapon.Whip,
        WeaponKind.StakeCrossbow => Weapon.StakeCrossbow,
        WeaponKind.ThrowingKnives => Weapon.ThrowingKnives,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown weapon."),
    };

    /// <summary>True for the weapons that strike in melee.</summary>
    public static bool StrikesInMelee(Weapon weapon) => weapon is Weapon.Blade or Weapon.Club or Weapon.HuntersAxe or Weapon.Whip;

    /// <summary>True for the hits that weigh more: a club, an axe or a fully charged swing of any blade.</summary>
    public static bool StrikesHeavily(Weapon weapon, float charge) => weapon is Weapon.Club or Weapon.HuntersAxe || charge >= 1f;

    /// <summary>
    /// True for the weapons whose hit shows only when the weapon is seen to arrive (<see cref="Presentation.HeldBlows"/>): the axe
    /// (issue #1541) and the silver blade (issue #1583). The hits of the others show in the tick of the swing.
    /// </summary>
    public static bool ShowsWithTheImpact(Weapon weapon) => weapon is Weapon.HuntersAxe or Weapon.Blade;
}

/// <summary>
/// A ranged weapon a player carries: its kind, and its own cooldown and magazine - each weapon keeps its rounds when
/// it is put away.
/// </summary>
public sealed class RangedWeapon
{
    /// <summary>A ready, full <paramref name="kind"/> with the values of <paramref name="balance"/>.</summary>
    public RangedWeapon(WeaponKind kind, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (Weapons.Info(kind).Hand != WeaponHand.Ranged)
        {
            throw new ArgumentException($"{kind} is no ranged weapon.", nameof(kind));
        }

        Kind = kind;
        var values = balance.Ranged(kind);
        Cooldown = new Cooldown(values.Cooldown);
        Magazine = new Magazine(values.MagazineSize, values.ReloadTime);
    }

    public WeaponKind Kind { get; }

    /// <summary>Its name, hand and tier.</summary>
    public WeaponInfo Info => Weapons.Info(Kind);

    /// <summary>Time between two shots.</summary>
    public Cooldown Cooldown { get; }

    /// <summary>Rounds left and the reload.</summary>
    public Magazine Magazine { get; }
}
