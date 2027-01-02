// How many ways lead through the levels (issue #1013): loops per level, levels without one, and the share of rooms with at
// least two ways in. A developer tool, not part of the game: it builds the bare levels with the LevelGenerator of
// SilverAndAsh.Core; nothing is played and no file is changed. Useful whenever rooms or the generator change.
//
//   dotnet run tools/level-ways.cs -- [--seeds 1000]
//
// Run it from the repository folder; it only uses what the generator has always offered, so a copy of it also measures an
// older state. Levels are those of the seeds 1 to --seeds. A way in is a door; corridors are ways, not rooms. Start, boss,
// treasure and secret rooms have one door by rule, so only the combat rooms and the antechamber can have two. The time is
// that of one level on one core after a short run-in; compare it only with a run on the same, equally busy computer.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var option = Array.IndexOf(args, "--seeds");
var seeds = option < 0 ? 1000 : int.Parse(args[option + 1], CultureInfo.InvariantCulture);
var layout = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance.Layout;
var templates = RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms"));
for (var seed = 1; seed <= 20; seed++)
{
    LevelGenerator.Generate(templates, seed, layout);
}

var times = new List<double>();
var levels = new List<GeneratedLevel>();
for (var seed = 1; seed <= seeds; seed++)
{
    var clock = Stopwatch.StartNew();
    levels.Add(LevelGenerator.Generate(templates, seed, layout));
    times.Add(clock.Elapsed.TotalMilliseconds);
}

var loops = levels.Select(level => level.Doors.Count - level.Rooms.Count + 1).ToList();
Console.WriteLine($"Levels of the seeds 1..{seeds}");
Console.WriteLine();
Console.WriteLine($"| loops per level | {loops.Average():F2} ({loops.Min()} - {loops.Max()}) |");
Console.WriteLine($"| levels with 0 / 1 / 2+ loops | {loops.Count(n => n == 0)} / {loops.Count(n => n == 1)} / {loops.Count(n => n > 1)} |");
Share("combat rooms", kind => kind == RoomKind.Combat);
Share("rooms without corridors", kind => kind != RoomKind.Corridor);
times.Sort();
Console.WriteLine($"| ms per level, average / median / 99 % / most | {times.Average():F2} / {times[seeds / 2]:F2} / {times[seeds * 99 / 100]:F2} / {times[^1]:F2} |");

void Share(string name, Func<RoomKind, bool> counts)
{
    var shares = levels.Select(level =>
    {
        var rooms = level.Rooms.Where(room => counts(room.Kind)).ToList();
        return 100.0 * rooms.Count(room => level.Doors.Count(door => door.Joins(room.Index)) >= 2) / rooms.Count;
    }).ToList();
    Console.WriteLine($"| {name} with two or more ways in, per level | {shares.Average():F1} % ({shares.Min():F1} - {shares.Max():F1}) |");
}
