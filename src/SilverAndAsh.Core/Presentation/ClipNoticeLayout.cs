namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the notices at the top of the screen start: the one after F9 (issue #1039) and the name of the sound pack after K
/// (issue #1425), both under the boss frame of the HUD. The HUD grows with the window while the notices keep their size in
/// window pixels, so the line comes from the layout of the HUD. Over the Esc menu and the end screen they move to the upper
/// edge of the window instead (issue #1428; which notice on which page: <see cref="ClipNoticeOverMenu"/> and
/// <see cref="SoundPackOverMenu"/>). Pure arithmetic - the Game project draws the text.
/// </summary>
public static class ClipNoticeLayout
{
    /// <summary>A notice never starts above this line of the window.</summary>
    public const int LeastTop = 48;

    /// <summary>
    /// The line of the window a notice starts on where it moves to the upper edge: above "Paused" and "YOU DIED", which
    /// stand where the boss frame would push the notices. The HUD lies under the shade there anyway.
    /// </summary>
    public const int OverMenuTop = 2;

    /// <summary>The column the name of the sound pack starts on there: the top left corner, beside the notice after F9.</summary>
    public const int OverMenuLeft = 8;

    /// <summary>The size of the first line of the notice after F9, in window pixels.</summary>
    public const int HeadlineSize = 22;

    /// <summary>The size of its second line, the path of the GIF.</summary>
    public const int DetailSize = 20;

    /// <summary>The room between two lines.</summary>
    public const int LineGap = 6;

    /// <summary>The height of the notice after F9, both lines.</summary>
    public const int Height = HeadlineSize + LineGap + DetailSize;

    /// <summary>
    /// From the line the notice starts on to the first line of its letters: the pixel font centres its capitals in the line
    /// (<see cref="PixelFont.TopOffset"/>; held against the font by a test).
    /// </summary>
    public const int LettersTop = 4;

    /// <summary>From there to the line under the letters of the path, their shadow included.</summary>
    public const int LettersBottom = 47;

    /// <summary>
    /// Whether the notice after F9 goes to the upper edge: over the end screen and over the Esc menu, but not over its
    /// settings page (<paramref name="settingsPage"/>). There the heading "Settings" stands at the upper edge, and the line
    /// under the boss frame falls on the panel. Where its letters would cover the heading after all,
    /// <see cref="ClipNoticeTop"/> moves it.
    /// </summary>
    public static bool ClipNoticeOverMenu(bool menuOpen, bool settingsPage, bool runOver) =>
        runOver || (menuOpen && !settingsPage);

    /// <summary>
    /// The line of the window the notice after F9 starts on: <see cref="Top"/>, at the upper edge where
    /// <see cref="ClipNoticeOverMenu"/> says so. On the settings page it keeps its line under the boss frame unless its
    /// letters would cover the heading <paramref name="settingsHeading"/> there, as in a window narrower than 16:9
    /// (issue #1436). Then it stands above the heading if its letters fit there inside the window, else right under the
    /// heading if they end over <paramref name="firstSettingsRow"/>. Small windows have room for neither; there it keeps
    /// its line, on the heading.
    /// </summary>
    public static int ClipNoticeTop(
        HudLayout? hud, int pictureWidth, int pictureHeight, int windowWidth, int windowHeight,
        bool menuOpen, bool settingsPage, bool runOver, MenuRect settingsHeading, MenuRect firstSettingsRow)
    {
        var overMenu = ClipNoticeOverMenu(menuOpen, settingsPage, runOver);
        var top = Top(hud, pictureWidth, pictureHeight, windowWidth, windowHeight, overMenu);
        var covers = menuOpen && settingsPage && !runOver
            && top + LettersTop < settingsHeading.Bottom && top + LettersBottom > settingsHeading.Y;
        if (!covers)
        {
            return top;
        }

        var above = Math.Min(OverMenuTop, (int)MathF.Floor(settingsHeading.Y) - LettersBottom);
        if (above >= -LettersTop)
        {
            return above;
        }

        var under = (int)MathF.Ceiling(settingsHeading.Bottom) - LettersTop;
        return under + LettersBottom <= firstSettingsRow.Y ? under : top;
    }

    /// <summary>
    /// Whether the name of the sound pack goes to the upper left corner: over the end screen and every page of the Esc menu,
    /// the corner is free on all of them.
    /// </summary>
    public static bool SoundPackOverMenu(bool menuOpen, bool runOver) => menuOpen || runOver;

    /// <summary>
    /// The line of a window <paramref name="windowWidth"/> x <paramref name="windowHeight"/> the notice starts on, with the
    /// picture <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> placed as the HUD places it: one spacing of
    /// the HUD under the boss frame, in a fight or not, so the notice does not move with the fight.
    /// <see cref="LeastTop"/> without a HUD, and <see cref="OverMenuTop"/> at the upper edge (<paramref name="overMenu"/>).
    /// </summary>
    public static int Top(
        HudLayout? hud, int pictureWidth, int pictureHeight, int windowWidth, int windowHeight, bool overMenu = false)
    {
        if (overMenu)
        {
            return OverMenuTop;
        }

        if (hud is null)
        {
            return LeastTop;
        }

        var screen = Letterbox.Fit(pictureWidth, pictureHeight, windowWidth, windowHeight);
        var zoom = screen.Width / HudCanvas.For(pictureWidth).Width;
        var under = screen.Y + ((hud.BossBottom + HudLayout.Spacing) * zoom);
        return Math.Max(LeastTop, (int)MathF.Ceiling(under));
    }

    /// <summary>
    /// The line the name of the sound pack starts on: the line of <see cref="Top"/>, and under the notice after F9 while
    /// that one shows (<paramref name="clipNoticeShown"/>), so neither covers the other. Over the Esc menu or the end screen
    /// (<paramref name="overMenu"/>) the name stays on the upper line, in the corner (<see cref="SoundPackLeft"/>).
    /// </summary>
    public static int SoundPackTop(
        HudLayout? hud, int pictureWidth, int pictureHeight, int windowWidth, int windowHeight, bool clipNoticeShown,
        bool overMenu = false)
    {
        var top = Top(hud, pictureWidth, pictureHeight, windowWidth, windowHeight, overMenu);
        return clipNoticeShown && !overMenu ? top + Height + LineGap : top;
    }

    /// <summary>
    /// The column the name of the sound pack, <paramref name="nameWidth"/> wide, starts on: centred, and in the corner over
    /// the Esc menu or the end screen (<paramref name="overMenu"/>).
    /// </summary>
    public static int SoundPackLeft(int windowWidth, int nameWidth, bool overMenu = false) =>
        overMenu ? OverMenuLeft : (windowWidth - nameWidth) / 2;
}
