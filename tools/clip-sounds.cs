// The sounds of motion scenes, tick by tick, as the game would play them (issue #1567): the other half of a film with
// sound. A developer tool, not part of the game: it runs the scenes of "--clip" without a window; nothing is played.
//
//   dotnet run tools/clip-sounds.cs -- --out tmp/film [--balance assets/balance.json] [--lead-in] <scene> [<scene> ...]
//
// Run it from the repository folder. It writes <scene>.csv for tools/audio/klangfilm.py (--meldungen), which lays them under
// the pictures of the same scene:
//   C;tick;file;volume;pan;stop;voice;fade seconds   one line per sound; the volume is without the master volume
//   E;tick;event                                     the events of the world, to look something up; klangfilm.py skips them
//   L;tick;file;volume;pan                           a loop of the world (SoundLoops) from this tick on, told when it changes
//   T;ticks                                          how long the scene is
// The events go through HeldBlows as in the game: a blow is heard when its weapon arrives. Not in it: the music.
// --lead-in: also what happened in the last tick before the scene, heard at tick 0 (issue #1802) - for a scene that begins right
// after an enemy has begun to announce its attack or its call.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var balanceFile = Path.Combine("assets", "balance.json");
string? folder = null;
var names = new List<string>();
var leadIn = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--out" when i + 1 < args.Length:
            folder = args[++i];
            break;
        case "--balance" when i + 1 < args.Length:
            balanceFile = args[++i];
            break;
        case "--lead-in":
            leadIn = true;
            break;
        default:
            names.Add(args[i]);
            break;
    }
}

var scenes = names.Select(name => MotionScenes.All.FirstOrDefault(scene => scene.Name == name)).ToList();
if (folder is null || names.Count == 0 || scenes.Contains(null))
{
    Console.Error.WriteLine("Usage: dotnet run tools/clip-sounds.cs -- --out <folder> [--balance <file>] [--lead-in] <scene> [<scene> ...]");
    Console.Error.WriteLine("Unknown scenes: " + string.Join(", ", names.Where((_, index) => scenes[index] is null)));
    return 1;
}

Directory.CreateDirectory(folder);
var studio = new PhotoStudio([], BalanceFile.Load(balanceFile).Balance);
foreach (var scene in scenes)
{
    var setup = scene!.Build(studio);
    var world = setup.World;
    var sounds = new SoundCues(PhotoStudio.Seed);
    var blows = new HeldBlows(world.Player.Id);
    var lines = new List<string>();
    var loops = new Dictionary<string, LoopCue>();
    var tick = 0;

    // The loops hang on the state of the world, not on events: one line whenever what is to be heard changes.
    void Loops()
    {
        foreach (var loop in SoundLoops.For(world, SoundListener.Of(world.Player)))
        {
            if (!loops.TryGetValue(loop.File, out var last) || last != loop)
            {
                loops[loop.File] = loop;
                lines.Add($"L;{tick};{loop.File};{loop.Volume};{loop.Pan}");
            }
        }
    }

    Loops();
    if (leadIn)
    {
        Listen();
    }

    setup.Film(scene.FrameEvery, _ => { }, () =>
    {
        tick++;
        Listen();
    });
    lines.Add($"T;{tick}");
    var file = Path.Combine(folder, scene.Name + ".csv");
    File.WriteAllLines(file, lines);
    Console.WriteLine($"{file}: {tick} ticks, {lines.Count(line => line.StartsWith('C'))} sounds");

    void Listen()
    {
        var player = world.Player;
        blows.Read(world, HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick));
        lines.AddRange(world.Events.Select(gameEvent => $"E;{tick};{gameEvent.GetType().Name}"));
        lines.AddRange(sounds.For(world, blows, SoundPack.Default, SoundListener.Of(player))
            .Select(cue => $"C;{tick};{cue.File};{cue.Volume};{cue.Pan};{cue.Stop};{cue.Voice};{cue.FadeSeconds}"));
        Loops();
    }
}

return 0;
