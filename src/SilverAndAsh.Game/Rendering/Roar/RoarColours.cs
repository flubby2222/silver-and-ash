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

    /// <summary>The bright outer edge of a ring.</summary>
    public const int Edge = 13;

    /// <summary>The veil inside the edge.</summary>
    public const int Haze = 9;

    /// <summary>The dark inner edge.</summary>
    public const int Echo = 1;

    /// <summary>The colour of a step.</summary>
    public static (byte R, byte G, byte B) Of(int step) => Steps[step];
}
