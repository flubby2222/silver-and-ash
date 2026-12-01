using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The outline round the figure of an enemy that is Marked or leeched (issue #890). The trial pieces grow a ring out of the
/// silhouette of the picture; here the figure is drawn eight more times, shifted across the view by the width of the ring
/// (<see cref="OutlineLook.ShiftsOf"/>), flat in the ring's colour, before the figure itself - what the figure then does not
/// cover is the ring. The dark contour of Marked is the same once more, one pixel wider. The copies do not write the depth,
/// so they cover nothing nearer and nothing the figure itself is drawn over. What the ring looks like comes from
/// <see cref="StatusLooks.OutlineOf(Ghoul)"/> and <see cref="OutlineLook"/> in Core; here it is only drawn.
/// </summary>
internal static class StatusOutlineView
{
    /// <summary>
    /// Draws the outline <paramref name="shown"/> (<see cref="StatusLooks.OutlineOf(Ghoul)"/>), if there is one, round the figure
    /// whose middle is at <paramref name="middle"/>. Call right before the figure's own drawing, with the figure's
    /// <paramref name="frames"/> (the matrices of its parts) and a scratch array <paramref name="shifted"/> of the same length;
    /// <paramref name="drawParts"/> is given the shifted copy of the frames to draw the figure with.
    /// </summary>
    public static void Draw(
        LevelShader shader, StatusOutline? shown, Vector3 middle, Matrix4x4[] frames, Matrix4x4[] shifted,
        Action<Matrix4x4[]> drawParts)
    {
        if (shown is not { } outline)
        {
            return;
        }

        var eye = shader.CameraPosition;
        var width = OutlineLook.WidthOf(outline, Vector3.Distance(eye, middle));

        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        shader.SetGlow(1f);
        if (outline.Contour is { } contour)
        {
            DrawCopies(shader, OutlineLook.ShiftsOf(width + 1, eye, middle), frames, shifted, drawParts, StatusView.Colour(contour));
        }

        shader.SetOutlinePattern(StatusView.Colour(outline.Alt), outline.Pattern, OutlineLook.PhaseAt(outline.Pattern, shader.ClockTicks));
        DrawCopies(shader, OutlineLook.ShiftsOf(width, eye, middle), frames, shifted, drawParts, StatusView.Colour(outline.Colour));

        shader.ClearOutlinePattern();
        shader.SetPattern(Color.White, 0f);
        shader.SetGlow(0f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    // Every shift of the figure in one flat colour: the pattern with a share of 1 takes the colour everywhere.
    private static void DrawCopies(
        LevelShader shader, IReadOnlyList<Vector3> shifts, Matrix4x4[] frames, Matrix4x4[] shifted,
        Action<Matrix4x4[]> drawParts, Color colour)
    {
        shader.SetPattern(colour, 1f);
        foreach (var shift in shifts)
        {
            var move = Matrix4x4.CreateTranslation(shift);
            for (var i = 0; i < frames.Length; i++)
            {
                shifted[i] = frames[i] * move;
            }

            drawParts(shifted);
        }

        Rlgl.DrawRenderBatchActive();
    }
}
