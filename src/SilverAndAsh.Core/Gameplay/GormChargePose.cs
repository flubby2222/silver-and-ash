using System.Collections.Immutable;
using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How Gorm's body moves through his charge (issue #1241 part 2, the designer's sample #982 round 3), and where that puts
/// his head (issue #1562). The one source of both: the rules take the head from here (<see cref="Gorm.ShotBodies"/>), the
/// picture draws the same poses (<c>GormCharge</c>) - change a pose, and the head zone goes with it.
/// The warning (ready, sight, load), the run with its landing sag and hop, and the end of it (the blow after a hit, the
/// braking and skidding after a miss, the rebound after a crash, then winded, then back to rest). Every phase is laid over
/// the state the world gives: the warning over the wind-up (<c>chargeWindUp</c> in assets/balance.json), the run over the
/// ticks since it began (<see cref="Gorm.ChargeTicks"/>), the end over the rest time (<c>chargeRecoverTime</c>) - so the
/// motion follows the balance values and never decides how long anything lasts. A later charge has no warning: the run
/// comes out of his walk.
/// </summary>
internal static class GormChargePose
{
    /// <summary>
    /// The moment asked for. <paramref name="Progress"/>: how far the warning or the rest has come (0..1);
    /// <paramref name="Ticks"/>: ticks since the run began; <paramref name="Warned"/>: whether it followed a warning;
    /// <paramref name="Ending"/>: how it ended (null before).
    /// </summary>
    internal readonly record struct Moment(
        GormState State, float Progress, bool Phase2, int Ticks, bool Warned, GormChargeEnding? Ending)
    {
        /// <summary>Where the warning starts and the rest after the run ends.</summary>
        public GormBody Rest => Phase2 ? GormBody.Phase2Rest : GormBody.Rest;
    }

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

    // Where a pose is reached; null: his rest.
    private readonly record struct Key(float At, GormBody? Pose, Ease Ease = Ease.Smooth);

    // The designer's vectors: torso lift and turn, head, jaw, chain arm (lift, spread, forearm), club arm (lift, spread,
    // forearm), chain thigh and shin, club thigh and shin; the last number says how far the thighs are held in the
    // world (1) rather than in the turn of the torso (0).
    private static readonly GormBody Ready = Build(-42, 36, 34, -14, 40, 16, 55, -25, 12, 95, 30, -20, -20, -48, 0f);
    private static readonly GormBody Sight = Build(-24, 46, 21, -8, 24, 12, 59, -35, 32, 89, 42, -32, 4, -42, 1f);
    private static readonly GormBody Load = Build(-49, 47, 38, -8, 47, 10, 78, -34, 28, 110, 67, -62, -6, -64, 1f);
    private static readonly GormBody Tired = Build(-39, 9, 0, -36, 32, 21, 44, 0, 26, 74, 46, -46, 14, -38, 1f);
    private static readonly GormBody Impact = Build(-25, 52, 15, -26, 34, 8, 66, -41, 34, 98, 54, -46, -22, -55, 1f);
    private static readonly GormBody Brake = Build(-47, 16, 12, -30, 18, 51, 65, 2, 50, 73, 62, -42, -13, -52, 1f);
    // Issue #1253 (provisional, an estimate from the other poses - the animation designer redoes it if it is turned down):
    // the blow into the wall - torso thrown up and back, head snapped back, arms flung wide; then the rebound.
    private static readonly GormBody Slam = Build(-8, 10, -14, -34, 12, 38, 40, 14, 40, 50, 20, -30, 30, -28, 1f);
    private static readonly GormBody Recoil = Build(-30, -14, 8, -20, 6, 30, 48, 10, 36, 62, 30, -40, 40, -34, 1f);
    private static readonly GormBody Skid = Build(-17, -12, -12, -24, -12, 42, 37, 24, 46, 52, 17, -46, 56, -31, 1f);

