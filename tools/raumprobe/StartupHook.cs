// Room trial (issue #1585): shows a room template with fixed wall pieces, niches, pillars, lights and floor zones in a real
// level 0, in the running hidden photo process and without touching a source file or the game's rooms. See raumprobe.sh.
//   RAUM         the template to try, e.g. .../a/boss/great-hall.txt (it replaces the game's template of the same name)
//   RAUM_PLAN    what stands in it, in cells of the template as written (empty: as the generator dresses it today)
//   RAUM_KAMERAS the cameras: name x z lookX lookY lookZ [nogorm] [world], positions in metres from the template's corner
//   RAUM_ZAHLEN  a file for the counts (faces of the room, pieces) of the last camera's world
//   RAUM_BEGEHEN 1: no photos - a trial copy with WalkProbe starts its normal loop in the room, at the first camera
//   RAUM_LAUF    with RAUM_BEGEHEN: a file for the report of a walk over every floor cell, done before the window opens
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

internal class StartupHook
{
    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable("RAUM_BEGEHEN") != "1")
        {
            RaumProbe.Add();
        }
    }
}

public static class RaumProbe
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    // How far a light hangs in front of the wall's face, and how high the flames of candles on a niche's shelf are.
    private const float OffWall = 0.5f;
    private const float FlameHeight = 1.35f;

    private static int _seed = 1;
    private static bool _walked;

    public static void Add()
    {
        var photos = Backing(PhotoScenes.All);
        photos.Clear();                                              // --photo all then takes only these
        foreach (var words in Lines(Need("RAUM_KAMERAS")))
        {
            photos.Add(new PhotoScene(words[0], "room trial", studio => Scene(studio, words)));
        }
    }

    // The world to walk in: the player at the first camera, whoever is in the room an exhibit that stands still.
    public static GameWorld Walk(Balance balance)
    {
        if (!_walked && Environment.GetEnvironmentVariable("RAUM_LAUF") is { Length: > 0 } report)
        {
            _walked = true;
            var (trial, hall) = Entered(balance);
            File.WriteAllLines(report, WalkEveryCell(trial, hall));
        }

        return Entered(balance).World;
    }

    private static (GameWorld World, PlacedRoom Room) Entered(Balance balance)
    {
        var (world, room, exhibits) = Build(balance);
        var corner = new Vector3(room.X * Level.CellSize, 0f, room.Z * Level.CellSize);
        var words = Lines(Need("RAUM_KAMERAS"))[0];
        typeof(Player).GetMethod("PlaceAt", Hidden)!.Invoke(world.Player, [corner + new Vector3(F(words[1]), 0f, F(words[2]))]);
        PhotoStudio.Face(world.Player, corner + new Vector3(F(words[3]), F(words[4]), F(words[5])));
        if (world.Gorm is { } gorm)
        {
            typeof(Gorm).GetProperty(nameof(Gorm.Facing))!.SetValue(gorm, Vector3.Normalize((world.Player.Position - gorm.Position) with { Y = 0f }));
        }

        typeof(GameWorld).GetField("_showroom", Hidden)!.SetValue(world, exhibits ?? new ShowroomExhibits(null, [], [], [], []));
        return (world, room);
    }

    // Row by row from cell to cell, back and forth, as the game ticks. A cell not reached in four seconds is reported.
    private static List<string> WalkEveryCell(GameWorld world, PlacedRoom room)
    {
        var report = new List<string>();
        var reached = 0;
        var cells = room.FloorCells.GroupBy(cell => cell.Z).OrderBy(row => row.Key)
            .SelectMany((row, index) => index % 2 == 0 ? row.OrderBy(cell => cell.X) : row.OrderByDescending(cell => cell.X)).ToList();
        foreach (var (x, z) in cells)
        {
            var goal = world.Level.CellCenter(x, z);
            var ticks = 0;
            float Away() => Vector2.Distance(new Vector2(goal.X, goal.Z), new Vector2(world.Player.Position.X, world.Player.Position.Z));
            for (; ticks < 240 && Away() > 0.3f; ticks++)
            {
                PhotoStudio.Face(world.Player, goal with { Y = world.Player.EyePosition.Y });
                world.Tick(new PlayerInput(new Vector2(ticks / 60 % 2, 1f), Vector2.Zero, Jump: ticks % 90 == 60, Dash: ticks % 120 == 100));
            }

            if (Away() <= 0.3f)
            {
                reached++;
            }
            else
            {
                report.Add(string.Create(CultureInfo.InvariantCulture, $"not reached: cell {x - room.X} {z - room.Z}, {Away():0.00} m short, player at {world.Player.Position - new Vector3(room.X * Level.CellSize, 0f, room.Z * Level.CellSize)}"));
            }
        }

        report.Insert(0, $"{reached} of {cells.Count} cells reached in {world.Ticks} ticks, health {world.Player.Health}");
        foreach (var door in world.Doors.Where(door => door.RoomA == room.Index || door.RoomB == room.Index))
        {
            report.Add($"door {door.Kind} at {string.Join(' ', door.Cells.Select(cell => (cell.X - room.X, cell.Z - room.Z)))}: open {door.IsOpen}");
        }

        return report;
    }

    private static PhotoSetup Scene(PhotoStudio studio, string[] words)
    {
        var (world, room, exhibits) = Build(studio.Balance);
        var corner = new Vector3(room.X * Level.CellSize, 0f, room.Z * Level.CellSize);
        typeof(Player).GetMethod("PlaceAt", Hidden)!.Invoke(world.Player, [corner + new Vector3(F(words[1]), 0f, F(words[2]))]);
        PhotoStudio.Face(world.Player, corner + new Vector3(F(words[3]), F(words[4]), F(words[5])));
        var options = words[6..];
        if (options.Contains("nogorm"))
        {
            typeof(GameWorld).GetField("_gorm", Hidden)!.SetValue(world, null);
        }

        // In a showroom the enemies stand still as exhibits; niches and pillars are drawn only there. So the world lives a
        // moment as a normal one (Gorm notices the player), then gets its exhibits for the picture.
        // Option "gorm=x,z": he stands at rest there instead (metres from the corner), facing the player.
        var stand = options.FirstOrDefault(option => option.StartsWith("gorm=", StringComparison.Ordinal));
        if (stand is not null)
        {
            var at = stand[5..].Split(',');
            var gorm = world.Gorm!;
            var place = corner + new Vector3(F(at[0]), 0f, F(at[1]));
            typeof(Gorm).GetProperty(nameof(Gorm.Position))!.SetValue(gorm, place);
            typeof(Gorm).GetProperty(nameof(Gorm.Facing))!.SetValue(gorm, Vector3.Normalize((world.Player.Position - place) with { Y = 0f }));
        }

        for (var tick = 0; tick < 30 && stand is null; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        typeof(GameWorld).GetField("_showroom", Hidden)!.SetValue(world, exhibits);
        return new PhotoSetup(world) { ShowsOnlyTheWorld = options.Contains("world") };
    }

    private static (GameWorld World, PlacedRoom Room, ShowroomExhibits? Exhibits) Build(Balance balance)
    {
        var path = Need("RAUM");
        var kind = Enum.Parse<RoomKind>(Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(path)))!, true);
        var name = $"{kind.ToString().ToLowerInvariant()}/{Path.GetFileName(path)}";
        var own = RoomTemplateParser.Parse(File.ReadAllText(path), kind, name);
        var templates = RoomTemplateParser.LoadAll(Path.Combine(AppContext.BaseDirectory, "assets", "rooms"))
            .Select(each => each.Name == name ? own : each).ToList();
        var zero = new LevelZero(templates);
        for (var seed = _seed; seed < 2000; seed++)
        {
            var generated = zero.Build(seed, balance);
            if (generated.Rooms.FirstOrDefault(each => each.TemplateName == name && LiesAsWritten(each, own)) is not { } room)
            {
                continue;
            }

            var (world, exhibits) = World(generated, room, seed, balance);
            _seed = seed;                                            // the next world needs no search
            Count(world, exhibits, room, seed);
            return (world, room, exhibits);
        }

        throw new InvalidOperationException($"No seed lays {name} as it is written.");
    }

    // Neither turned nor mirrored: the plan then only needs the room's corner added.
    private static bool LiesAsWritten(PlacedRoom room, RoomTemplate template)
    {
        List<(int X, int Z)> Moved(IReadOnlyList<(int X, int Z)> slots) => slots.Select(slot => (slot.X + room.X, slot.Z + room.Z)).ToList();
        bool Same(IReadOnlyList<(int X, int Z)>? placed, IReadOnlyList<(int X, int Z)> written) => (placed ?? []).ToHashSet().SetEquals(Moved(written));
        return room.Width == template.Width && room.Depth == template.Depth
            && Same(room.BossSlots, template.BossSlots) && Same(room.GhoulSlots, template.GhoulSlots) && Same(room.ChestSlots, template.ChestSlots);
    }

    private static (GameWorld World, ShowroomExhibits? Exhibits) World(GeneratedLevel generated, PlacedRoom room, int seed, Balance balance)
    {
        var tiles = WallTilePlacement.Place(generated).ToList();
        var surfaces = SurfaceVariants.For(generated);
        var plan = Environment.GetEnvironmentVariable("RAUM_PLAN") is { Length: > 0 } file ? Lines(file) : null;
        if (plan is null)
        {
            return (New(generated, generated.Level, seed, balance, surfaces, tiles), null);
        }

        var cells = room.FloorCells.ToHashSet();
        tiles.RemoveAll(tile => cells.Contains((tile.X, tile.Z)));
        var looks = surfaces.Rooms.ToList();
        var lookOf = new Dictionary<(int X, int Z), int>();
        foreach (var each in generated.Rooms)
        {
            foreach (var cell in each.FloorCells)
            {
                lookOf[cell] = each.Index;
            }
        }

        var niches = new List<ExhibitWallNiche>();
        var pillars = new List<ExhibitWallPillar>();
        var columns = new List<ExhibitColumn>();
        var lights = new List<RoomLight>();
        var models = new List<FreeModel>();
        var holes = new List<WallCutout>();
        var layers = new List<string>();
        var look = looks[room.Index];
        var corner = new Vector3(room.X * Level.CellSize, 0f, room.Z * Level.CellSize);
        foreach (var w in plan)
        {
            switch (w[0])
            {
                case "look":                                         // look <wall> <floor> <ceiling> [x0 z0 x1 z1]: a zone, else the room
                    var zone = new RoomLook(E<TextureVariant>(w[1]), E<TextureVariant>(w[2]), E<TextureVariant>(w[3]));
                    if (w.Length == 4)
                    {
                        looks[room.Index] = look = zone;
                        break;
                    }

                    looks.Add(zone);
                    foreach (var cell in cells.Where(c => c.X - room.X >= I(w[4]) && c.Z - room.Z >= I(w[5]) && c.X - room.X <= I(w[6]) && c.Z - room.Z <= I(w[7])))
                    {
                        lookOf[cell] = looks.Count - 1;
                    }

                    break;
                case "tile":                                         // tile <kind> <x> <z> <side>
                    tiles.Add(new WallTile(I(w[2]) + room.X, I(w[3]) + room.Z, E<RoomSide>(w[4]), E<WallTileKind>(w[1])));
                    break;
                case "pillar":                                       // pillar <x> <z> <side>
                    var cellOf = generated.Level[I(w[1]) + room.X, I(w[2]) + room.Z];
                    var (foot, front) = WallPillarLook.Place(generated.Level, I(w[1]) + room.X, I(w[2]) + room.Z, E<RoomSide>(w[3]));
                    pillars.Add(new ExhibitWallPillar(look.Wall, cellOf.CeilingHeight - cellOf.FloorHeight, foot, front));
                    break;
                case "pillarat":                                     // pillarat <x> <z> <side> in metres: on the border of two cells
                    pillars.Add(new ExhibitWallPillar(look.Wall, 6f, corner + new Vector3(F(w[1]), 0f, F(w[2])), Inward(E<RoomSide>(w[3]))));
                    break;
                case "hole":                                         // hole <x> <z> <side> <bottom> <top> [<from> <to>]: opens the wall for a wall piece set with "model"
                    holes.Add(new WallCutout(I(w[1]) + room.X, I(w[2]) + room.Z, E<RoomSide>(w[3]), w.Length > 6 ? F(w[6]) : 0f, w.Length > 7 ? F(w[7]) : Level.CellSize, F(w[4]), F(w[5])));
                    break;
                case "moss" or "earth":                              // moss|earth <x> <y> <z> <reach> <strength 0..1> [<how much a metre up counts>] (needs a game with layers)
                    layers.Add(Line("spot", corner + new Vector3(F(w[1]), F(w[2]), F(w[3])), F(w[4]), w[0] == "moss" ? F(w[5]) : 0f, w[0] == "earth" ? F(w[5]) : 0f, w.Length > 6 ? F(w[6]) : 1f));
                    break;
                case "soot" or "water":                              // soot|water <x> <y> <z> <side> <length> <width>: up from a flame, down from a leak
                    var into = Inward(E<RoomSide>(w[4]));
                    layers.Add(Line("stain", corner + new Vector3(F(w[1]), F(w[2]), F(w[3])), F(w[5]), into.X, into.Z, F(w[6]), w[0] == "soot" ? 1f : 2f));
                    break;
                case "model" or "prop":                              // model <file.glb>[:part,part] <x> <y> <z> <degrees about y> in metres; path from the plan's folder; a prop takes no moss
                    var name = w[1].Split(':');
                    var glb = Path.GetFullPath(name[0], Path.GetDirectoryName(Path.GetFullPath(Need("RAUM_PLAN")))!);
                    models.Add(new FreeModel(glb, name.Length > 1 ? name[1] : "", Matrix4x4.CreateRotationY(F(w[5]) * MathF.PI / 180f) * Matrix4x4.CreateTranslation(corner + new Vector3(F(w[2]), F(w[3]), F(w[4]))), w[0] == "model"));
                    break;
                case "light":                                        // light <kind> <x> <y> <z> in metres: the flame of a model that stands there
                    lights.Add(new RoomLight(corner + new Vector3(F(w[2]), F(w[3]), F(w[4])), E<RoomLightKind>(w[1]), lights.Count * 7));
                    break;
                case "column":                                       // column <stage> <x> <z> in metres: an extra one, or instead of the one that stands there
                    columns.Add(new ExhibitColumn(E<ColumnStage>(w[1]), new Vector3(F(w[2]) + (room.X * Level.CellSize), 0f, F(w[3]) + (room.Z * Level.CellSize)), 0f));
                    break;
                case "niche":                                        // niche <form> <filling> <x> <z> <side> [lit]
                    var (at, facing) = WallPillarLook.Place(generated.Level, I(w[3]) + room.X, I(w[4]) + room.Z, E<RoomSide>(w[5]));
                    niches.Add(new ExhibitWallNiche(look.Wall, WallNicheSize.Room, at, facing) { Form = E<WallNicheForm>(w[1]), Filling = E<WallNicheFilling>(w[2]) });
                    if (w.Length > 6)
                    {
                        lights.Add(new RoomLight(at + (facing * OffWall) + new Vector3(0f, FlameHeight, 0f), RoomLightKind.Candelabrum, lights.Count * 7));
                    }

                    break;
                default:
                    throw new FormatException($"The plan knows no '{w[0]}'.");
            }
        }

        Layers.Set(layers);
        var level = generated.Level.WithLights([.. generated.Level.Lights(), .. lights]);
        level = level.WithWallCutouts([.. level.WallCutouts, .. niches.Select(WallNicheLook.HoleOf).OfType<WallCutout>(), .. holes]);
        level = level.WithColumns(level.Columns.Where(each => !columns.Any(own => Vector2.Distance(each.Centre, new Vector2(own.Position.X, own.Position.Z)) < 0.5f)));
        var exhibits = new ShowroomExhibits(null, [], [], [], []) { WallNiches = niches, WallPillars = pillars, Columns = columns, CeilingArches = new FreeModels(models) };
        return (New(generated, level, seed, balance, SurfaceVariants.Of(looks, lookOf), tiles), exhibits);
    }

    private static string Line(string word, Vector3 at, params float[] numbers) =>
        string.Join(' ', [word, .. new[] { at.X, at.Y, at.Z }.Concat(numbers).Select(number => number.ToString("0.####", CultureInfo.InvariantCulture))]);

    private static GameWorld New(
        GeneratedLevel generated, Level level, int seed, Balance balance, SurfaceVariants surfaces, IReadOnlyList<WallTile> tiles) =>
        new(level, seed, balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well, generated.Teleporters)
        {
            Surfaces = surfaces,
            WallTiles = tiles,
        };

    private static Vector3 Inward(RoomSide side) => side switch
    {
        RoomSide.North => Vector3.UnitZ,
        RoomSide.South => -Vector3.UnitZ,
        RoomSide.West => Vector3.UnitX,
        _ => -Vector3.UnitX,
    };

    // What the room is made of, for the triangle count (zaehlen.py adds the models).
    private static void Count(GameWorld world, ShowroomExhibits? exhibits, PlacedRoom room, int seed)
    {
        if (Environment.GetEnvironmentVariable("RAUM_ZAHLEN") is not { Length: > 0 } file)
        {
            return;
        }

        var cells = room.FloorCells.ToHashSet();
        var tiles = world.WallTiles.Where(tile => cells.Contains((tile.X, tile.Z))).ToList();
        var faces = LevelGeometry.Build(WallTileLook.WithHoles(world.LevelAsBuilt, tiles)).Where(face => cells.Contains(LevelGeometry.CellOf(face))).ToList();
        var look = world.Surfaces.Rooms[room.Index];
        var lines = new List<string> { $"# seed {seed}, room at cell {room.X},{room.Z}, look {look}", $"faces {faces.Count}", $"lights {world.Level.Lights().Count()}" };
        foreach (var column in world.Level.Columns)
        {
            lines.Add($"# column {column.X - (room.X * Level.CellSize)} {column.Z - (room.Z * Level.CellSize)}");
            lines.Add("model column_intact.glb");
        }

        foreach (var tile in tiles)
        {
            lines.Add($"# tile {tile.Kind} {tile.X - room.X} {tile.Z - room.Z} {tile.Side}");
            lines.AddRange(tile.Shape.Modules.Select(module => $"model {WallTileLook.FileName(module)}"));
        }

        foreach (var niche in exhibits?.WallNiches ?? [])
        {
            lines.Add($"model {WallNicheLook.FileName(niche.Form, niche.Size, niche.Variant)}");
            if (WallNicheFillingLook.FileName(niche.Filling) is { } filling)
            {
                lines.Add($"model {filling}");
            }
        }

        lines.AddRange(((exhibits?.CeilingArches as FreeModels)?.Models ?? []).Select(model => $"model {model.File}{(model.Parts.Length > 0 ? ":" + model.Parts : "")}"));
        lines.AddRange((exhibits?.WallPillars ?? []).Select(pillar => $"model {WallPillarLook.FileName(pillar.Variant, pillar.CeilingHeight)}"));
        File.WriteAllLines(file, lines);
    }

    private static string Need(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : throw new InvalidOperationException($"{name} is missing.");

    // A line "include <file>" stands for the lines of that file (path from the folder of the including one).
    private static List<string[]> Lines(string file) => File.ReadAllLines(file)
        .Select(line => line.Split('#')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length > 0)
        .SelectMany(words => words[0] == "include" ? Lines(Path.GetFullPath(words[1], Path.GetDirectoryName(Path.GetFullPath(file))!)) : [words]).ToList();

    private static T E<T>(string word) where T : struct, Enum => Enum.Parse<T>(word, true);

    private static int I(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper) =>
        wrapper as List<T> ?? (List<T>)wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType)).GetValue(wrapper)!;
}

