using System.Globalization;
using SilverAndAsh.Core.Audio;

// The music recording (issue #1254). Usage, from the repository folder (see also tools/audio/mitschnitt.ps1):
//   dotnet run -c Release --project tools/SilverAndAsh.MusicRender -- --out <file.wav> --marks <marks.txt>
//       [--assets assets/audio] [--riser-in percussion|phase1-loop] [--riser-after-s 4] [--ending yes|no]
//       [--catacombs-s 6] [--antechamber-s 12] [--master 0.7] [--boss-volume 1.99]
// With --boon 3-8,12-12.2 (seconds) the level-up window counts as open there (issue #1269): the music is muffled as in
// the game and level, highs and steps are printed. Renders offline - nothing is played, no window opens.
var options = RenderOptions.Parse(args, out var problem);
if (options is null)
{
    Console.Error.WriteLine(problem);
    return 1;
}

var recording = new Recording(options);
var clips = MusicClips.Load(options.AssetsDirectory, out problem);
if (clips is null)
{
    Console.Error.WriteLine(problem);
    return 1;
}

var ticks = recording.Play(clips);
var plan = recording.FinalPlan;
var samples = Renderer.Render(plan, ticks, options.Master);
Console.WriteLine(Levels.Report(samples, recording.BossWindow, Renderer.FramesPerTick));
if (options.Boon.Count > 0)
{
    var plain = samples;
    samples = Boon.Apply(plain, options.Boon, options.Music);
    Console.WriteLine(Levels.BoonReport(plain, samples, options.Boon, options.Music.BoonWindowFadeSeconds));
}

WavFile.Write(options.Out, samples, Renderer.SampleRate);
File.WriteAllText(options.Marks, MarksText.Of(recording.Events, plan, clips, options, ticks), new System.Text.UTF8Encoding(false));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{options.Out}: {ticks / 60.0:0.0} s, {plan.Segments.Count} segments."));
return 0;
