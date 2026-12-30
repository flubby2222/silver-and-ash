// Writes the frames of the warden's parts at film ticks, for bild.py (issue #1567): a quick look at a pose without the game.
// A tick with a leading b is a tick of the blow instead of the call, to compare the two.
//   dotnet run design/proben/animation/waechter-ruf-1567/bilder.cs -- <out.json> <tick>...   (run from the repository root)
#:project ../../../../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Presentation;

var model = File.ReadAllBytes(Path.Combine("assets", "models", CryptWardenLook.FileName));
var byName = GlbScene.Read(model).ToDictionary(part => part.Name, part => part.Pivot);
var pivots = CryptWardenLook.Parts.Select(part => byName[part.Name]).ToArray();
var lines = new List<string>();
foreach (var arg in args.Skip(1))
{
    var blow = arg.StartsWith('b');
    var tick = float.Parse(arg.TrimStart('b'), CultureInfo.InvariantCulture);
    var frames = new Matrix4x4[pivots.Length];
    if (blow)
    {
        CryptWardenSwing.Pose(new WardenFilm(tick), pivots, frames);
    }
    else
    {
        CryptWardenSwing.PoseCall(tick, pivots, frames);
    }
    var parts = frames.Select((m, i) => string.Format(CultureInfo.InvariantCulture,
        "\"{0}\":[{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12}]", CryptWardenLook.Parts[i].Name,
        m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43));
    lines.Add($"{{\"tick\":\"{arg}\",\"parts\":{{{string.Join(",", parts)}}}}}");
}

File.WriteAllText(args[0], "[" + string.Join(",\n", lines) + "]");