/// <summary>A model file that is not in the game, which of its parts to show (empty: all), where it stands, and whether it is stone (takes the layers).</summary>
internal sealed record FreeModel(string File, string Parts, Matrix4x4 Place, bool Stone);

/// <summary>Moss, earth, soot and water, if the game that runs is a trial copy that draws them (Probe.LayerProbe); see schichten/bauen.sh of #1585.</summary>
internal static class Layers
{
    private static readonly Type? Probe = Assembly.GetEntryAssembly()!.GetType("SilverAndAsh.Game.Probe.LayerProbe");

    public static void Set(IReadOnlyList<string> lines)
    {
        if (Probe is null && lines.Count > 0)
        {
            throw new InvalidOperationException("The plan has layers, but this game draws none: build one with schichten/bauen.sh and set SPIEL.");
        }

        Probe?.GetMethod("Set")!.Invoke(null, [lines]);
    }

    public static void On(bool on) => Probe?.GetMethod("Blocks")!.Invoke(null, [on]);
}

/// <summary>
/// The free models of the plan. They pose as the showroom's ceiling arches: the game asks for that list once a frame, in the
/// middle of drawing the figures (WorldPainter), and this list then draws its models itself and hands out no arch at all.
/// </summary>
internal sealed class FreeModels(IReadOnlyList<FreeModel> models) : IReadOnlyList<ExhibitCeilingArch>
{
    // Models stay loaded from scene to scene: the window is the same one.
    private static readonly Dictionary<string, (object Model, IReadOnlyList<string> Parts)> Loaded = [];
    private static readonly Type Textured = Assembly.GetEntryAssembly()!.GetType("SilverAndAsh.Game.Rendering.TexturedModel", true)!;
    private static readonly MethodInfo Draw = Textured.GetMethod("DrawPart", [typeof(int), typeof(Matrix4x4), typeof(float), typeof(int?), typeof(Vector2), typeof(bool)])!;

