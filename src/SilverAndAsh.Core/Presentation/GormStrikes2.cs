// PROBE ZU #982, Runde 2 - NICHT FÜR MAIN.
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Round 2 of the probe for issue #982: hammer, swing and throw with more weight. The parts do not move in step: hips and
/// feet lead, chest follows, head and forearms (with the club) drag and catch up - at the hit tick all of them are where
/// the key says. Core's durations, hit ticks and hit bodies are untouched; round 1 (<see cref="GormStrikes"/>) stays.
/// </summary>
public static class GormStrikes2
{
    // Torso pitch (+ back), twist (+ chest to the club side); head pitch, turn and tilt on top of the counter-twist; jaw.
    // Arms: lift, spread, turn; forearm lift. Hips: drop, forward, to the club side, roll (+ to the club side).
    // Feet: forward and outward from where they stand at rest.
    private readonly record struct Pose(
        float Torso = 0f, float Twist = 0f, float Head = 0f, float Jaw = -6f,
        float ClubLift = 0f, float ClubSpread = 0f, float ClubTurn = 0f, float ClubFore = 14f,
        float ChainLift = 0f, float ChainSpread = 0f, float ChainTurn = 0f, float ChainFore = 10f,
        float Drop = 0f, float Forward = 0f, float Side = 0f, float Roll = 0f,
        float ClubFootZ = 0f, float ClubFootX = 0f, float ChainFootZ = 0f, float ChainFootX = 0f,
        float HeadTurn = 0f, float HeadTilt = 0f)
    {
        public static Pose Mix(Pose a, Pose b, float u)
        {
            float M(float x, float y) => x + ((y - x) * u);
            return new(
                M(a.Torso, b.Torso), M(a.Twist, b.Twist), M(a.Head, b.Head), M(a.Jaw, b.Jaw),
                M(a.ClubLift, b.ClubLift), M(a.ClubSpread, b.ClubSpread), M(a.ClubTurn, b.ClubTurn), M(a.ClubFore, b.ClubFore),
                M(a.ChainLift, b.ChainLift), M(a.ChainSpread, b.ChainSpread), M(a.ChainTurn, b.ChainTurn), M(a.ChainFore, b.ChainFore),
                M(a.Drop, b.Drop), M(a.Forward, b.Forward), M(a.Side, b.Side), M(a.Roll, b.Roll),
                M(a.ClubFootZ, b.ClubFootZ), M(a.ClubFootX, b.ClubFootX), M(a.ChainFootZ, b.ChainFootZ), M(a.ChainFootX, b.ChainFootX),
                M(a.HeadTurn, b.HeadTurn), M(a.HeadTilt, b.HeadTilt));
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

    // How far each group of parts runs ahead of (positive) or behind the keys, in the keys' own unit.
    private readonly record struct Lead(
        float Hips, float Feet, float Chest, float Head, float ClubUpper, float ClubFore, float ChainUpper, float ChainFore);

    private static readonly Lead WindUpLead = new(0.06f, 0.07f, 0.025f, -0.05f, 0f, -0.04f, 0f, -0.06f);
    private static readonly Lead RecoverLead = new(0.05f, 0.04f, 0.02f, -0.05f, -0.015f, -0.05f, -0.02f, -0.07f);
    private static readonly Lead HitLead = new(2f / 60f, 0f, 0f, -3f / 60f, 0f, -2f / 60f, -1f / 60f, -4f / 60f);

    private static readonly Pose Rest = new(ClubFore: 14f, ChainFore: 10f);

    private static readonly Pose Rest2 = new(
        Torso: -8f, Head: -6f, Jaw: -22f, ClubLift: 8f, ClubSpread: 18f, ClubFore: 24f, ChainLift: 8f, ChainSpread: 18f,
        ChainFore: 24f);

    // ---------------- Hammer ----------------

    // The backswing: the club swings out and back on his club side, the weight goes over that leg.
    private static readonly Pose HammerBack = new(
        Torso: -12f, Twist: 28f, Head: 12f, Jaw: -10f, ClubLift: 30f, ClubSpread: -36f, ClubTurn: 104f, ClubFore: -4f,
        ChainLift: -26f, ChainSpread: 6f, ChainTurn: -30f, ChainFore: 70f, Drop: 0.21f, Forward: -0.04f, Side: 0.17f, Roll: 6f,
        ClubFootZ: -0.20f, ClubFootX: 0.14f, ChainFootX: 0.14f, HeadTilt: -4f);

    private static readonly Pose HammerRise = new(
        Torso: 0f, Twist: 14f, Head: 0f, Jaw: -18f, ClubLift: 76f, ClubSpread: -4f, ClubTurn: 96f, ClubFore: -8f,
        ChainLift: -40f, ChainSpread: 18f, ChainTurn: 0f, ChainFore: 52f, Drop: 0.10f, Forward: -0.02f, Side: 0.08f,
        ClubFootZ: -0.20f, ClubFootX: 0.14f, ChainFootX: 0.14f);

    // The club high over his club shoulder and a little forward - near the player, so it reads large - its whole length
    // against the dark; the chain arm out low on the other side.
    private static readonly Pose HammerApex = new(
        Torso: 16f, Twist: -9f, Head: -12f, Jaw: -30f, ClubLift: 108f, ClubSpread: 22f, ClubTurn: 70f, ClubFore: -11f,
        ChainLift: -34f, ChainSpread: 24f, ChainTurn: 0f, ChainFore: 40f, Drop: 0.01f, Forward: 0.02f, Side: -0.08f, Roll: -9f,
        ClubFootZ: -0.20f, ClubFootX: 0.14f, ChainFootX: 0.14f, HeadTilt: 5f);

    private static readonly Pose HammerCocked = HammerApex with
    {
        Torso = 18f, Twist = -11f, Head = -15f, ClubLift = 110f, ClubSpread = 19f, ClubTurn = 65f, ClubFore = -12f, ChainLift = -25f,
        ChainSpread = 30f, ChainFore = 36f, Forward = 0.06f, Side = -0.10f, Roll = -10f,
    };

    // The blow: a long step with the club foot, hips low, the chain arm flung back and out. His mask stays in Core's
    // hit body of the slam.
    private static readonly Pose HammerImpact = new(
        Torso: -21f, Twist: 12f, Head: 10f, Jaw: -30f, ClubLift: 16f, ClubSpread: 50f, ClubTurn: -61f, ClubFore: -3f,
        ChainLift: -5f, ChainSpread: 96f, ChainTurn: -63f, ChainFore: 8f, Drop: 0.19f, Forward: 0.02f, Side: 0.04f,
        ClubFootZ: 0.30f, ClubFootX: 0.20f, ChainFootX: 0.24f);

    private static readonly Pose HammerCrush = HammerImpact with
    {
        Torso = -24f, Head = -4f, Drop = 0.24f, ClubLift = 23f, ClubFore = -8f, ChainLift = -14f, ChainSpread = 86f, ChainTurn = -56f,
    };

    private static readonly Pose HammerBounce = HammerImpact with
    {
        Torso = -16f, Twist = 7f, Head = 16f, Drop = 0.12f, ClubLift = 26f, ClubFore = 6f, ChainLift = 2f, ChainSpread = 50f,
        ChainTurn = -20f, ChainFore = 55f,
    };

    private static readonly Pose HammerSettle = HammerImpact with
    {
        Torso = -20f, Twist = 10f, Head = 8f, Drop = 0.18f, ClubFore = -1f, ChainLift = -22f, ChainSpread = 40f,
        ChainTurn = 0f, ChainFore = 30f,
    };

    private static readonly Pose HammerStuck = HammerSettle with
    {
        Torso = -38f, Twist = 4f, Head = 16f, Jaw = -20f, ClubLift = 54f, ClubSpread = 30f, ClubTurn = -44f, ClubFore = -2f,
        ChainLift = 28f, ChainSpread = 26f, ChainFore = 14f, Drop = 0.13f, Forward = -0.08f,
    };

    // Half way down: the elbow still out to his club side, so the arm never crosses his mask.
    private static readonly Pose HammerStrike = new(
        Torso: 0f, Twist: 4f, Head: 2f, Jaw: -30f, ClubLift: 92f, ClubSpread: 52f, ClubTurn: 36f, ClubFore: -10f,
        ChainLift: -18f, ChainSpread: 90f, ChainTurn: -24f, ChainFore: 36f, Drop: 0.08f, Forward: 0.04f, Side: -0.02f, Roll: -5f,
        ClubFootZ: 0.14f, ClubFootX: 0.18f, ChainFootX: 0.20f);

    // He braces and heaves: hips back and down, back bowed up, the chain arm thrown out; the club does not move.
    private static readonly Pose HammerTug = HammerStuck with
    {
        Torso = -33f, Twist = 7f, Head = -2f, Jaw = -30f, ClubLift = 42f, Drop = 0.19f, Forward = -0.11f, ChainLift = -40f,
        ChainSpread = 56f, ChainFore = 40f, Roll = 4f,
    };

    private static readonly Pose HammerWrench = new(
        Torso: 12f, Twist: 24f, Head: -4f, Jaw: -30f, ClubLift: 70f, ClubSpread: 30f, ClubFore: 46f,
        ChainLift: 40f, ChainSpread: 62f, ChainFore: 40f, Drop: 0.08f, Forward: -0.24f, Side: 0.08f, Roll: 5f,
        ClubFootZ: -0.30f, ClubFootX: 0.18f, ChainFootX: 0.24f);

    private static readonly Pose HammerDrag = HammerSettle with
    {
        Torso = -28f, Head = -6f, Drop = 0.27f, Forward = -0.08f, ClubLift = 32f, ClubFore = -6f, ChainLift = 18f, ChainSpread = 30f,
    };

    private static readonly Pose HammerHaul = new(
        Torso: 6f, Twist: 20f, Head: -10f, Jaw: -30f, ClubLift: 46f, ClubSpread: 40f, ClubTurn: 6f, ClubFore: 44f,
        ChainLift: -26f, ChainSpread: 46f, ChainFore: 40f, Drop: 0.08f, Forward: -0.16f, Side: 0.08f, Roll: 5f,
        ClubFootZ: 0.30f, ClubFootX: 0.20f, ChainFootX: 0.24f);

    private static readonly Pose HammerSpent = new(
        Torso: -20f, Twist: 6f, Head: -10f, Jaw: -26f, ClubLift: 16f, ClubSpread: 10f, ClubFore: 22f,
        ChainLift: 14f, ChainSpread: 14f, ChainFore: 16f, Drop: 0.18f, Forward: -0.06f, HeadTurn: -10f,
        ClubFootZ: 0.06f, ClubFootX: 0.18f, ChainFootX: 0.18f);

    // ---------------- Swing ----------------

    // He drags the chain out to his chain side and winds his body the other way.
    private static readonly Pose SwingCoil = new(
        Torso: -8f, Twist: 22f, Head: 10f, Jaw: -12f, ClubLift: -2f, ClubSpread: 40f, ClubTurn: -14f, ClubFore: 62f,
        ChainLift: -40f, ChainSpread: 46f, ChainTurn: -30f, ChainFore: 12f, Drop: 0.19f, Side: 0.15f, Roll: 7f,
        ClubFootZ: 0.06f, ClubFootX: 0.16f, ChainFootZ: -0.24f, ChainFootX: 0.24f, HeadTilt: -5f);

    // On the way up the hook hand comes through low in front of his chest, not round the side.
    private static readonly Pose SwingRise = new(
        Torso: 2f, Twist: 8f, Head: 2f, Jaw: -20f, ClubLift: -6f, ClubSpread: 36f, ClubTurn: -14f, ClubFore: 56f,
        ChainLift: 52f, ChainSpread: 70f, ChainTurn: -26f, ChainFore: 104f, Drop: 0.10f, Side: 0.04f,
        ClubFootZ: 0.06f, ClubFootX: 0.16f, ChainFootZ: -0.24f, ChainFootX: 0.24f);

    private static readonly Pose SwingHigh = new(
        Torso: 10f, Twist: -8f, Head: -8f, Jaw: -26f, ClubLift: -18f, ClubSpread: 46f, ClubTurn: -13f, ClubFore: 58f,
        ChainLift: 156f, ChainSpread: 14f, ChainTurn: -20f, ChainFore: 28f, Drop: 0.04f, Side: -0.08f, Roll: -6f,
        ClubFootZ: 0.06f, ClubFootX: 0.16f, ChainFootZ: -0.24f, ChainFootX: 0.24f);

    private static readonly Pose SwingLoad = new(
        Torso: -8f, Twist: 40f, Head: 10f, Jaw: -30f, ClubLift: 15f, ClubSpread: 69f, ClubTurn: -68f, ClubFore: 75f,
        ChainLift: 152f, ChainSpread: -12f, ChainFore: 30f, Drop: 0.18f, Side: 0.16f, Roll: 6f,
        ClubFootZ: 0.06f, ClubFootX: 0.16f, ChainFootZ: -0.24f, ChainFootX: 0.24f, HeadTilt: -5f);

    // Where the sweep starts (chain at his left) and where it ends (at his right); in between the sweep angle leads.
    private static readonly Pose SwingFrom = new(
        Torso: -6f, Twist: 34f, Head: 6f, Jaw: -30f, ClubLift: -34f, ClubSpread: 48f, ClubFore: 46f,
        ChainLift: 16f, ChainSpread: 68f, ChainTurn: 90f, ChainFore: 2f, Drop: 0.14f, Side: 0.12f, Roll: -3f,
        ClubFootZ: 0.06f, ClubFootX: 0.18f, ChainFootZ: -0.24f, ChainFootX: 0.24f);

    private static readonly Pose SwingTo = new(
        Torso: -10f, Twist: -34f, Head: 6f, Jaw: -30f, ClubLift: 18f, ClubSpread: 52f, ClubFore: 30f,
        ChainLift: 16f, ChainSpread: 68f, ChainTurn: 30f, ChainFore: 2f, Drop: 0.14f, Side: -0.12f, Roll: 6f,
        ClubFootZ: 0.06f, ClubFootX: 0.18f, ChainFootZ: -0.24f, ChainFootX: 0.24f);

    private static readonly Pose SwingPast = new(
        Torso: -18f, Twist: -54f, Head: 4f, Jaw: -24f, ClubLift: 44f, ClubSpread: 40f, ClubFore: 40f,
        ChainLift: -30f, ChainSpread: 62f, ChainTurn: -14f, ChainFore: 20f, Drop: 0.24f, Side: -0.24f, Roll: -12f,
        ClubFootZ: 0.34f, ClubFootX: 0.12f, ChainFootZ: -0.24f, ChainFootX: 0.30f, HeadTilt: 8f);

    private static readonly Pose SwingStumble = SwingPast with
    {
        Torso = -8f, Twist = -36f, Head = -12f, Drop = 0.10f, Side = -0.14f, Roll = 5f, ChainLift = -6f, ChainSpread = 36f,
        ClubLift = 16f, HeadTilt = -6f,
    };

    private static readonly Pose SwingSpent = new(
        Torso: -22f, Twist: -24f, Head: -10f, Jaw: -26f, ClubLift: 20f, ClubSpread: 14f, ClubFore: 24f,
        ChainLift: 6f, ChainSpread: 18f, ChainFore: 16f, Drop: 0.19f, Side: -0.12f, Roll: -4f, HeadTurn: 8f,
        ClubFootZ: 0.34f, ClubFootX: 0.12f, ChainFootZ: -0.24f, ChainFootX: 0.30f);

    // ---------------- Throw ----------------

    private static readonly Pose ThrowStep = new(
        Torso: 2f, Twist: -30f, Head: 8f, Jaw: -12f, ClubLift: -36f, ClubSpread: 40f, ClubTurn: 10f, ClubFore: 14f,
        ChainLift: -6f, ChainSpread: 20f, ChainTurn: -84f, ChainFore: 96f, Drop: 0.17f, Forward: -0.14f, Side: -0.14f, Roll: -4f,
        ClubFootZ: 0.22f, ClubFootX: 0.08f, ChainFootZ: -0.42f, ChainFootX: 0.24f);

    // Side on, weight far back: the hook arm drawn back and out, elbow at the shoulder, the club arm pointing at you.
    private static readonly Pose ThrowCock = new(
        Torso: 14f, Twist: -34f, Head: -2f, Jaw: -28f, ClubLift: -41f, ClubSpread: 41f, ClubTurn: 17f, ClubFore: -6f,
        ChainLift: 112f, ChainSpread: -36f, ChainTurn: -12f, ChainFore: 34f, Drop: 0.18f, Forward: -0.24f, Side: -0.18f, Roll: -10f,
        ClubFootZ: 0.32f, ClubFootX: 0.08f, ChainFootZ: -0.42f, ChainFootX: 0.24f, HeadTilt: 6f);

    private static readonly Pose ThrowRigid = ThrowCock with
    {
        Torso = 17f, Twist = -37f, Head = 1f, ChainLift = 115f, ChainTurn = -15f, ChainFore = 39f, Drop = 0.21f, Forward = -0.27f,
    };

    // Over the top: the elbow comes through high and on the outside of the head.
    private static readonly Pose ThrowOver = new(
        Torso: -2f, Twist: -10f, Head: 0f, Jaw: -30f, ClubLift: 6f, ClubSpread: 46f, ClubFore: 24f,
        ChainLift: 130f, ChainSpread: -18f, ChainTurn: 8f, ChainFore: 44f, Drop: 0.08f, Forward: 0.04f,
        ClubFootZ: 0.32f, ClubFootX: 0.08f, ChainFootZ: -0.42f, ChainFootX: 0.24f);

    private static readonly Pose ThrowOut = new(
        Torso: -18f, Twist: 22f, Head: 8f, Jaw: -30f, ClubLift: -40f, ClubSpread: 52f, ClubFore: 8f,
        ChainLift: 92f, ChainSpread: 4f, ChainTurn: -14f, ChainFore: 8f, Drop: 0.18f, Forward: 0.18f, Side: 0.08f, Roll: 4f,
        ClubFootZ: 0.36f, ClubFootX: 0.08f, ChainFootZ: -0.40f, ChainFootX: 0.24f);

    private static readonly Pose ThrowFollow = ThrowOut with
    {
        Torso = -32f, Twist = 36f, Head = 20f, ChainLift = 70f, ChainTurn = -20f, ClubLift = -56f, Drop = 0.27f, Forward = 0.24f,
        ChainFootZ = -0.22f, HeadTilt = -6f,
    };

    private static readonly Pose ThrowBounce = ThrowFollow with
    {
        Torso = -18f, Twist = 24f, Head = 4f, ChainLift = 90f, ClubLift = -30f, Drop = 0.16f, ChainFootZ = -0.22f,
    };

    private static readonly Pose ThrowHeld = ThrowBounce with { Torso = -22f, Twist = 26f, ChainLift = 84f, Drop = 0.20f };

    private static readonly Pose ThrowHaul = new(
        Torso: 19f, Twist: -34f, Head: -8f, Jaw: -30f, ClubLift: -27f, ClubSpread: 53f, ClubTurn: 30f, ClubFore: -8f,
        ChainLift: -46f, ChainSpread: 24f, ChainTurn: 24f, ChainFore: 106f, Drop: 0.23f, Forward: -0.24f, Side: -0.12f, Roll: -6f,
        ClubFootZ: 0.36f, ClubFootX: 0.08f, ChainFootZ: -0.36f, ChainFootX: 0.24f, HeadTilt: 6f);

    private static readonly Pose ThrowSpent = new(
        Torso: -20f, Twist: -8f, Head: -10f, Jaw: -24f, ClubLift: 18f, ClubSpread: 12f, ClubFore: 24f,
        ChainLift: 20f, ChainSpread: 16f, ChainFore: 20f, Drop: 0.17f, Forward: -0.02f,
        ClubFootZ: 0.26f, ClubFootX: 0.08f, ChainFootZ: -0.30f, ChainFootX: 0.20f);

    private const float Tick = 1f / SimulationClock.TicksPerSecond;

    /// <summary>Turns of the whirled chain before it comes down.</summary>
    public static float WhirlTurns(GormMotion motion) => motion.Phase2 ? 1f : 1.5f;

    private static float DropTicks(GormMotion motion) => motion.Phase2 ? 7f : 9f;

    /// <summary>Whether this probe draws the motion (the three attacks that still had the old movement).</summary>
    public static bool Handles(GormMotion motion) => GormStrikes.Handles(motion);

    /// <summary>Progress of the swing wind-up at which the whirl is over and the chain comes down.</summary>
    public static float DropStart(GormMotion motion) => 1f - (DropTicks(motion) * Tick / Seconds(motion));

    /// <summary>
    /// The turns of all parts for <paramref name="motion"/>; <paramref name="since"/> and <paramref name="fromStuck"/>
    /// as in <see cref="GormStrikes.Turns"/>.
    /// </summary>
    public static void Turns(Rig rig, GormMotion motion, float since, bool fromStuck, Span<Matrix4x4> turns)
    {
        ArgumentNullException.ThrowIfNull(rig);
        var pose = At(motion, since, fromStuck);
        if (motion.State == GormState.Swinging)
        {
            pose = AtHitHeight(rig, pose);
        }
        else if (motion is { State: GormState.WindingUp, Attack: GormAttack.Swing } && motion.Progress > DropStart(motion))
        {
            // The last ticks of the wind-up draw the chain down from overhead to where the sweep starts, out to the side
            // first and then round in front - so that it is at hit height from the first tick in which it can hit.
            var u = Down(motion, (motion.Progress - DropStart(motion)) * Seconds(motion));
            var low = AtHitHeight(rig, Sweep(-MathF.PI / 2f));
            var across = Pose.Mix(pose, low, u);
            pose = across with { ChainTurn = pose.ChainTurn + ((low.ChainTurn - pose.ChainTurn) * u * u) };
        }

        Span<GormJoint> joints = stackalloc GormJoint[GormPose.Parts.Count];
        joints.Clear();
        Set(joints, GormPose.Torso, new(pose.Torso, 0f, pose.Twist));
        Set(joints, GormPose.Jaw, new(pose.Jaw));
        Set(joints, GormPose.ClubUpperArm, new(pose.ClubLift, pose.ClubSpread, pose.ClubTurn));
        Set(joints, GormPose.ClubForearm, new(pose.ClubFore));
        Set(joints, GormPose.ChainUpperArm, new(pose.ChainLift, pose.ChainSpread, pose.ChainTurn));
        Set(joints, GormPose.ChainForearm, new(pose.ChainFore));
        GormPose.Turns(joints, turns);
        turns[GormPose.IndexOf(GormPose.Head)] = Rig.Lift(pose.Head)
            * Matrix4x4.CreateRotationZ(-pose.HeadTilt * MathF.PI / 180f)
            * Matrix4x4.CreateRotationY((pose.HeadTurn - (0.8f * pose.Twist)) * MathF.PI / 180f);
        Stand(rig, motion, since, fromStuck, pose, turns);
    }

    private static void Stand(Rig rig, GormMotion motion, float since, bool fromStuck, Pose pose, Span<Matrix4x4> turns)
    {
        var torso = GormPose.IndexOf(GormPose.Torso);
        var turned = turns[torso] * Matrix4x4.CreateRotationZ(-pose.Roll * MathF.PI / 180f);
        var clubLift = FootLift(motion, since, fromStuck, true);
        var chainLift = FootLift(motion, since, fromStuck, false);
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
    private static Pose AtHitHeight(Rig rig, Pose pose)
    {
        var (low, high) = (-10f, 70f);
        for (var i = 0; i < 14; i++)
        {
            var middle = (low + high) / 2f;
            if (FistHeight(rig, pose with { ChainLift = middle }) > 1.12f)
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
    private static float FootLift(GormMotion motion, float since, bool fromStuck, bool club)
    {
        var before = At(motion, since - (3f * Tick), fromStuck, -3f * Tick);
        var after = At(motion, since + (3f * Tick), fromStuck, 3f * Tick);
        var moved = club
            ? MathF.Abs(after.ClubFootZ - before.ClubFootZ) + MathF.Abs(after.ClubFootX - before.ClubFootX)
            : MathF.Abs(after.ChainFootZ - before.ChainFootZ) + MathF.Abs(after.ChainFootX - before.ChainFootX);
        return MathF.Min(0.09f, moved * 0.6f);
    }

    // Seconds each state lasts in the game's standard values - for the foot lift and the last ticks of the swing.
    private static float Seconds(GormMotion motion)
    {
        var faster = motion.Phase2 ? 1.4f : 1f;
        return motion.State switch
        {
            GormState.WindingUp => (motion.Attack switch { GormAttack.Hammer => 0.8f, GormAttack.Swing => 0.6f, _ => 0.5f }) / faster,
            GormState.Swinging => 0.6f / faster,
            GormState.Stuck => 2f,
            GormState.Recovering => 1.2f / faster,
            _ => 1f,
        };
    }

    // Each group of parts looks at the keys a little earlier or later. The offset fades out at both ends, so a state
    // starts and ends with every part in the key pose (the hit tick in particular).
    private static Pose Overlap(ReadOnlySpan<Key> keys, float time, Lead lead, float fade, float end)
    {
        var window = Math.Clamp(MathF.Min(time, end - time) / fade, 0f, 1f);
        var hips = Between(time + (lead.Hips * window), keys);
        var feet = Between(time + (lead.Feet * window), keys);
        var chest = Between(time + (lead.Chest * window), keys);
        var head = Between(time + (lead.Head * window), keys);
        var clubUpper = Between(time + (lead.ClubUpper * window), keys);
        var clubFore = Between(time + (lead.ClubFore * window), keys);
        var chainUpper = Between(time + (lead.ChainUpper * window), keys);
        var chainFore = Between(time + (lead.ChainFore * window), keys);
        return new(
            chest.Torso, chest.Twist, head.Head, head.Jaw,
            clubUpper.ClubLift, clubUpper.ClubSpread, clubUpper.ClubTurn, clubFore.ClubFore,
            chainUpper.ChainLift, chainUpper.ChainSpread, chainUpper.ChainTurn, chainFore.ChainFore,
            hips.Drop, hips.Forward, hips.Side, hips.Roll,
            feet.ClubFootZ, feet.ClubFootX, feet.ChainFootZ, feet.ChainFootX,
            head.HeadTurn, head.HeadTilt);
    }

    private static Pose WindUp(ReadOnlySpan<Key> keys, float p) => Overlap(keys, p, WindUpLead, 0.12f, 1f);

    private static Pose Recover(ReadOnlySpan<Key> keys, float p) => Overlap(keys, p, RecoverLead, 0.1f, 1f);

    private static Pose Hit(ReadOnlySpan<Key> keys, float t) => Overlap(keys, t, HitLead, 3f * Tick, 100f);

    private static Pose At(GormMotion motion, float since, bool fromStuck, float shifted = 0f)
    {
        var rest = motion.Phase2 ? Rest2 : Rest;
        var p = Math.Clamp(motion.Progress + (shifted / Seconds(motion)), 0f, 1f);
        var t = MathF.Max(0f, since);
        return (motion.Attack, motion.State) switch
        {
            (GormAttack.Hammer, GormState.WindingUp) => WindUp(
            [
                new(0f, rest), new(0.20f, HammerBack), new(0.36f, HammerRise, Ease.In), new(0.52f, HammerApex, Ease.Out),
                new(0.81f, HammerCocked), new(0.90f, HammerStrike, Ease.In), new(1f, HammerImpact, Ease.Line),
            ], p),
            (GormAttack.Hammer, GormState.Slamming) => Breathe(t, Hit(
            [
                new(0f, HammerImpact), new(4f * Tick, HammerCrush, Ease.Out), new(12f * Tick, HammerBounce),
                new(24f * Tick, HammerSettle), new(38f * Tick, HammerSettle),
            ], t), 1.4f),
            (GormAttack.Hammer, GormState.Stuck) => Recover(
            [
                new(0f, HammerSettle), new(0.05f, HammerStuck), new(0.23f, HammerStuck), new(0.32f, HammerTug, Ease.Out),
                new(0.41f, HammerStuck, Ease.In), new(0.51f, HammerStuck), new(0.60f, HammerTug, Ease.Out),
                new(0.69f, HammerStuck, Ease.In), new(0.79f, HammerStuck), new(0.95f, HammerTug, Ease.Out),
                new(1f, HammerTug),
            ], p),
            (GormAttack.Hammer, GormState.Recovering) when fromStuck => Recover(
            [
                new(0f, HammerTug), new(0.14f, HammerWrench, Ease.Out), new(0.24f, HammerWrench),
                new(0.42f, HammerSpent), new(0.56f, HammerSpent with { Torso = -16f, Drop = 0.14f, Head = -4f }),
                new(0.70f, HammerSpent), new(1f, rest),
            ], p),
            (GormAttack.Hammer, GormState.Recovering) => Recover(
            [
                new(0f, HammerSettle), new(0.20f, HammerDrag), new(0.40f, HammerHaul, Ease.In), new(0.54f, HammerSpent, Ease.Out),
                new(0.66f, HammerSpent with { Torso = -16f, Drop = 0.14f, Head = -4f }), new(1f, rest),
            ], p),
            (GormAttack.Swing, GormState.WindingUp) => Whirl(motion, p, WindUp(
            [
                new(0f, rest), new(0.12f, SwingCoil), new(0.25f, SwingRise, Ease.In), new(0.41f, SwingHigh, Ease.Out),
                new(0.64f, SwingHigh),
                new(0.80f, SwingLoad), new(1f, SwingLoad),
            ], p)),
            (GormAttack.Swing, GormState.Swinging) => Sweep(motion.SwingAngle ?? 0f),
            (GormAttack.Swing, GormState.Recovering) => Recover(
            [
                new(0f, SwingTo), new(0.16f, SwingPast, Ease.Out), new(0.30f, SwingStumble), new(0.44f, SwingSpent),
                new(0.56f, SwingSpent with { Torso = -16f, Drop = 0.14f, Head = -4f }), new(0.68f, SwingSpent), new(1f, rest),
            ], p),
            (GormAttack.Throw, GormState.WindingUp) => WindUp(
            [
                new(0f, rest), new(0.20f, ThrowStep), new(0.45f, ThrowCock, Ease.Out), new(0.74f, ThrowRigid),
                new(0.87f, ThrowOver, Ease.In), new(1f, ThrowOut, Ease.Line),
            ], p),
            (GormAttack.Throw, GormState.Throwing) => Hit(
            [
                new(0f, ThrowOut), new(7f * Tick, ThrowFollow, Ease.Out), new(16f * Tick, ThrowBounce), new(28f * Tick, ThrowHeld),
            ], t),
            (GormAttack.Throw, GormState.Recovering) => Recover(
            [
                new(0f, ThrowHeld), new(0.19f, ThrowHaul, Ease.Out), new(0.31f, ThrowHaul with { Torso = 12f, Drop = 0.18f, ClubLift = -4f, ClubTurn = 14f, ClubFore = 22f }),
                new(0.50f, ThrowSpent), new(0.66f, ThrowSpent with { Torso = -15f, Drop = 0.13f, Head = -4f }), new(1f, rest),
            ], p),
            _ => rest,
        };
    }

    // While the chain whirls overhead the whole body swings against it: hips and shoulders circle opposite the hook,
    // the head stays on the player.
    private static Pose Whirl(GormMotion motion, float p, Pose pose)
    {
        var whirl = MathF.Min(1f, (p - GormPose.SwingArmRaised) / (DropStart(motion) - GormPose.SwingArmRaised));
        var weight = Math.Clamp(MathF.Min((p - 0.30f) / 0.12f, (0.86f - p) / 0.12f), 0f, 1f);
        var angle = (-MathF.PI / 2f) - ((1f - whirl) * WhirlTurns(motion) * 2f * MathF.PI);
        var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
        return pose with
        {
            Side = pose.Side + (0.12f * weight * sin),
            Forward = pose.Forward - (0.07f * weight * cos),
            Roll = pose.Roll + (8f * weight * sin),
            Torso = pose.Torso + (7f * weight * cos),
            Twist = pose.Twist + (9f * weight * sin),
            HeadTilt = pose.HeadTilt - (6f * weight * sin),
            ChainLift = pose.ChainLift + (10f * weight * cos),
        };
    }

    // The sweep: the chain arm follows Core's angle; hips run ahead of it, head behind, the body leans away from the
    // chain and drops in the middle.
    private static Pose Sweep(float angle)
    {
        var u = Math.Clamp((angle / MathF.PI) + 0.5f, 0f, 1f);
        static float S(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - (2f * x));
        }

        var body = Pose.Mix(SwingFrom, SwingTo, S(u));
        var hips = Pose.Mix(SwingFrom, SwingTo, S(u + 0.18f));
        var head = Pose.Mix(SwingFrom, SwingTo, S(u - 0.15f));
        var dip = MathF.Sin(u * MathF.PI);
        return body with
        {
            ChainTurn = GormPose.ArmTurn(angle) - body.Twist,
            Torso = body.Torso - (6f * dip),
            Drop = body.Drop + (0.07f * dip),
            Side = hips.Side,
            Roll = hips.Roll,
            Head = head.Head - (6f * dip),
            HeadTilt = -8f * dip,
        };
    }

    private static float Down(GormMotion motion, float since)
    {
        var u = Math.Clamp((since + Tick) / (DropTicks(motion) * Tick), 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    private static Pose Breathe(float t, Pose pose, float perSecond)
    {
        var breath = MathF.Sin(t * perSecond * 2f * MathF.PI) * Math.Clamp((t - 0.7f) * 3f, 0f, 1f);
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
