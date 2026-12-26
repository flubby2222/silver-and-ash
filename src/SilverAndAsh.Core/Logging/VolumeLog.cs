using System.Globalization;
using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Core.Logging;

/// <summary>
/// The volumes of the player's settings in the technical log, so a silent game shows at once (issue #1560). One line per
/// set of values: the same values again write nothing. With the master volume at 0 the line is a warning.
/// </summary>
public sealed class VolumeLog(FileLog? log)
{
    private (float Master, float Effects, float Ambience)? _written;

    /// <summary>
    /// Writes the three volumes of <paramref name="settings"/> and the total volume they make, unless they are the ones
    /// written last. The game calls it at its start and whenever it writes changed settings - not every frame of a drag.
    /// </summary>
    public void Write(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var volumes = (settings.MasterVolume, settings.EffectsVolume, settings.AmbienceVolume);
        if (volumes == _written)
        {
            return;
        }

        _written = volumes;
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"Volume settings: master {Percent(settings.MasterVolume)}, effects {Percent(settings.EffectsVolume)}, ambience {Percent(settings.AmbienceVolume)}; total volume {SoundBoard.MasterVolume * settings.MasterVolume:0.00}.");
        if (settings.MasterVolume > 0f)
        {
            log?.Info(line);
        }
        else
        {
            log?.Warning(line + " The game is silent: turn up 'Master volume' in the settings.");
        }
    }

    private static string Percent(float volume) =>
        string.Create(CultureInfo.InvariantCulture, $"{MathF.Round(volume * 100f):0}%");
}
