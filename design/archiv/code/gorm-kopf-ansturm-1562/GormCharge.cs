using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Gorm's charge (issue #1241 part 2, the designer's sample #982 round 3): the warning (ready, sight, load), the run
/// with its landing sag and hop, and the end of it (the blow after a hit, the braking and skidding after a miss or a
/// crash, then winded, then back to rest). Every phase is laid over the state the world gives: the warning over the
/// wind-up (<c>chargeWindUp</c> in assets/balance.json), the run over the ticks since it began
/// (<see cref="Gorm.ChargeTicks"/>), the end over the rest time (<c>chargeRecoverTime</c>) - so the motion follows the
/// balance values and never decides how long anything lasts. A later charge has no warning: the run comes out of his
/// walk. Pure presentation: the figure's pose and how far it must move so the lowest boot stays on the floor.
/// </summary>
public static class GormCharge
{
    /// <summary>Ticks of one double step of the run (the sample: 34 at 16 m/s, 9.1 m of ground).</summary>
    public const int StrideTicks = 34;

    /// <summary>Ticks of one step (one foot lands every step).</summary>
    public const int StepTicks = StrideTicks / 2;

    /// <summary>Ticks over which the pose of the run takes over from the walk (or the load).</summary>
    public const int RampTicks = 12;

    // How the weights below add up, the designer's ticks of the warning: ready 22, sight 14, load 10, held 2 - spread
    // over the wind-up of the balance file (0.8 s = 48 ticks, the same).
    private const float ReadyWeight = 22f;
    private const float SightWeight = 14f;
    private const float LoadWeight = 10f;
    private const float HeldWeight = 2f;
    private const float WarningTotal = ReadyWeight + SightWeight + LoadWeight + HeldWeight;

    // The foot is down for the first ticks of every step, then he flies; the hips rise by Hop in flight.
    private const int ContactTicks = 3;
    private const float Hop = 0.11f;

    // The landing: the body sags (fast down in three ticks, slowly up over the other fourteen), the torso tilts a little
    // more forward, the arms and the club fall with it, the head follows late.
    private const int SagDownTicks = 3;
    private const float SagTorso = 4f;
    private const float SagKnee = 26f;
    private const float SagOtherKnee = 10f;
    private const float SagArm = 8f;
    private const float SagForearm = 10f;
    private const float SagHeadLate = 3f;

    // The end after a hit (designer's ticks, of 90) and after a miss or a crash (of 120): each key is where the pose is
    // reached; the first key is the pose at the end of the run.
    private const float HitTotal = 90f;
    private const float MissTotal = 120f;

    private enum Ease
    {
        Smooth,
        Out,
    }

    private sealed record Key(float At, ImmutableArray<GormJoint> Pose, Ease Ease = Ease.Smooth);

    // The designer's vectors: torso lift and turn, head, jaw, chain arm (lift, spread, forearm), club arm (lift, spread,
    // forearm), chain thigh and shin, club thigh and shin; the last number says how far the thighs are held in the
    // world (1) rather than in the turn of the torso (0).
    private static readonly ImmutableArray<GormJoint> Ready = Build(-42, 36, 34, -14, 40, 16, 55, -25, 12, 95, 30, -20, -20, -48, 0f);
    private static readonly ImmutableArray<GormJoint> Sight = Build(-24, 46, 21, -8, 24, 12, 59, -35, 32, 89, 42, -32, 4, -42, 1f);
    private static readonly ImmutableArray<GormJoint> Load = Build(-49, 47, 38, -8, 47, 10, 78, -34, 28, 110, 67, -62, -6, -64, 1f);
    private static readonly ImmutableArray<GormJoint> Tired = Build(-39, 9, 0, -36, 32, 21, 44, 0, 26, 74, 46, -46, 14, -38, 1f);
    private static readonly ImmutableArray<GormJoint> Impact = Build(-25, 52, 15, -26, 34, 8, 66, -41, 34, 98, 54, -46, -22, -55, 1f);
    private static readonly ImmutableArray<GormJoint> Brake = Build(-47, 16, 12, -30, 18, 51, 65, 2, 50, 73, 62, -42, -13, -52, 1f);
    // Issue #1253 (provisional, an estimate from the other poses - the animation designer redoes it if it is turned down):
    // the blow into the wall - torso thrown up and back, head snapped back, arms flung wide; then the rebound.
    private static readonly ImmutableArray<GormJoint> Slam = Build(-8, 10, -14, -34, 12, 38, 40, 14, 40, 50, 20, -30, 30, -28, 1f);
    private static readonly ImmutableArray<GormJoint> Recoil = Build(-30, -14, 8, -20, 6, 30, 48, 10, 36, 62, 30, -40, 40, -34, 1f);
    private static readonly ImmutableArray<GormJoint> Skid = Build(-17, -12, -12, -24, -12, 42, 37, 24, 46, 52, 17, -46, 56, -31, 1f);

