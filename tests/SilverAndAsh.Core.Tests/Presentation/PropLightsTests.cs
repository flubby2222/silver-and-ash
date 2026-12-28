using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1446: the candle stands of the rooms burn and light what is around them. Every light belongs to something to see
/// that gives it, goes with it, and no wall lets it through.
/// </summary>
public class PropLightsTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // This close to the flames of a piece a light counts as theirs, in metres. The hall's lights stand a little out from
    // the wall and above their bowls.
    private const float AtTheFlames = 0.5f;

    // The one exception, only for the niches of the hall: their light stands 0.5 m out of the niche, 0.65 m from the
    // candles set back in it.
    private const string NicheFlames = "flammen_nische";
    private const float FromTheNiche = 0.66f;

    private const string Room = """
        #########
        #.......#
        #.......#
        #.......#
        #...P...#
        #.......#
        #.......#
        #.......#
        #########
        """;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Whole levels, as the game builds them. Generating is the slow part, so once.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() =>
        [.. Enumerable.Range(0, 40).Select(seed => new LevelZero(Templates).Build(seed, Balance.Default))]);

    [Fact]
    public void Every_light_of_a_built_level_has_the_flames_that_give_it()
    {
        var withStand = 0;
        var lights = 0;
        var without = new List<string>();
        foreach (var (generated, seed) in Levels.Value.Select((generated, seed) => (generated, seed)))
        {
            var flames = FlameBoxes(generated).ToList();
            withStand += generated.Level.Props.Any(prop => prop.Light is not null) ? 1 : 0;
            foreach (var light in generated.Level.Lights())
            {
                lights++;
                var (nearest, model) = flames.Count == 0
                    ? (float.MaxValue, string.Empty)
                    : flames.Select(flame => (Distance((flame.Min, flame.Max), light.Position), flame.Model)).Min();

                // A niche's light stands out in front of its niche, so that it reaches the room: the flames are set back.
                var limit = model == NicheFlames ? FromTheNiche : AtTheFlames;
                if (nearest > limit)
                {
                    without.Add($"seed {seed}: the {light.Kind} at {light.Position} has no flames ({nearest:0.00} m)");
                }
            }
        }

        Assert.True(without.Count == 0, $"{without.Count} lights without flames: {string.Join("; ", without.Take(5))}");

        // The run of seeds covers both kinds of light: the fittings of the hall and candle stands of the rooms.
        Assert.True(withStand > 0, "No level of these seeds has a candle stand.");
        Assert.True(lights > withStand, "No level of these seeds has a light of the fittings.");
    }

    [Fact]
    public void Every_candle_stand_of_a_built_level_burns_with_the_strong_candle_light()
    {
        var stands = Levels.Value
            .SelectMany(generated => generated.Level.Props.Where(prop => prop.Kind.Light is not null)
                .Select(prop => (generated.Level, Prop: prop)))
            .ToList();

        Assert.NotEmpty(stands);
        Assert.All(stands, stand =>
        {
            Assert.Equal(PropLibrary.CandleStand, stand.Prop.Kind);
            var light = Assert.Single(stand.Level.Lights(), light => light == stand.Prop.Light);
            Assert.Equal(RoomLightKind.Candelabrum, light.Kind);
        });

        // The accepted trial piece #1419: strength 0.8, reach 3.2 m, Messing 5.
        var look = RoomLightLooks.Of(RoomLightKind.Candelabrum);
        Assert.Equal((0.8f, 3.2f), (look.Strength, look.Reach));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_light_of_a_stand_lies_in_the_middle_of_its_flames(int turns)
    {
        var stand = new Prop(PropLibrary.CandleStand, 3f, 5f, 0.5f, turns);
        var flames = BoxOf(PropLibrary.CandleStand.Light!.FlameModel, Matrix4x4.CreateRotationY(turns * MathF.PI / 2f)
            * Matrix4x4.CreateTranslation(3f, 0.5f, 5f));

        Assert.Equal(0f, Distance(flames, stand.Light!.Value.Position));
    }

    [Fact]
    public void A_stand_brings_its_light_and_takes_it_away_and_leaves_the_others()
    {
        var torch = new RoomLight(new Vector3(3f, 1.5f, 3f), RoomLightKind.Torch);
        var barrel = new Prop(PropLibrary.Barrel, 5f, 5f);
        var stand = new Prop(PropLibrary.CandleStand, 7f, 7f);
        var room = LevelParser.Parse(Room).WithLights([torch]);

        var lit = room.WithProps([barrel, stand]);
        Assert.Equal([torch, stand.Light!.Value], lit.Lights());

        // A copy with the same props has each light once, not twice.
        Assert.Equal([torch, stand.Light!.Value], lit.WithProps(lit.Props).Lights());
        Assert.Equal([torch], lit.WithProps([barrel]).Lights());
    }

    [Fact]
    public void A_wall_keeps_the_light_of_a_stand_on_its_side()
    {
        const string twoRooms = """
            #######
            #P.#..#
            #..#..#
            #..#..#
            #######
            """;
        // The stand stands right at the middle wall, in the left room.
        var stand = new Prop(PropLibrary.CandleStand, 5.7f, 5f);
        var level = LevelParser.Parse(twoRooms).WithProps([stand]);
        var grid = RoomLightGrid.Of(level);

        var same = RoomLighting.At(level, grid, new Vector3(4f, 0f, 5f), Vector3.UnitY, 0);
        var beyond = RoomLighting.At(level, grid, new Vector3(8.2f, 0f, 5f), Vector3.UnitY, 0);

        Assert.True(same.X > 0.1f, $"the near floor is dark: {same}");
        Assert.Equal(Vector3.Zero, beyond);
    }

    [Fact]
    public void Twelve_stands_in_one_room_give_the_same_light_wherever_one_stands()
    {
        var stands = Enumerable.Range(0, 12)
            .Select(i => new Prop(PropLibrary.CandleStand, 3f + (i % 4 * 2.4f), 3f + (i / 4 * 4f)))
            .ToList();
        var level = LevelParser.Parse(Room).WithProps(stands);
        var grid = RoomLightGrid.Of(level);

        Assert.Equal(12, level.Lights().Count);
        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                Assert.True(grid.LightsAt(x, z).Count <= RoomLightGrid.MostPerCell);
            }
        }

        // The choice is made per cell from the level alone. Where one cell leaves a stand out that its neighbour takes,
        // the floor steps by less than this from one side of the border to the other.
        var worst = 0f;
        for (var cell = 2; cell < level.Width - 1; cell++)
        {
            for (var at = 2.05f; at < 15.9f; at += 0.1f)
            {
                var edge = cell * Level.CellSize;
                worst = MathF.Max(worst, Step(level, grid, new Vector3(edge - 0.001f, 0f, at), new Vector3(edge + 0.001f, 0f, at)));
                worst = MathF.Max(worst, Step(level, grid, new Vector3(at, 0f, edge - 0.001f), new Vector3(at, 0f, edge + 0.001f)));
            }
        }

        Assert.True(worst < 0.03f, $"a step of {worst:0.000} at a border of cells");
    }

    [Fact]
    public void The_light_of_a_broken_piece_stays_until_the_blow_is_seen()
    {
        // No piece that shines breaks today (the candle stand is iron). A breakable one that shines stands for the next.
        var kind = PropLibrary.Urn with { Light = PropLibrary.CandleStand.Light };
        var urn = new Prop(kind, 9f, 10.4f);
        var world = new GameWorld(LevelParser.Parse(Room).WithProps([urn]), balance: Balance.Default);
        var seen = new PropLights();
        PhotoStudio.Face(world.Player, new Vector3(urn.Centre.X, urn.Top / 2f, urn.Centre.Y));
        Assert.Same(world.Level, seen.Seen(world));

        world.Tick(PlayerInput.None with { Melee = true });
        for (var i = 0; world.Level.Props.Count > 0 && i < 2 * Second; i++)
        {
            world.Tick(PlayerInput.None);
        }

        var piece = Assert.Single(world.Props);
        Assert.Empty(world.Level.Lights());
        var impact = piece.HitTick + PropImpact.DelayTicks(piece.HitBy!.Value, world.Balance);
        Assert.True(world.Ticks < impact, "The blade is seen to arrive later than the world takes it.");
        var lingering = seen.Seen(world);
        Assert.Equal([urn.Light!.Value], lingering.Lights());
        Assert.Same(lingering, seen.Seen(world));
        Assert.True(PropLights.Burns(piece, world.Ticks, world.Balance));

        while (world.Ticks < impact)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Same(world.Level, seen.Seen(world));
        Assert.False(PropLights.Burns(piece, world.Ticks, world.Balance));
    }

    [Fact]
    public void A_piece_that_does_not_shine_leaves_the_picture_of_the_lights_as_it_is()
    {
        var barrel = new Prop(PropLibrary.Barrel, 5f, 5f);
        var stand = new Prop(PropLibrary.CandleStand, 7f, 7f);
        var level = LevelParser.Parse(Room).WithProps([barrel, stand]);

        Assert.True(RoomLightGrid.HoldsFor(level, level.WithProps([stand])));

        Assert.False(RoomLightGrid.HoldsFor(level, level.WithProps([barrel])));
        Assert.False(RoomLightGrid.HoldsFor(level, level.WithLights([stand.Light!.Value with { Kind = RoomLightKind.Torch }])));
        Assert.False(RoomLightGrid.HoldsFor(level, level.WithCells([(2, 2, Cell.Wall)])));
    }

    [Fact]
    public void No_stand_of_a_built_level_pushes_a_light_of_the_fittings_out_of_a_cell()
    {
        var crowded = new List<string>();
        foreach (var (generated, seed) in Levels.Value.Select((generated, seed) => (generated, seed)))
        {
            var level = generated.Level;
            var ofProps = level.Props.Select(prop => prop.Light).OfType<RoomLight>().ToHashSet();
            var bare = level.WithLights(level.Lights().Where(light => !ofProps.Contains(light)));
            var (with, without) = (RoomLightGrid.Of(level), RoomLightGrid.Of(bare));
            for (var x = 0; x < level.Width; x++)
            {
                for (var z = 0; z < level.Depth; z++)
                {
                    var kept = with.LightsAt(x, z).Select(i => level.Lights()[i]).ToHashSet();
                    if (without.LightsAt(x, z).Any(i => !kept.Contains(bare.Lights()[i])))
                    {
                        crowded.Add($"seed {seed}: cell ({x}, {z})");
                    }
                }
            }
        }

        Assert.True(crowded.Count == 0, $"{crowded.Count} cells lose a light: {string.Join("; ", crowded.Take(5))}");
    }

    private static float Step(Level level, RoomLightGrid grid, Vector3 one, Vector3 other) =>
        Vector3.Distance(
            RoomLighting.At(level, grid, one, Vector3.UnitY, 0),
            RoomLighting.At(level, grid, other, Vector3.UnitY, 0));

    // The boxes of all flames that are drawn: those of the fittings and those on props.
    private static IEnumerable<(Vector3 Min, Vector3 Max, string Model)> FlameBoxes(GeneratedLevel generated) =>
        generated.Fittings.Models
            .Where(model => model.Kind == FittedModelKind.Flame)
            .Select(model => (model.Model, model.Placement))
            .Concat(generated.Level.Props.Where(prop => prop.Kind.Light is not null).Select(prop => (
                Model: prop.Kind.Light!.FlameModel,
                Placement: Matrix4x4.CreateRotationY(prop.Turns * MathF.PI / 2f)
                    * Matrix4x4.CreateTranslation(prop.Centre.X, prop.Foot, prop.Centre.Y))))
            .Select(flame =>
            {
                var (min, max) = BoxOf(flame.Model, flame.Placement);
                return (min, max, flame.Model);
            });

    private static (Vector3 Min, Vector3 Max) BoxOf(string model, Matrix4x4 placement)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model}.glb")));
        var corners = parts.SelectMany(part => Enumerable.Range(0, 8).Select(corner => Vector3.Transform(
                part.Pivot + new Vector3(
                    (corner & 1) == 0 ? part.PositionMin.X : part.PositionMax.X,
                    (corner & 2) == 0 ? part.PositionMin.Y : part.PositionMax.Y,
                    (corner & 4) == 0 ? part.PositionMin.Z : part.PositionMax.Z),
                placement)))
            .ToList();
        return (corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
    }

    private static float Distance((Vector3 Min, Vector3 Max) box, Vector3 point) =>
        Vector3.Distance(point, Vector3.Clamp(point, box.Min, box.Max));
}
