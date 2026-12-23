namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the notices at the top of the screen start: the one after F9 (issue #1039) and the name of the sound pack after K
/// (issue #1425), both under the boss frame of the HUD. The HUD grows with the window while the notices keep their size in
/// window pixels, so the line comes from the layout of the HUD. Pure arithmetic - the Game project draws the text.
/// </summary>
public static class ClipNoticeLayout
{
    /// <summary>A notice never starts above this line of the window.</summary>
    public const int LeastTop = 48;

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
    /// the HUD under the boss frame, in a fight or not, so the notice never moves. <see cref="LeastTop"/> without a HUD.
    /// </summary>
    public static int Top(HudLayout? hud, int pictureWidth, int pictureHeight, int windowWidth, int windowHeight)
    {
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
    /// that one shows (<paramref name="clipNoticeShown"/>), so neither covers the other. The notice after F9 never moves.
    /// </summary>
    public static int SoundPackTop(
        HudLayout? hud, int pictureWidth, int pictureHeight, int windowWidth, int windowHeight, bool clipNoticeShown)
    {
        var top = Top(hud, pictureWidth, pictureHeight, windowWidth, windowHeight);
        return clipNoticeShown ? top + Height + LineGap : top;
    }
}
