using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The arrow of the turning minimap stands still and the map is painted only when it looks different (issue #1756).
/// </summary>
public class MinimapPictureTests
{
    private static readonly HudColor Outline = new(10, 8, 12);

    private static MinimapPlace PlaceIn(int width, int height)
    {
        var picture = PictureWidth.For(width, height, HudCanvas.DesignHeight);   // as the game chooses it
        return MinimapLayout.Place(Letterbox.Fit(picture, 480, width, height), HudCanvas.For(picture));
    }

    private static byte[] Painted(MinimapData data, MinimapPlace place, bool rotating)
    {
        var pixels = new byte[place.Raster * place.Raster * 4];
        MinimapRaster.Paint(data, place, rotating, pixels);
        return pixels;
    }

    private static IReadOnlyCollection<(int X, int Z)> Block(int left, int top, int width, int height) =>
        Enumerable.Range(left, width).SelectMany(x => Enumerable.Range(top, height).Select(z => (x, z))).ToList();

    // An open field of 40 x 40 cells with the player near its middle, a little off the middle of their cell.
    private static GameWorld Field()
    {
        var rows = Enumerable.Range(0, 40).Select(z => new string(Enumerable.Range(0, 40)
            .Select(x => x == 0 || z == 0 || x == 39 || z == 39 ? '#' : x == 20 && z == 20 ? 'P' : '.').ToArray()));
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 1);
        world.Tick(PlayerInput.None);
        for (var tick = 0; tick < 7; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(1f, 1f) });
        }

        for (var tick = 0; tick < 30; tick++)
        {
            world.Tick(PlayerInput.None);   // until they stand
        }

        return world;
    }

    // What the minimap shows of the field: a room with an inner corner around the start.
    private static MinimapData DataOf(GameWorld world) => MinimapData.From(
        [([.. Block(15, 16, 10, 8), .. Block(25, 18, 4, 3)], MinimapFloor.Floor)], [], [],
        new Vector2(world.Player.Position.X, world.Player.Position.Z) / Level.CellSize, world.Player.View.YawRadians);

    private static PlayerInput Turn(float pixels) => PlayerInput.None with { Look = new Vector2(pixels, 0f) };

    // As in the game: the look is taken at once, the rest of the input goes into the tick.
    private static void Play(GameWorld world, PlayerInput input)
    {
        world.Player.Look(input);
        world.Tick(input);
    }

    // All pixels of the arrow and of its outline, by their place in the raster.
    private static List<(int At, bool Gold)> ArrowOf(byte[] pixels)
    {
        var found = new List<(int, bool)>();
        for (var at = 0; at < pixels.Length; at += 4)
        {
            var colour = new HudColor(pixels[at], pixels[at + 1], pixels[at + 2]);
            if (colour == MinimapRaster.PlayerColour || colour == Outline)
            {
                found.Add((at, colour == MinimapRaster.PlayerColour));
            }
        }

        return found;
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1680, 1050)]
    [InlineData(1920, 1200)]
    public void Turning_on_the_spot_no_pixel_of_the_arrow_changes(int width, int height)
    {
        var place = PlaceIn(width, height);
        var world = Field();
        var start = DataOf(world);
        var first = ArrowOf(Painted(start, place, rotating: true));
        Assert.True(first.Count > 30, $"{first.Count} pixels of the arrow");
        var shape = MinimapRaster.Arrow(start, place, MinimapProjection.Of(start, place, rotating: true));

        for (var tick = 0; tick < 200; tick++)
        {
            Play(world, Turn(17f));
            var data = DataOf(world);

            Assert.Equal(start.Player, data.Player);
            Assert.Equal(shape, MinimapRaster.Arrow(data, place, MinimapProjection.Of(data, place, rotating: true)));
            Assert.True(first.SequenceEqual(ArrowOf(Painted(data, place, rotating: true))), $"tick {tick}, yaw {data.YawRadians}");
        }

        Assert.NotEqual(start.YawRadians, DataOf(world).YawRadians);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Standing_still_the_map_is_painted_once(bool rotating)
    {
        var (place, world, picture) = (PlaceIn(1280, 720), Field(), new MinimapPicture());
        var paints = 0;

        for (var tick = 0; tick < 60; tick++)
        {
            world.Tick(PlayerInput.None);
            paints += picture.Show(DataOf(world), place, rotating) ? 1 : 0;   // new data every tick, as in the game
        }

        Assert.Equal(1, paints);
        Assert.Equal(Painted(DataOf(world), place, rotating), picture.Pixels);
    }

    // Walking and turning tick by tick: the picture kept is always the one that would be painted now.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Walking_and_turning_the_kept_picture_is_never_stale(bool rotating)
    {
        var (place, world, picture) = (PlaceIn(1280, 720), Field(), new MinimapPicture());
        var (paints, moves) = (0, 0);
        MinimapProjection? before = null;

        for (var tick = 0; tick < 240; tick++)
        {
            var input = (tick / 40 % 3) switch
            {
                0 => PlayerInput.None with { Move = new Vector2(0f, 0.25f) },   // slowly: less than a pixel a tick
                1 => Turn(1f),                                                  // a turn too small to see north up
                _ => Turn(9f) with { Move = new Vector2(0.5f, 0f) },
            };
            Play(world, input);
            var data = DataOf(world);
            var painted = picture.Show(data, place, rotating);
            paints += painted ? 1 : 0;
            var projection = MinimapProjection.Of(data, place, rotating);
            moves += before != projection ? 1 : 0;
            before = projection;

            Assert.True(Painted(data, place, rotating).AsSpan().SequenceEqual(picture.Pixels), $"stale at tick {tick}");
        }

        if (rotating)
        {
            // The arrow is fixed: painted exactly when the map lies elsewhere or turned.
            Assert.Equal(moves, paints);
        }

        Assert.InRange(paints, 20, 239);   // some ticks paint, some do not
    }

    [Fact]
    public void Whatever_the_map_gets_to_know_is_painted_and_the_same_again_is_not()
    {
        var place = PlaceIn(1280, 720);
        var home = (Block(-2, -2, 5, 5), MinimapFloor.Floor);
        var next = (Block(3, -1, 3, 3), MinimapFloor.Floor);
        var door = new MinimapDoor([(3, 0)], new Vector2(3.5f, 0.5f), new HudColor(1, 2, 3), MapDoorMark.IronPlate);
        var chest = new MinimapSpot(MinimapSpotKind.LockedChest, new Vector2(1.5f, 1.5f));

        // Each step below changes one thing only, so no comparison can hide behind another.
        var open = door with { Colour = new HudColor(9, 9, 9) };
        var unmarked = open with { Mark = MapDoorMark.None };
        var moved = unmarked with { Middle = new Vector2(2.5f, 0.5f) };
        var unlocked = chest with { Kind = MinimapSpotKind.Chest };
        static MinimapData Of(
            (IReadOnlyCollection<(int X, int Z)>, MinimapFloor)[] rooms, MinimapDoor[] doors, MinimapSpot[] spots) =>
            MinimapData.From(rooms, doors, spots, new Vector2(0.5f, 0.5f), 0f);
        (string What, MinimapData Data)[] steps =
        [
            ("the start", Of([home], [], [])),
            ("another room", Of([home, next], [], [])),
            ("the room cleared", Of([home, (next.Item1, MinimapFloor.Cleared)], [], [])),
            ("a door", Of([home, next], [door], [])),
            ("the door open", Of([home, next], [open], [])),
            ("its mark gone", Of([home, next], [unmarked], [])),
            ("its mark elsewhere", Of([home, next], [moved], [])),
            ("a chest", Of([home, next], [moved], [chest])),
            ("the chest unlocked", Of([home, next], [moved], [unlocked])),
            ("the chest elsewhere", Of([home, next], [moved], [unlocked with { Place = new Vector2(-0.5f, 1.5f) }])),
            ("the chest gone", Of([home, next], [moved], [])),
            ("a new world with its room a cell further", Of([(Block(-1, -2, 5, 5), MinimapFloor.Floor)], [], [])),
            ("the old world again", Of([home], [], [])),
        ];
        var picture = new MinimapPicture();

        foreach (var (what, data) in steps)
        {
            Assert.True(picture.Show(data, place, rotating: true), what);
            Assert.True(Painted(data, place, rotating: true).AsSpan().SequenceEqual(picture.Pixels), what);
            Assert.False(picture.Show(data, place, rotating: true), $"{what}, shown twice");
        }
    }

    [Fact]
    public void The_switch_in_the_menu_and_the_window_size_paint_the_map_anew()
    {
        var picture = new MinimapPicture();
        var data = MinimapData.From(
            [(Block(-2, -2, 5, 5), MinimapFloor.Floor)], [], [], new Vector2(0.5f, 0.5f), 0.7f);

        foreach (var (width, height, rotating) in new[]
                 {
                     (1280, 720, true), (1280, 720, false), (1280, 720, true), (1920, 1080, true), (1280, 720, true),
                 })
        {
            var place = PlaceIn(width, height);

            Assert.True(picture.Show(data, place, rotating), $"{width} x {height}, rotating {rotating}");
            Assert.True(Painted(data, place, rotating).AsSpan().SequenceEqual(picture.Pixels));
        }
    }
}
