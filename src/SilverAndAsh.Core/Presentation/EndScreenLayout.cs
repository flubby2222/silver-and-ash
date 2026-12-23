namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the end screen writes, in window pixels: it keeps its size in every window. The Game project draws it; it lies
/// here so the notices at the top can be checked against it (issue #1428).
/// </summary>
public static class EndScreenLayout
{
    /// <summary>The size of "YOU DIED" and "VICTORY".</summary>
    public const int TitleSize = 72;

    /// <summary>The size of the numbers of the run.</summary>
    public const int FontSize = 24;

    /// <summary>From one line of the numbers to the next.</summary>
    public const int LineHeight = 32;

    /// <summary>The labels start this far left of the middle, the values end this far right of it.</summary>
    public const int HalfColumns = 200;

    /// <summary>The line of the window the heading starts on.</summary>
    public static int Heading(int windowHeight) => windowHeight / 8;

    /// <summary>The line of the first number.</summary>
    public static int StatsTop(int windowHeight) => Heading(windowHeight) + 100;

    /// <summary>The line of the first button, under <paramref name="lines"/> lines of numbers.</summary>
    public static int MenuTop(int windowHeight, int lines) => StatsTop(windowHeight) + (lines * LineHeight) + 30;
}
