using System.Globalization;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One row of the settings page: its label and what Left, Right, Enter or a click make of the settings. The kind of the
/// row (the records below) says how <see cref="MenuLayout.Settings"/> draws it. The rows themselves stand in
/// <see cref="SettingsRows.All"/>.
/// </summary>
/// <param name="Label">The text at the left of the row.</param>
public abstract record SettingsRow(string Label)
{
    /// <summary>
    /// The settings after <paramref name="step"/> on this row: -1 for Left, +1 for Right, 0 for Enter or a click (which a
    /// slider ignores).
    /// </summary>
    public virtual GameSettings Changed(GameSettings settings, int step) => settings;

    /// <summary>
    /// False while the row does nothing with these settings: it is drawn quiet and <see cref="Changed"/> leaves the
    /// settings as they are (issue #1805).
    /// </summary>
    public virtual bool IsActive(GameSettings settings) => true;
}

/// <summary>A value with a slider and its text at the right: Left and Right move it, the mouse drags it.</summary>
/// <param name="Label">The text at the left of the row.</param>
/// <param name="Fraction">Where the knob stands, 0 to 1.</param>
/// <param name="Value">The text at the right.</param>
/// <param name="Moved">The settings after so many steps (- less, + more).</param>
/// <param name="At">The settings with the value at this fraction of the slider (the mouse).</param>
public sealed record SliderRow(
    string Label,
    Func<GameSettings, float> Fraction,
    Func<GameSettings, string> Value,
    Func<GameSettings, int, GameSettings> Moved,
    Func<GameSettings, float, GameSettings> At) : SettingsRow(Label)
{
    public override GameSettings Changed(GameSettings settings, int step) => Moved(settings, step);
}

/// <summary>A switch or a short list of values, shown as text at the right; Left, Right, Enter and a click move it on.</summary>
/// <param name="Label">The text at the left of the row.</param>
/// <param name="Value">The text at the right.</param>
/// <param name="Next">The settings one value further (backwards for a step below 0).</param>
public sealed record ChoiceRow(
    string Label,
    Func<GameSettings, string> Value,
    Func<GameSettings, int, GameSettings> Next) : SettingsRow(Label)
{
    /// <summary>When the row does something; null: always.</summary>
    public Func<GameSettings, bool>? ActiveWhen { get; init; }

    public override GameSettings Changed(GameSettings settings, int step) =>
        IsActive(settings) ? Next(settings, step) : settings;

    public override bool IsActive(GameSettings settings) => ActiveWhen?.Invoke(settings) ?? true;
}

/// <summary>Window or full screen: both side by side, the one in use framed.</summary>
public sealed record DisplayRow() : SettingsRow("Display")
{
    public override GameSettings Changed(GameSettings settings, int step) => settings with { FullScreen = !settings.FullScreen };
}

/// <summary>"Back": a centred entry that changes nothing and leaves the page.</summary>
public sealed record BackRow() : SettingsRow("Back");

/// <summary>A group of the settings page: the heading over it and its rows (issue #1805).</summary>
public sealed record SettingsGroup(string Title, IReadOnlyList<SettingsRow> Rows);

/// <summary>
/// One line of the list on the settings page, as it stands from top to bottom: the heading of a group
/// (<see cref="Heading"/>, no entry) or the row <see cref="Entry"/> of <see cref="SettingsRows.All"/>.
/// </summary>
public readonly record struct SettingsLine(string? Heading, int Entry);

/// <summary>
/// The rows of the settings page from top to bottom, in groups (issue #1805): a new setting is one more entry in its
/// group (and its property in <see cref="GameSettings"/> and <see cref="SettingsFile"/>). "Back" comes last and stands
/// fixed. More lines above it - headings and rows - than <see cref="MenuLayout.SettingsRowsShown"/> turn the list
/// (issue #1030).
/// </summary>
public static class SettingsRows
{
    // By ClipRecorderChoice.
    private static readonly string[] ClipRecorderValues = ["Off", "On", "No HUD"];

    /// <summary>"Enemy health bars" (issue #1279).</summary>
    public static readonly ChoiceRow HealthBars = new(
        "Enemy health bars",
        settings => OnOff(settings.EnemyHealthBars),
        (settings, _) => settings with { EnemyHealthBars = !settings.EnemyHealthBars });

    /// <summary>"Damage numbers" (issue #343).</summary>
    public static readonly ChoiceRow DamageNumbers = new(
        "Damage numbers",
        settings => OnOff(settings.DamageNumbers),
        (settings, _) => settings with { DamageNumbers = !settings.DamageNumbers });

    /// <summary>"Minimap" (issue #1805): off leaves the corner bottom left free.</summary>
    public static readonly ChoiceRow Minimap = new(
        "Minimap",
        settings => OnOff(settings.Minimap),
        (settings, _) => settings with { Minimap = !settings.Minimap });

    /// <summary>"Rotating minimap" (issue #1463): off keeps north up. It does nothing without the minimap.</summary>
    public static readonly ChoiceRow RotatingMinimap = new(
        "Rotating minimap",
        settings => OnOff(settings.RotatingMinimap),
        (settings, _) => settings with { RotatingMinimap = !settings.RotatingMinimap })
    {
        ActiveWhen = settings => settings.Minimap,
    };

