using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Placeholder for the light ring of the crypt warden (issue #1332): a dashed circle of small boxes on the floor while it
/// announces the ring, growing brighter until the ring goes out. The accepted effect (variant I) replaces it in a follow-up
/// issue. Between BeginFigures and EndFigures; nothing for a warden that does not announce a ring.
/// </summary>
internal static class CryptWardenRingMarker
{
    private const int Dashes = 28;
    private static readonly Color Faint = new(70, 64, 48, 255);
    private static readonly Color Bright = new(235, 215, 150, 255);

    public static void Draw(IEnumerable<CryptWarden> wardens)
    {
        foreach (var warden in wardens.Where(warden => warden.IsAnnouncingRing))
        {
            var color = GormFloorEffects.Blend(Faint, Bright, 0.3f + (0.7f * warden.RingProgress));
            for (var dash = 0; dash < Dashes; dash += 2)
            {
                var angle = (dash + 0.5f) * 2f * MathF.PI / Dashes;
                var radius = warden.RingRadius;
                var spot = warden.ShownPosition + new Vector3(MathF.Cos(angle) * radius, 0.03f, MathF.Sin(angle) * radius);
                var place = Matrix4x4.CreateRotationY(-angle) * Matrix4x4.CreateTranslation(spot);
                ShadedBox.Draw(place, new Vector3(0.1f, 0.04f, 2f * MathF.PI * radius / Dashes), color);
            }
        }
    }
}
