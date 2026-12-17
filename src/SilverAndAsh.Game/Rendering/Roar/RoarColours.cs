namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// The colours of the roar (issue #1240): steps of the ramp "Stein" of the main palette (assets/palette/hauptpalette.json),
/// no colour of its own; a test compares them with the palette file. Never red.
/// </summary>
internal static class RoarColours
{
    /// <summary>The steps of the stone ramp the roar uses, by step number (0 is the darkest, 14 the lightest).</summary>
    public static IReadOnlyDictionary<int, (byte R, byte G, byte B)> Steps { get; } = new Dictionary<int, (byte, byte, byte)>
    {
        [1] = (38, 34, 40),
        [6] = (79, 67, 73),
        [8] = (95, 81, 88),
        [9] = (105, 91, 97),
        [10] = (113, 97, 104),
        [12] = (132, 113, 121),
        [13] = (140, 120, 129),
        [14] = (151, 127, 137),
    };

    /// <summary>
    /// The colours of the pressure wave (grey-white after the verdict of 2026-12-17): the series "Werkstein" of the main palette,
    /// the lightest neutral series there is (the series Stein leans to pink-brown; Eisen leans to blue), from light to dark.
    /// </summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Wave { get; } =
    [
        (209, 193, 200),
        (195, 182, 188),
        (183, 171, 176),
        (171, 159, 164),
    ];

    /// <summary>The step of the front band of a ring (index into <see cref="Wave"/>), new to old: it darkens as the wave dies.</summary>
    public static IReadOnlyList<int> Front { get; } = [0, 1, 2, 3, 3];

    /// <summary>The step of the thin trail behind the front, on every second block.</summary>
    public const int Trail = 3;

    /// <summary>The colour of a step of the wave.</summary>
    public static (byte R, byte G, byte B) OfWave(int step) => Wave[step];

    /// <summary>The colour of a step of the stone ramp (dust and chips).</summary>
    public static (byte R, byte G, byte B) Of(int step) => Steps[step];
}
