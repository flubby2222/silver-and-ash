using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The rattle of the ghouls that announce a leap (issue #1581, <see cref="AnnouncementSounds"/>): the clock of the take-off. Faded out when the
/// leap breaks off or the ghoul dies before it, left to ring out when it takes off. No two ghouls announce a leap at the same player in the same
/// tick (<see cref="AttackTurns"/>), so each has a voice of its own.
/// </summary>
internal sealed class GhoulLeapSounds() : AnnouncementSounds(SoundKind.GhoulLeapAnnounced, FadeSeconds)
{
    /// <summary>Over so long a broken off sound fades: short enough to end at once, long enough not to click.</summary>
    public const float FadeSeconds = 0.08f;

    protected override (Step Step, int Enemy)? StepOf(GameEvent gameEvent) => gameEvent switch
    {
        GhoulLeapAnnounced announced => (Step.Begins, announced.GhoulId),
        GhoulLeapBrokenOff broken => (Step.BreaksOff, broken.GhoulId),
        GhoulDied died => (Step.BreaksOff, died.GhoulId),
        GhoulLeapt leapt => (Step.IsDone, leapt.GhoulId),
        _ => null,
    };
}
