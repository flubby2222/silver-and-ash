using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The blow of the ghoul and the rest after it as they are shown (design probe #1026 round 2, issue #1481). Picture only: the times, the reach
/// and the tick of the damage are those of <see cref="Ghoul"/>. The arms are all the way up at <see cref="RaisedBy"/> of the wind-up, come
/// down in the rest of it and hit the floor in the tick the damage is dealt; then the rest is played from <see cref="GhoulRecoverTable"/>.
/// </summary>
public static class GhoulStrike
{
    /// <summary>The part of the wind-up after which the arms are all the way up: tick 25 of 30, from tick 26 on the blow comes down.</summary>
    public const float RaisedBy = 25f / 30f;

    // The blow speeds up on its way down.
    private const float Acceleration = 1.5f;

    /// <summary>The pose of <paramref name="ghoul"/> with the crawling of <paramref name="motion"/>, as its state is now.</summary>
    public static GhoulPosture Posture(Ghoul ghoul, GhoulMotion motion)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        if (ghoul.State == GhoulState.Recovering)
        {
            return GhoulPosture.Recovering(ghoul.RecoverProgress, ghoul.IsVariant);
        }

        return LeapOf(ghoul, motion) ?? WindingUp(ghoul.WindUpProgress, ghoul.IsVariant, motion);
    }

    // The leap of the stronger one (issue #1581), and its fall if that broke off in the air: countered, once the weapon has arrived.
    private static GhoulPosture? LeapOf(Ghoul ghoul, GhoulMotion motion) =>
        ghoul.State == GhoulState.Leaping || ghoul.AwaitsBlowInTheAir ? GhoulLeapPose.Posture(ghoul.Leap!, motion)
        : ghoul.Leap is { IsFalling: true } leap ? GhoulLeapPose.Falling(leap)
        : null;

    // Also the pose while it does not wind up at all (windUp 0).
    private static GhoulPosture WindingUp(float windUp, bool strong, GhoulMotion motion)
    {
        var pose = GhoulPosture.Of(motion with { WindUp = MathF.Min(1f, windUp / RaisedBy), Lunge = 0f });
        var blow = (windUp - RaisedBy) / (1f - RaisedBy);
        return blow <= 0f ? pose : GhoulPosture.Mix(pose, GhoulPosture.Recovering(0f, strong), MathF.Pow(blow, Acceleration));
    }
}
