// Searches how every piece stands while it comes up out of Sirius' Relief (issue #438) and writes the table the game
// looks it up in: src/SilverAndAsh.Core/Presentation/WellPoses.Table.cs. A developer tool, not part of the game.
//
//   dotnet run tools/well-poses.cs
//
// Run it from the repository folder after a new or changed loot model (a new weapon or item too), and commit the table.
// WellPosesTests is red while the table does not fit a model.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

var models = Path.Combine("assets", "models");
var table = new StringBuilder();
foreach (var piece in Equipment.All)
{
    var corners = WellPoses.CornersOf(piece, file => GlbMeshes.Read(File.ReadAllBytes(Path.Combine(models, file))));
    if (corners is null)
    {
        Console.WriteLine($"{piece.Name}: no loot model");
        continue;
    }

    var pose = WellRise.FindPose(corners);
    var scale = WellRise.ShapeOf(corners, pose).Scale;
    var was = WellPoses.Knows(piece) ? WellPoses.Of(piece) : (WellPose?)null;
    Console.WriteLine($"{piece.Name}: tip {pose.TipZ}/{pose.TipX}, turn {pose.Turn} (steps of 10 degrees), rises at {scale:0.00}"
        + (was == pose ? string.Empty : " - changed"));
    var key = piece.Weapon is { } weapon ? $"WeaponKind.{weapon}" : $"ItemKind.{piece.Item}";
    table.Append($"            [Equipment.Of({key})] = new({pose.TipZ}, {pose.TipX}, {pose.Turn}),\r\n");
}

var path = Path.Combine("src", "SilverAndAsh.Core", "Presentation", "WellPoses.Table.cs");
File.WriteAllText(path, string.Join("\r\n",
    "// Written by tools/well-poses.cs - do not edit by hand, run the tool.",
    "using System.Collections.Frozen;",
    "using SilverAndAsh.Core.Gameplay;",
    string.Empty,
    "namespace SilverAndAsh.Core.Presentation;",
    string.Empty,
    "public static partial class WellPoses",
    "{",
    "    private static readonly FrozenDictionary<Equipment, WellPose> Table =",
    "        new Dictionary<Equipment, WellPose>",
    "        {") + "\r\n" + table + "        }.ToFrozenDictionary();\r\n}\r\n");
Console.WriteLine($"Written: {path}");
