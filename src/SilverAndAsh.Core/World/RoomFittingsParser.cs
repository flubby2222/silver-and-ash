using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Reads the fixed fittings of a room (issue #1585) from the file beside its template: the same name with the ending
/// <see cref="Extension"/>. One piece per line, first its word, then its values; <c>#</c> begins a comment. All words are
/// in one table, described in docs/level-format.md. Everything that cannot be right - an unknown
/// word, a missing model, a place outside the room - is refused here with its line, not found out in the middle of a run.
/// </summary>
public static class RoomFittingsParser
{
    /// <summary>The ending of a file with fittings.</summary>
    public const string Extension = ".fittings";

    // Every word a line can begin with. A new kind of piece is one more line here.
    private static readonly Dictionary<string, Action<Reading, Words>> Readers = new(StringComparer.Ordinal)
    {
        ["look"] = ReadLook,
        ["gate"] = ReadGate,
        ["stairs"] = ReadStairs,
        ["group"] = BeginGroup,
        ["end"] = EndGroup,
        ["body"] = ReadBody,
        ["tile"] = ReadTile,
        ["niche"] = ReadNiche,
        ["pillar"] = ReadPillar,
        ["hole"] = ReadHole,
        ["model"] = (reading, words) => ReadModel(reading, words, FittedModelKind.Stone),
        ["prop"] = (reading, words) => ReadModel(reading, words, FittedModelKind.Prop),
        ["masonry"] = ReadMasonry,
        ["flame"] = (reading, words) => ReadModel(reading, words, FittedModelKind.Flame),
        ["breakable"] = ReadBreakable,
        ["light"] = ReadLight,
        ["moss"] = (reading, words) => ReadRound(reading, words, SurfaceLayerKind.Moss),
        ["earth"] = (reading, words) => ReadRound(reading, words, SurfaceLayerKind.Earth),
        ["damp"] = (reading, words) => ReadRound(reading, words, SurfaceLayerKind.Damp),
        ["soot"] = (reading, words) => ReadStreak(reading, words, SurfaceLayerKind.Soot),
        ["water"] = (reading, words) => ReadStreak(reading, words, SurfaceLayerKind.Water),
    };

    /// <summary>
    /// <paramref name="template"/>, read from <paramref name="file"/>, with the fittings from the file beside it - or as it
    /// is if there is none. The models are looked for in assets/models/, beside the folder of the rooms.
    /// </summary>
    /// <exception cref="LevelFormatException">If the fittings cannot be read.</exception>
    public static RoomTemplate WithFittingsBeside(RoomTemplate template, string file)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(file);
        var fittings = Path.ChangeExtension(file, Extension);
        if (!File.Exists(fittings))
        {
            return template;
        }

        var models = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "..", "..", "models");
        return template.WithFittings(Parse(
            File.ReadAllText(fittings), Path.ChangeExtension(template.Name, Extension), template,
            model => File.Exists(Path.Combine(models, $"{model}.glb"))));
    }

    /// <summary>
    /// Reads fittings for <paramref name="template"/> from <paramref name="text"/>. <paramref name="name"/> (e.g.
    /// "boss/great-hall.fittings") appears in error messages; <paramref name="modelExists"/> says whether there is a model
    /// of a name.
    /// </summary>
    /// <exception cref="LevelFormatException">With the line, if something in it cannot be right.</exception>
    public static RoomFittings Parse(string text, string name, RoomTemplate template, Func<string, bool> modelExists)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(modelExists);

        var reading = new Reading(name, template, modelExists);
        var lines = text.Split('\n');   // A '\r' before it is a space like any other to the words.
        for (var index = 0; index < lines.Length; index++)
        {
            var words = lines[index].Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                continue;
            }

            var line = new Words(name, index + 1, words);
            if (!Readers.TryGetValue(line.Word, out var read))
            {
                throw line.Problem($"Unknown word '{line.Word}'. Allowed: {string.Join(", ", Readers.Keys)}.");
            }

            read(reading, line);
            line.CheckAllRead();
        }

        return reading.Finish();
    }

    private static void ReadLook(Reading reading, Words words)
    {
        var look = new RoomLook(
            Variant(words, SurfaceKind.Wall), Variant(words, SurfaceKind.Floor), Variant(words, SurfaceKind.Ceiling));
        if (!reading.AllowsEarth && Enum.GetValues<SurfaceKind>().Any(kind => look.For(kind) == TextureVariant.Earth))
        {
            throw words.Problem("Earth lies only behind the walls of the castle: in a secret room.");
        }

        if (!words.HasMore)
        {
            reading.Looks.Add(new FittedLook(look));
            return;
        }

        var (from, to) = (words.Cell(), words.Cell());
        reading.CheckInside(words, from);
        reading.CheckInside(words, to);
        if (from.X > to.X || from.Z > to.Z)
        {
            throw words.Problem("The first cell of a look must lie to the north-west of the last.");
        }

        reading.Looks.Add(new FittedLook(look, from, to));
    }

    private static TextureVariant Variant(Words words, SurfaceKind kind)
    {
        var variant = words.Name<TextureVariant>($"variant of the {kind.ToString().ToLowerInvariant()}");
        return TextureVariants.WithEarth(kind).Contains(variant)
            ? variant
            : throw words.Problem($"There is no {kind.ToString().ToLowerInvariant()} {variant}.");
    }

    private static void ReadGate(Reading reading, Words words)
    {
        var (first, last) = (words.Cell(), words.Cell());
        reading.CheckInside(words, first);
        reading.CheckInside(words, last);
        if ((first.X != last.X && first.Z != last.Z) || !reading.IsWall(first) || !reading.IsWall(last))
        {
            throw words.Problem("A gate lies in one wall: both ends must be wall cells of one row or column.");
        }

        if (reading.Gate is not null)
        {
            throw words.Problem("Second 'gate' line; name it only once.");
        }

        reading.Gate = new FittedGate(first, last);
    }

    // Where the staircase rises after the boss (issue #1813). At a corner of four cells, because the ceiling is left open
    // over whole cells and the hole is wider than one.
    private static void ReadStairs(Reading reading, Words words)
    {
        var place = words.Pair();
        reading.CheckInside(words, new Vector3(place.X, 0f, place.Y));
        if (reading.Template.Kind != RoomKind.Boss)
        {
            throw words.Problem("Only a boss room has a staircase.");
        }

        var cells = Stairs.CellsAt(place);
        if (cells.Count != 4 || place / Level.CellSize != Vector2.Round(place / Level.CellSize) || cells.Any(reading.IsWall))
        {
            throw words.Problem("The staircase rises at a corner of four open cells.");
        }

        if (reading.Stairs is not null)
        {
            throw words.Problem("Second 'stairs' line; name it only once.");
        }

        reading.Stairs = place;
    }

    private static void BeginGroup(Reading reading, Words words)
    {
        if (reading.Group is not null)
        {
            throw words.Problem("A group inside a group: write 'end' first.");
        }

        var atGate = words.HasMore;
        if (atGate && words.Text("group") is var kind && kind != "gate")
        {
            throw words.Problem($"Unknown group '{kind}'. Write 'group' or 'group gate'.");
        }

        if (atGate && reading.Gate is null)
        {
            throw words.Problem("'group gate' needs a 'gate' line above it.");
        }

        (reading.Group, reading.GroupLine, reading.GroupAtGate) = ([], words.Line, atGate);
    }

    private static void EndGroup(Reading reading, Words words)
    {
        if (reading.Group is not { } pieces)
        {
            throw words.Problem("'end' without a 'group' above it.");
        }

        if (pieces.Count == 0)
        {
            throw words.Problem("The group is empty.");
        }

        reading.Groups.Add(new FittingGroup(pieces, reading.GroupAtGate));
        reading.Group = null;
    }

    // A prop of the room (issue #1855). Only a round one that breaks: its body stays the one of its kind however it is turned.
    private static void ReadBreakable(Reading reading, Words words)
    {
        var name = words.Text("prop");
        var allowed = PropLibrary.Kinds.Where(kind => kind.Breaks && kind.Node is null && kind.Body.IsRound).ToList();
        var kind = allowed.Find(kind => kind.Name == name)
            ?? throw words.Problem($"There is no round prop '{name}' that breaks. Allowed: {string.Join(", ", allowed.Select(kind => kind.Name))}.");
        var position = reading.Place(words);
        reading.Add(new FittedProp(kind, position, words.Number("degrees")));
    }

    private static void ReadBody(Reading reading, Words words)
    {
        var model = reading.Model(words);
        var form = words.Text("form");
        var body = form switch
        {
            "round" => Round(words.Positive("radius")),
            "box" => new FittedBody(words.Pair(), words.Pair(), 0f, 0f, IsRound: false),
            _ => throw words.Problem($"Unknown form '{form}'. Write 'round <radius>' or 'box <x0> <z0> <x1> <z1>'."),
        };
        body = body with { Bottom = words.Number("bottom"), Top = words.Number("top") };
        if (!(body.Min.X < body.Max.X && body.Min.Y < body.Max.Y && body.Bottom < body.Top))
        {
            throw words.Problem("A body needs its smaller numbers first: x0 < x1, z0 < z1, bottom < top.");
        }

        if (!reading.Bodies.TryAdd(model, body))
        {
            throw words.Problem($"Second body of '{model}'; name it only once.");
        }

        static FittedBody Round(float radius) => new(new Vector2(-radius), new Vector2(radius), 0f, 0f, IsRound: true);
    }

    private static void ReadTile(Reading reading, Words words)
    {
        var kind = words.Name<WallTileKind>("wall piece");
        var (x, z, side) = reading.Wall(words);
        reading.UseWall(words, (x, z), side);
        var cell = reading.Template.CellAt(x, z);
        if (WallTileShape.Of(kind).Top > cell.CeilingHeight - cell.FloorHeight)
        {
            throw words.Problem($"The wall piece {kind} is higher than the room.");
        }

        reading.Add(new FittedTile(x, z, side, kind));
    }

    private static void ReadNiche(Reading reading, Words words)
    {
        var form = words.Name<WallNicheForm>("form of niche");
        var filling = words.Name<WallNicheFilling>("filling");
        var (x, z, side) = reading.Wall(words);
        reading.UseWall(words, (x, z), side);
        var isLit = words.HasMore;
        if (isLit && words.Text("state") is var state && state != "lit")
        {
            throw words.Problem($"Unknown state '{state}' of a niche. Write 'lit' or nothing.");
        }

        if (!WallNicheShape.Fits(form, filling))
        {
            throw words.Problem($"A niche of form {form} takes no {filling}.");
        }

        reading.Add(new FittedNiche(x, z, side, form, filling, isLit));
    }

    private static void ReadPillar(Reading reading, Words words)
    {
        var place = words.Pair();
        var side = words.Name<RoomSide>("side");
        var position = new Vector3(place.X, 0f, place.Y);
        reading.CheckInside(words, position);
        reading.Add(new FittedPillar(position, side));
    }

    private static void ReadHole(Reading reading, Words words)
    {
        var (x, z, side) = reading.Wall(words);
        reading.UseWall(words, (x, z), side);
        var (bottom, top) = (words.Number("lower edge"), words.Number("upper edge"));
        var (from, to) = words.HasMore ? (words.Number("start"), words.Number("end")) : (0f, Level.CellSize);
        var cell = reading.Template.CellAt(x, z);
        if (!(bottom >= 0f && bottom < top && top <= cell.CeilingHeight - cell.FloorHeight && from >= 0f && from < to && to <= Level.CellSize))
        {
            throw words.Problem("The hole does not lie within its wall field.");
        }

        reading.Add(new FittedHole(x, z, side, from, to, bottom, top));
    }

    private static void ReadModel(Reading reading, Words words, FittedModelKind kind)
    {
        var model = reading.Model(words);
        var position = reading.Place(words);
        reading.Add(new FittedModel(model, position, words.Number("degrees"), kind));
    }

    // The edge of a broken wall: one model for each variant of the wall it carries on.
    private static void ReadMasonry(Reading reading, Words words)
    {
        var name = words.Text("model");
        var piece = new FittedModel(name, Vector3.Zero, 0f, FittedModelKind.Stone) { FollowsMasonry = true };
        foreach (var wall in TextureVariants.Of(SurfaceKind.Wall))
        {
            reading.CheckModel(words, piece.FileFor(wall));
        }

        var position = reading.Place(words);
        reading.Add(piece with { Position = position, Degrees = words.Number("degrees") });
    }

    private static void ReadLight(Reading reading, Words words)
    {
        var kind = words.Name<RoomLightKind>("light");
        reading.Add(new FittedLight(kind, reading.Place(words)));
    }

    private static void ReadRound(Reading reading, Words words, SurfaceLayerKind kind)
    {
        var position = reading.Place(words);
        var (reach, strength) = (words.Number("reach"), words.Number("strength"));
        var weight = words.HasMore ? words.Number("weight") : 1f;
        reading.Add(Layer(words, () => SurfaceLayer.Round(kind, position, reach, strength, weight)));
    }

    private static void ReadStreak(Reading reading, Words words, SurfaceLayerKind kind)
    {
        var position = reading.Place(words);
        var side = words.Name<RoomSide>("side");
        var (length, width) = (words.Number("length"), words.Number("width"));
        reading.Add(Layer(words, () => SurfaceLayer.OnWall(kind, position, side, length, width)));
    }

    // The layer says itself what its numbers may be; the line comes from here.
    private static FittedLayer Layer(Words words, Func<SurfaceLayer> make)
    {
        try
        {
            return new FittedLayer(make());
        }
        catch (ArgumentException problem)
        {
            throw words.Problem(problem.Message);
        }
    }

    // What has been read so far, and what the lines are checked against.
    private sealed class Reading(string name, RoomTemplate template, Func<string, bool> modelExists)
    {
        private readonly HashSet<(int X, int Z, RoomSide Side)> _usedWalls = [];

        public RoomTemplate Template => template;

        // Only what lies behind the walls was dug out of the earth.
        public bool AllowsEarth => template.Kind == RoomKind.Secret;

        public List<FittedLook> Looks { get; } = [];

        public List<FittingGroup> Groups { get; } = [];

        public Dictionary<string, FittedBody> Bodies { get; } = new(StringComparer.Ordinal);

        public FittedGate? Gate { get; set; }

        public Vector2? Stairs { get; set; }

        // The group being read, or null between groups: a piece there is a group of its own.
        public List<Fitting>? Group { get; set; }

        public int GroupLine { get; set; }

        public bool GroupAtGate { get; set; }

        public void Add(Fitting piece)
        {
            if (Group is { } group)
            {
                group.Add(piece);
            }
            else
            {
                Groups.Add(new FittingGroup([piece]));
            }
        }

        public RoomFittings Finish()
        {
            if (Group is not null)
            {
                throw new LevelFormatException(name, GroupLine, "The group has no 'end'.");
            }

            Fitting WithBody(Fitting piece) =>
                piece is FittedModel model && Bodies.TryGetValue(model.Model, out var body) ? model with { Body = body } : piece;

            return new RoomFittings
            {
                Looks = Looks,
                Groups = [.. Groups.Select(group => group with { Pieces = [.. group.Pieces.Select(WithBody)] })],
                Gate = Gate,
                Stairs = Stairs,
                Plan = RoomPlan.Of(template.Width, template.Depth),
            };
        }

        public bool IsWall((int X, int Z) cell) => template.CellAt(cell.X, cell.Z).IsSolid;

        public void CheckInside(Words words, (int X, int Z) cell)
        {
            if (cell.X < 0 || cell.X >= template.Width || cell.Z < 0 || cell.Z >= template.Depth)
            {
                throw words.Problem($"Cell {cell.X}/{cell.Z} lies outside the room of {template.Width} x {template.Depth} cells.");
            }
        }

        public void CheckInside(Words words, Vector3 place)
        {
            var (width, depth) = (template.Width * Level.CellSize, template.Depth * Level.CellSize);
            if (place.X < 0f || place.X > width || place.Z < 0f || place.Z > depth || place.Y < 0f || place.Y > template.CeilingHeight)
            {
                throw words.Problem(string.Create(
                    CultureInfo.InvariantCulture, $"The place {place.X}/{place.Y}/{place.Z} m lies outside the room of {width} x {depth} m."));
            }
        }

        public Vector3 Place(Words words)
        {
            var place = new Vector3(words.Number("x"), words.Number("height"), words.Number("z"));
            CheckInside(words, place);
            return place;
        }

        public string Model(Words words)
        {
            var model = words.Text("model");
            CheckModel(words, model);
            return model;
        }

        public void CheckModel(Words words, string model)
        {
            if (!modelExists(model))
            {
                throw words.Problem($"There is no model assets/models/{model}.glb.");
            }
        }

        // An open cell and the side its wall is on.
        public (int X, int Z, RoomSide Side) Wall(Words words)
        {
            var cell = words.Cell();
            CheckInside(words, cell);
            var side = words.Name<RoomSide>("side");
            var behind = WallTilePlacement.Behind(cell.X, cell.Z, side);
            if (IsWall(cell) || behind.X < 0 || behind.X >= template.Width || behind.Z < 0 || behind.Z >= template.Depth || !IsWall(behind))
            {
                throw words.Problem($"Cell {cell.X}/{cell.Z} is no open cell with a wall on its {side} side.");
            }

            return (cell.X, cell.Z, side);
        }

        public void UseWall(Words words, (int X, int Z) cell, RoomSide side)
        {
            if (!_usedWalls.Add((cell.X, cell.Z, side)))
            {
                throw words.Problem($"The {side} wall of cell {cell.X}/{cell.Z} already has a tile, niche or hole.");
            }
        }
    }

    // One line: its word and the values behind it, read one after the other.
    private sealed class Words(string name, int line, string[] words)
    {
        private int _next = 1;

        public int Line => line;

        public string Word => words[0];

        public bool HasMore => _next < words.Length;

        public LevelFormatException Problem(string problem) => new(name, line, problem);

        public void CheckAllRead()
        {
            if (HasMore)
            {
                throw Problem($"'{words[_next]}' is one value too many for '{Word}'.");
            }
        }

        public string Text(string what) => HasMore ? words[_next++] : throw Problem($"The {what} of '{Word}' is missing.");

        public float Number(string what)
        {
            var text = Text(what);
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && float.IsFinite(number)
                ? number
                : throw Problem($"The {what} of '{Word}' is no number: '{text}'.");
        }

        public float Positive(string what) => Number(what) is var number && number > 0f
            ? number
            : throw Problem($"The {what} of '{Word}' must be more than 0.");

        public Vector2 Pair() => new(Number("x"), Number("z"));

        public (int X, int Z) Cell() => (Whole("column"), Whole("row"));

        public T Name<T>(string what)
            where T : struct, Enum
        {
            var text = Text(what);
            foreach (var value in Enum.GetValues<T>())
            {
                if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }

            throw Problem($"Unknown {what} '{text}'. Allowed: {string.Join(", ", Enum.GetNames<T>().Select(known => known.ToLowerInvariant()))}.");
        }

        private int Whole(string what)
        {
            var text = Text(what);
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw Problem($"The {what} of '{Word}' is no cell number: '{text}'.");
        }
    }
}
