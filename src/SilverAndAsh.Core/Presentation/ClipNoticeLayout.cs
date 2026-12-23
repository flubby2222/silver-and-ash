namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the notices at the top of the screen start: the one after F9 (issue #1039) and the name of the sound pack after K
/// (issue #1425), both under the boss frame of the HUD. The HUD grows with the window while the notices keep their size in
/// window pixels, so the line comes from the layout of the HUD. Over the Esc menu and the end screen they move to the upper
/// edge of the window instead (issue #1428). Pure arithmetic - the Game project draws the text.
/// </summary>
public static class ClipNoticeLayout
{
    /// <summary>A notice never starts above this line of the window.</summary>
    public const int LeastTop = 48;

    /// <summary>
    /// The line of the window both notices start on over the Esc menu and the end screen: above "Paused" and "YOU DIED",
    /// which stand where the boss frame would push the notices. The HUD lies under the shade there anyway.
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
    /// The line of a window <paramref name="windowWidth"/> x <paramref name="windowHeight"/> the notice starts on, with the
    /// picture <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> placed as the HUD places it: one spacing of
    /// the HUD under the boss frame, in a fight or not, so the notice does not move with the fight.
    /// <see cref="LeastTop"/> without a HUD, and <see cref="OverMenuTop"/> over the Esc menu or the end screen
    /// (<paramref name="overMenu"/>).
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
    /// there is no room under it: the name stays on the line of <see cref="Top"/>, in the corner (<see cref="SoundPackLeft"/>).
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
