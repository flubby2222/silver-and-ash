using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the crawling cycle of a ghoul moves on from frame to frame (display state, kept per ghoul by the drawing): the phase
/// advances by one cycle per stride of <see cref="GhoulCrawlTable.StrideMetres"/>, and the gait weight comes in over a few ticks
/// when it starts to move and goes out when it stops (its speed itself jumps). Lives in Core so that the drawing, the frost
/// and the flames of the status effects all pose the ghoul with the same <see cref="GhoulMotion"/>.
/// </summary>
public static class GhoulGait
{
    /// <summary>Below this speed (metres per second) the ghoul counts as standing.</summary>
    public const float MovingSpeed = 0.1f;

    /// <summary>The gait comes in over 10 ticks.</summary>
    public const float RiseSeconds = 10f / 60f;

    /// <summary>The gait goes out over 12 ticks.</summary>
    public const float FallSeconds = 12f / 60f;

    /// <summary>
    /// The state after <paramref name="seconds"/> at <paramref name="speed"/> (metres per second, level): the new phase (radians)
    /// and the new gait weight, 0..1.
    /// </summary>
    public static (float Phase, float Crawl) Advance(float phase, float crawl, float speed, float seconds)
    {
        var next = phase + (speed * seconds / GhoulCrawlTable.StrideMetres * 2f * MathF.PI);
        var target = speed > MovingSpeed ? 1f : 0f;
        var step = seconds / (target > crawl ? RiseSeconds : FallSeconds);
        return (next, Math.Clamp(target, crawl - step, crawl + step));
    }

    /// <summary>
    /// How much of <paramref name="seconds"/> counts for the crawl of <paramref name="ghoul"/>: nothing while it staggers in its crawl
    /// (issue #1089) - phase and weight stand still, so it comes out of the stagger in the stride it was torn from.
    /// </summary>
    public static float SecondsOf(Ghoul ghoul, float seconds)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return ghoul.Stagger.IsActive && GhoulRecoilPose.Reacts(ghoul) ? 0f : seconds;
    }

    /// <summary>The level speed of <paramref name="velocity"/>, metres per second.</summary>
    public static float SpeedOf(Vector3 velocity) => new Vector2(velocity.X, velocity.Z).Length();
}
