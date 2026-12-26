using System.Globalization;
using System.Reflection;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE #1585, not for main: with RAUM_BEGEHEN=1 this trial copy starts in the room of the trial instead of a run, so one
/// can walk around in it. The world comes from the startup hook (tools/raumprobe). This copy never writes the player's
/// folder: every file it keeps goes below <see cref="Data"/>.
///   RAUM_DATEN     folder of its own for settings, logs and recordings
///   RAUM_VERBORGEN folder for the check without a window or sound: pictures of the running loop and its frame times
/// </summary>
internal static class WalkProbe
{
    private const int PictureEvery = 120;        // frames
    private const int WarmUp = 120;              // frames that load models and do not count
    private static readonly string? Check = Environment.GetEnvironmentVariable("RAUM_VERBORGEN") is { Length: > 0 } folder ? folder : null;
    private static readonly List<float> Times = [];
    private static int _frame;

    public static bool On { get; } = Environment.GetEnvironmentVariable("RAUM_BEGEHEN") == "1";

    /// <summary>True for the check: no window on the screen, no sound device.</summary>
    public static bool Hidden => Check is not null;

    /// <summary>Stands in for %LOCALAPPDATA% everywhere in this copy.</summary>
    public static string Data { get; } = Environment.GetEnvironmentVariable("RAUM_DATEN") is { Length: > 0 } own
        ? own
        : Path.Combine(Path.GetTempPath(), "halle-daten");

    public static GameWorld NewWorld(Balance balance)
    {
        var hook = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(each => each.GetName().Name == "RaumProbe")
            ?? throw new InvalidOperationException("RAUM_BEGEHEN needs the startup hook RaumProbe.dll.");
        return (GameWorld)hook.GetType("RaumProbe", true)!.GetMethod("Walk")!.Invoke(null, [balance])!;
    }

    /// <summary>After every drawn frame of the loop: the pictures and the frame times of the check.</summary>
    public static void AfterFrame(Player player)
    {
        if (Check is null)
        {
            return;
        }

        _frame++;
        if (_frame % PictureEvery == 0)
        {
            var image = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(image, Path.Combine(Check, $"bild-{_frame:0000}.png"));
            Raylib.UnloadImage(image);
            File.AppendAllText(Path.Combine(Check, "weg.txt"), string.Create(CultureInfo.InvariantCulture, $"{_frame} {player.Position} hp {player.Health}\n"));
            return;                              // writing a picture is no frame time
        }

        if (_frame > WarmUp && _frame % PictureEvery != 1)
        {
            Times.Add(Raylib.GetFrameTime() * 1000f);
        }

        if (Times.Count > 0 && _frame % 60 == 0)
        {
            var sorted = Times.Order().ToList();
            File.WriteAllText(Path.Combine(Check, "bildzeit.txt"), string.Create(
                CultureInfo.InvariantCulture,
                $"frames {sorted.Count}, median {sorted[sorted.Count / 2]:0.0} ms, 95 % {sorted[(int)(sorted.Count * 0.95f)]:0.0} ms, longest {sorted[^1]:0.0} ms\n"));
        }
    }
}
