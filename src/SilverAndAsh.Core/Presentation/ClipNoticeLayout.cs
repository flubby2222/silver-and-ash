namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the notice after F9 starts (issue #1039): under the boss frame of the HUD. The HUD grows with the window while the
/// notice keeps its size in window pixels, so the line comes from the layout of the HUD. Pure arithmetic - the Game project
/// draws the text.
/// </summary>
public static class ClipNoticeLayout
{
    /// <summary>The notice never starts above this line of the window, under the name of the sound pack.</summary>
    public const int LeastTop = 48;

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
}