    // The warning: ready (quick, then braking), sight, load, held - from his rest, over the whole wind-up.
    private static readonly ImmutableArray<Key> Warning =
    [
        new(ReadyWeight, Ready, Ease.Out),
        new(ReadyWeight + SightWeight, Sight),
        new(ReadyWeight + SightWeight + LoadWeight, Load),
        new(WarningTotal, Load),
    ];

    // The end of the run, from the pose he ran in: to the blow after a hit ...
    private static readonly ImmutableArray<Key> AfterHit =
    [
        new(9f, Impact), new(18f, Impact), new(33f, Tired), new(57f, Tired), new(HitTotal, null),
    ];

    // ... issue #1253: the wall stops him dead, he is thrown back, sags and comes to himself - not the skid of a miss ...
    private static readonly ImmutableArray<Key> AfterCrash =
    [
        new(3f, Slam), new(10f, Slam), new(22f, Recoil), new(40f, Tired), new(84f, Tired), new(MissTotal, null),
    ];

    // ... or braking and skidding after a miss; then winded, then back to his rest.
    private static readonly ImmutableArray<Key> AfterMiss =
    [
        new(15f, Brake), new(30f, Skid), new(45f, Tired), new(84f, Tired), new(MissTotal, null),
    ];

    /// <summary>Whether he is in his charge: the warning, the run, the rest after a run.</summary>
    public static bool Handles(GormAttack? attack, GormState state, GormChargeEnding? ending) => (attack, state) switch
    {
        (_, GormState.Charging) => true,
        (GormAttack.Charge, GormState.WindingUp) => true,
        (GormAttack.Charge, GormState.Recovering) => ending is not null,
        _ => false,
    };

    /// <summary>
    /// His body at <paramref name="moment"/>. A run without a warning comes out of <paramref name="walking"/>, the pose of
    /// his walk with its stride - his rest if none is given (the stride moves arms and legs only, neither head nor hips).
    /// </summary>
    public static GormBody At(Moment moment, GormBody? walking = null) => moment.State switch
    {
        GormState.WindingUp => Between(Progress(moment) * WarningTotal, moment.Rest, Warning, moment.Rest),
        GormState.Charging => Run(moment, walking ?? moment.Rest),
        _ => End(moment),
    };

    /// <summary>
    /// How far his hips move up (negative: down), metres, so the lowest point of his boots stays where it is at rest:
    /// crouched and in his stride they sink, in the flight of every step they rise.
    /// </summary>
    public static float HipLift(Moment moment, GormSkeleton skeleton)
    {
        var rest = skeleton.SoleHeight(moment.Rest);
        if (moment.State != GormState.Charging)
        {
            return rest - skeleton.SoleHeight(At(moment));
        }

        // The run takes over from where he came from: the load (crouched, hips low) or the walk (hips where they are).
        var weight = Smooth(RampWeight(moment.Ticks));
        var fromLift = moment.Warned ? rest - skeleton.SoleHeight(Load) : 0f;
        var runLift = rest - skeleton.SoleHeight(Stride(Math.Max(0, moment.Ticks), weight)) + HopAt(moment.Ticks);
        return fromLift + ((runLift - fromLift) * weight);
    }

    /// <summary>The middle of his head from the middle of his feet (X towards his club side, Y up, Z in front).</summary>
    public static Vector3 HeadAt(Moment moment) =>
        GormSkeleton.Standard.HeadIn(At(moment)) + new Vector3(0f, HipLift(moment, GormSkeleton.Standard), 0f);

    // Where in the step the foot is (0: it lands).
    private static int StepTick(int chargeTicks) => Math.Max(0, chargeTicks) % StepTicks;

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

    // The run: the pose of the stride from the tick he starts, taken over from the load (after a warning) or from the
    // walk (a charge without one) within RampTicks - so there is no jump in the tick the run begins.
    private static GormBody Run(Moment moment, GormBody walking)
    {
        var ticks = Math.Max(0, moment.Ticks);
        var weight = Smooth(RampWeight(ticks));
        return GormBody.Blend(moment.Warned ? Load : walking, Stride(ticks, weight), weight);
    }

