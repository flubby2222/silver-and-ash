using System.Collections.Frozen;
using System.Globalization;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Every item of the game (decision record 0008): passive, for the whole run, no place needed. The rules are in
/// <see cref="ItemEffects"/> (issues #195 and #196).
/// <para>
/// <see cref="Leech"/> is the item; the weapon effect of the same name is <see cref="StatusKind.Leech"/> (issue #510).
/// Both heal the same way (<see cref="Player.HealByLeech"/>), each with its own share
/// (<see cref="ItemsBalance.Leech"/> and <see cref="StatusEffectsBalance.Leech"/>).
/// </para>
/// </summary>
public enum ItemKind
{
    HuntersBoots,
    IronFlask,
    SilverRosary,
    QuickdrawHolster,
    BladeParry,
    HuntersEye,
    Leech,
    AshenHeart,
    RedThread,
}

/// <summary>What an item is: its name and the line telling its effect (both shown in the game), and its tier.</summary>
public readonly record struct ItemInfo(string Name, ItemTier Tier, string Effect);

/// <summary>
/// The fixed facts about each item. Its numbers (how much faster, how much healing ...) are in balance.json
/// (<see cref="ItemsBalance"/>); the effect lines are worked out from them, so a changed value changes the card.
/// </summary>
public static class Items
{
    // The effect line of each item, from the balancing values (issue #1178). A new item gets one entry here.
    private static readonly FrozenDictionary<ItemKind, Func<ItemsBalance, string>> EffectLines =
        new Dictionary<ItemKind, Func<ItemsBalance, string>>
        {
            [ItemKind.HuntersBoots] = values => $"You run {Percent(values.HuntersBootsSpeed)} faster.",
            [ItemKind.IronFlask] = values => $"Blood vials heal {Percent(values.IronFlaskHeal)} more.",
            [ItemKind.SilverRosary] = values => string.Create(CultureInfo.InvariantCulture, $"Every kill heals {values.SilverRosaryHeal}."),
            [ItemKind.QuickdrawHolster] = values => $"Ranged weapons reload {Percent(values.QuickdrawHolsterReload)} faster.",
            [ItemKind.BladeParry] = _ => "Melee strikes shatter blood bolts.",
            [ItemKind.HuntersEye] = values => $"Headshots gain +{Percent(values.HuntersEyeCritDamage)} crit damage.",
            [ItemKind.Leech] = values => $"{Percent(values.Leech.Share)} of the damage you deal heals you.",
            [ItemKind.AshenHeart] = values => string.Create(
                CultureInfo.InvariantCulture, $"Once: instead of dying, go on with {values.AshenHeartHealth} health. Then it breaks."),
            [ItemKind.RedThread] = _ => "The same hand twice: your combo drops a tier instead of ending.",
        }.ToFrozenDictionary();

    /// <summary>
    /// The facts about <paramref name="kind"/>. The numbers in its effect line come from <paramref name="values"/>
    /// (the game passes its own; without them the standard values of <see cref="Balance.Default"/> are used).
    /// </summary>
    public static ItemInfo Info(ItemKind kind, ItemsBalance? values = null)
    {
        var (name, tier) = NameAndTier(kind);
        return new(name, tier, EffectLines[kind](values ?? Balance.Default.Items));
    }

    private static (string Name, ItemTier Tier) NameAndTier(ItemKind kind) => kind switch
    {
        ItemKind.HuntersBoots => ("Hunter's Boots", ItemTier.Common),
        ItemKind.IronFlask => ("Iron Flask", ItemTier.Common),
        ItemKind.SilverRosary => ("Silver Rosary", ItemTier.Rare),
        ItemKind.QuickdrawHolster => ("Quickdraw Holster", ItemTier.Rare),
        ItemKind.BladeParry => ("Parry Shield", ItemTier.Epic),
        ItemKind.HuntersEye => ("Hunter's Eye", ItemTier.Epic),
        ItemKind.Leech => ("Leech", ItemTier.Vampiric),
        ItemKind.AshenHeart => ("Ashen Heart", ItemTier.Vampiric),
        ItemKind.RedThread => ("Red Thread", ItemTier.Legendary),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown item."),
    };

    /// <summary>A share as a percentage for a card, e.g. 0.1 gives "10%" and 0.125 gives "12.5%".</summary>
    private static string Percent(float share) => string.Create(CultureInfo.InvariantCulture, $"{share * 100f:0.#}%");

    /// <summary>
    /// The items whose effect is in the game (issue #791) - since #195 and #196 all of them. A new item without its rule
    /// yet stays out of this list; its card then says so (<see cref="Presentation.EquipmentCardText.Note"/>).
    /// </summary>
    private static readonly FrozenSet<ItemKind> WithEffect = new[]
    {
        ItemKind.HuntersBoots, ItemKind.IronFlask, ItemKind.SilverRosary, ItemKind.QuickdrawHolster,
        ItemKind.BladeParry, ItemKind.HuntersEye, ItemKind.Leech, ItemKind.AshenHeart,
        ItemKind.RedThread,
    }.ToFrozenSet();

    /// <summary>True if the effect of <paramref name="kind"/> is in the game, false if it comes later.</summary>
    public static bool HasEffect(ItemKind kind) => WithEffect.Contains(kind);
}