    public IReadOnlyList<FreeModel> Models => models;

    public int Count => 0;

    public ExhibitCeilingArch this[int index] => throw new ArgumentOutOfRangeException(nameof(index));

    public IEnumerator<ExhibitCeilingArch> GetEnumerator()
    {
        foreach (var each in models)
        {
            if (!Loaded.TryGetValue(each.File, out var model))
            {
                Loaded[each.File] = model = Load(each.File);
            }

            if (!each.Stone)
            {
                Layers.On(false);
            }

            var pivots = ((Rig)Textured.GetProperty("Rig")!.GetValue(model.Model)!).Pivots;
            for (var part = 0; part < model.Parts.Count; part++)
            {
                if (each.Parts.Length == 0 || each.Parts.Split(',').Contains(model.Parts[part]))
                {
                    // Embers shine on their own; everything else takes the light of the room.
                    Draw.Invoke(model.Model, [part, Matrix4x4.CreateTranslation(pivots[part]) * each.Place, 1f, null, Vector2.Zero, model.Parts[part] == "coals"]);
                }
            }

            if (!each.Stone)
            {
                Layers.On(true);
            }
        }

        return Enumerable.Empty<ExhibitCeilingArch>().GetEnumerator();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    // The game only loads files that stand in the checksum list beside them: a copy in the temporary folder gets its own list.
    private static (object Model, IReadOnlyList<string> Parts) Load(string file)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "raumprobe-" + Path.GetFileNameWithoutExtension(file))).FullName;
        var copy = Path.Combine(folder, Path.GetFileName(file));
        var bytes = File.ReadAllBytes(file);
        File.WriteAllBytes(copy, bytes);
        File.WriteAllText(Path.Combine(folder, ModelChecksums.FileName), ModelChecksums.LineFor(Path.GetFileName(file), bytes) + "\n");
        var parts = GlbScene.Read(bytes).Select(part => new RigPart(part.Name, null)).ToList();
        var model = Textured.GetMethod("TryLoad")!.Invoke(null, [copy, parts, null, null])
            ?? throw new InvalidOperationException($"The game does not take {file}.");
        return (model, parts.Select(part => part.Name).ToList());
    }
}
