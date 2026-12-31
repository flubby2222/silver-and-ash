using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The ember in the wound of a warden (issue #1802): it breathes with the time of the frames and goes out when he is seen to die.</summary>
public sealed partial class CryptWardenReactions
{
    private float _woundSeconds;

    /// <summary>How brightly the wound of <paramref name="warden"/> glows in this frame (<see cref="CryptWardenWoundLook.Light"/>).</summary>
    public float WoundLightOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return CryptWardenWoundLook.Light(_woundSeconds, warden.Id, SinceDeath(warden.Id));
    }

    // One whole breath after the other, so the number stays small in a long run.
    private void PassWounds(HitStop hold) => _woundSeconds = (_woundSeconds + hold.FrameSeconds) % CryptWardenWoundLook.PulseSeconds;
}
