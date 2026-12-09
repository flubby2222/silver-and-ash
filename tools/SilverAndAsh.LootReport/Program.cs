using System.Diagnostics;
using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.World;

// The loot report (issue #974): what a run really drops in loot, over many seeds, by source. Usage, from the repository folder:
//   dotnet run -c Release --project tools/SilverAndAsh.LootReport                                  -> seeds 1..200, Markdown
//   dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 1..500
//   dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --seeds 300                    -> seeds 1..300
//   dotnet run -c Release --project tools/SilverAndAsh.LootReport -- --format csv --out loot.csv    -> one line per seed and source
//   dotnet run -c Release --project tools/SilverAndAsh.LootReport -- my-balance.json
const string Usage = "Usage: [balance.json] [--seeds N | A..B] [--format md|csv] [--out file]";
var culture = CultureInfo.InvariantCulture;
string? file = null;
string? output = null;
var csv = false;
var (first, last) = (1, 200);
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--seeds" when i + 1 < args.Length && ParseSeeds(args[i + 1]) is { } range:
            (first, last) = range;
            i++;
            break;
        case "--format" when i + 1 < args.Length && args[i + 1] is "md" or "csv":
            csv = args[++i] == "csv";
            break;
        case "--out" when i + 1 < args.Length:
            output = args[++i];
            break;
        case "--help" or "-h":
            Console.WriteLine(Usage);
            return 0;
        default:
            if (args[i].StartsWith('-') || file is not null)
            {
                Console.Error.WriteLine($"Unknown argument '{args[i]}'. {Usage}");
                return 1;
            }

            file = args[i];
            break;
    }
}

var root = FindRepository();
if (root is null)
{
    Console.Error.WriteLine("Could not find the 'assets' folder - run the report from inside the repository.");
    return 1;
}

file ??= Path.Combine(root, "assets", "balance.json");
if (!File.Exists(file))
{
    Console.Error.WriteLine($"No balancing file at '{file}'.");
    return 1;
}

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine($"{Path.GetFileName(file)}: {warning}");
}

var clock = Stopwatch.StartNew();
var templates = RoomTemplateParser.LoadAll(Path.Combine(root, "assets", "rooms"));
var runs = LootReport.Run(templates, loaded.Balance, first, last);
var text = csv ? LootReport.ToCsv(runs) : LootReport.ToMarkdown(runs);
if (output is null)
{
    Console.Write(text);
}
else
{
    File.WriteAllText(output, text);
}

Console.Error.WriteLine(string.Create(culture, $"{runs.Count} seeds ({first}..{last}), {clock.Elapsed.TotalSeconds:0.0} s"));
return 0;

static (int First, int Last)? ParseSeeds(string text)
{
    var culture = CultureInfo.InvariantCulture;
    var parts = text.Split("..");
    if (parts.Length == 1 && int.TryParse(parts[0], culture, out var count) && count > 0)
    {
        return (1, count);
    }

    return parts.Length == 2 && int.TryParse(parts[0], culture, out var a) && int.TryParse(parts[1], culture, out var b) && b >= a ? (a, b) : null;
}

// The repository folder: the working folder or one above it that holds assets/balance.json.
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
