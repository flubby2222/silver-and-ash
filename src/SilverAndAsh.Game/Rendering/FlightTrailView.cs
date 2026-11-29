using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the trails behind flying things (issue #831): every piece as a narrow box with hard edges in one colour at
/// one opacity - steps, no gradient, no glow around it. Which pieces there are and how they look is
/// <see cref="FlightTrails"/> and <see cref="FlightTrail"/> in Core; the one routine for all trails.
/// </summary>
internal static class FlightTrailView
{
    /// <summary>Draws <paramref name="trails"/> between the last two ticks. Call between BeginFigures and EndFigures, after everything solid.</summary>
    public static void Draw(LevelShader shader, FlightTrails trails, float alpha)
    {
        var pieces = trails.Pieces(alpha);
        if (pieces.Count == 0)
        {
            return;
        }

        var look = trails.Look;
        using var seeThrough = shader.BeginSeeThrough();
        foreach (var piece in pieces)
        {
            var size = new Vector3(look.Width, look.Width, Vector3.Distance(piece.From, piece.To));
            ShadedBox.DrawGlowing(FlightTrail.Box(piece), size, new Color(look.Red, look.Green, look.Blue, piece.Opacity));
        }
    }
}
