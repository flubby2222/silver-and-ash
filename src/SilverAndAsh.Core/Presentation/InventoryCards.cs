using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The card of the piece a player's pointer rests on in the inventory (issue #1576): the card of the floor (issue #1311)
/// without a line with a key, beside the pointer. It knows nothing of the page: the page says which weapon place or which
/// item is under the pointer, so another layout of the inventory keeps the card as it is.
/// </summary>
public static class InventoryCards
{
    /// <summary>The space between the pointer and the card.</summary>
    public const int PointerGap = 14;

    /// <summary>The least space between the card and the edge of the canvas.</summary>
    public const int Margin = 4;

    /// <summary>The card of the weapon in <paramref name="place"/> of <paramref name="player"/>, or null while it is empty.</summary>
    public static GearCard? OfPlace(GameWorld world, Player player, InventoryClick place)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        WeaponKind? weapon = place.Place switch
        {
            InventoryPlace.Melee => player.Melee,
            InventoryPlace.Ranged => player.RangedSlots[place.Index]?.Kind,
            _ => player.Bag[place.Index],
        };
        if (weapon is not { } kind)
        {
            return null;
        }

        var name = WeaponEffects.Label(Weapons.Info(kind).Name, world.WeaponEffects.Of(kind));
        return GearCards.Of(world, player, Equipment.Of(kind), offer: null, name);
    }

    /// <summary>The card of the item <paramref name="item"/> <paramref name="player"/> carries.</summary>
    public static GearCard OfItem(GameWorld world, Player player, ItemKind item) =>
        GearCards.Of(world, player, Equipment.Of(item));

    /// <summary>
    /// Where <paramref name="card"/> stands while the pointer is at <paramref name="pointer"/> (canvas pixels): right of
    /// it, left of it where the right side has no room, and moved up where it would reach below the canvas. It never
    /// covers the pointer and never leaves the canvas.
    /// </summary>
    public static GearCardPlace Place(GearCard card, PixelFont font, MenuCanvas canvas, Vector2 pointer)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(font);
        var size = GearLayout.Card(card, font, 0).Bounds;
        var x = (int)MathF.Round(pointer.X);
        var y = (int)MathF.Round(pointer.Y);
        var right = x + PointerGap;
        var left = right + size.Width + Margin <= canvas.Width ? right : x - PointerGap - size.Width;
        var top = Math.Max(Margin, Math.Min(y - PointerGap, canvas.Height - Margin - size.Height));
        return GearLayout.Card(card, font, top, Math.Max(Margin, left));
    }
}