    private static GormBody End(Moment moment)
    {
        var run = Stride(Math.Max(0, moment.Ticks), 1f);
        return moment.Ending switch
        {
            GormChargeEnding.Hit => Between(Progress(moment) * HitTotal, run, AfterHit, moment.Rest),
            GormChargeEnding.Crashed => Between(Progress(moment) * MissTotal, run, AfterCrash, moment.Rest),
            _ => Between(Progress(moment) * MissTotal, run, AfterMiss, moment.Rest),
        };
    }

    // The stride: the sample's run (a double step in StrideTicks), with the sag of the landing; `amount` (0..1) is how
    // much of the landing's sag he shows.
    private static GormBody Stride(int ticks, float amount)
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

        return Build(
            -37f - (4f * second) - (SagTorso * sag), 34f + (6f * q), 29f + (3f * second) - (SagHeadLate * late), -15f,
            32f - (9f * q) - (SagArm * sag * 0.75f), 13f, 72f + (6f * q) + (SagForearm * sag * 0.8f),
            -20f + (20f * q) - (SagArm * sag), 21f, 90f - (15f * q) + (SagForearm * sag),
            19f + (36f * q), -24f - (58f * MathF.Pow(MathF.Max(0f, -s), 2f)) - (chainKnee * sag),
            19f - (36f * q), -24f - (58f * MathF.Pow(MathF.Max(0f, s), 2f)) - (clubKnee * sag),
            1f);
    }

    // The pose at `time` of a row of keys: from `from` to the first key, on to the next, ...
    private static GormBody Between(float time, GormBody from, ImmutableArray<Key> keys, GormBody rest)
    {
        var start = 0f;
        var before = from;
        var next = 0;
        while (next < keys.Length - 1 && time > keys[next].At)
        {
            start = keys[next].At;
            before = keys[next].Pose ?? rest;
            next++;
        }

        return Towards(keys[next], time, start, before, rest);
    }

    private static GormBody Towards(Key key, float time, float start, GormBody before, GormBody rest)
    {
        var u = Math.Clamp((time - start) / MathF.Max(0.0001f, key.At - start), 0f, 1f);
        return GormBody.Blend(before, key.Pose ?? rest, key.Ease == Ease.Out ? 1f - MathF.Pow(1f - u, 3f) : Smooth(u));
    }

    private static float Progress(Moment moment) => Math.Clamp(moment.Progress, 0f, 1f);

    private static float RampWeight(int ticks) => Math.Clamp(ticks / (float)RampTicks, 0f, 1f);

    private static float Smooth(float u) => u * u * (3f - (2f * u));

    // The designer's vector as the angles of the parts. The thighs of the vector are meant as the thighs of the world
    // (the legs run straight ahead whatever the torso does); the torso turns, so they are turned back by what the
    // torso does to them - for `held` between 0 (as in the torso's frame) and 1 (all the way).
    private static GormBody Build(
        float torso, float twist, float head, float jaw,
        float chainArm, float chainSpread, float chainForearm, float clubArm, float clubSpread, float clubForearm,
        float chainThigh, float chainShin, float clubThigh, float clubShin, float held)
    {
        var torsoJoint = new GormJoint(torso, 0f, twist);
        return new(
            torsoJoint, new(head, 0f, -twist + 4f), new(jaw),
            new(chainArm, chainSpread), new(chainForearm), new(clubArm, clubSpread), new(clubForearm),
            GormJoint.Blend(new(chainThigh, ChainThighSpread), Held(chainThigh, ChainThighSpread, -1f, torsoJoint), held), new(chainShin),
            GormJoint.Blend(new(clubThigh, ClubThighSpread), Held(clubThigh, ClubThighSpread, 1f, torsoJoint), held), new(clubShin));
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
        var world = GormSkeleton.Lift(lift) * Matrix4x4.CreateRotationZ(Radians(spread * side));
        var parent = GormSkeleton.Lift(torso.Lift) * Matrix4x4.CreateRotationZ(Radians(torso.Spread)) * Matrix4x4.CreateRotationY(Radians(torso.Turn));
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
