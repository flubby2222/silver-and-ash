// Writes down what the levels of the seeds consist of, one line per seed and part, to compare two states of the code:
// "nothing else of a level changes" then is a diff (issue #1825). A developer tool, not part of the game: it builds level 0
// as the game does (LevelZero of SilverAndAsh.Core); nothing is played and only the named file is written.
//
//   dotnet run tools/level-dump.cs -- <out.tsv> [--seeds 1000]
//
// Run it from the repository folder. For the other side of the comparison, unpack that state into a folder of its own
// (git archive <commit> | tar -x -C tmp/base), copy this file into its tools/ and run it from there; then compare the two
// files line by line. Parts: the open cells, teleporters (one part per place), chests, well, doors, props, lights, wall
// holes, fittings, wall pieces and, of the world of a new run, the enemies with their start positions.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0 || args[0].StartsWith("--", StringComparison.Ordinal))
{
    Console.Error.WriteLine("usage: dotnet run tools/level-dump.cs -- <out.tsv> [--seeds 1000]");
    return 2;
}

var at = Array.IndexOf(args, "--seeds");
var seeds = at >= 0 && at + 1 < args.Length ? int.Parse(args[at + 1], CultureInfo.InvariantCulture) : 1000;
var balance = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
using var file = new StreamWriter(args[0]);
for (var seed = 1; seed <= seeds; seed++)
{
    var built = levelZero.Build(seed, balance);
    var world = levelZero.NewRun(seed, balance);
    var level = built.Level;
    void Line(string part, IEnumerable<object?> values) => file.WriteLine($"{seed}\t{part}\t{string.Join("; ", values)}");

    var cells = new StringBuilder();
    for (var z = 0; z < level.Depth; z++)
    {
        for (var x = 0; x < level.Width; x++)
        {
            var cell = level[x, z];
            if (!cell.IsSolid)
            {
                cells.Append($"{x},{z},{cell.FloorHeight},{cell.CeilingHeight}|");
            }
        }
    }

    Line("cells", [Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cells.ToString())))]);
    foreach (var site in Enum.GetValues<TeleporterSite>())
    {
        Line($"teleporter {site}", (built.Teleporters ?? []).Where(plan => plan.Site == site));
    }

    Line("chests", built.Chests ?? []);
    Line("well", [built.Well]);
    Line("doors", built.Doors.Select(door => $"{door.X},{door.Z},{door.Kind},{door.HasGrate},{door.RoomA}-{door.RoomB}"));
    Line("props", level.Props.Select(prop => $"{prop.Kind.Name}@{prop.Ground.Min}-{prop.Ground.Max}"));
    Line("lights", level.Lights().Cast<object>());
    Line("wall holes", level.WallCutouts.Cast<object>());
    Line("fittings", built.Fittings.Models.Select(model => $"{model.Model}@{model.Position}/{model.Degrees}"));
    Line("wall pieces", world.WallTiles);
    Line("ghouls", world.Ghouls.Select(ghoul => $"{ghoul.Id}:{ghoul.Body.Position}/{ghoul.Body.Radius}"));
    Line("bats", world.Bats.Select(bat => $"{bat.Id}:{bat.Body.Position}"));
    Line("wardens", world.CryptWardens.Select(warden => $"{warden.Id}:{warden.Body.Position}"));
    Line("skeletons", world.CrossbowSkeletons.Select(skeleton => $"{skeleton.Id}:{skeleton.Body.Position}"));
}

return 0;
