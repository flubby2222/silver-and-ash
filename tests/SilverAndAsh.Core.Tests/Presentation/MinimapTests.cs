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
public partial class MinimapTests
{
    private const float Quarter = MathF.PI / 2f;
    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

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
        var centre = rotating ? projection.Middle : projection.ToRaster(data.Player);   // turning: fixed (issue #1756)
        var tip = Vector2.Normalize(arrow.Tip - centre);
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

    // The common window sizes, 16:10 among them, the smallest and a crooked one.
    public static TheoryData<int, int> WalkedWindows => new()
    {
        { 640, 480 }, { 800, 600 }, { 854, 480 }, { 1024, 768 }, { 1237, 713 }, { 1280, 720 }, { 1280, 800 }, { 1366, 768 },
        { 1440, 900 }, { 1600, 900 }, { 1680, 1050 }, { 1920, 1080 }, { 1920, 1200 }, { 2560, 1440 }, { 2560, 1600 },
    };

    // Review of PR 1741: a pixel whose middle lies on the edge of a cell or of a wall line must not change sides from one
    // tick to the next. So a player walks, ahead and sideways, and every picture is the first one slid by whole pixels -
    // far from the corner of the level, north up and turning, looking along the axes and between them.
    [Theory]
    [MemberData(nameof(WalkedWindows))]
    public void Walking_tick_by_tick_only_slides_the_map_and_no_line_changes_its_width(int width, int height)
    {
        var place = PlaceIn(width, height);
        foreach (var cell in new[] { 30, 77 })
        {
            foreach (var (rotating, quarters) in new[] { (false, 0f), (true, 0f), (true, 1f), (true, 2f), (true, -1f), (true, 0.45f) })
            {
                WalkAndCompare(place, cell, rotating, quarters);
            }
        }
    }

