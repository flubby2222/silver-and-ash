// How many props a level holds and how much silver they are expected to hold (issue #1443). A developer tool, not part of
// the game: it builds level 0 as the game does (LevelZero of SilverAndAsh.Core) and counts; nothing is played and no
// file is changed.
//
//   dotnet run tools/prop-count.cs -- [--balance assets/balance.json] [--seeds 1000]
//
// Run it from the repository folder. Levels are those of the seeds 1 to --seeds. Expected silver: every breakable prop
// holds silver with the chance of its kind (props.silverChances, issue #1814), between props.silverMin and
// props.silverMax. One line for every kind that breaks: how many a level holds on average and what they are expected to
// give.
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
var values = balance.Props;
var amount = (values.SilverMin + values.SilverMax) / 2.0;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
var all = new List<int>();
var breakable = new List<int>();
var silver = new List<double>();
var ofKind = PropLibrary.Kinds.Where(kind => kind.Breaks).ToDictionary(kind => kind, _ => 0);
for (var seed = 1; seed <= seeds; seed++)
{
    var props = levelZero.Build(seed, balance).Level.Props;
    var breaking = props.Where(prop => prop.Kind.Breaks).ToList();
    all.Add(props.Count);
    breakable.Add(breaking.Count);
    silver.Add(breaking.Sum(prop => (double)values.SilverChances.Of(prop.Kind)) * amount);
    foreach (var prop in breaking)
    {
        ofKind[prop.Kind]++;
    }
}

Console.WriteLine($"Levels of the seeds 1..{seeds}");
Console.WriteLine($"props per level: {all.Average():0.0} ({all.Min()} to {all.Max()}), breakable {breakable.Average():0.0} ({breakable.Min()} to {breakable.Max()})");
Console.WriteLine($"expected silver from props per level: {silver.Average():0.0} ({silver.Min():0.0} to {silver.Max():0.0})");
foreach (var (kind, count) in ofKind)
{
    var each = (double)count / seeds;
    Console.WriteLine($"  {kind.Name,-13} {each,5:0.0} per level, chance {values.SilverChances.Of(kind):0.00}, silver {each * values.SilverChances.Of(kind) * amount,5:0.0}");
}

return 0;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
