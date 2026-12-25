using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the window in the middle of the inventory shows (issue #1632): one piece, large, with its values. A weapon of
/// the bag stands beside the worn weapon a click would change it with, before the click.
/// </summary>
/// <param name="Piece">The piece.</param>
/// <param name="Name">Its name, with its status effect if it carries one.</param>
/// <param name="TierLine">E.g. "Rare - Ranged".</param>
/// <param name="Rows">The values of a weapon (none for an item).</param>
/// <param name="Note">E.g. "replaces Pistol [1]", or what an item does.</param>
public sealed record ShrineDetail(Equipment Piece, string Name, string TierLine, IReadOnlyList<ComparisonRow> Rows, string Note)
{
    /// <summary>The status effect of a weapon that carries one (issue #1580), else null.</summary>
    public GearEffect? Effect { get; init; }

    /// <summary>The weapon in <paramref name="place"/> of <paramref name="player"/>, or null while it is empty.</summary>
    public static ShrineDetail? OfPlace(GameWorld world, Player player, InventoryClick place)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        if (WeaponIn(player, place) is not { } kind)
        {
            return null;
        }

        var info = Weapons.Info(kind);
        WeaponKind? worn = null;
        var note = GearCards.WeaponDescription(kind);
        if (place.Place == InventoryPlace.Bag)
        {
            var target = player.EquipTarget(kind);
            var slot = target.Place == InventoryPlace.Melee ? "LMB" : (target.Index + 1).ToString(CultureInfo.InvariantCulture);
            var there = WeaponIn(player, target);
            note = there is { } replaced ? $"replaces {Weapons.Info(replaced).Name} [{slot}]" : $"goes into free slot [{slot}]";

            // Into a free slot nothing is replaced: the values stand beside the ranged weapon in the hand.
            worn = there ?? player.Ranged.Kind;
        }

        var effect = GearCards.EffectOf(world, kind);
        var name = WeaponEffects.Label(info.Name, effect?.Kind);
        return new ShrineDetail(
            Equipment.Of(kind), name, $"{info.Tier} - {info.Hand}", WeaponComparison.Rows(world, player, kind, worn), note)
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
    public static WeaponKind? WeaponIn(Player player, InventoryClick place)
    {
        ArgumentNullException.ThrowIfNull(player);
        return place.Place switch
        {
            InventoryPlace.Melee => player.Melee,
            InventoryPlace.Ranged => player.RangedSlots[place.Index]?.Kind,
            _ => player.Bag[place.Index],
        };
    }
}