    /// <summary>Whether the pose of <paramref name="motion"/> is this class's: the warning, the run, the rest after a run.</summary>
    public static bool Handles(GormMotion motion) => motion switch
    {
        { State: GormState.WindingUp, Attack: GormAttack.Charge } => true,
        { State: GormState.Charging } => true,
        { State: GormState.Recovering, Attack: GormAttack.Charge, ChargeEnding: not null } => true,
        _ => false,
    };

    /// <summary>
    /// The angle of every part (order of <see cref="GormPose.Parts"/>) for <paramref name="motion"/>, which
    /// <see cref="Handles"/> must say yes to; <paramref name="rest"/> is where the warning starts and the rest ends.
    /// </summary>
    public static void Joints(GormMotion motion, IReadOnlyDictionary<string, GormJoint> rest, Span<GormJoint> joints)
    {
        ArgumentNullException.ThrowIfNull(rest);
        var p = Math.Clamp(motion.Progress, 0f, 1f);
        var restPose = FromDictionary(rest);
        switch (motion.State)
        {
            case GormState.WindingUp:
                Warning(p, restPose, joints);
                break;
            case GormState.Charging:
                Run(motion, joints);
                break;
            default:
                End(motion, restPose, joints);
                break;
        }
    }

    /// <summary>
    /// How far the figure moves up (negative: down), metres, so the lowest point of his boots stays where it is at rest:
    /// crouched and in his stride the hips sink, in the flight of every step they rise. Zero when he does not charge.
    /// </summary>
    public static float FigureLift(Rig rig, GormMotion motion)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (!Handles(motion))
        {
            return 0f;
        }

        Span<GormJoint> joints = stackalloc GormJoint[GormPose.Parts.Count];
        Span<GormJoint> restJoints = stackalloc GormJoint[GormPose.Parts.Count];
        var rest = motion.Phase2 ? GormPose.Phase2Rest : GormPose.Rest;
        Joints(motion, rest, joints);
        FromDictionary(rest).CopyTo(restJoints);
        var fall = GormRoar.SoleHeight(rig, restJoints) - GormRoar.SoleHeight(rig, joints);
        if (motion.State != GormState.Charging)
        {
            return fall;
        }

