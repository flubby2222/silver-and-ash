using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What only hangs on the crossbow skeleton (issue #334): apron, cloth flaps, quiver, shoulder piece and the jaw swing after
/// the body like pendulums. The cloth also gives way to the thighs, so no bone sticks through it.
/// </summary>
internal sealed class SkeletonDangling
{
    // A pendulum: the part, the one it hangs on, swings per second, damping, degrees for a jerk of a metre per tick and
    // tick (forward, sideways), the widest it swings.
    private sealed record Pendulum(int Part, int Bearer, float Frequency, float Damping, float Forward, float Sideways, float Widest);

    // A little calmer than in the accepted film: the joint of the chest lies lower in the model of issue #1537 and swings wider.
    private static readonly Pendulum[] Pendulums =
    [
        new(CrossbowSkeletonBones.Apron, CrossbowSkeletonBones.Hips, 2.2f, 0.26f, 400f, 0f, 32f),
        new(CrossbowSkeletonBones.FlapRight, CrossbowSkeletonBones.Hips, 2.6f, 0.22f, 460f, 340f, 34f),
        new(CrossbowSkeletonBones.FlapLeft, CrossbowSkeletonBones.Hips, 2.3f, 0.22f, 460f, 340f, 34f),
        new(CrossbowSkeletonBones.Quiver, CrossbowSkeletonBones.Chest, 3.2f, 0.22f, 130f, 160f, 14f),
        new(CrossbowSkeletonBones.ShoulderPiece, CrossbowSkeletonBones.Chest, 4f, 0.18f, 0f, 140f, 16f),
    ];

    private const float HardestJerk = 0.025f;

    private readonly State[] _states = [.. Pendulums.Select(_ => new State())];
    private readonly State _jaw = new();
    private float _apron;
    private float _flapRight;
    private float _flapLeft;

    private sealed class State
    {
        public Vector3 Before;
        public Vector3 BeforeThat;
        public int Known;
        public float Forward;
        public float ForwardSpeed;
        public float Sideways;
        public float SidewaysSpeed;
    }

    /// <summary>Hangs the parts on <paramref name="bones"/> (in the figure's space), one tick on. The figure stands at <paramref name="place"/>, turned by <paramref name="turn"/>.</summary>
    public void Hang(Span<BonePlacement> bones, Quaternion turn, Vector3 place)
    {
        for (var i = 0; i < Pendulums.Length; i++)
        {
            var hangs = Pendulums[i];
            var bearer = bones[hangs.Bearer];
            var joint = bones[hangs.Part].Place;
            Swing(_states[i], hangs, Jerk(_states[i], joint, turn, place), joint.X > 0f ? 1f : -1f);
            var angles = new Vector2(_states[i].Forward, _states[i].Sideways);
            bones[hangs.Part] = new BonePlacement(
                bearer.Turn * CrossbowSkeletonBones.Turned(new Vector3(angles.X, 0f, angles.Y)), joint);
        }

        GiveWay(bones);
        Chatter(bones, turn, place);
    }

    private static Vector3 Jerk(State state, Vector3 joint, Quaternion turn, Vector3 place)
    {
        var now = Vector3.Transform(joint, turn) + place;
        var jerk = state.Known >= 2 ? now - (2f * state.Before) + state.BeforeThat : Vector3.Zero;
        (state.BeforeThat, state.Before, state.Known) = (state.Before, now, state.Known + 1);
        jerk = Vector3.Clamp(jerk, new Vector3(-HardestJerk), new Vector3(HardestJerk));
        return Vector3.Transform(jerk, Quaternion.Conjugate(turn));
    }

    private static void Swing(State state, Pendulum pendulum, Vector3 jerk, float side)
    {
        var quick = 2f * MathF.PI * pendulum.Frequency / 60f;
        state.ForwardSpeed += (quick * quick * ((pendulum.Forward * jerk.Z) - state.Forward)) - (2f * pendulum.Damping * quick * state.ForwardSpeed);
        state.Forward = Math.Clamp(state.Forward + state.ForwardSpeed, -pendulum.Widest, pendulum.Widest);
        var pull = (-pendulum.Sideways * jerk.X) - (0.5f * pendulum.Sideways * jerk.Y * side);
        state.SidewaysSpeed += (quick * quick * (pull - state.Sideways)) - (2f * pendulum.Damping * quick * state.SidewaysSpeed);
        state.Sideways = Math.Clamp(state.Sideways + state.SidewaysSpeed, -pendulum.Widest, pendulum.Widest);
    }

    private void GiveWay(Span<BonePlacement> bones)
    {
        _apron = Follow(_apron, MathF.Max(ClothRoom.Apron(bones), -_states[0].Forward));
        _flapRight = Follow(_flapRight, MathF.Max(ClothRoom.Flap(bones, left: false), -_states[1].Sideways));
        _flapLeft = Follow(_flapLeft, MathF.Max(ClothRoom.Flap(bones, left: true), _states[2].Sideways));
        var hips = bones[CrossbowSkeletonBones.Hips].Turn;
        bones[CrossbowSkeletonBones.Apron] = bones[CrossbowSkeletonBones.Apron] with { Turn = hips * CrossbowSkeletonBones.Turned(new Vector3(-_apron, 0f, 0f)) };
        bones[CrossbowSkeletonBones.FlapRight] = bones[CrossbowSkeletonBones.FlapRight] with { Turn = hips * CrossbowSkeletonBones.Turned(new Vector3(_states[1].Forward, 0f, -_flapRight)) };
        bones[CrossbowSkeletonBones.FlapLeft] = bones[CrossbowSkeletonBones.FlapLeft] with { Turn = hips * CrossbowSkeletonBones.Turned(new Vector3(_states[2].Forward, 0f, _flapLeft)) };
    }

    // Out of the way at once, back only gently (and never into the bones: `goal` is the least that clears them).
    private static float Follow(float now, float goal) => goal > now ? goal : now + MathF.Max(goal - now, -5f);

    // The jaw clacks when the head is stopped hard.
    private void Chatter(Span<BonePlacement> bones, Quaternion turn, Vector3 place)
    {
        var jerk = Jerk(_jaw, bones[CrossbowSkeletonBones.Jaw].Place, turn, place).Length();
        const float Quick = 2f * MathF.PI * 6f / 60f;
        _jaw.ForwardSpeed += (Quick * Quick * (MathF.Min(jerk * 1200f, 20f) - _jaw.Forward)) - (2f * 0.22f * Quick * _jaw.ForwardSpeed);
        _jaw.Forward = Math.Clamp(_jaw.Forward + _jaw.ForwardSpeed, 0f, 20f);
        bones[CrossbowSkeletonBones.Jaw] = bones[CrossbowSkeletonBones.Jaw] with
        {
            Turn = bones[CrossbowSkeletonBones.Jaw].Turn * CrossbowSkeletonBones.Turned(new Vector3(_jaw.Forward, 0f, 0f)),
        };
    }
}
