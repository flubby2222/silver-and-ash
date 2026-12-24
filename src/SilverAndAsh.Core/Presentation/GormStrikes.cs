using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Gorm's hammer, chain swing and hook throw with wind-up, blow and recovery (issue #1513, the designer's sample #982,
/// round 1, accepted by the human). Each moment is a row of numbers (<see cref="Pose"/>): torso, head and arms in
/// degrees, hips and feet in metres. The legs are not keyed: they are solved so that the soles stand where the row says,
/// however the hips move. Every state is laid over the progress the world counts (<see cref="Gorm.StateProgress"/>), so
/// phase 2 plays the same motion faster; only slamming and throwing, which have no progress of their own, run on the
/// ticks spent in them (<see cref="GormMotion.Since"/>). Core decides when the club lands and where the chain goes.
/// </summary>
public static class GormStrikes
{
    // Torso pitch (+ back), twist (+ chest to the club side); head pitch, turn on top of the counter-twist; jaw.
    // Arms: lift, spread, turn; forearm lift. Hips: drop, forward, to the club side, roll (+ to the club side).
    // Feet: forward and outward from where they stand at rest.
    private readonly record struct Pose(
        float Torso = 0f, float Twist = 0f, float Head = 0f, float Jaw = -6f,
        float ClubLift = 0f, float ClubSpread = 0f, float ClubTurn = 0f, float ClubFore = 14f,
        float ChainLift = 0f, float ChainSpread = 0f, float ChainTurn = 0f, float ChainFore = 10f,
        float Drop = 0f, float Forward = 0f, float Side = 0f, float Roll = 0f,
        float ClubFootZ = 0f, float ClubFootX = 0f, float ChainFootZ = 0f, float ChainFootX = 0f)
    {
        public static Pose Mix(Pose a, Pose b, float u)
        {
            float M(float x, float y) => x + ((y - x) * u);
            return new(
                M(a.Torso, b.Torso), M(a.Twist, b.Twist), M(a.Head, b.Head), M(a.Jaw, b.Jaw),
                M(a.ClubLift, b.ClubLift), M(a.ClubSpread, b.ClubSpread), M(a.ClubTurn, b.ClubTurn), M(a.ClubFore, b.ClubFore),
                M(a.ChainLift, b.ChainLift), M(a.ChainSpread, b.ChainSpread), M(a.ChainTurn, b.ChainTurn), M(a.ChainFore, b.ChainFore),
                M(a.Drop, b.Drop), M(a.Forward, b.Forward), M(a.Side, b.Side), M(a.Roll, b.Roll),
                M(a.ClubFootZ, b.ClubFootZ), M(a.ClubFootX, b.ClubFootX), M(a.ChainFootZ, b.ChainFootZ), M(a.ChainFootX, b.ChainFootX));
        }
    }

    private enum Ease
    {
        Smooth,
        In,
        Out,
        Line,
    }

    private readonly record struct Key(float At, Pose Pose, Ease Ease = Ease.Smooth);

    private static readonly Pose Rest = new(ClubFore: 14f, ChainFore: 10f);

    private static readonly Pose Rest2 = new(
        Torso: -8f, Head: -6f, Jaw: -22f, ClubLift: 8f, ClubSpread: 18f, ClubFore: 24f, ChainLift: 8f, ChainSpread: 18f,
        ChainFore: 24f);

    // ---------------- Hammer ----------------

