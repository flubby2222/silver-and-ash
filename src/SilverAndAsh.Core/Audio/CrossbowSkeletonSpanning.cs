using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The sounds of spanning crossbow skeletons that play (issue #1559, <see cref="AnnouncementSounds"/>): faded out when it
/// breaks off (a player too near, stun, counter) or dies, left to ring out when it shoots.
/// </summary>
internal sealed class CrossbowSkeletonSpanning() : AnnouncementSounds(SoundKind.CrossbowSkeletonWindUp, FadeSeconds)
{
    /// <summary>Over so long a broken off sound fades: short enough to end at once, long enough not to click.</summary>
    public const float FadeSeconds = 0.08f;

    protected override (Step Step, int Enemy)? StepOf(GameEvent gameEvent) => gameEvent switch
    {
        CrossbowSkeletonWindUp windUp => (Step.Begins, windUp.SkeletonId),
        CrossbowSkeletonBrokeOff broke => (Step.BreaksOff, broke.SkeletonId),
        CrossbowSkeletonDied died => (Step.BreaksOff, died.SkeletonId),
        CrossbowSkeletonShot shot => (Step.IsDone, shot.SkeletonId),
        _ => null,
    };
}
