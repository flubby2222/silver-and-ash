// The sounds of a motion scene (--clip), tick by tick, as the game would play them, so that a film of the scene gets the
// sound of the game: tools/audio/klangfilm.py mixes them under the pictures. A developer tool, not part of the game: it
// films the scene in SilverAndAsh.Core without a window, plays nothing and changes no file but the ones it writes.
//
//   dotnet run tools/clip-sounds.cs -- <folder> <scene> [<scene> ...]     -> <folder>/<scene>.csv
//   python tools/audio/klangfilm.py --meldungen <folder>/<scene>.csv --bilder <clip folder>/<scene> --aus film.mp4
//
// Heard by the first player of the scene. Lines: `C;tick;file;volume;pan;stop;voice;fade seconds` for a sound,
// `E;tick;event` for an event of the world (for captions), `T;ticks` at the end. Blows of the axe and the blade
// sound in the tick of the swing, not when they arrive (HeldBlows is not run here). Run it from the repository folder.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2)
{
    Console.Error.WriteLine("clip-sounds.cs -- <folder> <scene> [<scene> ...]");
    return 2;
}

var balance = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance;
var studio = new PhotoStudio(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")), balance);
Directory.CreateDirectory(args[0]);
foreach (var name in args.Skip(1))
{
    if (MotionScenes.Find(name) is not { } scene)
    {
        Console.Error.WriteLine($"no motion scene '{name}'");
        return 2;
    }

    var setup = scene.Build(studio);
    var world = setup.World;
    var cues = new SoundCues(world.Seed);
    var lines = new List<string>();
    var ticks = 0;
    setup.Film(scene.FrameEvery, _ => { }, () =>
    {
        ticks++;
        foreach (var cue in cues.For(world, SoundPack.Default, SoundListener.Of(world.Players[0])))
        {
            lines.Add($"C;{ticks};{cue.File};{cue.Volume:0.####};{cue.Pan:0.###};{cue.Stop};{cue.Voice};{cue.FadeSeconds:0.###}");
        }

        foreach (var happened in world.Events)
        {
            lines.Add($"E;{ticks};{happened}");
        }
    });
    lines.Add($"T;{ticks}");
    File.WriteAllLines(Path.Combine(args[0], $"{name}.csv"), lines);
    Console.WriteLine($"{name}: {ticks} ticks, {lines.Count(line => line[0] == 'C')} sounds");
}

return 0;
