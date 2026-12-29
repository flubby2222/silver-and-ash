using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the arc of the combo beside the crosshair (issue #1017) over the HUD, in hard pixels of the window. Which side,
/// how long and where each pixel lies comes from <see cref="ComboCrosshair"/> and <see cref="ComboArcShape"/>.
/// </summary>
internal static class ComboCrosshairView
{
    /// <summary>
    /// Draws <paramref name="mark"/> beside the middle of the window, at the scale of the HUD over a picture of the 3D
    /// world <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> pixels.
    /// </summary>
    public static void Draw(ComboMark mark, int pictureWidth, int pictureHeight)
    {
        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        if (screen.Width <= 0f)
        {
            return;
        }

        var scale = screen.Width / HudCanvas.For(pictureWidth).Width;
        var middleX = (int)MathF.Round(screen.X + (screen.Width / 2f));
        var middleY = (int)MathF.Round(screen.Y + (screen.Height / 2f));
        var size = ComboArcShape.CellPx(scale);
        foreach (var cell in ComboArcShape.Cells(mark, scale))
        {
            Raylib.DrawRectangle(middleX + cell.X, middleY + cell.Y, size, size, ColourOf(cell.Shade));
        }
    }

    private static Color ColourOf(ComboArcShade shade) => shade switch
    {
        ComboArcShade.Rim => new Color(16, 11, 20, 217),
        ComboArcShade.BoneLight => new Color(236, 231, 219, 255),
        ComboArcShade.BoneShade => new Color(204, 197, 183, 255),
        ComboArcShade.GoldLight => new Color(238, 228, 160, 255),
        ComboArcShade.GoldShade => new Color(227, 202, 111, 255),
        _ => new Color(255, 250, 225, 255),
    };
}
