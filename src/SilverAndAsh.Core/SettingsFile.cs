using System.Text;
using System.Text.Json;

namespace SilverAndAsh.Core;

/// <summary>
/// Reads and writes <see cref="GameSettings"/> as a small JSON file, e.g.
/// <c>%LOCALAPPDATA%\SilverAndAsh\settings.json</c>. Like the balancing file it never stops the game: a missing or
/// broken file gives the standard settings, values outside their range are brought back into it.
/// </summary>
public static class SettingsFile
{
    private const string MouseSensitivityName = "mouseSensitivity";
    private const string MasterVolumeName = "masterVolume";
    private const string EffectsVolumeName = "effectsVolume";
    private const string AmbienceVolumeName = "ambienceVolume";
    private const string CameraShakeName = "cameraShake";
    private const string HitStopName = "hitStop";
    private const string FullScreenName = "fullScreen";
    private const string EnemyHealthBarsName = "enemyHealthBars";
    private const string DamageNumbersName = "damageNumbers";
    private const string MinimapName = "minimap";
    private const string RotatingMinimapName = "rotatingMinimap";
    private const string FastWalkName = "fastWalkOutOfCombat";
    private const string RecordClipsName = "recordClips";
    private const string ClipWithoutHudName = "clipWithoutHud";
    private const string ClipHeightName = "clipHeight";
    private const string ClipFramesPerSecondName = "clipFramesPerSecond";

    /// <summary>The settings in the file at <paramref name="path"/>, or the standard settings if there are none.</summary>
    public static GameSettings Load(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return GameSettings.Default;
            }

            // A wrong or unknown entry is skipped on its own - it does not reset the other settings.
            var settings = GameSettings.Default;
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                settings = Read(settings, entry);
            }

            return settings.InRange();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return GameSettings.Default;
        }
    }

    /// <summary>
    /// Writes <paramref name="settings"/> to <paramref name="path"/> (creating the folder if needed).
    /// False if that was not possible - the game goes on, the settings just are not kept.
    /// </summary>
    public static bool Save(GameSettings settings, string path)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, ToJson(settings));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static GameSettings Read(GameSettings settings, JsonProperty entry)
    {
        var value = entry.Value;
        bool Is(string name) => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase);

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var whole))
        {
            if (Is(ClipHeightName))
            {
                return settings with { ClipHeight = whole };
            }

            if (Is(ClipFramesPerSecondName))
            {
                return settings with { ClipFramesPerSecond = whole };
            }
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out var number))
        {
            return Is(MouseSensitivityName) ? settings with { MouseSensitivity = number }
                : Is(MasterVolumeName) ? settings with { MasterVolume = number }
                : Is(EffectsVolumeName) ? settings with { EffectsVolume = number }
                : Is(AmbienceVolumeName) ? settings with { AmbienceVolume = number }
                : Is(CameraShakeName) ? settings with { CameraShake = number }
                : Is(HitStopName) ? settings with { HitStop = number }
                : settings;
        }

        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return settings;
        }

        return Is(FullScreenName) ? settings with { FullScreen = value.GetBoolean() }
            : Is(EnemyHealthBarsName) ? settings with { EnemyHealthBars = value.GetBoolean() }
            : Is(DamageNumbersName) ? settings with { DamageNumbers = value.GetBoolean() }
            : Is(MinimapName) ? settings with { Minimap = value.GetBoolean() }
            : Is(RotatingMinimapName) ? settings with { RotatingMinimap = value.GetBoolean() }
            : Is(FastWalkName) ? settings with { FastWalkOutOfCombat = value.GetBoolean() }
            : Is(RecordClipsName) ? settings with { RecordClips = value.GetBoolean() }
            : Is(ClipWithoutHudName) ? settings with { ClipWithoutHud = value.GetBoolean() }
            : settings;
    }

    private static string ToJson(GameSettings settings)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber(MouseSensitivityName, Math.Round((decimal)settings.MouseSensitivity, 2));
            writer.WriteNumber(MasterVolumeName, Math.Round((decimal)settings.MasterVolume, 2));
            writer.WriteNumber(EffectsVolumeName, Math.Round((decimal)settings.EffectsVolume, 2));
            writer.WriteNumber(AmbienceVolumeName, Math.Round((decimal)settings.AmbienceVolume, 2));
            writer.WriteNumber(CameraShakeName, Math.Round((decimal)settings.CameraShake, 2));
            writer.WriteNumber(HitStopName, Math.Round((decimal)settings.HitStop, 2));
            writer.WriteBoolean(EnemyHealthBarsName, settings.EnemyHealthBars);
            writer.WriteBoolean(DamageNumbersName, settings.DamageNumbers);
            writer.WriteBoolean(MinimapName, settings.Minimap);
            writer.WriteBoolean(RotatingMinimapName, settings.RotatingMinimap);
            writer.WriteBoolean(FastWalkName, settings.FastWalkOutOfCombat);
            writer.WriteBoolean(RecordClipsName, settings.RecordClips);
            writer.WriteBoolean(ClipWithoutHudName, settings.ClipWithoutHud);
            writer.WriteNumber(ClipHeightName, settings.ClipHeight);
            writer.WriteNumber(ClipFramesPerSecondName, settings.ClipFramesPerSecond);
            writer.WriteBoolean(FullScreenName, settings.FullScreen);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}
