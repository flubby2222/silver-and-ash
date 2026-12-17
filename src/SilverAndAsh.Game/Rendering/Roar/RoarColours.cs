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

    /// <summary>The front band of a ring, new to old: it darkens as the wave dies.</summary>
    public static IReadOnlyList<int> Front { get; } = [13, 12, 10, 8, 6];

    /// <summary>The band behind the front, on every second block (the veil of the wave).</summary>
    public const int Veil = 9;

    /// <summary>The dark band behind the veil (the shadow of the wave on the stone).</summary>
    public const int Shadow = 1;

    /// <summary>The colour of a step.</summary>
    public static (byte R, byte G, byte B) Of(int step) => Steps[step];
}
