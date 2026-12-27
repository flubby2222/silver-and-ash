using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The minimap (issue #1463): which way it looks in both settings, where its signs and the north mark stand, that no wall
/// line breaks while it turns, that it lies on whole window pixels and on nothing else of the HUD.
/// </summary>
public class MinimapTests
{
    private const float Quarter = MathF.PI / 2f;

    // The window sizes of the pictures: 4:3 and narrower canvases are covered by the HUD layout tests.
    private static readonly (int Width, int Height)[] Windows = [(854, 480), (1280, 720), (1920, 1080), (2560, 1440), (1024, 768)];

    private static MinimapPlace PlaceIn(int width, int height)
    {
        var picture = PictureWidth.For(width, height, HudCanvas.DesignHeight);   // as the game chooses it
        return MinimapLayout.Place(Letterbox.Fit(picture, 480, width, height), HudCanvas.For(picture));
    }

    // A hall of 41 x 41 cells around (0, 0) and whatever else is given; the player in the middle of cell (0, 0).
    private static MinimapData Hall(
        float yaw, IReadOnlyList<MinimapDoor>? doors = null, IReadOnlyList<MinimapSpot>? spots = null, Vector2? player = null) =>
        MinimapData.From(
            [(Block(-20, -20, 41, 41), MinimapFloor.Floor)], doors ?? [], spots ?? [], player ?? new Vector2(0.5f, 0.5f), yaw);

    private static IReadOnlyCollection<(int X, int Z)> Block(int left, int top, int width, int height) =>
        Enumerable.Range(left, width).SelectMany(x => Enumerable.Range(top, height).Select(z => (x, z))).ToList();

    private static byte[] Painted(MinimapData data, MinimapPlace place, bool rotating)
    {
        var pixels = new byte[place.Raster * place.Raster * 4];
        MinimapRaster.Paint(data, place, rotating, pixels);
        return pixels;
    }

    private static HudColor ColourAt(byte[] pixels, MinimapPlace place, Vector2 point)
    {
        var at = (((int)point.Y * place.Raster) + (int)point.X) * 4;
        return new HudColor(pixels[at], pixels[at + 1], pixels[at + 2]);
    }

    // ---------------------------------------------------------------- Directions

    [Theory]
    [InlineData(0f)]
    [InlineData(0.7f)]
    [InlineData(Quarter)]
    [InlineData(-2.4f)]
    public void Turning_the_view_direction_points_up_and_the_right_hand_right(float yaw)
    {
        var view = new FirstPersonView(yaw);
        var axes = MinimapAxes.For(yaw, rotating: true);

        var ahead = axes.ToMap(new Vector2(view.FlatForward.X, view.FlatForward.Z));
        var right = axes.ToMap(new Vector2(view.FlatRight.X, view.FlatRight.Z));

        Assert.True(Vector2.Distance(ahead, -Vector2.UnitY) < 1e-5f, $"ahead {ahead}");
        Assert.True(Vector2.Distance(right, Vector2.UnitX) < 1e-5f, $"right {right}");
    }

    [Fact]
    public void Not_turning_north_stays_up_and_east_right_as_on_the_big_map()
    {
        var axes = MinimapAxes.For(1.3f, rotating: false);

        Assert.Equal(-Vector2.UnitY, axes.ToMap(-Vector2.UnitY));
        Assert.Equal(Vector2.UnitX, axes.ToMap(Vector2.UnitX));
    }

    // Facing east (+X) north is at the left hand, facing south (yaw 0) behind; with the switch off it never leaves the top.
    [Theory]
    [InlineData(true, 0f, 0, 1)]
    [InlineData(true, Quarter, -1, 0)]
    [InlineData(true, MathF.PI, 0, -1)]
    [InlineData(false, 0f, 0, -1)]
    [InlineData(false, Quarter, 0, -1)]
    public void The_north_mark_runs_on_the_rim_towards_north(bool rotating, float yaw, int right, int down)
    {
        var place = PlaceIn(1280, 720);

        var (x, y) = MinimapLayout.North(place, MinimapAxes.For(yaw, rotating));

        var fromMiddle = new Vector2(x, y) - place.Centre;
        var towards = Vector2.Normalize(fromMiddle);
        Assert.True(Vector2.Distance(towards, new Vector2(right, down)) < 0.03f, $"north at {towards}");
        Assert.InRange(fromMiddle.Length(), place.Side * 0.45f, place.Side * 0.5f);
    }

    [Theory]
    [InlineData(false, 0, -1)]
    [InlineData(true, -1, 0)]
    public void A_teleporter_far_off_stands_on_the_rim_in_its_direction(bool rotating, int right, int down)
    {
        // Far north of the player, who faces east.
        var place = PlaceIn(1280, 720);
        var data = Hall(Quarter, spots: [new MinimapSpot(MinimapSpotKind.Teleporter, new Vector2(0.5f, -18.5f))]);
        var projection = MinimapProjection.Of(data, place, rotating);

        var sign = Assert.Single(MinimapSigns.Of(data, place, projection));

        Assert.True(sign.AtRim);
        var offset = sign.Middle - projection.Middle;
        Assert.True(Vector2.Distance(Vector2.Normalize(offset), new Vector2(right, down)) < 0.05f, $"at {offset}");
        var (half, _) = MinimapLayout.Hole(place);
        Assert.InRange(offset.Length(), half * 0.75f, half - 2f);
    }

    [Theory]
    [InlineData(MapDoorMark.Padlock, MinimapSign.Padlock)]
    [InlineData(MapDoorMark.Skull, MinimapSign.Skull)]
    public void Locked_and_boss_doors_show_the_way_from_the_rim_and_stand_in_their_place_when_near(MapDoorMark mark, MinimapSign sign)
    {
        var place = PlaceIn(1280, 720);
        MinimapDoor At(float z) => new([(0, (int)MathF.Floor(z))], new Vector2(0.5f, z), new HudColor(1, 2, 3), mark);
        var data = Hall(0f, doors: [At(-18.5f), At(3.5f)]);
        var projection = MinimapProjection.Of(data, place, rotating: false);

        var signs = MinimapSigns.Of(data, place, projection);

        var near = signs[0];
        Assert.Equal((sign, false), (near.Sign, near.AtRim));
        Assert.True(Vector2.Distance(near.Middle, projection.ToRaster(new Vector2(0.5f, 3.5f))) < 0.01f);
        var far = signs[1];
        Assert.Equal((sign, true), (far.Sign, far.AtRim));
        Assert.True(far.Middle.Y < projection.Middle.Y);
    }

    [Fact]
    public void Chests_and_iron_doors_outside_the_map_do_not_point_from_the_rim()
    {
        var place = PlaceIn(1280, 720);
        var data = Hall(
            0f,
            doors: [new MinimapDoor([(0, -18)], new Vector2(0.5f, -17.5f), new HudColor(1, 2, 3), MapDoorMark.IronPlate)],
            spots: [new MinimapSpot(MinimapSpotKind.LockedChest, new Vector2(0.5f, 19.5f))]);

        var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: true));

        Assert.Equal(2, signs.Count);
        Assert.All(signs, sign => Assert.False(sign.AtRim));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_room_east_of_a_player_facing_east_is_ahead_only_while_the_map_turns(bool rotating)
    {
        var place = PlaceIn(1280, 720);
        var data = MinimapData.From(
            [(Block(-1, -1, 3, 3), MinimapFloor.Floor), (Block(3, -1, 3, 3), MinimapFloor.Boss)],
            [], [], new Vector2(0.5f, 0.5f), Quarter);
        var pixels = Painted(data, place, rotating);
        var away = 4f * place.PixelsPerCell;
        var middle = new Vector2(place.Raster / 2f);
        var boss = new HudColor(64, 17, 28);

        Assert.Equal(rotating, ColourAt(pixels, place, middle + new Vector2(0f, -away)) == boss);
        Assert.Equal(!rotating, ColourAt(pixels, place, middle + new Vector2(away, 0f)) == boss);
    }

    [Theory]
    [InlineData(false, 0.9f)]
    [InlineData(true, 0.9f)]
    [InlineData(true, -2.2f)]
    public void The_arrow_points_where_the_player_looks(bool rotating, float yaw)
    {
        var place = PlaceIn(1280, 720);
        var data = Hall(yaw);
        var projection = MinimapProjection.Of(data, place, rotating);

        var arrow = MinimapRaster.Arrow(data, place, projection);

        var view = new FirstPersonView(yaw);
        var looks = rotating ? -Vector2.UnitY : new Vector2(view.FlatForward.X, view.FlatForward.Z);
        var tip = Vector2.Normalize(arrow.Tip - projection.ToRaster(data.Player));
        Assert.True(Vector2.Distance(tip, looks) < 1e-4f, $"tip {tip}, looks {looks}");
        Assert.Equal(MinimapRaster.PlayerColour, ColourAt(Painted(data, place, rotating), place, projection.Middle));
    }

    // ---------------------------------------------------------------- No line breaks or changes on the way

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Walls_are_unbroken_at_every_angle(int width, int height)
    {
        var place = PlaceIn(width, height);
        var ground = new HudColor(MinimapRaster.Ground.R, MinimapRaster.Ground.G, MinimapRaster.Ground.B);
        var fill = new HudColor(79, 67, 73);
        for (var degrees = 0; degrees < 360; degrees += 5)
        {
            // A room with an inner corner, walked into off the middle of a cell.
            var data = MinimapData.From(
                [([.. Block(-3, -3, 6, 6), .. Block(3, -1, 4, 2)], MinimapFloor.Floor)],
                [], [], new Vector2(0.37f, 0.81f), degrees * MathF.PI / 180f);
            var pixels = Painted(data, place, rotating: true);
            var walls = 0;
            for (var y = 1; y < place.Raster - 1; y++)
            {
                for (var x = 1; x < place.Raster - 1; x++)
                {
                    var colour = ColourAt(pixels, place, new Vector2(x, y));
                    walls += colour == new HudColor(132, 113, 121) ? 1 : 0;
                    if (colour != fill)
                    {
                        continue;
                    }

                    foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                    {
                        Assert.False(ColourAt(pixels, place, new Vector2(x + dx, y + dy)) == ground,
                            $"{degrees} degrees: floor meets the ground at ({x}, {y}) without a wall");
                    }
                }
            }

            Assert.True(walls > 40, $"{degrees} degrees: {walls} wall pixels");
        }
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Walking_along_a_wall_moves_the_map_by_whole_pixels(int width, int height)
    {
        // North up, walking east through a passage with a cross wall: every picture shows the walls as wide as the first.
        var place = PlaceIn(width, height);
        var cells = Block(-20, -2, 41, 5).Where(cell => cell.X != 3 || cell.Z == 2).ToList();
        int? first = null;
        for (var x = 0.5f; x < 1.5f; x += 0.013f)
        {
            var data = MinimapData.From([(cells, MinimapFloor.Floor)], [], [], new Vector2(x, 0.5f), 0f);
            var pixels = Painted(data, place, rotating: false);
            var row = (place.Raster / 2) - (int)place.PixelsPerCell;
            var walls = Enumerable.Range(0, place.Raster)
                .Count(column => ColourAt(pixels, place, new Vector2(column, row)) == new HudColor(132, 113, 121));

            first ??= walls;
            Assert.True(walls > 0 && walls == first, $"at {x}: {walls} wall pixels, first {first}");
        }
    }

    // ---------------------------------------------------------------- Place in the window

    [Fact]
    public void The_minimap_stands_bottom_left_on_whole_window_pixels_in_every_window()
    {
        foreach (var (width, height) in Windows)
        {
            var place = PlaceIn(width, height);
            var spacing = (int)MathF.Round(HudLayout.Spacing * place.Scale);

            Assert.True(place.Block >= 1 && place.Raster > 0, $"{width}: {place}");
            Assert.Equal(spacing, place.Left);
            Assert.InRange(height - (place.Top + place.Side), spacing - 1, spacing + 1);

            // The map covers the hole of the frame and stays inside the frame.
            var covered = place.Raster * place.Block;
            Assert.InRange(covered, (MinimapLayout.Size - (2 * MinimapLayout.Inset)) * place.Scale, place.Side);
            Assert.InRange(place.RasterLeft - place.Left, 0, place.Side - covered);
            Assert.InRange(place.RasterTop - place.Top, 0, place.Side - covered);

            // Never more than a few ten thousand pixels to paint.
            Assert.InRange(place.Raster, 100, 240);
        }
    }

    [Theory]
    [InlineData(854, 480, 250)]
    [InlineData(1280, 720, 250)]
    [InlineData(1920, 1080, 306)]
    [InlineData(2560, 1440, 408)]
    public void The_number_of_a_heal_stays_right_of_the_minimap(int width, int height, int left)
    {
        var place = PlaceIn(width, height);

        var x = MinimapLayout.ClearOfMinimap(250, height);

        Assert.Equal(left, x);
        Assert.True(x >= place.Left + place.Side, $"{x} lies on the map up to {place.Left + place.Side}");
    }

    // ---------------------------------------------------------------- What it shows of the world

    // An antechamber with a teleporter, the boss door, and Gorm's room beyond it (as in MapTravelTests).
    private static GameWorld BeforeGorm()
    {
        const string map = "#.P..#\n##..##\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#...T#";
        List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => Enumerable.Range(1, 4).Select(x => (x, z))).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Antechamber, "antechamber", 0, 0, 6, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Boss, "boss", 0, 2, 6, 8, 1, Rows(2, 9), [(4, 9)], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(3, 1)] }];
        TeleporterPlan[] teleporters = [new(2, 0, 0, TeleporterSite.BossGate)];
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default, doors, rooms, teleporters: teleporters);
        world.Tick(PlayerInput.None);
        return world;
    }

    [Fact]
    public void It_shows_the_discovered_rooms_the_known_door_with_its_sign_and_the_unlocked_teleporter()
    {
        var world = BeforeGorm();

        var data = MinimapData.Of(world, world.Player);

        Assert.NotNull(data);
        Assert.Equal((int)MinimapFloor.Floor, data.CodeAt(1, 0));
        Assert.Equal(0, data.CodeAt(1, 5)); // Gorm's room is not discovered
        var door = Assert.Single(data.Doors);
        Assert.Equal((MapDoorMark.Skull, MapDoorSigns.Of(DoorKind.Boss).Colour), (door.Mark, door.Colour));
        Assert.Equal(MinimapData.FirstDoorCode, data.CodeAt(3, 1));
        var spot = Assert.Single(data.Spots);
        Assert.Equal(new MinimapSpot(MinimapSpotKind.Teleporter, new Vector2(2.5f, 0.5f)), spot);
        Assert.Equal(world.Player.Position.X / Level.CellSize, data.Player.X);
        Assert.Equal(world.Player.View.YawRadians, data.YawRadians);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Under_the_map_page_and_the_inventory_there_is_no_minimap(bool map)
    {
        var world = BeforeGorm();

        world.Tick(map ? PlayerInput.None with { PressMenu = MenuKey.Map } : PlayerInput.None with { PressMenu = MenuKey.Equipment });

        Assert.True(map ? world.Player.Menu.IsOpen : world.Player.IsInventoryOpen);
        Assert.Null(MinimapData.Of(world, world.Player));
    }

    [Fact]
    public void A_level_without_rooms_has_no_minimap()
    {
        var world = new GameWorld(LevelParser.Parse("P"), 1);

        Assert.Null(MinimapData.Of(world, world.Player));
    }

    // ---------------------------------------------------------------- The switch

    [Fact]
    public void The_map_turns_from_the_start_the_menu_switches_it_and_the_choice_is_saved()
    {
        var path = Path.Combine(Path.GetTempPath(), $"minimap-{Guid.NewGuid():N}.json");
        try
        {
            var off = SettingsRows.RotatingMinimap.Changed(GameSettings.Default, +1);

            Assert.True(GameSettings.Default.RotatingMinimap);
            Assert.False(off.RotatingMinimap);
            Assert.True(SettingsRows.RotatingMinimap.Changed(off, +1).RotatingMinimap);
            Assert.Equal("Rotating minimap", MenuLayout.SettingsLabels[MenuLayout.RotatingMinimapRow]);
            Assert.True(SettingsFile.Save(off, path));
            Assert.False(SettingsFile.Load(path).RotatingMinimap);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---------------------------------------------------------------- Nothing under it

    // Everything on the HUD at once and at its widest, with the longest message.
    [Theory]
    [InlineData(854)]
    [InlineData(768)]
    [InlineData(640)]
    [InlineData(1120)]
    [InlineData(1706)]
    public void Nothing_of_the_hud_lies_under_the_minimap(int pictureWidth)
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);
        var world = new GameWorld(LevelParser.Parse("P"), 1);
        var readout = HudReadout.Of(world, world.Player) with
        {
            Silver = 99999,
            Keys = 99,
            SkillPoints = 99,
            Items = Enum.GetValues<ItemKind>().ToList(),
            Boss = new HudBoss(Gorm.Name, 0.5f),
            ConsecratedSecondsLeft = 12.5f,
            MaxLife = Balance.Default.Boons.HealthCap,
        };
        var canvas = HudCanvas.For(pictureWidth);

        var picture = hud.Arrange(readout, PickupToast.AllTexts().MaxBy(text => font.Width(text)), canvas);

        var minimap = MinimapLayout.Bounds(canvas);
        var taken = picture.Parts.Select(hud.Bounds).Concat(picture.Texts.Select(hud.Bounds)).ToList();
        Assert.All(taken, other => Assert.False(minimap.Overlaps(other), $"{other} under the minimap {minimap} on {canvas}"));
        Assert.DoesNotContain(picture.Parts, part => part.Name.StartsWith("frame_item", StringComparison.Ordinal));
        Assert.True(minimap.Right <= canvas.Width && minimap.Bottom <= canvas.Height - HudLayout.Spacing);
    }

    [Theory]
    [InlineData(1024, 768)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1200)]
    public void The_longest_equipment_card_ends_above_the_minimap(int width, int height)
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);
        var canvas = HudCanvas.For(PictureWidth.For(width, height, HudCanvas.DesignHeight));
        var world = new GameWorld(LevelParser.Parse("P"), 1);

        foreach (var piece in Equipment.All)
        {
            var card = GearCards.Of(
                world, world.Player, piece, new InteractionOffer("Locked - needs a key", false, piece.Tier), $"{piece.Name} - Marked");
            var bounds = GearLayout.Card(card, font, GearLayout.Top(hud)).Bounds;

            Assert.False(bounds.Overlaps(MinimapLayout.Bounds(canvas)), $"{piece.Name}: card {bounds}");
        }
    }
}
