using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the marks of the combo beside the crosshair (issue #1017) over the HUD, in hard pixels of the window. Which side,
/// how long and where each pixel lies comes from <see cref="ComboCrosshair"/> and <see cref="ComboMarkShape"/>. Two
/// versions for the choice after the film: an arc by default, a straight stroke with the environment variable
/// <c>SILVERANDASH_COMBO_MARK=b</c>; <c>SILVERANDASH_COMBO_FLARE=off</c> leaves out the flare of a landed combo. The
/// rejected one goes.
/// </summary>
internal static class ComboCrosshairView
{
    private static readonly Color Light = new(238, 228, 160, 255);
    private static readonly Color Shade = new(227, 202, 111, 255);
    private static readonly Color Hot = new(255, 250, 225, 255);
    private static readonly Color Rim = new(16, 11, 20, 217);

    private static readonly ComboMarkStyle Style = Environment.GetEnvironmentVariable("SILVERANDASH_COMBO_MARK") == "b"
        ? ComboMarkStyle.Stroke
        : ComboMarkStyle.Arc;

    private static readonly bool Flare = Environment.GetEnvironmentVariable("SILVERANDASH_COMBO_FLARE") != "off";

    /// <summary>
    /// Draws <paramref name="marks"/> around the middle of the window, at the scale of the HUD over a picture of the 3D
    /// world <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> pixels.
    /// </summary>
    public static void Draw(IReadOnlyList<ComboMark> marks, int pictureWidth, int pictureHeight)
    {
        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        if (screen.Width <= 0f)
        {
            return;
        }

        var scale = screen.Width / HudCanvas.For(pictureWidth).Width;
        var middleX = (int)MathF.Round(screen.X + (screen.Width / 2f));
        var middleY = (int)MathF.Round(screen.Y + (screen.Height / 2f));
        var size = ComboMarkShape.CellPx(scale);
        foreach (var mark in marks)
        {
            if (mark.Fired && !Flare)
            {
                continue;
            }

            // The flare fades; everything else is fully there until it is gone.
            var age = mark.Fired ? (float)mark.Age / ComboCrosshair.FireTicks : 0f;
            var alpha = 1f - (age * age);
            foreach (var cell in ComboMarkShape.Cells(Style, mark, scale))
            {
                var colour = cell.Shade switch
                {
                    ComboMarkShade.Rim => Rim,
                    ComboMarkShade.Light => Light,
                    ComboMarkShade.Shade => Shade,
                    _ => Hot,
                };
                Raylib.DrawRectangle(middleX + cell.X, middleY + cell.Y, size, size, Raylib.Fade(colour, alpha * colour.A / 255f));
            }
        }
    }
}
