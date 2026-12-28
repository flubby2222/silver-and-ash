using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The map page of the menu (issues #347, #348, #390), opened and closed with Tab, G or a click on the other tab turns to
/// the equipment page: at the right the player's values and chosen boons in the see-through frame both pages share
/// (<see cref="MenuTabs.DrawSheet"/>, issue #1261), left of it the discovered rooms from above, the doors of those rooms
/// (coloured by state, marked by kind: rivets on an iron one, a padlock on a locked one, a skull on the boss door - see
/// <see cref="MapDoorSigns"/>), the unopened chests there (in their tier's
/// colour, a padlock if locked), blood vials left behind and an arrow for the player's position and view
/// direction. North is up (the first row of the level). It is see-through, so the game can be played with it open -
/// the game goes on meanwhile, and only Tab or Esc close it (issue #346). The unlocked teleporters are marked and can be
/// travelled to from here (issue #980, <see cref="MapTravelPicker"/>).
/// Pure presentation - what is discovered and who may travel decides Core.
/// </summary>
internal static class MapView
{
    private static readonly Color Shade = new(0, 0, 0, 80);
    private static readonly Color Floor = new(120, 112, 108, 160);
    private static readonly Color CorridorFloor = new(92, 86, 84, 160);
    private static readonly Color StartFloor = new(104, 118, 104, 160);
    private static readonly Color BossFloor = new(130, 60, 62, 160);
    private static readonly Color TreasureFloor = new(150, 126, 60, 160);
    private static readonly Color SecretFloor = new(110, 84, 140, 160);
    private static readonly Color Cleared = new(150, 140, 120, 160);
    private static readonly Color Lock = new(240, 200, 80, 255);
    private static readonly Color LockDark = new(60, 44, 16, 255);
    private static readonly Color Bone = new(236, 228, 210, 255);
    private static readonly Color DoorOpen = new(210, 200, 180, 255);
    private static readonly Color DoorBarred = new(150, 152, 165, 255);
    private static readonly Color Iron = new(30, 34, 44, 255);
    private static readonly Color PlayerColor = new(230, 190, 90, 255);
    private static readonly Color Vial = new(220, 40, 50, 255);
    private static readonly Color VialRim = new(40, 8, 12, 255);
    private static readonly Color Hint = new(150, 150, 160, 255);

    private static MapTravelLayout? _travel;

    /// <summary>
    /// The teleporters of the map page as they stand on <paramref name="canvas"/> with <paramref name="selected"/> chosen,
    /// or null where the level has no map.
    /// </summary>
    public static MapTravelPage? TravelPageOf(
        GameWorld world, MenuCanvas canvas, IReadOnlyList<TravelChoice> choices, MapTravelBlock block, int? selected)
    {
        var page = MenuArt.Layout.Map(canvas);
        var discovered = world.Rooms.Where(room => room.IsDiscovered).ToList();
        if (discovered.Count == 0)
        {
            return null;
        }

        return TravelLayoutOfMap.Page(canvas, page.MapArea, Fit(discovered, choices, page, canvas), choices, block, selected);
    }

    private static MapTravelLayout TravelLayoutOfMap => _travel ??= new MapTravelLayout(PixelText.MeasureScaled, PixelText.CapHeight(1));

    // The area of the map in window pixels.
    private static Rectangle AreaOf(MapPage page, MenuCanvas canvas) => new(
        canvas.Screen.X + (page.MapArea.X * canvas.Scale), canvas.ToWindowY(page.MapArea.Y),
        page.MapArea.Width * canvas.Scale, page.MapArea.Height * canvas.Scale);

    // Fits the discovered part (plus a margin) into the area below the heading.
    private static TravelMap Fit(
        IReadOnlyList<RoomState> discovered, IReadOnlyList<TravelChoice> choices, MapPage page, MenuCanvas canvas) =>
        MapTravelLayout.MapOf(
            canvas, page.MapArea,
            discovered.SelectMany(room => room.Cells)
                .Concat(choices.Select(choice => (choice.Teleporter.Plan.X, choice.Teleporter.Plan.Z)))
                .ToList());

    /// <summary>
    /// Draws the page: values and boons at the right, the map left of them. <paramref name="chosen"/> is the teleporter
    /// chosen on the map (<see cref="MapTravelPicker.Selected"/>), or null.
    /// </summary>
    public static void Draw(GameWorld world, Player player, float seconds, int? chosen)
    {
        MenuArt.Shade(Shade);
        MenuTabs.DrawSheet(world, player);

        // Tabs, hint and the area of the map come from Core (issue #390): the tabs where the equipment page has them,
        // the map below, right of the frame of values. The map itself is drawn in window pixels.
        var canvas = MenuArt.Canvas;
        var page = MenuArt.Layout.Map(canvas);
        MenuArt.Draw(page.Frame, canvas);
        var area = AreaOf(page, canvas);

        var discovered = world.Rooms.Where(room => room.IsDiscovered).ToList();
        if (discovered.Count == 0)
        {
            const string none = "This level has no map.";
            PixelText.Draw(none, (int)(area.X + ((area.Width - PixelText.Measure(none, 24)) / 2)), (int)(area.Y + (area.Height / 2)), 24, Hint);
            return;
        }

        var choices = world.MapTravelChoices(player);
        var map = Fit(discovered, choices, page, canvas);
        var size = map.Size;

        Vector2 ToScreen(float cellX, float cellZ) => map.ToCanvas(cellX, cellZ);

        foreach (var room in discovered)
        {
            var color = room.Kind switch
            {
                RoomKind.Start => StartFloor,
                RoomKind.Corridor => CorridorFloor,
                RoomKind.Boss => BossFloor,
                RoomKind.Treasure => TreasureFloor,
                RoomKind.Secret => SecretFloor,
                _ when room.IsCleared => Cleared,
                _ => Floor,
            };
            foreach (var (x, z) in room.Cells)
            {
                var corner = ToScreen(x, z);
                Raylib.DrawRectangleV(corner, new Vector2(size, size), color);
            }
        }

        // Padlock and skull keep their size on the canvas, so they read on a large window too (issue #1488).
        var smallestMark = 10f * canvas.Scale;
        var ironPlate = MapIronPlate.For(size, smallestMark);
        foreach (var door in world.Doors.Where(world.IsKnown))
        {
            var sign = MapDoorSigns.Of(door.Kind);
            var color = door.IsBarred ? DoorBarred
                : door.IsOpen ? DoorOpen
                : new Color(sign.Colour.R, sign.Colour.G, sign.Colour.B, (byte)255);
            var inset = size * MapDoorSigns.SquareInset;
            foreach (var cell in door.Cells)
            {
                // Every cell of a wider door (the boss door, issue #566) gets its square.
                var cellCorner = ToScreen(cell.X, cell.Z);
                Raylib.DrawRectangleV(cellCorner + new Vector2(inset, inset), new Vector2(size - 2 * inset, size - 2 * inset), color);
            }

            var middle = ToScreen(door.X, door.Z) + new Vector2(size / 2f, size / 2f);
            DrawDoorMark(sign.MarkFor(door.IsOpen), middle, MathF.Max(size * 0.7f, smallestMark), ironPlate, color);
        }

        // Unopened chests: a small box in the chest colour with its band (one kind of chest, issue #1306), a padlock if locked.
        foreach (var chest in world.KnownChests)
        {
            var place = ToScreen(chest.Position.X / Level.CellSize, chest.Position.Z / Level.CellSize);
            var box = new Vector2(MathF.Max(size * 0.7f, 9f), MathF.Max(size * 0.5f, 7f));
            var (body, band) = ChestView.Colours;
            var corner = place - (box / 2f);
            Raylib.DrawRectangleV(corner - Vector2.One, box + (2f * Vector2.One), LockDark);
            Raylib.DrawRectangleV(corner, box, body);
            Raylib.DrawRectangleV(corner + new Vector2(0f, box.Y * 0.35f), new Vector2(box.X, MathF.Max(1f, box.Y * 0.18f)), band);
            if (chest.IsLocked)
            {
                DrawPadlock(place + new Vector2(0f, box.Y * 0.1f), box.Y * 0.9f, Lock);
            }
        }

        // Blood vials left behind: a small red drop with a dark rim.
        foreach (var vial in world.KnownBloodVials)
        {
            var place = ToScreen(vial.Position.X / Level.CellSize, vial.Position.Z / Level.CellSize);
            var radius = MathF.Max(size * 0.28f, 3f);
            Raylib.DrawCircleV(place, radius + 1f, VialRim);
            Raylib.DrawCircleV(place, radius, Vial);
        }

        // The teleporters lie over chests and doors, the player's arrow over them.
        // A level without teleporters has nothing to say about them.
        var block = world.Teleporters.Count == 0 ? MapTravelBlock.None : world.MapTravelBlockOf(player);
        var travel = TravelLayoutOfMap.Page(canvas, page.MapArea, map, choices, block, chosen);
        var shown = MapTravelLayout.Selection(choices, block, chosen);
        DrawTeleporters(canvas, travel, block, shown);
        DrawPlayer(player, ToScreen, size);
        DrawTravel(canvas, travel, shown);
    }

    private static void DrawTeleporters(MenuCanvas canvas, MapTravelPage travel, MapTravelBlock block, int? shown)
    {
        MenuArt.Begin(canvas);
        foreach (var spot in travel.Spots)
        {
            var mark = TravelLayout.MarkOf(spot.Choice, shown);
            TravelWindow.DrawMark(mark, spot.Centre, greyed: block != MapTravelBlock.None && mark == TravelMark.Ready);
        }

        MenuArt.End();
    }

    // Over everything else: the names, the button or the line that says why not, and the word on a sealed one.
    private static void DrawTravel(MenuCanvas canvas, MapTravelPage travel, int? shown)
    {
        MenuArt.Begin(canvas);
        foreach (var spot in travel.Spots)
        {
            MenuArt.DrawText(spot.Name with { Color = spot.Choice.Teleporter.Id == shown ? MenuTextColor.Selected : MenuTextColor.Second });
        }

        MenuArt.End();
        if (travel.Spots.Count > 0 || travel.Frame.Texts.Count > 0)
        {
            MenuArt.Draw(travel.Frame, canvas);
        }

        var mouse = canvas.ToCanvas(Controls.GetMousePosition());
        var hovered = MapTravelLayout.SpotAt(travel, mouse);
        if (travel.Spots.Any(spot => spot.Choice.Teleporter.Id == hovered && spot.Choice.State == TravelState.Sealed))
        {
            MenuArt.Begin(canvas);
            MenuArt.DrawText(new MenuText(TravelWindow.SealedHint, (int)mouse.X + 10, (int)mouse.Y + 12, 1, MenuTextColor.Main));
            MenuArt.End();
        }
    }

    // The mark of a door (MapDoorSigns) around `centre`, about `size` tall - the iron plate instead has its own measure
    // (MapIronPlate, issue #1570); `square` is the colour of its door.
    private static void DrawDoorMark(MapDoorMark mark, Vector2 centre, float size, MapIronPlate ironPlate, Color square)
    {
        switch (mark)
        {
            case MapDoorMark.IronPlate:
                DrawIronPlate(centre, ironPlate, square);
                break;
            case MapDoorMark.Padlock:
                DrawPadlock(centre, size, Lock);
                break;
            case MapDoorMark.Skull:
                DrawSkull(centre, size);
                break;
        }
    }

    // An iron door: a plate in the door's colour with a dark rim and a dark rivet in every corner. On whole pixels, so
    // the four rivets come out alike.
    private static void DrawIronPlate(Vector2 centre, MapIronPlate shape, Color plate)
    {
        var (side, rim, rivet, inset) = shape;
        var left = (int)MathF.Round(centre.X - (side / 2f));
        var top = (int)MathF.Round(centre.Y - (side / 2f));
        Raylib.DrawRectangle(left - rim, top - rim, side + (2 * rim), side + (2 * rim), Iron);
        Raylib.DrawRectangle(left, top, side, side, plate);
        foreach (var x in new[] { left + inset, left + side - inset - rivet })
        {
            foreach (var y in new[] { top + inset, top + side - inset - rivet })
            {
                Raylib.DrawRectangle(x, y, rivet, rivet, Iron);
            }
        }
    }

    // A padlock, about `size` tall: a shackle (half ring) on a square body with a keyhole.
    private static void DrawPadlock(Vector2 centre, float size, Color color)
    {
        var body = new Vector2(size * 0.7f, size * 0.5f);
        var bodyCorner = centre + new Vector2(-body.X / 2f, -size * 0.05f);
        var shackleCentre = new Vector2(centre.X, bodyCorner.Y);
        var outer = size * 0.28f;
        Raylib.DrawRing(shackleCentre, outer * 0.55f, outer, 180f, 360f, 12, LockDark);
        Raylib.DrawRing(shackleCentre, outer * 0.62f, outer * 0.92f, 180f, 360f, 12, color);
        Raylib.DrawRectangleV(bodyCorner - Vector2.One, body + (2f * Vector2.One), LockDark);
        Raylib.DrawRectangleV(bodyCorner, body, color);
        Raylib.DrawCircleV(bodyCorner + new Vector2(body.X / 2f, body.Y * 0.45f), MathF.Max(1f, size * 0.07f), LockDark);
    }

    // A skull, about `size` tall: round head, jaw, two dark eyes.
    private static void DrawSkull(Vector2 centre, float size)
    {
        var head = centre + new Vector2(0f, -size * 0.1f);
        var radius = size * 0.32f;
        var jaw = new Vector2(size * 0.36f, size * 0.2f);
        Raylib.DrawCircleV(head, radius + 1f, LockDark);
        Raylib.DrawRectangleV(new Vector2(centre.X - jaw.X / 2f - 1f, head.Y + radius * 0.5f - 1f), jaw + (2f * Vector2.One), LockDark);
        Raylib.DrawCircleV(head, radius, Bone);
        Raylib.DrawRectangleV(new Vector2(centre.X - jaw.X / 2f, head.Y + radius * 0.5f), jaw, Bone);
        var eye = MathF.Max(1f, radius * 0.3f);
        Raylib.DrawCircleV(head + new Vector2(-radius * 0.42f, radius * 0.1f), eye, LockDark);
        Raylib.DrawCircleV(head + new Vector2(radius * 0.42f, radius * 0.1f), eye, LockDark);
    }

    // A small arrow: the tip points where the player looks (the view's yaw; +Z is down on the map).
    private static void DrawPlayer(Player player, Func<float, float, Vector2> toScreen, float size)
    {
        var centre = toScreen(player.Position.X / Level.CellSize, player.Position.Z / Level.CellSize);
        var yaw = player.View.YawRadians;
        var forward = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        var side = new Vector2(-forward.Y, forward.X);
        var length = MathF.Max(size * 0.9f, 8f);
        var tip = centre + forward * length;
        var backLeft = centre - forward * length * 0.5f + side * length * 0.55f;
        var backRight = centre - forward * length * 0.5f - side * length * 0.55f;

        // Raylib wants the corners counter-clockwise on screen; draw both ways so the order never hides it.
        Raylib.DrawTriangle(tip, backLeft, backRight, PlayerColor);
        Raylib.DrawTriangle(tip, backRight, backLeft, PlayerColor);
    }
}