    /// <summary>"Fast walk out of combat" (issue #1579).</summary>
    public static readonly ChoiceRow FastWalk = new(
        "Fast walk out of combat",
        settings => OnOff(settings.FastWalkOutOfCombat),
        (settings, _) => settings with { FastWalkOutOfCombat = !settings.FastWalkOutOfCombat });

    /// <summary>The clip recorder (issue #1038): Off, On or No HUD (issue #1040).</summary>
    public static readonly ChoiceRow ClipRecorder = new(
        "Clip recorder (F9)",
        settings => ClipRecorderValues[(int)settings.ClipChoice],
        (settings, step) => settings.ChangedClipRecorder(step));

    /// <summary>The groups from top to bottom, without "Back".</summary>
    public static readonly IReadOnlyList<SettingsGroup> Groups =
    [
        new("Gameplay",
        [
            Percentage("Camera shake", settings => settings.CameraShake,
                (settings, steps) => settings.ChangedCameraShake(steps), (settings, value) => settings with { CameraShake = value }),
            Percentage("Hit-stop", settings => settings.HitStop,
                (settings, steps) => settings.ChangedHitStop(steps), (settings, value) => settings with { HitStop = value }),
            HealthBars,
            DamageNumbers,
            Minimap,
            RotatingMinimap,
            FastWalk,
            ClipRecorder,
            new DisplayRow(),
        ]),
        new("Audio",
        [
            Percentage("Master volume", settings => settings.MasterVolume,
                (settings, steps) => settings.ChangedMasterVolume(steps), (settings, value) => settings with { MasterVolume = value }),
            Percentage("Effects volume", settings => settings.EffectsVolume,
                (settings, steps) => settings.ChangedEffectsVolume(steps), (settings, value) => settings with { EffectsVolume = value }),
            Percentage("Ambience volume", settings => settings.AmbienceVolume,
                (settings, steps) => settings.ChangedAmbienceVolume(steps), (settings, value) => settings with { AmbienceVolume = value }),
        ]),
        new("Controls",
        [
            new SliderRow(
                "Mouse sensitivity",
                settings => (settings.MouseSensitivity - GameSettings.MinMouseSensitivity)
                    / (GameSettings.MaxMouseSensitivity - GameSettings.MinMouseSensitivity),
                settings => string.Create(CultureInfo.InvariantCulture, $"{settings.MouseSensitivity:0.0}x"),
                (settings, steps) => settings.ChangedSensitivity(steps),
                (settings, fraction) => settings with { MouseSensitivity = SensitivityAt(fraction) }),
        ]),
    ];

    /// <summary>Every row of the page in the order the menu steps through: those of the groups, then "Back".</summary>
    public static readonly IReadOnlyList<SettingsRow> All = [.. Groups.SelectMany(group => group.Rows), new BackRow()];

    /// <summary>The list above "Back" from top to bottom: the heading of each group, then its rows.</summary>
    public static readonly IReadOnlyList<SettingsLine> Lines = LinesOf(Groups);

    /// <summary>The place in <see cref="Lines"/> of the row <paramref name="entry"/> of <see cref="All"/> ("Back" has none).</summary>
    public static int LineOf(int entry)
    {
        for (var i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Heading is null && Lines[i].Entry == entry)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(entry), entry, "This entry stands in no group.");
    }

    private static List<SettingsLine> LinesOf(IReadOnlyList<SettingsGroup> groups)
    {
        var lines = new List<SettingsLine>();
        var entry = 0;
        foreach (var group in groups)
        {
            lines.Add(new SettingsLine(group.Title, -1));
            foreach (var _ in group.Rows)
            {
                lines.Add(new SettingsLine(null, entry++));
            }
        }

        return lines;
    }

    /// <summary>The place of <paramref name="row"/> in <see cref="All"/>, counted from 0.</summary>
    public static int IndexOf(SettingsRow row)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (ReferenceEquals(All[i], row))
            {
                return i;
            }
        }

        throw new ArgumentException("The row is not on the settings page.", nameof(row));
    }

    // A slider from 0 to 100 %.
    private static SliderRow Percentage(
        string label,
        Func<GameSettings, float> value,
        Func<GameSettings, int, GameSettings> moved,
        Func<GameSettings, float, GameSettings> at) =>
        new(label, value, settings => Percent(value(settings)), moved, at);

    private static string Percent(float value) =>
        string.Create(CultureInfo.InvariantCulture, $"{MathF.Round(value * 100f):0}%");

    private static string OnOff(bool on) => on ? "On" : "Off";

    // The mouse lands on whole steps of the sensitivity, as the menu shows it.
    private static float SensitivityAt(float fraction) =>
        MathF.Round((GameSettings.MinMouseSensitivity
            + (fraction * (GameSettings.MaxMouseSensitivity - GameSettings.MinMouseSensitivity))) / GameSettings.MouseSensitivityStep)
        * GameSettings.MouseSensitivityStep;
}
