using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The sounds of crypt wardens that call ghouls (issue #1567, <see cref="AnnouncementSounds"/>): faded out when the call
/// breaks off (stun, counter, no one left to go after) or the warden dies during it, left to ring out when the ghouls rise.
/// </summary>
internal sealed class CryptWardenCalling() : AnnouncementSounds(SoundKind.CryptWardenSummonWindUp, FadeSeconds)
{
    /// <summary>Over so long the choir of a broken off call fades (listening test of issue #1567, version D1).</summary>
    public const float FadeSeconds = 0.25f;

    protected override (Step Step, int Enemy)? StepOf(GameEvent gameEvent) => gameEvent switch
    {
        CryptWardenSummonWindUp windUp => (Step.Begins, windUp.WardenId),
        CryptWardenSummonBroken broken => (Step.BreaksOff, broken.WardenId),
        CryptWardenDied died => (Step.BreaksOff, died.WardenId),
        CryptWardenSummoned summoned => (Step.IsDone, summoned.WardenId),
        _ => null,
    };
}
