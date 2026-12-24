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

    // PROBE #1264, NOT FOR MAIN.
    private static readonly Dictionary<int, (float Progress, long Died)> Announced = [];

    private static bool Gutters(CryptWarden warden)
    {
        if (!warden.IsDead || TodEffekte.Folder is null || !Announced.TryGetValue(warden.Id, out var ring))
        {
            return false;
        }

        if (ring.Died < 0)
        {
            Announced[warden.Id] = ring with { Died = TodProbe.WorldTick };
        }

        return TodProbe.WorldTick - Announced[warden.Id].Died < 24;
    }

    public static void Draw(IEnumerable<CryptWarden> wardens)
    {
        // PROBE #1264, NOT FOR MAIN: with the effects the ring of a dying warden gutters out instead of vanishing.
        foreach (var warden in wardens.Where(warden => warden.IsAnnouncingRing || Gutters(warden)))
        {
            var progress = warden.RingProgress;
            var color = GormFloorEffects.Blend(Faint, Bright, 0.3f + (0.7f * progress));
            if (warden.IsAnnouncingRing)
            {
                Announced[warden.Id] = (progress, -1);
            }
            else
            {
                var since = TodProbe.WorldTick - Announced[warden.Id].Died;
                var left = since < 4 ? 0.8f : since is >= 8 and < 13 ? 0.45f : since is >= 17 and < 21 ? 0.2f : 0f;
                if (left == 0f)
                {
                    continue;
                }

                color = GormFloorEffects.Blend(Faint, Bright, (0.3f + (0.7f * Announced[warden.Id].Progress)) * left);
            }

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
