using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The teleporters on the map page (issue #980): a mark and a name per unlocked teleporter, and under the map the Travel
/// button, the line that says why there is no travel now, or nothing.
/// </summary>
public sealed record MapTravelPage(MenuPicture Frame, MenuRect? Button, IReadOnlyList<TravelSpot> Spots);

/// <summary>
/// Where the map page (issue #980) draws its teleporters, on the menu canvas. Pure arithmetic: the Game project draws the
/// result and asks it what lies under the mouse. Whether a player may travel comes from Core
/// (<see cref="GameWorld.MapTravelBlockOf"/>).
/// </summary>
public sealed class MapTravelLayout
{
    /// <summary>Largest cell of the map, in window pixels (the map is drawn in those).</summary>
    public const float MaxCellPixels = 28f;

    /// <summary>The height of the Travel button under the map, in canvas pixels.</summary>
    public const float ButtonHeight = 20f;

    // Room left and right of the button's text: as wide as the pointed end of the small lance, so the lance of the
    // gothic menus (#1631) does not run into the first and last letter.
    private const int ButtonAir = 20;

    private readonly Func<string, int, int> _width;
    private readonly int _capHeight;

    /// <summary>A layout measuring texts with <paramref name="width"/> (text, enlargement), capitals <paramref name="capHeight"/> high at 1x.</summary>
    public MapTravelLayout(Func<string, int, int> width, int capHeight)
    {
        _width = width ?? throw new ArgumentNullException(nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capHeight);
        _capHeight = capHeight;
    }

    /// <summary>
    /// The cells (at least one; plus a margin of one) fitted into the middle of the area of
    /// <paramref name="width"/> x <paramref name="height"/> window pixels at (<paramref name="left"/>, <paramref name="top"/>).
    /// </summary>
    public static TravelMap Fit(IReadOnlyCollection<(int X, int Z)> cells, float left, float top, float width, float height)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var minX = cells.Min(cell => cell.X) - 1;
        var minZ = cells.Min(cell => cell.Z) - 1;
        var spanX = cells.Max(cell => cell.X) - minX + 2;
        var spanZ = cells.Max(cell => cell.Z) - minZ + 2;
        var size = MathF.Min(MathF.Min(width / spanX, height / spanZ), MaxCellPixels);
        return new TravelMap(left + ((width - (spanX * size)) / 2f), top + ((height - (spanZ * size)) / 2f), size, minX, minZ);
    }

    /// <summary>
    /// The map of <paramref name="cells"/> inside <paramref name="mapArea"/> of <paramref name="canvas"/>: in window pixels
    /// (the map page draws its rooms in those), see <see cref="Fit"/>.
    /// </summary>
    public static TravelMap MapOf(MenuCanvas canvas, MenuRect mapArea, IReadOnlyCollection<(int X, int Z)> cells) => Fit(
        cells,
        canvas.Screen.X + (mapArea.X * canvas.Scale), canvas.ToWindowY(mapArea.Y),
        mapArea.Width * canvas.Scale, mapArea.Height * canvas.Scale);

    /// <summary>
    /// The destination shown as chosen: <paramref name="selected"/> while it is one, else the first; none while the player
    /// may not travel.
    /// </summary>
    public static int? Selection(IReadOnlyList<TravelChoice> choices, MapTravelBlock block, int? selected) =>
        block == MapTravelBlock.None ? TravelCursor.Keep(choices, selected) : null;

    /// <summary>
    /// The line under the map that says why there is no travel, or null: nothing to say while there is no destination, or
    /// to the dead.
    /// </summary>
    public static string? BlockText(MapTravelBlock block) => block switch
    {
        MapTravelBlock.None => null,
        MapTravelBlock.Dead => null,
        MapTravelBlock.NoDestination => null,
        MapTravelBlock.SealedRoom => "No travel: the room is sealed",
        MapTravelBlock.Hunted => "No travel: an enemy is after you",
        _ => throw new ArgumentOutOfRangeException(nameof(block), block, null),
    };

    /// <summary>The text of the button.</summary>
    public static string ButtonText(TravelChoice choice) => $"Travel to {TravelLayout.Name(choice)} [Enter]";

    /// <summary>
    /// The teleporters on <paramref name="canvas"/>: the map lies at <paramref name="map"/> (window pixels, see
    /// <see cref="Fit"/>) inside <paramref name="mapArea"/> (canvas pixels), the button or line right under that area.
    /// </summary>
    public MapTravelPage Page(
        MenuCanvas canvas, MenuRect mapArea, TravelMap map, IReadOnlyList<TravelChoice> choices, MapTravelBlock block, int? selected)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var shown = Selection(choices, block, selected);
        var centres = choices.Select(choice => canvas.ToCanvas(map.CellCentre(choice.Teleporter.Plan.X, choice.Teleporter.Plan.Z))).ToList();
        var spots = TravelLayout.Spots(choices, centres, mapArea, _width, _capHeight, out _);

        var texts = new List<MenuText>();
        var cursors = new List<MenuCursor>();
        var rows = new List<MenuRect>();
        MenuRect? button = null;
        var lineMiddle = mapArea.Bottom + 1 + (ButtonHeight / 2f);
        if (choices.FirstOrDefault(choice => choice.Teleporter.Id == shown) is { } chosen)
        {
            var text = ButtonText(chosen);
            var width = _width(text, 2) + (2 * ButtonAir);
            var shape = new MenuRect(MathF.Round(mapArea.CentreX - (width / 2f)), mapArea.Bottom + 1, width, ButtonHeight);
            button = shape;
            rows.Add(shape);
            cursors.Add(new MenuCursor(shape, Small: false));
            texts.Add(Centred(text, mapArea.CentreX, lineMiddle, MenuTextColor.Selected));
        }
        else if (BlockText(block) is { } reason)
        {
            texts.Add(Centred(reason, mapArea.CentreX, lineMiddle, MenuTextColor.Main));
        }

        return new MapTravelPage(new MenuPicture([], cursors, [], [], texts, rows), button, spots);
    }

    /// <summary>The teleporter number of the destination whose mark is under <paramref name="point"/> (canvas pixels), or null.</summary>
    public static int? SpotAt(MapTravelPage page, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Spots.FirstOrDefault(spot => spot.Target.Contains(point))?.Choice.Teleporter.Id;
    }

    private MenuText Centred(string text, float centreX, float centreY, MenuTextColor color) =>
        new(text, (int)MathF.Round(centreX - (_width(text, 2) / 2f)), (int)MathF.Round(centreY - _capHeight), 2, color);
}
