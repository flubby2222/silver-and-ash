// How many levels hold a crypt warden (issue #1518), for one or several values of
// difficulty.cryptWardenRoomsBeforeBoss. A developer tool, not part of the game: it builds level 0 as the game does
// (LevelZero of SilverAndAsh.Core) and counts; nothing is played and no file is changed.
//
//   dotnet run tools/warden-count.cs -- [--balance assets/balance.json] [--seeds 1000] [--rooms 2,3,4,5]
//
// Run it from the repository folder. Levels are those of the seeds 1 to --seeds. "rooms from start" is the distance of
// the warden's room from the start room, so 1 would be directly next to it.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var values = (Option("--rooms") ?? "2,3,4,5").Split(',').Select(text => int.Parse(text, CultureInfo.InvariantCulture)).ToList();

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var balance = loaded.Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));

Console.WriteLine($"Levels of the seeds 1..{seeds}; value in the file: {balance.Difficulty.CryptWardenRoomsBeforeBoss}");
Console.WriteLine();
Console.WriteLine("| cryptWardenRoomsBeforeBoss | levels with a warden | wardens in all | levels with 0 / 1 / 2 / 3 / 4+ | nearest warden, rooms from start | wardens at most 2 rooms from start |");
Console.WriteLine("|---|---|---|---|---|---|");
foreach (var value in values)
{
    var changed = balance with { Difficulty = balance.Difficulty with { CryptWardenRoomsBeforeBoss = value } };
    var perLevel = new int[5];
    var levels = 0;
    var all = 0;
    var early = 0;
    var nearest = int.MaxValue;
    for (var seed = 1; seed <= seeds; seed++)
    {
        var built = levelZero.Build(seed, changed);
        var cells = built.Level.WardenPositions.Select(position => Level.ToGrid(position.X, position.Z)).ToList();
        perLevel[Math.Min(cells.Count, perLevel.Length - 1)]++;
        levels += cells.Count > 0 ? 1 : 0;
        all += cells.Count;
        foreach (var cell in cells)
        {
            var room = built.Rooms.First(each => each.FloorCells.Contains(cell));
            nearest = Math.Min(nearest, room.DistanceFromStart);
            early += room.DistanceFromStart <= 2 ? 1 : 0;
        }
    }

    Console.WriteLine($"| {value} | {levels} of {seeds} ({100.0 * levels / seeds:0.0} %) | {all} | {string.Join(" / ", perLevel)} | {(all == 0 ? "-" : nearest.ToString(CultureInfo.InvariantCulture))} | {early} |");
}

return 0;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
