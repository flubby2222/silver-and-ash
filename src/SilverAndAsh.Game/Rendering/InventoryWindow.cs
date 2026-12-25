using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The equipment page of the menu (G, decision record 0008) as a shrine (issue #1632, design A of #1577), Tab or a click
/// on the map tab turns to the map page: the weapons in hand and the bag at the left, one piece large in the window in the
/// middle - the one the pointer rests on, else the ranged weapon in hand - and the items with the values at the right.
/// The game goes on behind it; only G or Esc close it, neither moving nor a hit (issue #346). A left click equips; nothing
/// is ever dropped (issue #1576). It only reads and shows - the click goes to Core as input
/// (<see cref="Core.Input.PlayerInput.InventoryClick"/>); where what sits decides <see cref="MenuLayout.Equipment"/>,
/// what the window says <see cref="ShrineDetail"/>.
/// </summary>
internal static class InventoryWindow
{
    /// <summary>Seconds after opening before a click counts - like the bonus choice, so a click meant for the blade does not land here.</summary>
    public const float ClickDelaySeconds = BoonWindow.ClickDelaySeconds;

    private static readonly Color Shade = new(10, 6, 12, 140);
    private static readonly Color Better = new(120, 192, 104, 255);
    private static readonly Color Worse = new(214, 72, 72, 255);
    private static readonly Color BarTrack = new(92, 88, 96, 120);   // the silver of the niches, faint
    private static readonly Color BarThumb = new(201, 162, 74, 255); // their gold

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
        return MenuLayout.PlaceAt(MenuArt.Layout.Equipment(canvas, 0), Mouse(canvas));
    }

    /// <summary>Draws the window for <paramref name="player"/>.</summary>
    /// <param name="world">The world whose values the window shows.</param>
    /// <param name="player">The player whose equipment the window shows.</param>
    /// <param name="seconds">The clock of the views (in photos: the ticks run so far), for the pulse of Vampiric - not the
    /// time since the window opened, so two photos of the same scene are the same picture (issue #651).</param>
    /// <param name="pointedPlace">The place the pointer rests on instead of the mouse (a photo has none), or null.</param>
    /// <param name="pointedItem">The item (its number) the pointer rests on instead, or null.</param>
    /// <param name="itemRow">The first row of item niches in view.</param>
    /// <param name="itemsShown">Photos only: the items repeated up to this number.</param>
    public static void Draw(
        GameWorld world, Player player, float seconds, InventoryClick? pointedPlace = null, int? pointedItem = null,
        int itemRow = 0, int itemsShown = 0)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);

        // The turning pictures of all weapons shown (issue #838), rendered before anything of the window is drawn.
        var tiles = MenuLayout.Places
            .Where(place => ShrineDetail.WeaponIn(player, place) is not null)
            .Select(place => new HudPlacedModel(ShrineDetail.WeaponIn(player, place)!.Value, default, TileOf(place)))
            .ToList();
        var canvas = MenuArt.Canvas;
        var layout = MenuArt.Layout;
        var page = layout.Equipment(canvas, player.Bag.Count(place => place is not null));
        var items = InventoryItems.Filled(InventoryItems.Rows(player.Items, world.Balance.Items), itemsShown);
        var shownRows = Enumerable.Range(0, page.Items.Count)
            .Select(i => MenuLayout.ItemIn(i, items.Count, itemRow) is { } index ? items[index] : (InventoryItemRow?)null)
            .ToList();
        var pointer = pointedPlace is { } aimed ? Middle(MenuLayout.NicheOf(page, aimed))
            : pointedItem is { } listed
                ? Middle(page.Items[listed - (MenuLayout.ItemTopRow(itemRow, items.Count) * MenuLayout.ItemColumns)])
            : Mouse(canvas);
        var hoveredPlace = MenuLayout.PlaceAt(page, pointer);
        var hoveredItem = MenuLayout.ItemAt(page, pointer, items.Count, itemRow);

        // In the window: what the pointer rests on, else the ranged weapon in the hand.
        var shown = hoveredPlace ?? new InventoryClick(InventoryPlace.Ranged, player.SelectedSlot);
        var detail = hoveredItem is { } item
            ? ShrineDetail.OfItem(world, items[item].Kind)
            : ShrineDetail.OfPlace(world, player, shown);

        var pieces = page.Items.Zip(shownRows)
            .Where(pair => pair.Second is not null)
            .Select(pair => new HudPlacedPiece(PiecePictures.PieceOf(pair.Second!.Value.Kind), ItemPicture(pair.First)))
            .ToList();
        MenuArt.Hud?.RenderWeaponTiles(
            tiles, HudView.PictureSeconds(world), pieces, detail?.Piece.Weapon,
            detail?.Piece.Item is { } kind ? PiecePictures.PieceOf(kind) : null);

        MenuArt.Shade(Shade);
        MenuArt.Draw(page.Frame, canvas);
        MenuArt.Begin(canvas);

        foreach (var place in MenuLayout.Places)
        {
            DrawWeaponNiche(page, player, place, hoveredPlace == place, seconds, world);
        }

        for (var i = 0; i < page.Items.Count; i++)
        {
            var hovered = hoveredItem is not null && hoveredItem == MenuLayout.ItemIn(i, items.Count, itemRow);
            DrawItemNiche(page.Items[i], shownRows[i], hovered, seconds);
        }

        DrawScrollBar(MenuLayout.ScrollBar(page, items.Count, itemRow));

        DrawWindow(layout, page, detail, seconds, world.Ticks);

        foreach (var text in layout.Values(page, CharacterSheet.Stats(world, player), CharacterSheet.Boons(player, world.Balance.Boons)))
        {
            MenuArt.DrawText(text);
        }

        MenuArt.End();
    }

    // A niche of a hand or of the bag: gold for the weapon in use and under the pointer; the picture over the squares of
    // its effect (issue #1580), the line of its tier and the key that draws it.
    private static void DrawWeaponNiche(EquipmentPage page, Player player, InventoryClick place, bool hovered, float seconds, GameWorld world)
    {
        var niche = MenuLayout.NicheOf(page, place);
        var inUse = place.Place == InventoryPlace.Melee || (place.Place == InventoryPlace.Ranged && place.Index == player.SelectedSlot);
        var part = place.Place == InventoryPlace.Bag ? "niche_bag" : "niche_hand";
        MenuArt.DrawSprite(inUse || hovered ? part + "_gold" : part, niche, Color.White);
        if (ShrineDetail.WeaponIn(player, place) is { } kind)
        {
            var picture = MenuLayout.NichePicture(page, place);
            var area = new HudRect((int)picture.X, (int)picture.Y, (int)picture.Width, (int)picture.Height);
            if (world.WeaponEffects.Of(kind) is { } carried)
            {
                WeaponEffectPainter.Draw(carried, area, world.Ticks);
            }

            MenuArt.Hud?.DrawWeaponTile(kind, TileOf(place), area);
            DrawTierLine(niche, Weapons.Info(kind).Tier, seconds);
        }

        if (MenuLayout.NicheKey(page, place, inUse) is { } key)
        {
            MenuArt.DrawText(key);
        }
    }

    private static void DrawItemNiche(MenuRect niche, InventoryItemRow? row, bool hovered, float seconds)
    {
        MenuArt.DrawSprite(hovered ? "niche_bag_gold" : "niche_bag", niche, Color.White);
        if (row is not { } item)
        {
            return;
        }

        if (MenuArt.Hud?.DrawPieceTile(PiecePictures.PieceOf(item.Kind), ItemPicture(niche)) == false)
        {
            MenuArt.Hud.DrawItemSign(item.Kind, niche, 3);
        }

        DrawTierLine(niche, item.Tier, seconds);
        if (item.Count > 1)
        {
            var count = string.Create(CultureInfo.InvariantCulture, $"x{item.Count}");
            MenuArt.DrawText(new MenuText(
                count, (int)niche.Right - 6 - PixelText.MeasureScaled(count, 1), (int)niche.Bottom - 15, 1, MenuTextColor.Main));
        }
    }

    /// <summary>
    /// The first row of item niches in view after this frame's wheel: it turns only with the pointer over the items (the
    /// free mouse of the menu sends no wheel to the weapons).
    /// </summary>
    public static int Turn(Player player, int row)
    {
        var canvas = MenuArt.Canvas;
        return MenuLayout.TurnItems(
            MenuArt.Layout.Equipment(canvas, 0), Mouse(canvas), Controls.GetMouseWheelMove(), row,
            InventoryItems.Rows(player.Items).Count);
    }

    /// <summary>The bar beside a list, in canvas pixels; nothing without one. Also used by the settings (issue #1030).</summary>
    internal static void DrawScrollBar(ItemScrollBar? bar)
    {
        if (bar is not { } shown)
        {
            return;
        }

        Raylib.DrawRectangleRec(Box(shown.Track), BarTrack);
        Raylib.DrawRectangleRec(Box(shown.Thumb), BarThumb);

        static Rectangle Box(MenuRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    }

    private static void DrawWindow(MenuLayout layout, EquipmentPage page, ShrineDetail? detail, float seconds, long ticks)
    {
        var window = page.Window;
        MenuArt.DrawSprite("window", window, Color.White);
        if (detail is null)
        {
            return;
        }

        var tier = TierColours.Of(detail.Piece.Tier, seconds);
        MenuArt.DrawSprite("window_glow", window, tier);
        if (detail.Effect is { } effect)
        {
            WeaponEffectPainter.Draw(effect.Kind, InWindow(window), ticks);
        }

        DrawInWindow(window, detail.Piece);

        var texts = layout.Window(page, detail);
        // Issue #1556: lettering in a tier colour is brighter where the colour itself is too dark to read.
        var lettering = TierColours.Lettering(detail.Piece.Tier, tier);
        MenuArt.DrawText(texts.Name, lettering);
        if (texts.NameRest is { } rest)
        {
            MenuArt.DrawText(rest, lettering);
        }

        foreach (var line in texts.Lines)
        {
            MenuArt.DrawText(line);
        }

        foreach (var row in texts.Rows)
        {
            MenuArt.DrawText(row.Label);
            MenuArt.DrawText(row.Value);
            if (row.Delta is { } delta)
            {
                MenuArt.DrawText(delta, row.Better == true ? Better : Worse);
            }
        }
    }

    // The piece large in the window: its turning model, twice the pixels of its picture, or its flat sign without one.
    private static void DrawInWindow(MenuRect window, Equipment piece)
    {
        var hud = MenuArt.Hud;
        if (hud?.WeaponPictures is not { } pictures)
        {
            return;
        }

        var tile = InWindow(window);
        if (piece.Weapon is { } weapon && !pictures.Loaded.Contains(weapon))
        {
            hud.DrawWeaponTile(weapon, 0, tile);
        }
        else if (piece.Item is { } item && !pictures.LoadedPieces.Contains(PiecePictures.PieceOf(item)))
        {
            hud.DrawItemSign(item, new MenuRect(window.X, window.Y + 40, window.Width, 140), 8);
        }
        else
        {
            hud.DrawWindowPicture(tile);
        }
    }

    // Where the large picture stands in the window, and with it the squares of the effect behind it.
    private static HudRect InWindow(MenuRect window) => new((int)window.CentreX - 80, (int)window.Y + 40, 160, 120);

    private static HudRect ItemPicture(MenuRect niche) => new((int)niche.CentreX - 26, (int)niche.CentreY - 19, 52, 39);

    private static void DrawTierLine(MenuRect niche, ItemTier tier, float seconds) =>
        Raylib.DrawRectangleRec(
            new Rectangle(niche.X + 5, niche.Bottom - 5, niche.Width - 10, 1.5f), TierColours.Of(tier, seconds));

    /// <summary>The number of the picture of <paramref name="place"/>: the hands as in the HUD, the bag after them.</summary>
    private static int TileOf(InventoryClick place) => place.Place switch
    {
        InventoryPlace.Melee => 0,
        InventoryPlace.Ranged => 1 + place.Index,
        _ => 1 + Player.RangedSlotCount + place.Index,
    };

    private static Vector2 Mouse(MenuCanvas canvas) => canvas.ToCanvas(Controls.GetMousePosition());

    private static Vector2 Middle(MenuRect box) => new(box.CentreX, box.CentreY);
}
