using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How one long weapon kicks when it is fired (issue #878, the approved recoil of the probe of issue #839, round 4): the
/// hand is pushed back by <paramref name="Shift"/> and the muzzle lifted by <paramref name="LiftDegrees"/> at full amount;
/// the amount runs from 1 at the shot to 0 after <paramref name="Ticks"/> ticks as (1 - u)^2 * (1 - <paramref name="Settle"/> * u),
/// u being the share of the time gone. With a <paramref name="Settle"/> above 0 the weapon swings a little past its place
/// before it rests (the blunderbuss), with 0 it only eases back (the rifle).
/// </summary>
/// <param name="Ticks">How long the kick lasts, in ticks of 1/60 s.</param>
/// <param name="Settle">How far the curve swings past rest (0: not at all).</param>
/// <param name="Shift">The hand's move at full amount (camera space, metres, before <see cref="WeaponPose.ShrinkTowardsEye"/>).</param>
/// <param name="LiftDegrees">The extra lift of the muzzle at full amount.</param>
public sealed record LongWeaponKick(int Ticks, float Settle, Vector3 Shift, float LiftDegrees)
{
    /// <summary>
    /// The amount of the kick <paramref name="ticksSinceShot"/> ticks after the shot: 1 at the shot, 0 from <see cref="Ticks"/>
    /// on (and before the shot); between, with a settling kick, a little below 0 for a while.
    /// </summary>
    public float Amount(float ticksSinceShot)
    {
        if (ticksSinceShot < 0f || ticksSinceShot >= Ticks)
        {
            return 0f;
        }

        var u = ticksSinceShot / Ticks;
        return (1f - u) * (1f - u) * (1f - (Settle * u));
    }
}

/// <summary>
/// The time of one kick of a long weapon for the picture, in the real time of the frames (like <see cref="MuzzleBlastClock"/>):
/// the frame that fires does not advance it, so the full kick is always seen at least once, however short the frames are,
/// and the smoke set at the muzzle of that frame sits where the kick has put it.
/// </summary>
public sealed class LongWeaponRecoilClock
{
    private WeaponKind _kind;
    private float _seconds;
    private bool _fresh;
    private bool _active;

    /// <summary>A shot of <paramref name="kind"/>: the kick starts over from its full amount (a weapon without a kick of this kind changes nothing).</summary>
    public void Fire(WeaponKind kind)
    {
        if (LongWeaponPose.Hold(kind) is null)
        {
            return;
        }

        _kind = kind;
        _seconds = 0f;
        _fresh = true;
        _active = true;
    }

    /// <summary>Lets <paramref name="frameSeconds"/> pass.</summary>
    public void Step(float frameSeconds)
    {
        if (!_active)
        {
            return;
        }

        if (_fresh)
        {
            _fresh = false;
            return;
        }

        _seconds += frameSeconds;
        if (_seconds * SimulationClock.TicksPerSecond >= LongWeaponPose.Hold(_kind)!.Kick.Ticks)
        {
            _active = false;
        }
    }

    /// <summary>The amount of the kick now for the weapon <paramref name="inHand"/>: 0 when no kick runs or another weapon was fired.</summary>
    public float Amount(WeaponKind inHand) =>
        _active && inHand == _kind ? LongWeaponPose.Hold(_kind)!.Kick.Amount(_seconds * SimulationClock.TicksPerSecond) : 0f;
}
