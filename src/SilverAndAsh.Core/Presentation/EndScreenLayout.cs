namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the end screen writes and where its buttons lie in one window, all in window pixels: the line the heading starts
/// on, the line of the first number, the room from one number to the next, and the buttons "New run" and "Title". The
/// buttons are drawn and clicked on the same rectangles.
/// </summary>
public sealed record EndScreenPlacement(int Heading, int StatsTop, int LineHeight, IReadOnlyList<MenuRect> Buttons);

/// <summary>
/// Where the end screen writes, in window pixels: its letters keep their size in every window. The Game project draws it;
/// it lies here so the notices at the top can be checked against it (issue #1428). In a window that is too low for it, the
/// screen closes up: the heading moves up and the gaps close (issue #1438), and the numbers stand closer together if that
/// is still needed (issues #1436 and #1461).
/// </summary>
public static class EndScreenLayout
{
    /// <summary>The size of "YOU DIED" and "VICTORY".</summary>
    public const int TitleSize = 72;

    /// <summary>The size of the numbers of the run.</summary>
    public const int FontSize = 24;

    /// <summary>From one line of the numbers to the next, where there is room.</summary>
    public const int LineHeight = 32;

    /// <summary>The least room from one line of the numbers to the next: the letters of <see cref="FontSize"/> stay apart.</summary>
    public const int LeastLineHeight = 18;

    /// <summary>The labels start this far left of the middle, the values end this far right of it.</summary>
    public const int HalfColumns = 200;

    /// <summary>The width of a button.</summary>
    public const int ButtonWidth = 380;

    /// <summary>The height of a button.</summary>
    public const int ButtonHeight = 50;

    /// <summary>The room between the two buttons.</summary>
    public const int ButtonGap = 14;

    private const int ButtonCount = 2;

    // From the line of the heading to the first number.
    private const int UnderHeading = 100;
    private const int UnderHeadingClosedUp = 84;

    // From under the last line of numbers to the first button.
    private const int OverButtons = 30;
    private const int OverButtonsClosedUp = 16;

    // What the closed up screen leaves free under the last button.
    private const int BottomMargin = 16;

    /// <summary>
    /// The end screen with <paramref name="lines"/> lines of numbers in a window <paramref name="windowWidth"/> x
    /// <paramref name="windowHeight"/>. Wherever the buttons end inside the window, it stands as it always did; otherwise
    /// it closes up. At 16:9 and wider a window too low even for the closed up screen (under 457 rows with 11 lines) keeps
    /// the screen as it was.
    /// </summary>
    public static EndScreenPlacement For(int windowWidth, int windowHeight, int lines)
    {
        var heading = windowHeight / 8;
        var roomy = Place(windowWidth, heading, heading + UnderHeading, LineHeight, OverButtons, lines);
        if (roomy.Buttons[^1].Bottom <= windowHeight)
        {
            return roomy;
        }

        var closedUp = ClosedUp(windowWidth, windowHeight, lines);
        var wide = windowWidth * 9 >= windowHeight * 16;
        return !wide || closedUp.Buttons[^1].Bottom <= windowHeight ? closedUp : roomy;
    }

    // The heading higher, the gaps smaller, the numbers as close together as the window asks for, every line still there.
    private static EndScreenPlacement ClosedUp(int windowWidth, int windowHeight, int lines)
    {
        var heading = windowHeight / 10;
        var statsTop = heading + UnderHeadingClosedUp;
        var buttons = (ButtonCount * ButtonHeight) + ((ButtonCount - 1) * ButtonGap);
        var forNumbers = windowHeight - statsTop - OverButtonsClosedUp - buttons - BottomMargin;
        var lineHeight = Math.Clamp(forNumbers / Math.Max(1, lines), LeastLineHeight, LineHeight);
        return Place(windowWidth, heading, statsTop, lineHeight, OverButtonsClosedUp, lines);
    }

    private static EndScreenPlacement Place(
        int windowWidth, int heading, int statsTop, int lineHeight, int overButtons, int lines)
    {
        var top = statsTop + (lines * lineHeight) + overButtons;
        var buttons = Enumerable.Range(0, ButtonCount)
            .Select(i => new MenuRect(
                (windowWidth - ButtonWidth) / 2f, top + (i * (ButtonHeight + ButtonGap)), ButtonWidth, ButtonHeight))
            .ToArray();
        return new EndScreenPlacement(heading, statsTop, lineHeight, buttons);
    }
}