    private static void WalkAndCompare(MinimapPlace place, int cell, bool rotating, float quarters, int ticks = 30)
    {
        // An open field of 90 x 90 cells; the map knows a room with an inner corner, an iron door and a chest around the start.
        var rows = Enumerable.Range(0, 90).Select(z => new string(Enumerable.Range(0, 90)
            .Select(x => x == 0 || z == 0 || x == 89 || z == 89 ? '#' : x == cell && z == cell ? 'P' : '.').ToArray()));
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 1);
        world.Tick(PlayerInput.None);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(quarters * QuarterTurnPixels, 0f) });
        (IReadOnlyCollection<(int X, int Z)>, MinimapFloor)[] rooms =
            [([.. Block(cell - 4, cell - 3, 8, 6), .. Block(cell + 4, cell - 1, 3, 2)], MinimapFloor.Floor)];
        MinimapDoor[] doors =
            [new([(cell - 5, cell)], new Vector2(cell - 4.5f, cell + 0.5f), new HudColor(1, 2, 3), MapDoorMark.IronPlate)];
        MinimapSpot[] spots = [new(MinimapSpotKind.Chest, new Vector2(cell + 2.5f, cell + 1.5f))];
        MinimapData Now() => MinimapData.From(
            rooms, doors, spots, new Vector2(world.Player.Position.X, world.Player.Position.Z) / Level.CellSize,
            world.Player.View.YawRadians);

        var data = Now();
        var first = Painted(data, place, rotating);
        var start = MinimapProjection.Of(data, place, rotating).Origin;
        var arrow = (10f * place.PixelsPerCanvas) + 2f;
        bool Shows(byte[] pixels, int x, int y) =>
            x >= 0 && y >= 0 && x < place.Raster && y < place.Raster
            && pixels[(((y * place.Raster) + x) * 4) + 3] != 0
            && MathF.Max(MathF.Abs(x + 0.5f - (place.Raster / 2f)), MathF.Abs(y + 0.5f - (place.Raster / 2f))) > arrow;
        var slid = Vector2.Zero;
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None with { Move = tick < ticks / 2 ? new Vector2(0f, 1f) : new Vector2(1f, 0f) });
            data = Now();
            var pixels = Painted(data, place, rotating);
            slid = MinimapProjection.Of(data, place, rotating).Origin - start;
            var (dx, dy) = ((int)slid.X, (int)slid.Y);
            var (compared, changed) = (0, 0);
            for (var y = 0; y < place.Raster; y++)
            {
                for (var x = 0; x < place.Raster; x++)
                {
                    if (Shows(pixels, x, y) && Shows(first, x + dx, y + dy))
                    {
                        compared++;
                        var now = pixels.AsSpan(((y * place.Raster) + x) * 4, 4);
                        var before = first.AsSpan((((y + dy) * place.Raster) + x + dx) * 4, 4);
                        changed += now.SequenceEqual(before) ? 0 : 1;
                    }
                }
            }

            var at = $"{place.Raster} pixels, cell {cell}, rotating {rotating}, {quarters} quarters, tick {tick}";
            Assert.True(changed == 0, $"{at}: {changed} pixels are not where the slid map has them");
            Assert.True(compared > place.Raster * place.Raster / 4, $"{at}: only {compared} pixels compared");
        }

        Assert.True(slid.Length() > 4f, $"the map slid only {slid} pixels");
    }

    // Where a cell is a whole number of pixels (1920 x 1200, 1440 x 900), the walls on all four sides of a room are
    // equally thick, wherever the player stands - also turning, looking along any of the four axes.
    [Theory]
    [MemberData(nameof(WalkedWindows))]
    public void Where_a_cell_is_whole_pixels_all_four_walls_of_a_room_are_equally_wide(int width, int height)
    {
        var place = PlaceIn(width, height);
        if (MathF.Abs(place.PixelsPerCell - MathF.Round(place.PixelsPerCell)) > 0.001f)
        {
            return;
        }

        foreach (var (x, z, quarters) in
            from spot in new[] { (X: 0.5f, Z: 0.5f), (X: 0.53f, Z: 0.77f), (X: 0.04f, Z: 0.96f) }
            from turned in new[] { 0, 1, 2, -1 }
            select (spot.X, spot.Z, turned))
        {
            var data = MinimapData.From(
                [(Block(-2, -2, 5, 5), MinimapFloor.Floor)], [], [], new Vector2(x, z), quarters * MathF.PI / 2f);
            var pixels = Painted(data, place, rotating: true);
            var projection = MinimapProjection.Of(data, place, rotating: true);

            // A row and a column through the room, a cell and a half beside its middle, clear of the arrow.
            var beside = projection.ToRaster(new Vector2(-1.5f, -1.5f));
            var row = Enumerable.Range(0, place.Raster).Select(i => ColourAt(pixels, place, new Vector2(i, beside.Y))).ToList();
            var column = Enumerable.Range(0, place.Raster).Select(i => ColourAt(pixels, place, new Vector2(beside.X, i))).ToList();
            var widths = new List<int>();
            foreach (var line in new[] { row, column })
            {
                var room = line.Where((_, i) => line[i] != line[0]).ToList();
                widths.Add(room.TakeWhile(colour => colour == room[0]).Count());
                widths.Add(Enumerable.Reverse(room).TakeWhile(colour => colour == room[^1]).Count());
            }

            var at = $"{width} x {height} at {x}/{z}, {quarters} quarters";
            Assert.True(widths.Distinct().Count() == 1, $"{at}: {string.Join(' ', widths)}");
        }
    }

    // ---------------------------------------------------------------- Signs under the frame

    // What the game draws over the map, as window pixels: the frame and the north mark from the finer picture of the parts,
    // placed and scaled as HudView.DrawPartInWindow and DrawPartAround do, one texel per window pixel.
    private sealed class Cover
    {
        private static readonly HudParts Layout = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));
        private static readonly HudParts Fine = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts_x2.json")));
        private static readonly (int Width, int Height, byte[] Rgba) Picture = TestPng.Read(RepositoryFiles.Find("assets/hud/hud_parts_x2.png"));
        private readonly List<(int Left, int Top, int Width, int Height, HudPart Part)> _drawn = [];

        public Cover(MinimapPlace place, MinimapAxes axes)
        {
            var body = Layout["frame_minimap"].Body;
            Add("frame_minimap", place.Left - Whole(body.X * place.Scale), place.Top - Whole(body.Y * place.Scale), place.Scale);
            var (x, y) = MinimapLayout.North(place, axes);
            var north = Layout["minimap_north"];
            Add("minimap_north", x - Whole(north.Width * place.Scale / 2f), y - Whole(north.Height * place.Scale / 2f), place.Scale);
        }

        public bool Hides(int x, int y)
        {
            foreach (var (left, top, width, height, part) in _drawn)
            {
                if (x < left || y < top || x >= left + width || y >= top + height)
                {
                    continue;
                }

                var u = part.X + (int)((x + 0.5f - left) * part.Width / width);
                var v = part.Y + (int)((y + 0.5f - top) * part.Height / height);
                if (Picture.Rgba[(((v * Picture.Width) + u) * 4) + 3] != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static int Whole(float value) => (int)MathF.Round(value, MidpointRounding.AwayFromZero);

        private void Add(string name, int left, int top, float scale)
        {
            var plain = Layout[name];
            _drawn.Add((left, top, Whole(plain.Width * scale), Whole(plain.Height * scale), Fine[name]));
        }
    }

    // The raster pixels in which two paintings differ.
    private static List<(int X, int Y)> Changed(byte[] with, byte[] without, int raster)
    {
        var changed = new List<(int X, int Y)>();
        for (var y = 0; y < raster; y++)
        {
            for (var x = 0; x < raster; x++)
            {
                var at = ((y * raster) + x) * 4;
                if (!with.AsSpan(at, 4).SequenceEqual(without.AsSpan(at, 4)))
                {
                    changed.Add((x, y));
                }
            }
        }

        return changed;
    }

    // Review of PR 1741: a padlock at the top edge lost its shackle under the frame, a skull in a corner all but its jaw.
    // Every sign that points from the rim is painted far off in every direction, and each of its pixels must be there and
    // free of the frame and of the north mark - north up, and turning with the mark right over the sign and beside it.
    [Theory]
    [MemberData(nameof(WalkedWindows))]
    public void A_sign_on_the_rim_is_whole_all_around_the_frame(int width, int height)
    {
        var place = PlaceIn(width, height);
        MapDoorMark[] marks = [MapDoorMark.Padlock, MapDoorMark.Skull, MapDoorMark.None]; // None: a teleporter
        static MinimapData With(float yaw, Vector2 at, MapDoorMark? mark)
        {
            // The door's cell lies far off: only its sign shows, not the square under it.
            MinimapDoor[] doors = mark is MapDoorMark.Padlock or MapDoorMark.Skull
                ? [new([(90, 90)], at, new HudColor(1, 2, 3), mark.Value)]
                : [];
            MinimapSpot[] spots = mark is MapDoorMark.None ? [new(MinimapSpotKind.Teleporter, at)] : [];
            return Hall(yaw, doors, spots);
        }

        // The pixels of each sign where nothing is in its way: a few cells south of the player, north up.
        var south = new Vector2(0.5f, 3.5f);
        var bare = Painted(With(0f, south, null), place, rotating: false);
        var whole = marks.ToDictionary(mark => mark, mark =>
        {
            var data = With(0f, south, mark);
            var sign = Assert.Single(MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: false)));
            Assert.False(sign.AtRim);
            return Changed(Painted(data, place, rotating: false), bare, place.Raster).Count;
        });
        Assert.All(whole.Values, count => Assert.True(count > 30, $"{count} pixels of a sign"));

        for (var angle = 0; angle < 360; angle += 6)
        {
            foreach (var (rotating, beside) in new[] { (false, 0), (true, 0), (true, 10) })
            {
                // The sign at `angle` of the picture (0 = up); turning, the yaw that puts north at `angle + beside`.
                var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180f);
                var yaw = rotating ? MathF.PI + ((angle + beside) * MathF.PI / 180f) : 0f;
                var axes = MinimapAxes.For(yaw, rotating);
                var at = new Vector2(0.5f, 0.5f) + (axes.ToWorld(new Vector2(sin, -cos)) * 40f);
                var blank = Painted(With(yaw, at, null), place, rotating);
                var cover = new Cover(place, axes);
                foreach (var mark in marks)
                {
                    var data = With(yaw, at, mark);
                    var sign = Assert.Single(MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating)));
                    var changed = Changed(Painted(data, place, rotating), blank, place.Raster);
                    var hidden = changed.Sum(point => Enumerable.Range(0, place.Block * place.Block).Count(i => cover.Hides(
                        place.RasterLeft + (point.X * place.Block) + (i % place.Block),
                        place.RasterTop + (point.Y * place.Block) + (i / place.Block))));

                    var where = $"{mark} at {angle} degrees, rotating {rotating}, north {beside} beside, {width} x {height}";
                    Assert.True(sign.AtRim, where);
                    Assert.True(changed.Count == whole[mark], $"{where}: {changed.Count} of {whole[mark]} pixels");
                    Assert.True(hidden == 0, $"{where}: {hidden} window pixels under the frame or the north mark");
                }
            }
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

    // The start room, an arena behind a door and a secret room behind a cracked wall, with a chest in the start room and one
    // in the secret room (issue #1463): the minimap must not tell what the player has not found.
    [Fact]
    public void A_cracked_wall_and_what_lies_in_an_undiscovered_room_are_not_on_it()
    {
        const string map = "#.P.#\n##.##\n#...#\n#...#\n#...#\n#...#\n##.##\n#...#\n#...#";
        List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => Enumerable.Range(1, 3).Select(x => (x, z))).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [], []),
            new(2, RoomKind.Secret, "nook", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South, DoorKind.Cracked)];
        ChestPlan[] chests = [new(1, 0, 0, ItemTier.Common, false, false), new(2, 8, 2, ItemTier.Common, false, false)];
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default, doors, rooms, chests);
        world.Tick(PlayerInput.None);
        world.Rooms[1].Discover(); // the cracked wall borders a discovered room

        var data = MinimapData.Of(world, world.Player);

        Assert.NotNull(data);
        Assert.Equal((int)MinimapFloor.Floor, data.CodeAt(2, 5));
        Assert.Equal(0, data.CodeAt(2, 6)); // the wall
        Assert.Equal(0, data.CodeAt(2, 8)); // the secret room
        Assert.Equal((2, 1), Assert.Single(Assert.Single(data.Doors).Cells));
        Assert.Equal(new MinimapSpot(MinimapSpotKind.Chest, new Vector2(1.5f, 0.5f)), Assert.Single(data.Spots));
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
