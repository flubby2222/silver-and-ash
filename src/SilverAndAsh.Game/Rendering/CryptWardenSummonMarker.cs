using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The call of the crypt warden (issue #1567), drawn with the dashes of its light ring until it has an effect of its own: a
/// circle that draws in towards the warden while it announces the call - the light ring stands still and lies far wider -
/// and a small one round every place where a called ghoul rises, going out as it comes. Between BeginFigures and EndFigures.
/// </summary>
internal static class CryptWardenSummonMarker
{
    // Metres: where the circle round the warden begins and ends, and the one round a rising ghoul.
    private const float Widest = 2.6f;
    private const float Narrowest = 0.9f;
    private const float RisingRadius = 0.8f;
    private const int Dashes = 20;
    private const int RisingDashes = 12;

    public static void Draw(IEnumerable<CryptWarden> wardens, CryptWardenReactions reactions, IEnumerable<Ghoul> ghouls)
    {
        foreach (var warden in wardens.Where(reactions.ShowsCallCircle))
        {
            var progress = warden.SummonProgress;
            CryptWardenRingMarker.DrawCircle(warden.ShownPosition, Widest + ((Narrowest - Widest) * progress), 0.3f + (0.7f * progress), Dashes);
        }

        foreach (var ghoul in ghouls.Where(ghoul => ghoul.SummonedBy is not null && ghoul.Emergence.IsEmerging))
        {
            CryptWardenRingMarker.DrawCircle(ghoul.Position, RisingRadius, 1f - (0.7f * ghoul.Emergence.Fraction), RisingDashes);
        }
    }
}
