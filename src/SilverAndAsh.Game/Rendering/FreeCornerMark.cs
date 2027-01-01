using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>A frame around the area the HUD keeps free for a camera (issue #1278): only photos show it.</summary>
internal static class FreeCornerMark
{
    /// <summary>
    /// Draws the frame over the picture <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> as it lies in
    /// the window; nothing while no corner is free.
    /// </summary>
    public static void Draw(FreeCorner free, int pictureWidth, int pictureHeight)
    {
        var canvas = HudCanvas.For(pictureWidth);
        if (free.Area(canvas) is not { } area)
        {
            return;
        }

        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        var scale = screen.Width / canvas.Width;
        var frame = new Rectangle(
            screen.X + (area.X * scale), screen.Y + (area.Y * scale), area.Width * scale, area.Height * scale);
        Raylib.DrawRectangleLinesEx(frame, MathF.Max(2f, MathF.Round(scale * 2f)), new Color(64, 224, 255, 255));
    }
}
