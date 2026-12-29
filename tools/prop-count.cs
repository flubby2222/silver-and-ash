// How many props a level holds and how much silver they are expected to hold (issue #1443). A developer tool, not part of
// the game: it builds level 0 as the game does (LevelZero of SilverAndAsh.Core) and counts; nothing is played and no
// file is changed.
//
//   dotnet run tools/prop-count.cs -- [--balance assets/balance.json] [--seeds 1000]
//
// Run it from the repository folder. Levels are those of the seeds 1 to --seeds. Expected silver: every breakable prop
// holds silver with props.silverChance, between props.silverMin and props.silverMax.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var balance = loaded.Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
var breakable = new List<int>();
var all = new List<int>();
for (var seed = 1; seed <= seeds; seed++)
{
    var props = levelZero.Build(seed, balance).Level.Props;
    all.Add(props.Count);
    breakable.Add(props.Count(prop => prop.Kind.Breaks));
}

var values = balance.Props;
var silver = values.SilverChance * ((values.SilverMin + values.SilverMax) / 2.0);
Console.WriteLine($"Levels of the seeds 1..{seeds}");
Console.WriteLine($"props per level: {all.Average():0.0} ({all.Min()} to {all.Max()}), breakable {breakable.Average():0.0} ({breakable.Min()} to {breakable.Max()})");
Console.WriteLine($"expected silver from props per level: {breakable.Average() * silver:0.0} ({breakable.Min() * silver:0.0} to {breakable.Max() * silver:0.0})");
return 0;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
