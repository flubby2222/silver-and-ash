// How often two combat rooms in a row have the same concept (issue #1011), and what the rule against it does to the
// levels: the same seeds once with the rule and once without it (then no room has a concept). A developer tool, not part
// of the game: it builds the bare levels with the LevelGenerator of SilverAndAsh.Core; nothing is played and no file is
// changed. Useful whenever rooms are added or get another concept.
//
//   dotnet run tools/room-concepts.cs -- [--seeds 1000] [--same crossroads=blind-corners,...]
//
// Run it from the repository folder. Levels are those of the seeds 1 to --seeds. "In a row" means joined directly or
// through a corridor. --same treats two concepts as one, to see whether fewer concepts would do. "Loops" are the ways
// beyond a tree (layout.maxLoops). Exit code 1 if the rule is broken or a level cannot be built.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var same = (Option("--same") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries)
    .Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => pair[1]);
var layout = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance.Layout;
var templates = RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms"))
    .Select(room => room.Concept is { } concept && same.TryGetValue(concept, out var other) ? room.WithConcept(room.Layout, other, room.Idea) : room)
    .ToList();
var concepts = templates.Where(room => room.Kind == RoomKind.Combat).ToDictionary(room => room.Name, room => room.Concept);
var plain = templates.Select(room => room.WithConcept(RoomLayout.None, null, null)).ToList();
foreach (var unknown in same.Keys.Concat(same.Values).Where(name => !concepts.ContainsValue(name) && !same.ContainsKey(name)))
{
    Console.Error.WriteLine($"no combat room has the concept '{unknown}'");
    return 2;
}

var (without, with) = (new Tally(), new Tally());
var (changed, changedForNothing) = (0, 0);
for (var seed = 1; seed <= seeds; seed++)
{
    var before = Build(plain, seed, without);
    var after = Build(templates, seed, with);
    if (before is null || after is null || Describe(before) == Describe(after))
    {
        continue;
    }

    changed++;
    changedForNothing += Repeats(before) == 0 ? 1 : 0;
}

Console.WriteLine($"Levels of the seeds 1..{seeds}; concepts of the combat rooms: {string.Join(", ", concepts.Select(pair => $"{pair.Key} {pair.Value ?? "none"}"))}");
Console.WriteLine($"Levels that differ: {changed} of {seeds} ({100.0 * changed / seeds:0.0} %), {changedForNothing} of them without a repeated concept before");
Console.WriteLine();
Console.WriteLine("| | without the rule | with the rule |");
Console.WriteLine("|---|---|---|");
Row("levels not built", tally => $"{tally.NotBuilt}");
Row("pairs of combat rooms in a row", tally => $"{tally.Pairs}");
Row("pairs with the same concept", tally => $"{tally.Repeats} ({100.0 * tally.Repeats / Math.Max(1, tally.Pairs):0.0} %)");
Row("levels with such a pair", tally => $"{tally.LevelsWithRepeats}");
Row("combat rooms per level", tally => Average(tally.CombatRooms));
Row("corridors per level", tally => Average(tally.Corridors));
Row("loops per level", tally => Average(tally.Loops));
Row("levels with 0 / 1 / 2+ loops", tally => $"{tally.Loops.Count(loops => loops == 0)} / {tally.Loops.Count(loops => loops == 1)} / {tally.Loops.Count(loops => loops >= 2)}");
Row("rooms from the start to the boss", tally => Average(tally.BossDistance));
foreach (var name in concepts.Keys)
{
    Row($"share of {name}", tally => $"{100.0 * tally.Templates.GetValueOrDefault(name) / Math.Max(1, tally.Templates.Values.Sum()):0.0} %");
}

return with.Repeats == 0 && with.NotBuilt == 0 ? 0 : 1;

void Row(string name, Func<Tally, string> value) => Console.WriteLine($"| {name} | {value(without)} | {value(with)} |");

static string Average(List<int> values) => $"{values.DefaultIfEmpty(0).Average():0.00} ({values.DefaultIfEmpty(0).Min()} - {values.DefaultIfEmpty(0).Max()})";

GeneratedLevel? Build(List<RoomTemplate> rooms, int seed, Tally tally)
{
    GeneratedLevel level;
    try
    {
        level = LevelGenerator.Generate(rooms, seed, layout);
    }
    catch (InvalidOperationException)
    {
        tally.NotBuilt++;
        return null;
    }

    var repeats = Repeats(level);
    tally.Pairs += InARow(level).Count;
    tally.Repeats += repeats;
    tally.LevelsWithRepeats += repeats > 0 ? 1 : 0;
    tally.CombatRooms.Add(level.Rooms.Count(room => room.Kind == RoomKind.Combat));
    tally.Corridors.Add(level.Rooms.Count(room => room.Kind == RoomKind.Corridor));
    tally.Loops.Add(level.Doors.Count - (level.Rooms.Count - 1));
    tally.BossDistance.Add(level.Rooms.Single(room => room.Kind == RoomKind.Boss).DistanceFromStart);
    foreach (var room in level.Rooms.Where(room => room.Kind == RoomKind.Combat))
    {
        tally.Templates[room.TemplateName] = tally.Templates.GetValueOrDefault(room.TemplateName) + 1;
    }

    return level;
}

int Repeats(GeneratedLevel level) =>
    InARow(level).Count(pair => concepts[pair.A.TemplateName] is { } concept && concept == concepts[pair.B.TemplateName]);

// Every two combat rooms that share a door or a corridor.
static List<(PlacedRoom A, PlacedRoom B)> InARow(GeneratedLevel level)
{
    List<int> Beyond(int room) => level.Doors.Where(door => door.Joins(room)).Select(door => door.Beyond(room)).ToList();
    return level.Rooms.Where(room => room.Kind == RoomKind.Combat)
        .SelectMany(room => Beyond(room.Index)
            .SelectMany(next => level.Rooms[next].Kind == RoomKind.Corridor ? Beyond(next) : [next])
            .Where(next => next > room.Index && level.Rooms[next].Kind == RoomKind.Combat)
            .Distinct()
            .Select(next => (room, level.Rooms[next])))
        .ToList();
}

static string Describe(GeneratedLevel level) => string.Join(
    "|", level.Rooms.Select(room => $"{room.TemplateName} {room.X} {room.Z} {string.Join(",", room.FloorCells)}").Concat(level.Doors.Select(door => $"{door}")));

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

sealed class Tally
{
    public int NotBuilt { get; set; }

    public int Pairs { get; set; }

    public int Repeats { get; set; }

    public int LevelsWithRepeats { get; set; }

    public List<int> CombatRooms { get; } = [];

    public List<int> Corridors { get; } = [];

    public List<int> Loops { get; } = [];

    public List<int> BossDistance { get; } = [];

    public Dictionary<string, int> Templates { get; } = [];
}
