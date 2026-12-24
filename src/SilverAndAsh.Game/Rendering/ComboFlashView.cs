using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the flash of a combo hit (issue #1016) into the small picture, over the struck enemy: two crossing strokes of
/// pale gold - the two hands - a ring that flies apart and a white core. Unlike the red flash of a critical hit and the
/// cone of the muzzle flash; no sound comes with it. When, where and how large comes from <see cref="ComboFlashes"/>.
/// </summary>
internal static class ComboFlashView
{
    private static readonly Color Core = new(255, 250, 225, 255);
    private static readonly Color Pale = new(238, 228, 160, 255);
    private static readonly Color Gold = new(227, 202, 111, 255);
    private static readonly Color Edge = new(16, 11, 20, 255);

    /// <summary>Draws <paramref name="flashes"/> as <paramref name="camera"/> sees them in the small picture.</summary>
    public static void Draw(IReadOnlyList<ComboFlash> flashes, Camera3D camera, int pictureWidth, int pictureHeight)
    {
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        foreach (var flash in flashes)
        {
            if (Vector3.Dot(flash.Place - camera.Position, forward) < 0.3f)
            {
                continue;
            }

            var point = Raylib.GetWorldToScreenEx(flash.Place, camera, pictureWidth, pictureHeight);
            var radius = ComboFlashes.RadiusPx(Vector3.Distance(camera.Position, flash.Place), pictureHeight);
            Burst(point, radius, flash.Age);
        }
    }

    // The strokes shoot out in the first third and stay while they fade; the ring runs outwards, the core shrinks.
    private static void Burst(Vector2 centre, int radius, float age)
    {
        var alpha = 1f - (age * age);
        var reach = radius * MathF.Min(1f, 0.55f + (age * 1.5f));
        foreach (var direction in new[] { new Vector2(1f, 1f), new Vector2(1f, -1f) })
        {
            var arm = Vector2.Normalize(direction) * reach;
            Stroke(centre - arm, centre + arm, alpha);
        }

        var ring = radius * (0.4f + (0.7f * age));
        Raylib.DrawRing(centre, ring - 1f, ring + 1f, 0f, 360f, 32, Raylib.Fade(Gold, alpha * 0.8f));

        var core = radius * 0.3f * (1f - age);
        Raylib.DrawCircleV(centre, core + 2f, Raylib.Fade(Pale, alpha));
        Raylib.DrawCircleV(centre, core, Raylib.Fade(Core, alpha));
    }

    // A stroke pointed at both ends: thick in the middle, on a dark edge so it shows on a bright body too.
    private static void Stroke(Vector2 from, Vector2 to, float alpha)
    {
        var middle = (from + to) / 2f;
        var inner = from + ((to - from) * 0.2f);
        var outer = from + ((to - from) * 0.8f);
        Raylib.DrawLineEx(from, to, 3f, Raylib.Fade(Edge, alpha * 0.6f));
        Raylib.DrawLineEx(from, to, 1f, Raylib.Fade(Gold, alpha));
        Raylib.DrawLineEx(inner, outer, 3f, Raylib.Fade(Pale, alpha));
        Raylib.DrawLineEx(middle + ((inner - middle) * 0.5f), middle + ((outer - middle) * 0.5f), 5f, Raylib.Fade(Core, alpha));
    }
}
