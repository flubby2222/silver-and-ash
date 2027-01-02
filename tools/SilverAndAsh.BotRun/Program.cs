using System.Globalization;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

// The bot run (issue #573). Usage, from the repository folder:
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- arena                 -> seeds 1..6
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- death --seeds 1..20
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- boss --seeds 7
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- slam                  -> the boss portal (issue #629)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- bat
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- stuck --seeds 1..40   -> enemies that hang (issue #591)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- seeds --seeds 1..1000
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --seeds 1..6 --weapon whip  -> a mortal fight to Gorm (issue #803)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- fight --room all --seeds 1..5     -> each fight room three ways (issue #1404)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- furnished --seeds 1..1000 --parallel 2 -> halls with props (issue #1509)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- hunt --seeds 1..50 --parallel 2   -> a hunt round a teleporter (issue #1509)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- run --seeds 1..20 --parallel 2    -> whole levels: keys, silver, loot, time (issue #1859)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- gorm --seeds 1..10 --parallel 2   -> stand in front of Gorm and combo (issue #1877)
//   dotnet run --project tools/SilverAndAsh.BotRun -c Release -- all                                -> everything but "fight" and "gorm"
// Exit code: 0 = no findings, 1 = findings, 2 = wrong arguments or the tool itself failed, 3 = assets/balance.json gave
// a warning (nothing was played, issue #688).

// The modes, in the order "all" plays them: see BotModes.cs.
var stuck = new HangingEnemies();
var fight = new FightMode();
var furnished = new FurnishedMode();
var hunt = new HuntMode();
var run = new RunMode();
var gorm = new GormMode();
var modes = BotModes.Create(stuck, fight, furnished, hunt, run, gorm);
var usage = $"Usage: <{string.Join('|', modes.Select(m => m.Name))}|all> [--seeds FROM..TO] [--weapon NAMES (fight only)] [--both-hands (fight only)] [--repo FOLDER]\n" + FightOptions.Usage + "\n" + FurnishedOptions.Usage + "\n" + HuntOptions.Usage + "\n" + RunOptions.Usage + "\n" + GormOptions.Usage;

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine(usage);
    foreach (var each in modes)
    {
        Console.WriteLine($"  {each.Name,-6} {each.Help}");
    }

    Console.WriteLine($"  {"all",-6} all of the above, one after the other");
    return args.Length == 0 ? 2 : 0;
}

var mode = args[0];
var chosen = mode == "all" ? modes.Where(m => m.InAll).ToArray() : modes.Where(m => m.Name == mode).ToArray();
if (chosen.Length == 0)
{
    Console.Error.WriteLine($"Unknown mode '{mode}'. {usage}");
    return 2;
}

var from = 1;
var to = 6;
string? repo = null;
string? fightOption = null;
for (var i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--seeds" when i + 1 < args.Length && SeedRange.TryParse(args[i + 1], out from, out to):
            i++;
            break;
        case "--repo" when i + 1 < args.Length:
            repo = args[++i];
            break;
        case var name when RunOptions.Claims(mode, name):
            if (RunOptions.Read(run, args, ref i) is { } unfit)
            {
                Console.Error.WriteLine(unfit);
                return 2;
            }

            break;
        case var name when GormOptions.Claims(mode, name):
            if (GormOptions.Read(gorm, args, ref i) is { } off)
            {
                Console.Error.WriteLine(off);
                return 2;
            }

            break;
        case "--weapon" when i + 1 < args.Length:
            if (!FightWeapons.TryParse(args[i + 1], out var weapons))
            {
                Console.Error.WriteLine(FightWeapons.UnknownMessage(args[i + 1]));
                return 2;
            }

            fight.Weapons = weapons;
            i++;
            break;
        case "--both-hands":
            fight.BothHands = true;
            break;
        case var name when HuntOptions.Claims(mode, name):
            if (HuntOptions.Read(hunt, mode, args, ref i) is { } bad)
            {
                Console.Error.WriteLine(bad);
                return 2;
            }

            break;
        case var name when FurnishedOptions.Claims(mode, name):
            if (FurnishedOptions.Read(furnished, mode, args, ref i) is { } wrong)
            {
                Console.Error.WriteLine(wrong);
                return 2;
            }

            break;
        case var name when i + 1 < args.Length && FightOptions.ByName.TryGetValue(name, out var apply):
            fightOption ??= name;
            if (apply(fight, args[++i]) is { } error)
            {
                Console.Error.WriteLine(error);
                return 2;
            }

            break;
        default:
            Console.Error.WriteLine($"Unknown or incomplete argument '{args[i]}'. {usage}");
            return 2;
    }
}

if ((FightOptions.Misplaced(mode, fightOption) ?? FightOptions.Check(fight)) is { } misfit)
{
    Console.Error.WriteLine(misfit);
    return 2;
}

repo ??= FindRepository();
if (repo is null || !Directory.Exists(Path.Combine(repo, "assets", "rooms")))
{
    Console.Error.WriteLine("Could not find the 'assets/rooms' folder - run the bot from inside the repository or pass --repo.");
    return 2;
}

// The balancing as the game ships it (assets/balance.json), so a balancing round is played with its new values.
if (ShippedBalance(repo) is not { } balance)
{
    return 3;
}

Play.Use(balance);
fight.Balance = balance;
run.Balance = balance;
gorm.Balance = balance;
gorm.Load(Path.Combine(repo, "assets", "rooms"));
if (fight.Rooms.Load(Path.Combine(repo, "assets", "rooms")) is { } noRoom)
{
    Console.Error.WriteLine(noRoom);
    return 2;
}
var templates = RoomTemplateParser.LoadAll(Path.Combine(repo, "assets", "rooms"));
var zero = new LevelZero(templates);
hunt.Load(templates);
var report = new Report();
foreach (var current in chosen)
{
    report.Section(current.Name);
    for (var seed = from; seed <= to; seed++)
    {
        try
        {
            current.Run(zero, seed, report);
        }
        catch (MissingCoreMember e)
        {
            Console.Error.WriteLine($"The bot itself failed: {e.Message}");
            return 2;
        }
        catch (Exception e)
        {
            report.Finding($"seed {seed}: {current.Name} threw {e.GetType().Name}: {e.Message}");
        }
    }

    current.After?.Invoke(report);
}

report.Print(mode, furnished.Hall is null ? $"seeds {from}..{to}" : "the one hall of --hall");
return report.Findings == 0 ? 0 : 1;

// The balancing of assets/balance.json, or null (exit code 3) if reading it gave a warning (issue #688): the loader
// then plays standard values in place of the file's, and a run would check other values than the file holds - in a
// balancing round as in a gegenprobe that changes the file (tools/gegenprobe.sh --bot then ends with exit code 2 and
// this message instead of SURVIVED).
static Balance? ShippedBalance(string repo)
{
    var loaded = BalanceFile.Load(Path.Combine(repo, "assets", "balance.json"));
    foreach (var warning in loaded.Warnings)
    {
        Console.Error.WriteLine($"balance.json: {warning}");
    }

    if (loaded.Warnings.Count == 0)
    {
        return loaded.Balance;
    }

    Console.Error.WriteLine($"The bot does not run: balance.json gave {loaded.Warnings.Count} warning(s) (above), so the game would play standard values in place of the file's - fix the file (exit code 3).");
    return null;
}

static string? FindRepository()
{
    for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "assets", "balance.json")))
        {
            return directory.FullName;
        }
    }

    return null;
}

/// <summary>
/// One mode of the bot: its name on the command line, one line of help, what it plays for one seed, and what it prints
/// once after the last seed (if anything).
/// </summary>
internal sealed record BotMode(string Name, string Help, Action<LevelZero, int, Report> Run, Action<Report>? After = null, bool InAll = true);

/// <summary>Reads "7" or "1..6" (also "1-6").</summary>
internal static class SeedRange
{
    public static bool TryParse(string text, out int from, out int to)
    {
        var parts = text.Split(["..", "-"], StringSplitOptions.None);
        from = 0;
        to = 0;
        if (parts.Length is < 1 or > 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out from)
            || !int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out to))
        {
            return false;
        }

        return from <= to;
    }
}
