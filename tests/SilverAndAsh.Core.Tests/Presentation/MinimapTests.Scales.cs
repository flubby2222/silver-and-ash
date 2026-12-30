using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The scales of the minimap (issue #1806): 8, 6 and 4 canvas pixels per cell are drawn cleanly, the frame, the north
/// mark, the arrow and the signs keep their size, and no sign lies on another.
/// </summary>
public partial class MinimapTests
{
    private static MinimapPlace PlaceIn(int width, int height, int cellSize) => PlaceIn(width, height) with { CellSize = cellSize };

    // Every scale in every window of the walks.
    public static TheoryData<int, int, int> Scales
    {
        get
        {
            var data = new TheoryData<int, int, int>();
            foreach (var cellSize in new[] { 8, 6, 4 })
            {
                foreach (var row in new[] { (640, 480), (854, 480), (1237, 713), (1280, 720), (1920, 1080), (1920, 1200), (2560, 1440) })
                {
                    data.Add(row.Item1, row.Item2, cellSize);
                }
            }

            return data;
        }
    }

    [Fact]
    public void The_game_takes_the_one_scale_and_a_cell_is_as_many_raster_pixels_as_it_says()
    {
        var place = PlaceIn(1280, 720);

        Assert.Equal(MinimapLayout.CellSize, place.CellSize);
        Assert.Equal(MinimapLayout.CellSize * place.Scale / place.Block, place.PixelsPerCell, 1e-4f);
        Assert.Equal(8f * place.Scale, (place with { CellSize = 8 }).PixelsPerCell, 1e-4f);
        Assert.Equal(4f * place.Scale, (place with { CellSize = 4 }).PixelsPerCell, 1e-4f);
    }

    // A room nine to ten cells east of a player in the middle of their cell: beyond the edge at 8, on the map at 6 and 4.
    [Theory]
    [InlineData(8, false)]
    [InlineData(6, true)]
    [InlineData(4, true)]
    public void A_smaller_cell_shows_further(int cellSize, bool seen)
    {
        var place = PlaceIn(1280, 720, cellSize);
        var data = MinimapData.From(
            [(Block(-1, -1, 3, 3), MinimapFloor.Floor), (Block(8, -1, 3, 3), MinimapFloor.Boss)],
            [], [], new Vector2(0.5f, 0.5f), 0f);

        var pixels = Painted(data, place, rotating: false);

        var boss = new HudColor(64, 17, 28);
        var found = Enumerable.Range(0, place.Raster).Count(x => ColourAt(pixels, place, new Vector2(x, place.Raster / 2)) == boss);
        Assert.Equal(seen, found > 0);
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void At_every_scale_walls_are_unbroken_at_every_angle(int width, int height, int cellSize)
    {
        var place = PlaceIn(width, height, cellSize);
        var ground = new HudColor(MinimapRaster.Ground.R, MinimapRaster.Ground.G, MinimapRaster.Ground.B);
        var fill = new HudColor(79, 67, 73);
        for (var degrees = 0; degrees < 360; degrees += 5)
        {
            // A room with an inner corner and a passage one cell wide, walked into off the middle of a cell.
            var data = MinimapData.From(
                [([.. Block(-3, -3, 6, 6), .. Block(3, -1, 4, 1)], MinimapFloor.Floor)],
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
    [MemberData(nameof(Scales))]
    public void At_every_scale_walking_only_slides_the_map(int width, int height, int cellSize)
    {
        var place = PlaceIn(width, height, cellSize);
        foreach (var (rotating, quarters) in new[] { (false, 0f), (true, 0f), (true, 1f), (true, 0.45f) })
        {
            // Twice as long as at the set scale: at 4 and 480 rows half a second is only a few pixels of map.
            WalkAndCompare(place, 30, rotating, quarters, ticks: 60);
        }
    }

    // A wooden door has no sign but its square: at 4 it fills its cell and stays as wide as at 6, where it has always had
    // a rim of ground around it.
    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void A_door_square_does_not_shrink_to_a_dot(int width, int height)
    {
        var colour = new HudColor(150, 104, 62);
        int Wide(int cellSize)
        {
            var place = PlaceIn(width, height, cellSize);
            var data = Hall(0f, doors: [new MinimapDoor([(0, 4)], new Vector2(0.5f, 4.5f), colour, MapDoorMark.None)]);
            var pixels = Painted(data, place, rotating: false);
            var row = (int)MinimapProjection.Of(data, place, rotating: false).ToRaster(new Vector2(0.5f, 4.5f)).Y;
            return Enumerable.Range(0, place.Raster).Count(x => ColourAt(pixels, place, new Vector2(x, row)) == colour);
        }

        var (at8, at6, at4) = (Wide(8), Wide(6), Wide(4));

        Assert.True(at4 >= at6 - 1 && at8 > at6, $"{at8}, {at6} and {at4} pixels at 8, 6 and 4");
    }

    // The scale moves nothing but the map: frame, north mark and arrow stand and look the same.
    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void The_scale_changes_neither_frame_nor_north_mark_nor_arrow(int width, int height)
    {
        var place = PlaceIn(width, height, 8);
        foreach (var rotating in new[] { false, true })
        {
            var data = Hall(0.7f);
            var at8 = MinimapProjection.Of(data, place, rotating);
            var tip = MinimapRaster.Arrow(data, place, at8).Tip - at8.PlayerOnMap(data.Player);
            foreach (var cellSize in new[] { 6, 4 })
            {
                var other = place with { CellSize = cellSize };
                var projection = MinimapProjection.Of(data, other, rotating);

                Assert.Equal(place, other with { CellSize = 8 });
                Assert.Equal(
                    MinimapLayout.North(place, at8.Axes), MinimapLayout.North(other, projection.Axes));
                var otherTip = MinimapRaster.Arrow(data, other, projection).Tip - projection.PlayerOnMap(data.Player);
                Assert.True(Vector2.Distance(tip, otherTip) < 1e-4f, $"tip {tip} at 8, {otherTip} at {cellSize}");
                Assert.Equal(MinimapSigns.PixelSize(place), MinimapSigns.PixelSize(other));
            }
        }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(6)]
    [InlineData(4)]
    public void At_another_scale_the_kept_picture_is_painted_anew(int cellSize)
    {
        var picture = new MinimapPicture();
        var data = Hall(0.7f);
        picture.Show(data, PlaceIn(1280, 720, cellSize == 8 ? 6 : 8), rotating: true);

        var painted = picture.Show(data, PlaceIn(1280, 720, cellSize), rotating: true);

        Assert.True(painted);
        Assert.True(Painted(data, PlaceIn(1280, 720, cellSize), rotating: true).AsSpan().SequenceEqual(picture.Pixels));
    }

    // ---------------------------------------------------------------- No sign lies on another

    // The boss door with the teleporter before it and a locked door beside them, all far off in one direction - the
    // picture of every run on the way to Gorm, where the signs lay on each other at every scale.
    private static MinimapData FarInOneDirection(float yaw, Vector2 direction)
    {
        Vector2 At(float cells) => new Vector2(0.5f, 0.5f) + (direction * cells);
        MinimapDoor[] doors =
        [
            new([(90, 90)], At(42f), new HudColor(1, 2, 3), MapDoorMark.Skull),
            new([(91, 90)], At(36f), new HudColor(1, 2, 3), MapDoorMark.Padlock),
        ];
        MinimapSpot[] spots = [new(MinimapSpotKind.Teleporter, At(40f))];
        return Hall(yaw, doors, spots);
    }

    // Two signs cover each other if their patterns, 7 pixels of a sign wide, share a raster pixel.
    private static bool Cover7(MinimapSignPlace first, MinimapSignPlace second, MinimapPlace place)
    {
        var width = 7 * MinimapSigns.PixelSize(place);
        var gap = Vector2.Abs(first.Middle - second.Middle);
        return gap.X < width && gap.Y < width;
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void Signs_in_one_direction_stand_side_by_side_on_the_rim_whole_and_near_their_direction(
        int width, int height, int cellSize)
    {
        var place = PlaceIn(width, height, cellSize);
        for (var angle = 0; angle < 360; angle += 6)
        {
            foreach (var (rotating, yaw) in new[] { (false, 0f), (true, 0.6f), (true, angle * MathF.PI / 180f) })
            {
                var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180f);
                var axes = MinimapAxes.For(yaw, rotating);
                var towards = new Vector2(sin, -cos);
                var data = FarInOneDirection(yaw, axes.ToWorld(towards));
                var projection = MinimapProjection.Of(data, place, rotating);

                var signs = MinimapSigns.Of(data, place, projection);

                var where = $"{angle} degrees, rotating {rotating}, {width} x {height}, cell {cellSize}";
                Assert.Equal(3, signs.Count);
                var cover = new Cover(place, axes);
                for (var i = 0; i < signs.Count; i++)
                {
                    Assert.True(signs[i].AtRim, where);
                    var off = Vector2.Normalize(signs[i].Middle - projection.Middle);
                    Assert.True(Vector2.Dot(off, towards) > MathF.Cos(45f * MathF.PI / 180f), $"{where}: {signs[i].Sign} at {off}");

                    // All of it is free of the frame and the north mark, its outline left aside.
                    var side = 7 * MinimapSigns.PixelSize(place) * place.Block;
                    var left = place.RasterLeft + (int)((signs[i].Middle.X * place.Block) - (side / 2f));
                    var top = place.RasterTop + (int)((signs[i].Middle.Y * place.Block) - (side / 2f));
                    foreach (var (dx, dy) in new[] { (1, 1), (side - 2, 1), (1, side - 2), (side - 2, side - 2), (side / 2, side / 2) })
                    {
                        Assert.False(cover.Hides(left + dx, top + dy), $"{where}: {signs[i].Sign} under the frame");
                    }

                    for (var j = i + 1; j < signs.Count; j++)
                    {
                        Assert.False(Cover7(signs[i], signs[j], place), $"{where}: {signs[i].Sign} on {signs[j].Sign}");
                    }
                }
            }
        }
    }

    // Left and right of the true directions stay as they are: the teleporter a little east of the boss door far north
    // stands east of it, a little west it stands west.
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void A_sign_that_makes_way_stays_on_the_side_of_its_place(float side)
    {
        var place = PlaceIn(1280, 720);
        var data = Hall(
            0f,
            doors: [new MinimapDoor([(90, 90)], new Vector2(0.5f, -40f), new HudColor(1, 2, 3), MapDoorMark.Skull)],
            spots: [new MinimapSpot(MinimapSpotKind.Teleporter, new Vector2(0.5f + side, -38f))]);

        var signs = MinimapSigns.Of(data, place, MinimapProjection.Of(data, place, rotating: false));

        var skull = Assert.Single(signs, sign => sign.Sign == MinimapSign.Skull);
        var teleporter = Assert.Single(signs, sign => sign.Sign == MinimapSign.Teleporter);
        Assert.False(Cover7(skull, teleporter, place));
        Assert.Equal(MathF.Sign(side), MathF.Sign(teleporter.Middle.X - skull.Middle.X));
    }

    // A chest by the edge stays where it is; the sign from the rim moves beside it instead of lying on it.
    [Theory]
    [InlineData(8, 6.5f)]
    [InlineData(6, 8.5f)]
    [InlineData(4, 13f)]
    public void A_sign_on_the_rim_makes_way_for_a_chest_by_the_edge(int cellSize, float cells)
    {
        var place = PlaceIn(1280, 720, cellSize);
        var chest = new Vector2(0.5f, 0.5f - cells);
        var data = Hall(
            MathF.PI / 2f,
            spots:
            [
                new MinimapSpot(MinimapSpotKind.Chest, chest),
                new MinimapSpot(MinimapSpotKind.Teleporter, new Vector2(0.5f, -40f)),
            ]);
        var projection = MinimapProjection.Of(data, place, rotating: false);

        var signs = MinimapSigns.Of(data, place, projection);

        var box = Assert.Single(signs, sign => sign.Sign == MinimapSign.Chest);
        var teleporter = Assert.Single(signs, sign => sign.Sign == MinimapSign.Teleporter);
        Assert.True(Vector2.Distance(box.Middle, projection.ToRaster(chest)) < 0.01f, "the chest moved");
        Assert.True(teleporter.AtRim);
        Assert.False(Cover7(box, teleporter, place), $"teleporter at {teleporter.Middle} on the chest at {box.Middle}");
    }
}
