using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the window in the middle of the inventory shows (issue #1632): one piece, large, with its values.
/// </summary>
/// <param name="Piece">The piece.</param>
/// <param name="Name">Its name, with its status effect if it carries one.</param>
/// <param name="TierLine">E.g. "Rare - Ranged".</param>
/// <param name="Rows">The values of a weapon (none for an item).</param>
/// <param name="Note">What the weapon or the item does.</param>
public sealed record ShrineDetail(Equipment Piece, string Name, string TierLine, IReadOnlyList<SheetLine> Rows, string Note)
{
    /// <summary>The status effect of a weapon that carries one (issue #1580), else null.</summary>
    public GearEffect? Effect { get; init; }

    /// <summary>The weapon in <paramref name="place"/> of <paramref name="player"/>, or null while it is empty.</summary>
    public static ShrineDetail? OfPlace(GameWorld world, Player player, InventorySpot place)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        if (WeaponIn(player, place) is not { } kind)
        {
            return null;
        }

        var info = Weapons.Info(kind);
        var effect = GearCards.EffectOf(world, kind);
        var name = WeaponEffects.Label(info.Name, effect?.Kind);
        return new ShrineDetail(
            Equipment.Of(kind), name, $"{info.Tier} - {info.Hand}", WeaponValues.Of(world, player, kind),
            GearCards.WeaponDescription(kind))
        {
            Effect = effect,
        };
    }

    /// <summary>The item <paramref name="item"/>: its name, tier and effect.</summary>
    public static ShrineDetail OfItem(GameWorld world, ItemKind item)
    {
        ArgumentNullException.ThrowIfNull(world);
        var info = Items.Info(item, world.Balance.Items);
        return new ShrineDetail(Equipment.Of(item), info.Name, $"{info.Tier} - Item", [], info.Effect);
    }

    /// <summary>The weapon in <paramref name="place"/> of <paramref name="player"/>, or null.</summary>
    public static WeaponKind? WeaponIn(Player player, InventorySpot place)
    {
        ArgumentNullException.ThrowIfNull(player);
        return place.Place == InventoryPlace.Melee ? player.Melee : player.RangedSlots[place.Index]?.Kind;
    }
}
