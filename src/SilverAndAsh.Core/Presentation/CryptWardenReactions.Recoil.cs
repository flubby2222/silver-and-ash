using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hit reactions of the crypt wardens in one picture (issue #1686): one <see cref="WardenBearing"/> per warden, run by the
/// frames and the hit-stop of this picture. His fall blends out of the pose he died in.
/// </summary>
public sealed partial class CryptWardenReactions
{
    /// <inheritdoc cref="WardenBearing.HeavyStrength"/>
    public const float HeavyStrength = WardenBearing.HeavyStrength;

    /// <inheritdoc cref="WardenBearing.ArmourShare"/>
    public const float ArmourShare = WardenBearing.ArmourShare;

    /// <inheritdoc cref="WardenBearing.SwingOverTicks"/>
    public const float SwingOverTicks = WardenBearing.SwingOverTicks;

    private readonly Dictionary<int, WardenBearing> _bearings = [];

    /// <summary>
    /// A player standing at <paramref name="attacker"/> has hit an enemy (any enemy: ids that are no warden's are never asked
    /// for). <paramref name="leadSeconds"/>: see <see cref="HitRecoils.LeadSeconds"/>.
    /// </summary>
    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds)
    {
        ArgumentNullException.ThrowIfNull(hit);
        BearingOf(hit.TargetId).OnHit(hit.TargetId, hit.Weapon, hit.Charge, attacker, leadSeconds);
    }

    /// <summary>
    /// The pose of <paramref name="warden"/> in this frame. Call once per frame for every warden that is out, drawn or not,
    /// after <see cref="Update"/>.
    /// </summary>
    public WardenRecoil RecoilOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return BearingOf(warden.Id).RecoilOf(warden, _hold?.SecondsFor(warden.Id) ?? 0f);
    }

    private WardenBearing BearingOf(int id)
    {
        if (!_bearings.TryGetValue(id, out var bearing))
        {
            _bearings[id] = bearing = new WardenBearing();
        }

        return bearing;
    }
}
