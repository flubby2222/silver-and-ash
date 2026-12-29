using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The pose of Gorm over time (issue #1513). A pose needs more than the world says of this one tick: how long he has been
/// in his state (slamming and throwing have no progress), whether his rest follows the stuck club, how long the hook flew,
/// and - when the roar or his death throws him out of a blow - where he was thrown out of, so that he does not jump.
/// <see cref="Tick"/> is called once per tick of the world; <see cref="Turns"/> gives the turns of the parts.
/// </summary>
public sealed class GormAnimator
{
    /// <summary>Ticks over which he comes out of a hammer, swing or throw the roar or his death broke off.</summary>
    public const int FadeTicks = GormHeadTrack.FadeTicks;

    private GormState _state = GormState.Walking;
    private int _ticksInState;
    private int _throwTicks;
    private bool _fromStuck;
    private GormMotion? _last;       // the motion of the latest tick
    private GormMotion? _fadeFrom;   // the pose he was thrown out of
    private GormMotion? _fadeInto;   // the first pose he headed for then
    private int _fadeTick;

    /// <summary>The motion of him as a corpse: the fall is the view's, his limbs are at rest.</summary>
    public static GormMotion Dead(GormMotion motion) =>
        motion with { State = GormState.Recovering, Attack = null, SwingAngle = null, Stride = 0f };

    /// <summary>One tick of the world has passed: <paramref name="gorm"/> as it is now.</summary>
    public void Tick(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        if (gorm.State != _state)
        {
            _fromStuck = gorm.State == GormState.Recovering && _state == GormState.Stuck;
            _throwTicks = _state == GormState.Throwing ? _ticksInState : 0;
            _state = gorm.State;
            _ticksInState = 0;
        }
        else
        {
            _ticksInState++;
        }

        var motion = GormMotion.Of(gorm, 0f, 0f);
        motion = Timed(gorm.IsDead ? Dead(motion) : motion);
        if (_last is { } last && GormStrikes.Handles(last) && !GormStrikes.Handles(motion) && (gorm.IsDead || motion.State == GormState.Roaring))
        {
            _fadeFrom = last;
            _fadeInto = motion;
            _fadeTick = 0;
        }
        else if (_fadeFrom is not null && ++_fadeTick >= FadeTicks)
        {
            _fadeFrom = null;
        }

        _last = motion;
    }

    /// <summary>
    /// <paramref name="motion"/> (of the Gorm last ticked) with what only the ticks before it know: the time spent in the
    /// state, the stuck club before the rest, the flight of the hook.
    /// </summary>
    public GormMotion Timed(GormMotion motion) => motion with
    {
        Since = _ticksInState * SimulationClock.SecondsPerTick,
        FromStuck = _fromStuck,
        ThrowSeconds = _throwTicks > 0 ? _throwTicks * SimulationClock.SecondsPerTick : null,
    };

    /// <summary>
    /// The turns of all parts (order of <see cref="GormPose.Parts"/>) for <paramref name="motion"/> (see
    /// <see cref="Timed"/>), and how far the whole figure moves up (metres) so that his boots stay on the floor.
    /// </summary>
    public float Turns(Rig rig, GormMotion motion, Span<Matrix4x4> turns)
    {
        var lift = Posed(rig, motion, turns);
        if (_fadeFrom is not { } from || _fadeInto is not { } into)
        {
            return lift;
        }

        Span<Matrix4x4> old = stackalloc Matrix4x4[GormPose.Parts.Count];
        var oldLift = Posed(rig, from, old);
        Span<Matrix4x4> first = stackalloc Matrix4x4[GormPose.Parts.Count];
        Posed(rig, into, first);
        var u = (_fadeTick + 1) / (float)(FadeTicks + 1);
        var amount = u * u * (3f - (2f * u));
        for (var i = 0; i < turns.Length; i++)
        {
            turns[i] = Between(old[i], first[i], turns[i], amount);
        }

        return oldLift + ((lift - oldLift) * amount);
    }

    // The pose of one motion alone: hammer, swing and throw have their own, everything else is GormPose's.
    private static float Posed(Rig rig, GormMotion motion, Span<Matrix4x4> turns)
    {
        if (GormStrikes.Handles(motion))
        {
            GormStrikes.Turns(rig, motion, turns);
            return 0f;
        }

        Span<GormJoint> joints = stackalloc GormJoint[GormPose.Parts.Count];
        GormPose.Joints(motion, joints);
        GormPose.Turns(joints, turns);
        return GormPose.FigureLift(rig, motion);
    }

    // A turn part of the way to another, its place in a straight line (also used by GormDeathPlay). The rotation goes the way round that was the
    // shortest when the blow broke off (towards `first`): the pose he heads for moves on, and the shortest arc to it can
    // change sides, which would throw an arm across in one tick.
    internal static Matrix4x4 Between(Matrix4x4 from, Matrix4x4 first, Matrix4x4 to, float amount)
    {
        var start = Quaternion.CreateFromRotationMatrix(from);
        var heading = Near(Quaternion.CreateFromRotationMatrix(first), start);
        var end = Near(Quaternion.CreateFromRotationMatrix(to), heading);
        var result = Matrix4x4.CreateFromQuaternion(Arc(start, end, amount));
        result.Translation = Vector3.Lerp(from.Translation, to.Translation, amount);
        return result;
    }

    // Of the two quaternions of one rotation the one nearer to `other`.
    private static Quaternion Near(Quaternion turn, Quaternion other) => Quaternion.Dot(turn, other) < 0f ? -turn : turn;

    // Quaternion.Slerp without its choice of the shorter way.
    private static Quaternion Arc(Quaternion from, Quaternion to, float amount)
    {
        var angle = MathF.Acos(Math.Clamp(Quaternion.Dot(from, to), -1f, 1f));
        var sine = MathF.Sin(angle);
        var (near, far) = sine < 0.001f
            ? (1f - amount, amount)
            : (MathF.Sin((1f - amount) * angle) / sine, MathF.Sin(amount * angle) / sine);
        return Quaternion.Normalize((from * near) + (to * far));
    }
}