    private static readonly Pose HammerGather = new(
        Torso: -16f, Twist: 14f, Head: 12f, Jaw: -10f, ClubLift: -12f, ClubSpread: 16f, ClubFore: 40f,
        ChainLift: 25f, ChainSpread: 30f, ChainFore: 30f, Drop: 0.17f, Forward: -0.02f, Side: 0.08f,
        ClubFootZ: -0.18f, ClubFootX: 0.10f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    private static readonly Pose HammerHeave = new(
        Torso: 12f, Twist: -4f, Head: -4f, Jaw: -18f, ClubLift: 108f, ClubSpread: 4f, ClubFore: 10f,
        ChainLift: 48f, ChainSpread: 52f, ChainFore: 30f, Drop: 0.04f, Forward: -0.10f, Side: 0.04f,
        ClubFootZ: -0.18f, ClubFootX: 0.10f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    private static readonly Pose HammerTop = new(
        Torso: 17f, Twist: -9f, Head: -6f, Jaw: -30f, ClubLift: 124f, ClubSpread: -14f, ClubFore: -8f,
        ChainLift: 56f, ChainSpread: 66f, ChainFore: 24f, Drop: 0.01f, Forward: -0.12f, Side: -0.08f, Roll: -9f,
        ClubFootZ: -0.18f, ClubFootX: 0.10f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    // The club on the floor, hips low and back: the head stays where Core's hit body is while he slams.
    private static readonly Pose HammerImpact = new(
        Torso: -22f, Twist: 6f, Head: 6f, Jaw: -30f, ClubLift: 55f, ClubSpread: 5f, ClubFore: 10f,
        ChainLift: -18f, ChainSpread: 34f, ChainFore: 30f, Drop: 0.10f, Forward: 0.03f,
        ClubFootZ: -0.18f, ClubFootX: 0.10f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    private static readonly Pose HammerCrush = HammerImpact with
    {
        Torso = -27f, Head = -2f, Drop = 0.17f, Forward = 0f, ClubFore = 4f, ChainLift = -26f, ChainSpread = 42f,
    };

    private static readonly Pose HammerStuck = new(
        Torso: GormPose.StuckBend, Twist: 4f, Head: 14f, Jaw: -20f, ClubLift: 62f, ClubSpread: 5f, ClubFore: 0f,
        ChainLift: 30f, ChainSpread: 26f, ChainFore: 14f, Drop: 0.14f, Forward: -0.10f,
        ClubFootZ: -0.18f, ClubFootX: 0.10f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    // He braces his legs and heaves: hips back and down, back bowed up, the club does not move.
    private static readonly Pose HammerTug = HammerStuck with
    {
        Torso = -30f, Head = 2f, Jaw = -30f, ClubLift = 54f, Drop = 0.23f, Forward = -0.24f, ChainLift = 14f, ChainSpread = 40f,
    };

    private static readonly Pose HammerWrench = new(
        Torso: 10f, Twist: 16f, Head: 0f, Jaw: -30f, ClubLift: 72f, ClubSpread: 18f, ClubFore: 40f,
        ChainLift: 30f, ChainSpread: 55f, ChainFore: 30f, Drop: 0.06f, Forward: -0.20f,
        ClubFootZ: -0.34f, ClubFootX: 0.14f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    private static readonly Pose HammerSpent = new(
        Torso: -18f, Twist: 6f, Head: -8f, Jaw: -24f, ClubLift: 16f, ClubSpread: 8f, ClubFore: 22f,
        ChainLift: 14f, ChainSpread: 12f, ChainFore: 14f, Drop: 0.16f, Forward: -0.06f,
        ClubFootZ: -0.34f, ClubFootX: 0.14f, ChainFootZ: 0.22f, ChainFootX: 0.10f);

    // ---------------- Swing ----------------

    private static readonly Pose SwingCoil = new(
        Torso: -10f, Twist: 30f, Head: 8f, Jaw: -12f, ClubLift: 20f, ClubSpread: 20f, ClubFore: 30f,
        ChainLift: 80f, ChainSpread: 20f, ChainTurn: 40f, ChainFore: 45f, Drop: 0.18f, Side: 0.12f, Roll: 4f,
        ClubFootZ: 0.08f, ClubFootX: 0.14f, ChainFootZ: -0.16f, ChainFootX: 0.26f);

    private static readonly Pose SwingHigh = new(
        Torso: 9f, Twist: -8f, Head: -4f, Jaw: -24f, ClubLift: 30f, ClubSpread: 45f, ClubFore: 30f,
        ChainLift: 168f, ChainSpread: 8f, ChainFore: 24f, Drop: 0.05f, Side: -0.08f, Roll: -5f,
        ClubFootZ: 0.08f, ClubFootX: 0.14f, ChainFootZ: -0.16f, ChainFootX: 0.26f);

    private static readonly Pose SwingLoad = new(
        Torso: -2f, Twist: 36f, Head: 6f, Jaw: -30f, ClubLift: -8f, ClubSpread: 40f, ClubFore: 40f,
        ChainLift: 154f, ChainSpread: -12f, ChainTurn: 0f, ChainFore: 30f, Drop: 0.14f, Side: 0.10f, Roll: 4f,
        ClubFootZ: 0.08f, ClubFootX: 0.14f, ChainFootZ: -0.16f, ChainFootX: 0.26f);

    // Where the sweep starts (chain at his left) and where it ends (at his right); in between the sweep angle leads.
    private static readonly Pose SwingFrom = new(
        Torso: -6f, Twist: 30f, Head: 4f, Jaw: -28f, ClubLift: -8f, ClubSpread: 40f, ClubFore: 34f,
        ChainLift: 16f, ChainSpread: 56f, ChainTurn: 90f, ChainFore: 2f, Drop: 0.09f, Side: 0.08f, Roll: 4f,
        ClubFootZ: 0.08f, ClubFootX: 0.14f, ChainFootZ: -0.16f, ChainFootX: 0.26f);

    private static readonly Pose SwingTo = new(
        Torso: -6f, Twist: -30f, Head: 4f, Jaw: -28f, ClubLift: 6f, ClubSpread: 30f, ClubFore: 34f,
        ChainLift: 16f, ChainSpread: 56f, ChainTurn: 30f, ChainFore: 2f, Drop: 0.09f, Side: -0.08f, Roll: -4f,
        ClubFootZ: 0.08f, ClubFootX: 0.14f, ChainFootZ: -0.16f, ChainFootX: 0.26f);

    private static readonly Pose SwingPast = new(
        Torso: -16f, Twist: -48f, Head: 0f, Jaw: -24f, ClubLift: 26f, ClubSpread: 26f, ClubFore: 34f,
        ChainLift: -26f, ChainSpread: 52f, ChainTurn: -6f, ChainFore: 14f, Drop: 0.20f, Side: -0.22f, Roll: -10f,
        ClubFootZ: 0.30f, ClubFootX: 0.10f, ChainFootZ: -0.16f, ChainFootX: 0.30f);

    private static readonly Pose SwingSpent = new(
        Torso: -20f, Twist: -26f, Head: -6f, Jaw: -24f, ClubLift: 18f, ClubSpread: 14f, ClubFore: 24f,
        ChainLift: 6f, ChainSpread: 18f, ChainFore: 16f, Drop: 0.16f, Side: -0.12f, Roll: -4f,
        ClubFootZ: 0.30f, ClubFootX: 0.10f, ChainFootZ: -0.16f, ChainFootX: 0.30f);

    // ---------------- Throw ----------------

    private static readonly Pose ThrowStep = new(
        Torso: -6f, Twist: -14f, Head: 6f, Jaw: -10f, ClubLift: 40f, ClubSpread: 8f, ClubFore: 30f,
        ChainLift: -20f, ChainSpread: 40f, ChainFore: 40f, Drop: 0.13f, Forward: -0.06f, Side: -0.08f,
        ClubFootZ: 0.26f, ClubFootX: 0.06f, ChainFootZ: -0.34f, ChainFootX: 0.20f);

    // Side on, weight on the rear leg: the hook arm out to the side, elbow bent, fist and hook beside the head; the
    // club held low out in front.
    private static readonly Pose ThrowCock = new(
        Torso: 12f, Twist: -22f, Head: -2f, Jaw: -26f, ClubLift: -10f, ClubSpread: 30f, ClubTurn: 20f, ClubFore: 10f,
        ChainLift: 112f, ChainSpread: -20f, ChainTurn: -36f, ChainFore: 52f, Drop: 0.15f, Forward: -0.20f, Side: -0.14f, Roll: -9f,
        ClubFootZ: 0.34f, ClubFootX: 0.06f, ChainFootZ: -0.36f, ChainFootX: 0.20f);

    private static readonly Pose ThrowRigid = ThrowCock with { Torso = 15f, Twist = -26f, ChainFore = 66f, ChainTurn = -42f, Drop = 0.17f };

    // Over the top: the elbow comes through high and on the outside of the head.
    private static readonly Pose ThrowOver = new(
        Torso: -2f, Twist: -10f, Head: 0f, Jaw: -30f, ClubLift: 24f, ClubSpread: 40f, ClubFore: 24f,
        ChainLift: 130f, ChainSpread: -18f, ChainTurn: 10f, ChainFore: 40f, Drop: 0.06f, Forward: 0.04f,
        ClubFootZ: 0.34f, ClubFootX: 0.06f, ChainFootZ: -0.36f, ChainFootX: 0.20f);

    private static readonly Pose ThrowOut = new(
        Torso: -16f, Twist: 22f, Head: 6f, Jaw: -30f, ClubLift: 12f, ClubSpread: 46f, ClubFore: 30f,
        ChainLift: 92f, ChainSpread: 4f, ChainTurn: -14f, ChainFore: 8f, Drop: 0.14f, Forward: 0.17f, Side: 0.08f, Roll: 4f,
        ClubFootZ: 0.34f, ClubFootX: 0.06f, ChainFootZ: -0.36f, ChainFootX: 0.20f);

    private static readonly Pose ThrowFollow = ThrowOut with
    {
        Torso = -28f, Twist = 34f, Head = 16f, ChainLift = 74f, ChainTurn = -18f, ClubLift = 18f, Drop = 0.22f, Forward = 0.22f,
    };

    private static readonly Pose ThrowHeld = ThrowOut with { Torso = -18f, Twist = 24f, ChainLift = 88f, Drop = 0.17f };

    private static readonly Pose ThrowHaul = new(
        Torso: 17f, Twist: -30f, Head: -2f, Jaw: -30f, ClubLift: 30f, ClubSpread: 40f, ClubFore: 30f,
        ChainLift: -34f, ChainSpread: 24f, ChainFore: 100f, Drop: 0.19f, Forward: -0.20f, Side: -0.10f,
        ClubFootZ: 0.34f, ClubFootX: 0.06f, ChainFootZ: -0.36f, ChainFootX: 0.20f);

    private static readonly Pose ThrowSpent = new(
        Torso: -18f, Twist: -8f, Head: -8f, Jaw: -22f, ClubLift: 18f, ClubSpread: 12f, ClubFore: 24f,
        ChainLift: 20f, ChainSpread: 16f, ChainFore: 20f, Drop: 0.15f, Forward: -0.02f,
        ClubFootZ: 0.26f, ClubFootX: 0.06f, ChainFootZ: -0.30f, ChainFootX: 0.18f);

    private const float Tick = 1f / SimulationClock.TicksPerSecond;
    private const float DropTicks = 9f;

    // The height of the sweep where a motion does not say (GormMotion.Of takes it from the world).
    private static readonly float StandardSwingHeight = (Balance.Default.Gorm.SwingLow + Balance.Default.Gorm.SwingHigh) / 2f;

    /// <summary>Turns of the chain whirled above his head before it comes down.</summary>
    public const float WhirlTurns = 1.5f;

    /// <summary>Whether the pose of <paramref name="motion"/> is this class's: hammer, chain swing and hook throw.</summary>
    public static bool Handles(GormMotion motion) =>
        motion.Attack is GormAttack.Hammer or GormAttack.Swing or GormAttack.Throw
        && motion.State is GormState.WindingUp or GormState.Slamming or GormState.Swinging or GormState.Throwing
            or GormState.Stuck or GormState.Recovering;

    /// <summary>Progress of the swing wind-up at which the whirl is over and the chain comes down.</summary>
    public static float DropStart(GormMotion motion) => 1f - (DropTicks * Tick / Seconds(motion));

    /// <summary>
    /// Where the chain points while he whirls it above his head in the swing wind-up (radians from his facing towards his
    /// right), ending at his left where the sweep begins; null while he does not whirl (before his arm is up the chain
    /// hangs, as at rest).
    /// </summary>
    public static float? WhirlAngle(GormMotion motion)
    {
        if (motion is not { State: GormState.WindingUp, Attack: GormAttack.Swing }
            || motion.Progress < GormPose.SwingArmRaised)
        {
            return null;
        }

        var whirl = MathF.Min(1f, (motion.Progress - GormPose.SwingArmRaised) / (DropStart(motion) - GormPose.SwingArmRaised));
        return (-MathF.PI / 2f) - ((1f - whirl) * WhirlTurns * 2f * MathF.PI);
    }

    /// <summary>
    /// The turns of all parts (order of <see cref="GormPose.Parts"/>) for <paramref name="motion"/>, which
    /// <see cref="Handles"/> must say yes to. The torso's turn carries where the hips go.
    /// </summary>
    public static void Turns(Rig rig, GormMotion motion, Span<Matrix4x4> turns)
    {
        ArgumentNullException.ThrowIfNull(rig);
        var pose = At(motion, motion.Since);
        if (motion.State == GormState.Swinging)
        {
            pose = AtHitHeight(rig, motion, pose);
        }
        else if (motion is { State: GormState.WindingUp, Attack: GormAttack.Swing } && motion.Progress > DropStart(motion))
        {
            // The last ticks of the wind-up draw the chain down from overhead to where the sweep starts, out to the side
            // first and then round in front - so that it is at hit height from the first tick in which it can hit.
            var u = Down((motion.Progress - DropStart(motion)) * Seconds(motion));
            var low = AtHitHeight(rig, motion, Sweep(-MathF.PI / 2f));
            var across = Pose.Mix(pose, low, u);
            pose = across with { ChainTurn = pose.ChainTurn + ((low.ChainTurn - pose.ChainTurn) * u * u) };
        }

        Span<GormJoint> joints = stackalloc GormJoint[GormPose.Parts.Count];
        joints.Clear();
        Set(joints, GormPose.Torso, new(pose.Torso, 0f, pose.Twist));
        Set(joints, GormPose.Head, new(pose.Head, 0f, -0.8f * pose.Twist));
        Set(joints, GormPose.Jaw, new(pose.Jaw));
        Set(joints, GormPose.ClubUpperArm, new(pose.ClubLift, pose.ClubSpread, pose.ClubTurn));
        Set(joints, GormPose.ClubForearm, new(pose.ClubFore));
        Set(joints, GormPose.ChainUpperArm, new(pose.ChainLift, pose.ChainSpread, pose.ChainTurn));
        Set(joints, GormPose.ChainForearm, new(pose.ChainFore));
        GormPose.Turns(joints, turns);
        Stand(rig, motion, pose, turns);
    }

    private static void Stand(Rig rig, GormMotion motion, Pose pose, Span<Matrix4x4> turns)
    {
        var torso = GormPose.IndexOf(GormPose.Torso);
        var turned = turns[torso] * Matrix4x4.CreateRotationZ(-pose.Roll * MathF.PI / 180f);
        var clubLift = FootLift(motion, true);
        var chainLift = FootLift(motion, false);
        for (var sink = 0f; ; sink += 0.01f)
        {
            turns[torso] = turned * Matrix4x4.CreateTranslation(pose.Side, -pose.Drop - sink, pose.Forward);
            var club = Leg(rig, turns, turned, GormPose.ThighClubSide, GormPose.ShinClubSide, 1f, pose.ClubFootX, pose.ClubFootZ, clubLift);
            var chain = Leg(rig, turns, turned, GormPose.ThighChainSide, GormPose.ShinChainSide, -1f, pose.ChainFootX, pose.ChainFootZ, chainLift);
            if (MathF.Max(club, chain) < 0.012f || sink >= 0.2f)
            {
                break;
            }
        }
    }

    // The chain arm's lift at which the fist is at the height of Core's swing.
    private static Pose AtHitHeight(Rig rig, GormMotion motion, Pose pose)
    {
        var (low, high) = (-10f, 70f);
        for (var i = 0; i < 14; i++)
        {
            var middle = (low + high) / 2f;
            if (FistHeight(rig, pose with { ChainLift = middle }) > (motion.SwingHeight ?? StandardSwingHeight))
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return pose with { ChainLift = (low + high) / 2f };
    }

    private static float FistHeight(Rig rig, Pose pose)
    {
        var torso = GormPose.IndexOf(GormPose.Torso);
        var torsoTurn = Turn(new(pose.Torso, 0f, pose.Twist), 0f) * Matrix4x4.CreateRotationZ(-pose.Roll * MathF.PI / 180f);
        var torsoFrame = torsoTurn * Matrix4x4.CreateTranslation(rig.Pivots[torso] + new Vector3(pose.Side, -pose.Drop, pose.Forward));
        var upper = GormPose.IndexOf(GormPose.ChainUpperArm);
        var fore = GormPose.IndexOf(GormPose.ChainForearm);
        var upperFrame = Turn(new(pose.ChainLift, pose.ChainSpread, pose.ChainTurn), -1f)
            * Matrix4x4.CreateTranslation(rig.Pivots[upper] - rig.Pivots[torso]) * torsoFrame;
        var foreFrame = Turn(new(pose.ChainFore), 0f) * Matrix4x4.CreateTranslation(rig.Pivots[fore] - rig.Pivots[upper]) * upperFrame;
        return Vector3.Transform(GormPose.Fist, foreFrame).Y;
    }

    // As GormPose.Turns composes one part.
    private static Matrix4x4 Turn(GormJoint joint, float side) =>
        Rig.Lift(joint.Lift)
        * Matrix4x4.CreateRotationZ(joint.Spread * side * MathF.PI / 180f)
        * Matrix4x4.CreateRotationY(joint.Turn * MathF.PI / 180f);

    private static void Set(Span<GormJoint> joints, string name, GormJoint joint) => joints[GormPose.IndexOf(name)] = joint;

    // A foot that changes its place is picked up: as high as it still has to go, at most 9 cm.
    private static float FootLift(GormMotion motion, bool club)
    {
        var before = At(motion, motion.Since - (3f * Tick), -3f * Tick);
        var after = At(motion, motion.Since + (3f * Tick), 3f * Tick);
        var moved = club
            ? MathF.Abs(after.ClubFootZ - before.ClubFootZ) + MathF.Abs(after.ClubFootX - before.ClubFootX)
            : MathF.Abs(after.ChainFootZ - before.ChainFootZ) + MathF.Abs(after.ChainFootX - before.ChainFootX);
        return MathF.Min(0.09f, moved * 0.6f);
    }

    // How long the state lasts, as the world counts it - only to move a pose forth and back for the foot lift and to
    // find the last ticks of the wind-up.
    private static float Seconds(GormMotion motion) => motion.StateSeconds > 0f ? motion.StateSeconds : 1f;

    private static Pose At(GormMotion motion, float since, float shifted = 0f)
    {
        var rest = motion.Phase2 ? Rest2 : Rest;
        var p = Math.Clamp(motion.Progress + (shifted / Seconds(motion)), 0f, 1f);
        var t = MathF.Max(0f, since);
        return (motion.Attack, motion.State) switch
        {
            (GormAttack.Hammer, GormState.WindingUp) => Between(p,
            [
                new(0f, rest), new(0.17f, HammerGather), new(0.56f, HammerHeave), new(0.78f, HammerTop, Ease.Out),
                new(1f, HammerImpact, Ease.In),
            ]),
            (GormAttack.Hammer, GormState.Slamming) => Breathe(t, Between(t,
            [
                new(0f, HammerImpact), new(5f * Tick, HammerCrush, Ease.Out), new(16f * Tick, HammerImpact with { Torso = -19f, Drop = 0.09f }),
                new(30f * Tick, HammerImpact),
            ]), 1.4f),
            (GormAttack.Hammer, GormState.Stuck) => Between(p,
            [
                new(0f, HammerImpact), new(0.09f, HammerStuck), new(0.24f, HammerStuck), new(0.32f, HammerTug, Ease.Out),
                new(0.42f, HammerStuck, Ease.In), new(0.52f, HammerStuck), new(0.60f, HammerTug, Ease.Out),
                new(0.70f, HammerStuck, Ease.In), new(0.80f, HammerStuck), new(0.96f, HammerTug, Ease.Out),
                new(1f, HammerTug),
            ]),
            (GormAttack.Hammer, GormState.Recovering) when motion.FromStuck => Between(p,
            [
                new(0f, HammerTug), new(0.13f, HammerWrench, Ease.Out), new(0.38f, HammerSpent), new(0.55f, HammerSpent with { Torso = -15f, Drop = 0.13f }),
                new(0.68f, HammerSpent), new(1f, rest),
            ]),
            (GormAttack.Hammer, GormState.Recovering) => Between(p,
            [
                new(0f, HammerImpact), new(0.22f, HammerCrush with { Torso = -24f, Drop = 0.19f }), new(0.55f, HammerSpent),
                new(0.66f, HammerSpent), new(1f, rest),
            ]),
            (GormAttack.Swing, GormState.WindingUp) => Whirl(motion, p, Between(p,
            [
                new(0f, rest), new(0.22f, SwingCoil), new(0.48f, SwingHigh), new(0.70f, SwingHigh), new(0.92f, SwingLoad),
                new(1f, SwingLoad),
            ])),
            (GormAttack.Swing, GormState.Swinging) => Sweep(motion.SwingAngle ?? 0f),
            (GormAttack.Swing, GormState.Recovering) => Between(p,
            [
                new(0f, SwingTo), new(0.16f, SwingPast, Ease.Out), new(0.34f, SwingSpent), new(0.50f, SwingSpent with { Torso = -16f, Drop = 0.12f }),
                new(0.64f, SwingSpent), new(1f, rest),
            ]),
            (GormAttack.Throw, GormState.WindingUp) => Between(p,
            [
                new(0f, rest), new(0.18f, ThrowStep), new(0.50f, ThrowCock, Ease.Out), new(0.68f, ThrowRigid),
                new(0.86f, ThrowOver, Ease.In), new(1f, ThrowOut, Ease.Line),
            ]),
            (GormAttack.Throw, GormState.Throwing) => Thrown(t),
            (GormAttack.Throw, GormState.Recovering) => Between(p,
            [
                new(0f, motion.ThrowSeconds is { } flown ? Thrown(flown) : ThrowHeld),
                new(0.20f, ThrowHaul, Ease.Out), new(0.30f, ThrowHaul with { Torso = 13f }),
                new(0.50f, ThrowSpent), new(0.66f, ThrowSpent), new(1f, rest),
            ]),
            _ => rest,
        };
    }

    // The hook's flight: he follows through and holds. A hook that stops early ends it early; the pause starts from
    // where he was then (see ThrowSeconds).
    private static Pose Thrown(float since) => Between(since,
    [
        new(0f, ThrowOut), new(6f * Tick, ThrowFollow, Ease.Out), new(20f * Tick, ThrowHeld),
    ]);

    // While the chain whirls overhead the body sways against it, two turns as the view lays them.
    private static Pose Whirl(GormMotion motion, float p, Pose pose)
    {
        var whirl = MathF.Min(1f, (p - GormPose.SwingArmRaised) / (DropStart(motion) - GormPose.SwingArmRaised));
        var weight = Math.Clamp(MathF.Min((p - 0.36f) / 0.14f, (0.86f - p) / 0.12f), 0f, 1f);
        var angle = whirl * WhirlTurns * 2f * MathF.PI;
        return pose with
        {
            Side = pose.Side + (0.07f * weight * MathF.Sin(angle)),
            Forward = pose.Forward + (0.05f * weight * MathF.Cos(angle)),
            Roll = pose.Roll + (5f * weight * MathF.Sin(angle)),
            ChainLift = pose.ChainLift + (8f * weight * MathF.Cos(angle)),
        };
    }

    // The sweep: the chain arm follows Core's angle, the body turns through under it and the weight goes over.
    private static Pose Sweep(float angle)
    {
        var u = Math.Clamp((angle / MathF.PI) + 0.5f, 0f, 1f);
        var body = Pose.Mix(SwingFrom, SwingTo, u * u * (3f - (2f * u)));
        var dip = MathF.Sin(u * MathF.PI);
        return body with
        {
            ChainTurn = GormPose.ArmTurn(angle) - body.Twist,
            Torso = body.Torso - (4f * dip),
        };
    }

    private static float Down(float since)
    {
        var u = Math.Clamp((since + Tick) / (DropTicks * Tick), 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    private static Pose Breathe(float t, Pose pose, float perSecond)
    {
        var breath = MathF.Sin(t * perSecond * 2f * MathF.PI) * Math.Clamp((t - 0.5f) * 3f, 0f, 1f);
        return pose with { Torso = pose.Torso + (1.6f * breath), Head = pose.Head - (1.2f * breath) };
    }

    private static Pose Between(float time, ReadOnlySpan<Key> keys)
    {
        if (time <= keys[0].At)
        {
            return keys[0].Pose;
        }

        for (var i = 1; i < keys.Length; i++)
        {
            if (time <= keys[i].At)
            {
                var u = (time - keys[i - 1].At) / (keys[i].At - keys[i - 1].At);
                u = keys[i].Ease switch
                {
                    Ease.In => u * u,
                    Ease.Out => 1f - ((1f - u) * (1f - u)),
                    Ease.Line => u,
                    _ => u * u * (3f - (2f * u)),
                };
                return Pose.Mix(keys[i - 1].Pose, keys[i].Pose, u);
            }
        }

        return keys[^1].Pose;
    }

    // Solves one leg: the sole's middle keeps its place (rest place plus the offsets) at height `lift` above the floor,
    // the knee stays forward. Thigh and shin are turned in the figure's space, so a turning torso does not move the foot.
    private static float Leg(
        Rig rig, Span<Matrix4x4> turns, Matrix4x4 torsoTurn, string thighName, string shinName, float side,
        float outward, float forward, float lift)
    {
        var torso = GormPose.IndexOf(GormPose.Torso);
        var thigh = GormPose.IndexOf(thighName);
        var shin = GormPose.IndexOf(shinName);
        var torsoFrame = turns[torso] * Matrix4x4.CreateTranslation(rig.Pivots[torso]);
        var thighOffset = rig.Pivots[thigh] - rig.Pivots[torso];
        var shinOffset = rig.Pivots[shin] - rig.Pivots[thigh];
        Matrix4x4.Invert(torsoTurn, out var back);

        var restFoot = rig.Pivots[shin] + new Vector3(-0.02f * side, -0.59f, 0f);
        var target = new Vector3(restFoot.X + (outward * side), lift, restFoot.Z + forward);

        // Unknowns: thigh lift, shin lift (both degrees) and thigh spread.
        Span<float> x = [20f, -32f, 6f];
        Span<Vector3> columns = stackalloc Vector3[3];
        for (var step = 0; step < 24; step++)
        {
            var error = Error(x, torsoFrame, thighOffset, shinOffset, side, target);
            if (error.LengthSquared() < 1e-7f)
            {
                break;
            }

            const float Delta = 0.5f;
            for (var k = 0; k < 3; k++)
            {
                x[k] += Delta;
                columns[k] = (Error(x, torsoFrame, thighOffset, shinOffset, side, target) - error) / Delta;
                x[k] -= Delta;
            }

            var jacobian = new Matrix4x4(
                columns[0].X, columns[0].Y, columns[0].Z, 0f,
                columns[1].X, columns[1].Y, columns[1].Z, 0f,
                columns[2].X, columns[2].Y, columns[2].Z, 0f,
                0f, 0f, 0f, 1f);
            if (!Matrix4x4.Invert(jacobian, out var inverse))
            {
                break;
            }

            var change = Vector3.Transform(error, inverse);
            x[0] = Math.Clamp(x[0] - (0.7f * change.X), -45f, 80f);
            x[1] = Math.Clamp(x[1] - (0.7f * change.Y), -100f, -2f);
            x[2] = Math.Clamp(x[2] - (0.7f * change.Z), -10f, 45f);
        }

        turns[thigh] = Thigh(x[0], x[2], side) * back;
        turns[shin] = Rig.Lift(x[1]);
        return Error(x, torsoFrame, thighOffset, shinOffset, side, target).Length();
    }

    private static Matrix4x4 Thigh(float lift, float spread, float side) =>
        Rig.Lift(lift) * Matrix4x4.CreateRotationZ(spread * side * MathF.PI / 180f);

    // How far the sole is from where it should be: sideways, height of its lowest corner, forwards.
    private static Vector3 Error(
        ReadOnlySpan<float> x, Matrix4x4 torsoFrame, Vector3 thighOffset, Vector3 shinOffset, float side, Vector3 target)
    {
        var hip = Vector3.Transform(thighOffset, torsoFrame);
        var thighFrame = Thigh(x[0], x[2], side) * Matrix4x4.CreateTranslation(hip);
        var shinFrame = Rig.Lift(x[1]) * Matrix4x4.CreateTranslation(shinOffset) * thighFrame;
        var middle = Vector3.Transform(new Vector3(-0.02f * side, -0.59f, 0f), shinFrame);
        var low = float.MaxValue;
        foreach (var corner in GormRoar.SoleCorners)
        {
            low = MathF.Min(low, Vector3.Transform(new Vector3(corner.X * side, corner.Y, corner.Z), shinFrame).Y);
        }

        return new Vector3(middle.X - target.X, low - target.Y, middle.Z - target.Z);
    }
}
