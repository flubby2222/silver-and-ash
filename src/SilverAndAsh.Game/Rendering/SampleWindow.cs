using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the sample page of the menu Bausteine (issue #1669, docs/design/neue-menues.md), only for the photo scene
/// "menu-sample". A new window starts as a copy of this: the layout says where (<see cref="MenuLayout.Sample"/>),
/// <see cref="MenuArt"/> draws - no frame, font or colour of its own.
/// </summary>
internal static class SampleWindow
{
    private const int Pieces = 14;    // more than the niches hold, so there is something to scroll
    private const int Row = 1;        // turned down by one row
    private const int Chosen = 1;     // the niche the window shows
    private const int Selected = 0;   // the entry in the lance

    public static void Draw(GameWorld world, float seconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        var canvas = MenuArt.Canvas;
        var layout = MenuArt.Layout;
        var page = layout.Sample(canvas, Selected);
        var kinds = Enum.GetValues<ItemKind>();
        var shown = Enumerable.Range(0, page.Bag.Count)
            .Select(i => MenuLayout.ItemIn(i, Pieces, Row) is { } index ? kinds[index % kinds.Length] : (ItemKind?)null)
            .ToList();
        var detail = shown[Chosen] is { } chosen ? ShrineDetail.OfItem(world, chosen) : null;

        // The turning models are rendered before anything of the window is drawn.
        var pictures = shown
            .Select((kind, niche) => (Kind: kind, Niche: niche))
            .Where(entry => entry.Kind is not null)
            .Select(entry => new HudPlacedPiece(PiecePictures.PieceOf(entry.Kind!.Value), InNiche(page, entry.Niche)))
            .ToList();
        MenuArt.Hud?.RenderWeaponTiles(
            [], HudView.PictureSeconds(world), pictures, inWindow: null,
            detail?.Piece.Item is { } large ? PiecePictures.PieceOf(large) : null);

        MenuArt.Shade(MenuArt.Veil);
        MenuArt.Draw(page.Frame, canvas);
        MenuArt.Begin(canvas);
        for (var i = 0; i < page.Bag.Count; i++)
        {
            MenuArt.DrawSprite(i == Chosen ? "niche_bag_gold" : "niche_bag", page.Bag[i], Color.White);
            if (shown[i] is { } kind && MenuArt.Hud?.DrawPieceTile(PiecePictures.PieceOf(kind), InNiche(page, i)) == false)
            {
                MenuArt.Hud.DrawItemSign(kind, page.Bag[i], 3);
            }
        }

        DrawDetail(layout, page, detail, seconds);
        MenuArt.End();
    }

    private static void DrawDetail(MenuLayout layout, EquipmentPage page, ShrineDetail? detail, float seconds)
    {
        var window = page.Window;
        MenuArt.DrawSprite("window", window, Color.White);
        if (detail is null)
        {
            return;
        }

        var tier = TierColours.Of(detail.Piece.Tier, seconds);
        MenuArt.DrawSprite("window_glow", window, tier);

        // Twice the pixels of the largest picture, in the middle of the window.
        MenuArt.Hud?.DrawWindowPicture(new HudRect(
            (int)window.CentreX - PiecePictures.LargestWidth, (int)window.CentreY - PiecePictures.LargestHeight,
            2 * PiecePictures.LargestWidth, 2 * PiecePictures.LargestHeight));

        var texts = layout.Window(page, detail);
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
    }

    private static HudRect InNiche(EquipmentPage page, int niche)
    {
        var picture = MenuLayout.NichePicture(page, new InventoryClick(InventoryPlace.Bag, niche));
        return new HudRect((int)picture.X, (int)picture.Y, (int)picture.Width, (int)picture.Height);
    }
}
