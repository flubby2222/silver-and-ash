using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the end screen writes and where its buttons lie in one window, all in window pixels: the line the heading starts
/// on, the line of the first number, the room from one number to the next, and the buttons "New run" and "Title". The
/// buttons are drawn and clicked on the same rectangles. <paramref name="RowsShown"/> rows of numbers are in view; with
/// more of them the list turns (issue #1690).
/// </summary>
public sealed record EndScreenPlacement(
    int Heading, int StatsTop, int LineHeight, IReadOnlyList<MenuRect> Buttons, int RowsShown);

/// <summary>
/// Where the end screen writes, in window pixels: its letters keep their size in every window. The Game project draws it;
/// it lies here so the notices at the top can be checked against it (issue #1428). In a window that is too low for it, the
/// screen closes up: the heading moves up and the gaps close (issue #1438), and the numbers stand closer together if that
/// is still needed (issues #1436 and #1461). Rows that still do not fit turn above the fixed buttons (issue #1690).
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

    /// <summary>The width of the bar beside a list that turns.</summary>
    public const int ScrollBarWidth = 4;

    /// <summary>From the right end of the values to that bar.</summary>
    public const int ScrollBarGap = 8;

    /// <summary>
    /// The lines of the HUD's picture at its foot that the buttons of a screen with more than the usual lines keep clear:
    /// the stamina frame with its ornament (26) and a little air.
    /// </summary>
    public const int HudBarLines = 30;

    // The lines of a lost run with Gorm: the screen as approved, which stands as it does wherever it ends in the window.
    private const int UsualLines = 11;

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
    /// it closes up, and where even that is not enough only so many lines are in view as fit above the buttons. With more
    /// lines than usual, and wherever the list turns, the buttons end above the HUD's bar at the foot of the picture.
    /// </summary>
    public static EndScreenPlacement For(int windowWidth, int windowHeight, int lines)
    {
        var heading = windowHeight / 8;
        var roomy = Place(windowWidth, heading, heading + UnderHeading, LineHeight, OverButtons, lines);
        return Holds(roomy, windowWidth, windowHeight, lines) ? roomy : ClosedUp(windowWidth, windowHeight, lines);
    }

    /// <summary>The rows in view and the room of the bar beside them: where the wheel turns the list.</summary>
    public static MenuRect List(EndScreenPlacement place, int windowWidth)
    {
        ArgumentNullException.ThrowIfNull(place);
        return MenuRect.FromEdges(
            (windowWidth / 2) - HalfColumns,
            place.StatsTop,
            (windowWidth / 2) + HalfColumns + ScrollBarGap + ScrollBarWidth,
            place.StatsTop + (place.RowsShown * place.LineHeight));
    }

    /// <summary>
    /// The first row in view after a frame: <paramref name="keys"/> rows by the arrow keys (positive: further down) and one
    /// by the mouse <paramref name="wheel"/> (negative: towards you, further down) while the pointer is over the list.
    /// </summary>
    public static int Turn(
        EndScreenPlacement place, int windowWidth, int lines, int first, Vector2 pointer, float wheel, int keys)
    {
        var turned = List(place, windowWidth).Contains(pointer) ? -Math.Sign(wheel) : 0;
        return InventoryItems.Scroll(first, keys + turned, lines, place.RowsShown);
    }

    /// <summary>The bar beside the list with <paramref name="first"/> on top, or null while every line is in view.</summary>
    public static ItemScrollBar? ScrollBar(EndScreenPlacement place, int windowWidth, int lines, int first)
    {
        var list = List(place, windowWidth);
        return MenuLayout.ScrollBar(
            new MenuRect(list.Right - ScrollBarWidth, list.Y, ScrollBarWidth, list.Height), lines, place.RowsShown, first);
    }

    // The heading higher, the gaps smaller, the numbers as close together as the window asks for; if they still push the
    // buttons out, fewer of them are in view.
    private static EndScreenPlacement ClosedUp(int windowWidth, int windowHeight, int lines)
    {
        var heading = windowHeight / 10;
        var statsTop = heading + UnderHeadingClosedUp;
        var buttons = (ButtonCount * ButtonHeight) + ((ButtonCount - 1) * ButtonGap);
        var forNumbers = windowHeight - statsTop - OverButtonsClosedUp - buttons - BottomMargin;
        var lineHeight = Math.Clamp(forNumbers / Math.Max(1, lines), LeastLineHeight, LineHeight);
        var all = Place(windowWidth, heading, statsTop, lineHeight, OverButtonsClosedUp, lines);
        return Holds(all, windowWidth, windowHeight, lines) ? all : Turning(windowWidth, windowHeight);
    }

    // Whether a screen with every line may stand as placed.
    private static bool Holds(EndScreenPlacement place, int windowWidth, int windowHeight, int lines) =>
        place.Buttons[^1].Bottom <= (lines <= UsualLines ? windowHeight : AboveHudBar(windowWidth, windowHeight));

    // The window line the HUD's bar at the foot of the picture leaves free above it (the picture as the HUD places it).
    private static float AboveHudBar(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        return canvas.Screen.Y + canvas.Screen.Height - (HudBarLines * canvas.Scale);
    }

    // The list turns: the heading stays where it always is, clear of the notices at the top, and the rows stand as close
    // as they may, so as many as possible are in view.
    private static EndScreenPlacement Turning(int windowWidth, int windowHeight)
    {
        var heading = windowHeight / 8;
        var statsTop = heading + UnderHeadingClosedUp;
        var buttons = (ButtonCount * ButtonHeight) + ((ButtonCount - 1) * ButtonGap);
        var rows = (int)((AboveHudBar(windowWidth, windowHeight) - statsTop - OverButtonsClosedUp - buttons) / LeastLineHeight);
        return Place(windowWidth, heading, statsTop, LeastLineHeight, OverButtonsClosedUp, Math.Max(1, rows));
    }

    private static EndScreenPlacement Place(
        int windowWidth, int heading, int statsTop, int lineHeight, int overButtons, int rows)
    {
        var top = statsTop + (rows * lineHeight) + overButtons;
        var buttons = Enumerable.Range(0, ButtonCount)
            .Select(i => new MenuRect(
                (windowWidth - ButtonWidth) / 2f, top + (i * (ButtonHeight + ButtonGap)), ButtonWidth, ButtonHeight))
            .ToArray();
        return new EndScreenPlacement(heading, statsTop, lineHeight, buttons, rows);
    }
}