        // The run takes over from where he came from: the load (crouched, hips low) or the walk (hips where they are).
        var weight = Smooth(RampWeight(motion.ChargeTicks));
        var fromLift = motion.ChargeWarned ? GormRoar.SoleHeight(rig, restJoints) - GormRoar.SoleHeight(rig, Load.AsSpan()) : 0f;
        Span<GormJoint> run = stackalloc GormJoint[GormPose.Parts.Count];
        Stride(Math.Max(0, motion.ChargeTicks), weight, run);
        var runLift = GormRoar.SoleHeight(rig, restJoints) - GormRoar.SoleHeight(rig, run) + HopAt(motion.ChargeTicks);
        return fromLift + ((runLift - fromLift) * weight);
    }

    /// <summary>Where in the step the foot is (0: it lands), for the tests and the sag.</summary>
    public static int StepTick(int chargeTicks) => Math.Max(0, chargeTicks) % StepTicks;

    /// <summary>How far the hips are up in the flight of this tick of the run, metres.</summary>
    public static float HopAt(int chargeTicks)
    {
        var tick = StepTick(chargeTicks);
        if (tick < ContactTicks)
        {
            return 0f;
        }

        var u = (tick - ContactTicks) / (float)(StepTicks - ContactTicks);
        return Hop * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.65f)), 1.3f);
    }

    /// <summary>How deep the body sags at this tick of the run (0..1): fast down in the landing, slowly up again.</summary>
    public static float SagAt(int chargeTicks)
    {
        var tick = StepTick(chargeTicks);
        if (tick < SagDownTicks)
        {
            return Smooth((tick + 1) / (float)SagDownTicks);
        }

        return 1f - Smooth((tick - SagDownTicks) / (float)(StepTicks - SagDownTicks));
    }

    // The warning: ready (quick, then braking), sight, load, held - from his rest, over the whole wind-up.
    private static void Warning(float p, ImmutableArray<GormJoint> rest, Span<GormJoint> joints)
    {
        var time = p * WarningTotal;
        ImmutableArray<Key> keys =
        [
            new(ReadyWeight, Ready, Ease.Out),
            new(ReadyWeight + SightWeight, Sight),
            new(ReadyWeight + SightWeight + LoadWeight, Load),
            new(WarningTotal, Load),
        ];
        Between(time, rest, keys, joints);
    }

    // The run: the pose of the stride from the tick he starts, taken over from the load (after a warning) or from the
    // walk (a charge without one) within RampTicks - so there is no jump in the tick the run begins.
    private static void Run(GormMotion motion, Span<GormJoint> joints)
    {
        var ticks = Math.Max(0, motion.ChargeTicks);
        var weight = Smooth(RampWeight(ticks));
        Span<GormJoint> from = stackalloc GormJoint[GormPose.Parts.Count];
        if (motion.ChargeWarned)
        {
            Load.AsSpan().CopyTo(from);
        }
        else
        {
            GormPose.Walking(motion with { State = GormState.Walking, Attack = null }, from);
        }

        Span<GormJoint> run = stackalloc GormJoint[GormPose.Parts.Count];
        Stride(ticks, weight, run);
        for (var i = 0; i < joints.Length; i++)
        {
            joints[i] = GormJoint.Blend(from[i], run[i], weight);
        }
    }

    // The end of the run: from the pose he ran in to the blow (after a hit) or to braking and skidding (after a miss or
    // a crash), then winded, then back to his rest - over the rest time of the balance file.
    private static void End(GormMotion motion, ImmutableArray<GormJoint> rest, Span<GormJoint> joints)
    {
        var p = Math.Clamp(motion.Progress, 0f, 1f);
        var last = new GormJoint[GormPose.Parts.Count];
        Stride(Math.Max(0, motion.ChargeTicks), 1f, last);
        var run = ImmutableArray.Create(last);
        if (motion.ChargeEnding == GormChargeEnding.Hit)
        {
            ImmutableArray<Key> keys =
            [
                new(9f, Impact), new(18f, Impact), new(33f, Tired), new(57f, Tired), new(HitTotal, rest),
            ];
            Between(p * HitTotal, run, keys, joints);
            return;
        }

        if (motion.ChargeEnding == GormChargeEnding.Crashed)
        {
            // Issue #1253: the wall stops him dead, he is thrown back, sags and comes to himself - not the skid of a miss.
            ImmutableArray<Key> crashed =
            [
                new(3f, Slam), new(10f, Slam), new(22f, Recoil), new(40f, Tired), new(84f, Tired), new(MissTotal, rest),
            ];
            Between(p * MissTotal, run, crashed, joints);
            return;
        }

        ImmutableArray<Key> missed =
        [
            new(15f, Brake), new(30f, Skid), new(45f, Tired), new(84f, Tired), new(MissTotal, rest),
        ];
        Between(p * MissTotal, run, missed, joints);
    }

    // The stride: the sample's run (a double step in StrideTicks), with the sag of the landing; `amount` (0..1) is how
    // much of the landing's sag he shows.
    private static void Stride(int ticks, float amount, Span<GormJoint> joints)
    {
        var a = 2f * MathF.PI * ticks / StrideTicks;
        var q = MathF.Cos(a);
        var s = MathF.Sin(a);
        var second = MathF.Cos(2f * a);
        var sag = SagAt(ticks) * amount;
        var late = SagAt(ticks - 2) * amount;
        var chainLands = StepTicks > 0 && (ticks % StrideTicks) < StepTicks;   // the chain side lands first, the club side after
        var chainKnee = chainLands ? SagKnee : SagOtherKnee;
        var clubKnee = chainLands ? SagOtherKnee : SagKnee;

        var look = Build(
            -37f - (4f * second) - (SagTorso * sag), 34f + (6f * q), 29f + (3f * second) - (SagHeadLate * late), -15f,
            32f - (9f * q) - (SagArm * sag * 0.75f), 13f, 72f + (6f * q) + (SagForearm * sag * 0.8f),
            -20f + (20f * q) - (SagArm * sag), 21f, 90f - (15f * q) + (SagForearm * sag),
            19f + (36f * q), -24f - (58f * MathF.Pow(MathF.Max(0f, -s), 2f)) - (chainKnee * sag),
            19f - (36f * q), -24f - (58f * MathF.Pow(MathF.Max(0f, s), 2f)) - (clubKnee * sag),
            1f);
        look.AsSpan().CopyTo(joints);
    }

    // The pose at `time` of a row of keys: from `from` to the first key, on to the next, ...
    private static void Between(float time, ImmutableArray<GormJoint> from, ImmutableArray<Key> keys, Span<GormJoint> joints)
    {
        var start = 0f;
        var before = from;
        for (var i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            if (time > key.At && i < keys.Length - 1)
            {
                start = key.At;
                before = key.Pose;
                continue;
            }

            var u = Math.Clamp((time - start) / MathF.Max(0.0001f, key.At - start), 0f, 1f);
            var eased = key.Ease == Ease.Out ? 1f - MathF.Pow(1f - u, 3f) : Smooth(u);
            for (var part = 0; part < joints.Length; part++)
            {
                joints[part] = GormJoint.Blend(before[part], key.Pose[part], eased);
            }

            return;
        }
    }

    private static float RampWeight(int ticks) => Math.Clamp(ticks / (float)RampTicks, 0f, 1f);

    private static float Smooth(float u) => u * u * (3f - (2f * u));

    private static ImmutableArray<GormJoint> FromDictionary(IReadOnlyDictionary<string, GormJoint> pose)
    {
        var joints = new GormJoint[GormPose.Parts.Count];
        for (var i = 0; i < joints.Length; i++)
        {
            joints[i] = pose.GetValueOrDefault(GormPose.Parts[i].Name);
        }

        return ImmutableArray.Create(joints);
    }

    // The designer's vector as the angles of the parts. The thighs of the vector are meant as the thighs of the world
    // (the legs run straight ahead whatever the torso does); the torso turns, so they are turned back by what the
    // torso does to them - for `held` between 0 (as in the torso's frame) and 1 (all the way).
    private static ImmutableArray<GormJoint> Build(
        float torso, float twist, float head, float jaw,
        float chainArm, float chainSpread, float chainForearm, float clubArm, float clubSpread, float clubForearm,
        float chainThigh, float chainShin, float clubThigh, float clubShin, float held)
    {
        var joints = new GormJoint[GormPose.Parts.Count];
        var torsoJoint = new GormJoint(torso, 0f, twist);
        joints[GormPose.IndexOf(GormPose.Torso)] = torsoJoint;
        joints[GormPose.IndexOf(GormPose.Head)] = new(head, 0f, -twist + 4f);
        joints[GormPose.IndexOf(GormPose.Jaw)] = new(jaw);
        joints[GormPose.IndexOf(GormPose.ChainUpperArm)] = new(chainArm, chainSpread);
        joints[GormPose.IndexOf(GormPose.ChainForearm)] = new(chainForearm);
        joints[GormPose.IndexOf(GormPose.ClubUpperArm)] = new(clubArm, clubSpread);
        joints[GormPose.IndexOf(GormPose.ClubForearm)] = new(clubForearm);
        joints[GormPose.IndexOf(GormPose.ThighChainSide)] = GormJoint.Blend(new(chainThigh, ChainThighSpread), Held(chainThigh, ChainThighSpread, -1f, torsoJoint), held);
        joints[GormPose.IndexOf(GormPose.ShinChainSide)] = new(chainShin);
        joints[GormPose.IndexOf(GormPose.ThighClubSide)] = GormJoint.Blend(new(clubThigh, ClubThighSpread), Held(clubThigh, ClubThighSpread, 1f, torsoJoint), held);
        joints[GormPose.IndexOf(GormPose.ShinClubSide)] = new(clubShin);
        return ImmutableArray.Create(joints);
    }

    // The sample spreads the chain thigh 8 degrees and the club thigh 10 outwards.
    private const float ChainThighSpread = 8f;
    private const float ClubThighSpread = 10f;

    /// <summary>
    /// The turn of a thigh (lift, spread, turn) that puts it where <paramref name="lift"/> and <paramref name="spread"/>
    /// would put it in the world - whatever the torso <paramref name="torso"/> does to the leg it hangs from.
    /// </summary>
    public static GormJoint Held(float lift, float spread, float side, GormJoint torso)
    {
        var world = Rig.Lift(lift) * Matrix4x4.CreateRotationZ(Radians(spread * side));
        var parent = Rig.Lift(torso.Lift) * Matrix4x4.CreateRotationZ(Radians(torso.Spread)) * Matrix4x4.CreateRotationY(Radians(torso.Turn));
        Matrix4x4.Invert(parent, out var inverse);
        var local = world * inverse;
        var spreadAngle = MathF.Asin(Math.Clamp(local.M12, -1f, 1f));
        var liftAngle = MathF.Atan2(-local.M32, local.M22);
        var turnAngle = MathF.Atan2(-local.M13, local.M11);
        return new(-Degrees(liftAngle), Degrees(spreadAngle) * side, Degrees(turnAngle));
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    private static float Degrees(float radians) => radians * 180f / MathF.PI;
}
