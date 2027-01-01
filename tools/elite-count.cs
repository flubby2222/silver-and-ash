// How many elite enemies the combat rooms hold (issue #1812), and what a level brings with them: health, experience, the
// stronger ghouls. A developer tool, not part of the game: it builds the world of a new run as the game does (LevelZero of
// SilverAndAsh.Core) and counts; nothing is played and no file is changed. Elites are the stronger ghouls, the crossbow
// skeletons and the crypt warden, counted by the room their start cell lies in.
//
//   dotnet run tools/elite-count.cs -- [--balance assets/balance.json[,other.json]] [--seeds 1000]
//
// Run it from the repository folder; several balancing files stand side by side (e.g. one with another
// difficulty.maxElitesPerRoom). Levels are those of the seeds 1 to --seeds. Health is that of every enemy of the level
// (Gorm too), experience what killing each of them once gives, without the multi-kill bonus and boons. The levels with
// too many elites are counted against the lowest difficulty.maxElitesPerRoom of the files, the same in every column.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var files = (Option("--balance") ?? Path.Combine("assets", "balance.json")).Split(',');
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));

var limit = files.Min(file => BalanceFile.Load(file).Balance.Difficulty.MaxElitesPerRoom);
var columns = files.Select(Measure).ToList();
Console.WriteLine($"Levels of the seeds 1..{seeds}");
Console.WriteLine();
Console.WriteLine($"| | {string.Join(" | ", files.Select(Path.GetFileName))} |");
Console.WriteLine($"|---|{string.Concat(files.Select(_ => "---|"))}");
foreach (var name in columns.SelectMany(column => column.Select(row => row.Name)).Distinct())
{
    Console.WriteLine($"| {name} | {string.Join(" | ", columns.Select(column => column.FirstOrDefault(row => row.Name == name).Value ?? "0"))} |");
}

return 0;

List<(string Name, string Value)> Measure(string file)
{
    var loaded = BalanceFile.Load(file);
    foreach (var warning in loaded.Warnings)
    {
        Console.Error.WriteLine($"{Path.GetFileName(file)}: {warning}");
    }

    var balance = loaded.Balance;
    var perRoom = new SortedDictionary<int, int>();
    var (rooms, ghouls, strong, skeletons, wardens) = (new List<double>(), new List<double>(), new List<double>(), new List<double>(), new List<double>());
    var (health, experience, levelsOver) = (new List<double>(), new List<double>(), 0);
    var mostInRoom = 0;
    for (var seed = 1; seed <= seeds; seed++)
    {
        var world = levelZero.NewRun(seed, balance);
        var elites = world.Ghouls.Where(ghoul => ghoul.IsVariant).Select(ghoul => ghoul.Position)
            .Concat(world.CrossbowSkeletons.Select(skeleton => skeleton.Position))
            .Concat(world.CryptWardens.Select(warden => warden.Position))
            .Select(position => Level.ToGrid(position.X, position.Z))
            .ToList();
        var combat = world.Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();
        var overHere = false;
        foreach (var room in combat)
        {
            var count = elites.Count(room.Cells.Contains);
            perRoom[count] = perRoom.GetValueOrDefault(count) + 1;
            mostInRoom = Math.Max(mostInRoom, count);
            overHere |= count > limit;
        }

        levelsOver += overHere ? 1 : 0;
        rooms.Add(combat.Count);
        ghouls.Add(world.Ghouls.Count);
        strong.Add(world.Ghouls.Count(ghoul => ghoul.IsVariant));
        skeletons.Add(world.CrossbowSkeletons.Count);
        wardens.Add(world.CryptWardens.Count);
        health.Add(world.Ghouls.Sum(ghoul => ghoul.MaxHealth) + world.Bats.Count * balance.Bat.MaxHealth
            + world.CryptWardens.Count * balance.CryptWarden.MaxHealth + world.CrossbowSkeletons.Count * balance.CrossbowSkeleton.MaxHealth
            + (world.Gorm is null ? 0 : balance.Gorm.MaxHealth));
        experience.Add(world.Ghouls.Count * balance.Experience.Ghoul + world.Bats.Count * balance.Experience.Bat
            + world.CryptWardens.Count * balance.Experience.CryptWarden + world.CrossbowSkeletons.Count * balance.Experience.CrossbowSkeleton);
    }

    var total = perRoom.Values.Sum();
    var result = new List<(string, string)> { ("Combat rooms in all", total.ToString(CultureInfo.InvariantCulture)) };
    for (var count = 0; count <= mostInRoom; count++)
    {
        var here = perRoom.GetValueOrDefault(count);
        result.Add(($"Rooms with {count} elite(s)", $"{here} ({100.0 * here / total:0.00} %)"));
    }

    result.Add(("Most elites in one room", mostInRoom.ToString(CultureInfo.InvariantCulture)));
    result.Add(($"Levels with a room over {limit} elites", $"{levelsOver} of {seeds}"));
    result.Add(("Combat rooms per level (avg)", Spread(rooms)));
    result.Add(("Ghouls per level", Spread(ghouls)));
    result.Add(("Stronger ghouls per level", Spread(strong)));
    result.Add(("Crossbow skeletons per level", Spread(skeletons)));
    result.Add(("Crypt wardens per level", Spread(wardens)));
    result.Add(("Enemy health per level (with Gorm)", Spread(health)));
    result.Add(("Experience per level", Spread(experience)));
    return result;
}

static string Spread(List<double> values) => $"{values.Average():0.00} ({values.Min():0} - {values.Max():0})";

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
