using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The equipment page of the menu (G, decision record 0008, issues #193, #348, #390), Tab or a click on the map tab turns
/// to the map page: the frame of values at the right, the weapons in hand on top (melee and the three ranged places), the
/// six places of the bag below, the items under them (name, number and effect, issue #976; more than fit turn with the
/// mouse wheel). The game goes on behind it; only G or Esc
/// close it, neither moving nor a hit (issue #346). A left click equips; nothing is ever dropped (issue #1576). While the pointer rests on
/// a weapon or an item, its card shows beside it (<see cref="InventoryCards"/>). Every frame is in the colour of the weapon's
/// tier. It only reads and shows - the click goes to Core as input (<see cref="Core.Input.PlayerInput.InventoryClick"/>).
/// Drawn in the design "C2 Slim" on the menu canvas (issue #371), so it fits every window; where what sits decides
/// <see cref="MenuLayout.Equipment"/>.
/// </summary>
internal static class InventoryWindow
{
    /// <summary>Seconds after opening before a click counts - like the bonus choice, so a click meant for the blade does not land here.</summary>
    public const float ClickDelaySeconds = BoonWindow.ClickDelaySeconds;

    private static readonly Color Shade = new(10, 6, 12, 60);
    private static readonly Color Box = new(12, 10, 16, 150);
    private static readonly Color BoxHovered = new(58, 44, 52, 200);
    private static readonly Color Empty = new(90, 88, 98, 255);

    // Where on a line of the item list a photo's pointer rests, from the line's left end.
    private const int PhotoPointerIndent = 24;

    /// <summary>
    /// The left click of this frame (equip) on the place under the cursor, once the window has been open for
    /// <see cref="ClickDelaySeconds"/> - <paramref name="openSeconds"/>; null without a click or off the places.
    /// </summary>
    public static InventoryClick? Pick(float openSeconds)
    {
        if (openSeconds < ClickDelaySeconds || !Controls.IsMouseButtonPressed(MouseButton.Left))
        {
            return null;
        }

        var canvas = MenuArt.Canvas;
        return Hovered(MenuArt.Layout.Equipment(canvas, 0), Mouse(canvas));
    }

    /// <summary>
    /// The first line in view of the item list after the mouse wheel in this frame, starting from
    /// <paramref name="first"/>: towards you goes down the list, like on to the next weapon. It only turns what is shown,
    /// so it stays here and is no input of the tick.
    /// </summary>
    public static int Scroll(GameWorld world, Player player, int first)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var wheel = Controls.GetMouseWheelMove();
        if (wheel == 0f)
        {
            return first;
        }

        var rows = InventoryItems.Rows(player.Items, world.Balance.Items);
        var capacity = MenuArt.Layout.Equipment(MenuArt.Canvas, 0).ItemCapacity;
        return InventoryItems.Scroll(first, wheel < 0f ? 1 : -1, rows.Count, capacity);
    }

    /// <summary>Draws the window for <paramref name="player"/>, with the frame of values both pages share (issue #390).</summary>
    /// <param name="world">The world whose values the frame shows.</param>
    /// <param name="player">The player whose equipment the window shows.</param>
    /// <param name="seconds">The clock of the views (in photos: the ticks run so far), for the pulse of Vampiric - not the
    /// time since the window opened, so two photos of the same scene are the same picture (issue #651).</param>
    /// <param name="firstItem">The first line of the item list in view (<see cref="Scroll"/>).</param>
    /// <param name="pointedPlace">The place the pointer rests on instead of the mouse (a photo has none), or null.</param>
    /// <param name="pointedItem">The line in view of the item list the pointer rests on instead, or null.</param>
    public static void Draw(
        GameWorld world, Player player, float seconds, int firstItem = 0, InventoryClick? pointedPlace = null, int? pointedItem = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);

        // The turning pictures of all weapons shown (issue #838), rendered before anything of the window is drawn.
        var tiles = Places()
            .Where(place => WeaponAt(player, place) is not null)
            .Select(place => new HudPlacedModel(WeaponAt(player, place)!.Value, default, TileOf(place)))
            .ToList();
        MenuArt.Hud?.RenderWeaponTiles(tiles, HudView.PictureSeconds(world));

        MenuArt.Shade(Shade);
        MenuTabs.DrawSheet(world, player);

        var canvas = MenuArt.Canvas;
        var layout = MenuArt.Layout;
        var used = player.Bag.Count(place => place is not null);
        var rows = InventoryItems.Rows(player.Items, world.Balance.Items);
        var page = layout.Equipment(canvas, used, rows, firstItem);
        var pointer = pointedPlace is { } aimed ? Middle(BoxAt(page, aimed))
            : pointedItem is { } listed ? new Vector2(page.Divider.X + PhotoPointerIndent, page.Items[listed].Name.Top + 3)
            : Mouse(canvas);
        var hovered = Hovered(page, pointer);

        MenuArt.Draw(page.Frame, canvas);
        MenuArt.Begin(canvas);
        var divider = page.Divider;
        Raylib.DrawRectangle((int)divider.X, (int)divider.Y, (int)divider.Width, (int)divider.Height, Empty);

        var effects = world.WeaponEffects;
        var ticks = world.Ticks;
        DrawBox(page, new InventoryClick(InventoryPlace.Melee, 0), "LMB", player.Melee, effects, selected: true, hovered, seconds, ticks);
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            var key = string.Create(CultureInfo.InvariantCulture, $"{slot + 1}");
            DrawBox(page, new InventoryClick(InventoryPlace.Ranged, slot), key, player.RangedSlots[slot]?.Kind, effects, slot == player.SelectedSlot, hovered, seconds, ticks);
        }

        for (var index = 0; index < Player.InventorySlotCount; index++)
        {
            DrawBox(page, new InventoryClick(InventoryPlace.Bag, index), string.Empty, player.Bag[index], effects, selected: false, hovered, seconds, ticks);
        }

        foreach (var line in page.Items)
        {
            MenuArt.DrawText(line.Name, TierColours.Lettering(line.Tier, TierColours.Of(line.Tier, seconds)));
            MenuArt.DrawText(line.Effect);
        }

        // On top of everything: the card of what the pointer rests on (issue #1576).
        var card = hovered is { } over ? InventoryCards.OfPlace(world, player, over)
            : layout.ItemAt(page, pointer) is { } row ? InventoryCards.OfItem(world, player, rows[row].Kind)
            : null;
        if (card is not null && MenuArt.Hud is { } hud)
        {
            GearView.DrawCardAt(hud, card, InventoryCards.Place(card, hud.Font, canvas, pointer), world.Ticks);
        }

        MenuArt.End();
    }

    private static void DrawBox(
        EquipmentPage page, InventoryClick place, string key, WeaponKind? weapon, WeaponEffects effects, bool selected, InventoryClick? hovered,
        float seconds, long ticks)
    {
        var box = BoxAt(page, place);
        var rect = new Rectangle(box.X, box.Y, box.Width, box.Height);
        var isHovered = hovered is { } h && h.Place == place.Place && h.Index == place.Index;
        Raylib.DrawRectangleRec(rect, isHovered ? BoxHovered : Box);
        if (weapon is not { } held)
        {
            Raylib.DrawRectangleLinesEx(rect, 1f, Empty);
            var empty = MenuArt.Layout.Box(box, key, null, null);
            MenuArt.DrawText(empty.Key);
            MenuArt.DrawText(empty.Name);
            return;
        }

        var info = Weapons.Info(held);
        var frame = TierColours.Of(info.Tier, seconds);
        Raylib.DrawRectangleLinesEx(rect, selected || isHovered ? 2f : 1f, frame);
        var kind = $"{(info.Hand == WeaponHand.Melee ? "Melee" : "Ranged")} - {info.Tier}";

        // Issue #505: a weapon with a status effect shows it after its name ("Club - Marked").
        // Issue #838: the weapon's picture at the bottom right, the texts left of it.
        var texts = MenuArt.Layout.WeaponBox(box, key, WeaponEffects.Label(info.Name, effects.Of(held)), kind);
        var nameColor = selected ? MenuTextColor.Selected : MenuTextColor.Main;
        MenuArt.DrawText(texts.Key);
        MenuArt.DrawText(texts.Name with { Color = nameColor, Effect = effects.Of(held) });
        if (texts.NameRest is { } rest)
        {
            MenuArt.DrawText(rest with { Color = nameColor, Effect = effects.Of(held) });
        }

        MenuArt.DrawText(texts.Kind, TierColours.Lettering(info.Tier, frame));
        var tile = texts.Tile;
        var area = new HudRect((int)tile.X, (int)tile.Y, (int)tile.Width, (int)tile.Height);
        if (effects.Of(held) is { } carried)
        {
            WeaponEffectPainter.Draw(carried, area, ticks);
        }

        MenuArt.Hud?.DrawWeaponTile(held, TileOf(place), area);
    }

    /// <summary>The weapon in <paramref name="place"/>, or null.</summary>
    private static WeaponKind? WeaponAt(Player player, InventoryClick place) => place.Place switch
    {
        InventoryPlace.Melee => player.Melee,
        InventoryPlace.Ranged => player.RangedSlots[place.Index]?.Kind,
        _ => player.Bag[place.Index],
    };

    /// <summary>The number of the picture of <paramref name="place"/>: the hands as in the HUD, the bag after them.</summary>
    private static int TileOf(InventoryClick place) => place.Place switch
    {
        InventoryPlace.Melee => 0,
        InventoryPlace.Ranged => 1 + place.Index,
        _ => 1 + Player.RangedSlotCount + place.Index,
    };

    private static Vector2 Mouse(MenuCanvas canvas) => canvas.ToCanvas(Controls.GetMousePosition());

    private static Vector2 Middle(MenuRect box) => new(box.X + (box.Width / 2f), box.Y + (box.Height / 2f));

    /// <summary>The place under <paramref name="pointer"/>, or null.</summary>
    private static InventoryClick? Hovered(EquipmentPage page, Vector2 pointer)
    {
        foreach (var place in Places())
        {
            if (BoxAt(page, place).Contains(pointer))
            {
                return place;
            }
        }

        return null;
    }

    private static IEnumerable<InventoryClick> Places()
    {
        yield return new InventoryClick(InventoryPlace.Melee, 0);
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            yield return new InventoryClick(InventoryPlace.Ranged, slot);
        }

        for (var index = 0; index < Player.InventorySlotCount; index++)
        {
            yield return new InventoryClick(InventoryPlace.Bag, index);
        }
    }

    /// <summary>The box of <paramref name="place"/>: the hands in one row, the bag in rows of four below.</summary>
    private static MenuRect BoxAt(EquipmentPage page, InventoryClick place) => place.Place switch
    {
        InventoryPlace.Melee => page.Hands[0],
        InventoryPlace.Ranged => page.Hands[place.Index + 1],
        _ => page.Bag[place.Index],
    };
}
