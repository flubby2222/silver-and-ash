using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Gorm's roar into phase 2 (issue #1241, the designer's sample #1230, variant B): he crouches and gathers himself,
/// rears up with his arms thrown wide into a Y, settles and roars with a trembling body - then comes back to his
/// phase-2 rest. The whole motion is laid over the roaring state, whatever its length: the sections below are weights
/// (the designer's ticks), the progress of the state (<see cref="Gorm.StateProgress"/>, from <c>roarTime</c> in
/// assets/balance.json) is spread over them. So it always fills the whole roar - never shorter - and follows the balance
/// value. Pure presentation: the figure's pose and how far it must sink so the feet stay on the floor.
/// </summary>
public static class GormRoar
{
    /// <summary>How a section runs: <c>Smooth</c> eases in and out, <c>Out</c> comes in fast and brakes softly, <c>Hold</c> stays at the target.</summary>
    private enum Run
    {
        Smooth,
        Out,
        Hold,
    }

    private sealed record Section(float Weight, Run Run, IReadOnlyDictionary<string, GormJoint>? Target, bool Trembles = false);

    /// <summary>Crouched deep: back bowed, club arm up out of the floor, thighs and shins bent (the hips sink, see <see cref="FigureLift"/>).</summary>
    private static readonly IReadOnlyDictionary<string, GormJoint> Crouch = new Dictionary<string, GormJoint>
    {
        [GormPose.Torso] = new(-32f, 0f, 10f), [GormPose.Head] = new(-8f, 0f, -8f), [GormPose.Jaw] = new(-4f),
        [GormPose.ClubUpperArm] = new(-10f, 16f), [GormPose.ChainUpperArm] = new(-30f, 16f),
        [GormPose.ClubForearm] = new(95f), [GormPose.ChainForearm] = new(36f),
        [GormPose.ThighClubSide] = new(55f, 14f), [GormPose.ThighChainSide] = new(55f, 14f),
        [GormPose.ShinClubSide] = new(-75f), [GormPose.ShinChainSide] = new(-75f),
    };

    /// <summary>Reared up, a little too far (the overswing): chest out, head thrown back, jaw wide, arms in a wide Y.</summary>
    private static readonly IReadOnlyDictionary<string, GormJoint> Rear = new Dictionary<string, GormJoint>
    {
        [GormPose.Torso] = new(28f), [GormPose.Head] = new(50f), [GormPose.Jaw] = new(-54f),
        [GormPose.ClubUpperArm] = new(10f, 132f), [GormPose.ChainUpperArm] = new(10f, 132f),
        [GormPose.ThighClubSide] = new(0f, 14f), [GormPose.ThighChainSide] = new(0f, 14f),
    };

    /// <summary>The roar held: a little less far back than the overswing, legs planted wide.</summary>
    private static readonly IReadOnlyDictionary<string, GormJoint> Held = new Dictionary<string, GormJoint>
    {
        [GormPose.Torso] = new(22f), [GormPose.Head] = new(42f), [GormPose.Jaw] = new(-48f),
        [GormPose.ClubUpperArm] = new(14f, 124f), [GormPose.ChainUpperArm] = new(14f, 124f),
        [GormPose.ThighClubSide] = new(0f, 14f), [GormPose.ThighChainSide] = new(0f, 14f),
    };

    // The weights are the designer's ticks (60 a second) for a roar of about 1.7 s; the roar of the game is spread over
    // them. Crouch 16, rear up 12, settle 8, roar 54, back to rest 14.
    private const float CrouchWeight = 16f;
    private const float RearWeight = 12f;
    private const float SettleWeight = 8f;
    private const float RoarWeight = 54f;
    private const float BackWeight = 14f;

    /// <summary>The sum of the weights.</summary>
    private const float Total = CrouchWeight + RearWeight + SettleWeight + RoarWeight + BackWeight;

    /// <summary>
    /// Where in the roaring state (0..1) he has reared up and his jaw is wide - the roar sounds and the ground
    /// trembles from here (<see cref="Gameplay.GormRoarBroke"/>, sent by <c>Gorm</c> in the tick that reaches it).
    /// </summary>
    public const float OpenAt = (CrouchWeight + RearWeight) / Total;

    /// <summary>Where in the roaring state (0..1) he stops roaring and goes back.</summary>
    public const float RoarEnds = (Total - BackWeight) / Total;

    // The trembling of the roaring body: designer's weights, 12 Hz at the weight's own pace.
    private const float TremorPeriod = 5f;
    private const float TremorSecondPeriod = 4f;
    private const float TremorFadeIn = 4f;
    private const float TremorFadeOut = 8f;

    // The soles of his boots (in the file, around the pivot of the shin on his club side; mirrored for the other):
    // the lowest points of the boot, the ball of the foot and the heel.
    private static readonly ImmutableArray<Vector3> SoleClubSide =
    [
        new(-0.02f, -0.599f, 0.149f), new(-0.161f, -0.587f, 0.153f), new(0.121f, -0.587f, 0.153f),
        new(-0.02f, -0.577f, -0.082f), new(-0.02f, -0.536f, -0.289f), new(-0.02f, -0.569f, 0.217f), new(-0.161f, -0.587f, 0.153f), new(0.121f, -0.587f, 0.153f), new(-0.02f, -0.419f, -0.308f), new(-0.008f, -0.17f, -0.282f), new(-0.002f, -0.03f, 0.222f),
    ];

    /// <summary>The sole points of the boot on his club side (see <see cref="GormStrikes"/>, which places his feet).</summary>
    internal static ImmutableArray<Vector3> SoleCorners => SoleClubSide;

    private static readonly ImmutableArray<Section> Sections =
    [
        new(CrouchWeight, Run.Smooth, Crouch),
        new(RearWeight, Run.Out, Rear),
        new(SettleWeight, Run.Smooth, Held),
        new(RoarWeight, Run.Hold, Held, Trembles: true),
        new(BackWeight, Run.Smooth, null),
    ];

    /// <summary>
    /// The angle of every part (order of <see cref="GormPose.Parts"/>) at <paramref name="progress"/> of the roar (0..1),
    /// starting and ending at <paramref name="rest"/>.
    /// </summary>
    public static void Joints(float progress, IReadOnlyDictionary<string, GormJoint> rest, Span<GormJoint> joints)
    {
        ArgumentNullException.ThrowIfNull(rest);
        var time = Math.Clamp(progress, 0f, 1f) * Total;
        var start = 0f;
        var from = rest;
        for (var i = 0; i < Sections.Length; i++)
        {
            var section = Sections[i];
            if (time > start + section.Weight && i < Sections.Length - 1)
            {
                start += section.Weight;
                from = section.Target ?? rest;
                continue;
            }

            var u = Math.Clamp((time - start) / section.Weight, 0f, 1f);
            Fill(joints, from, section.Target ?? rest, Ease(section.Run, u));
            if (section.Trembles)
            {
                Shake(joints, u * section.Weight, u);
            }

            return;
        }
    }

    /// <summary>
    /// How far the figure moves up (negative: down), metres, so the lowest point of his boots stays where it is at rest:
    /// crouched, the hips sink and the feet stay on the floor. Zero when he is not roaring.
    /// </summary>
    public static float FigureLift(Rig rig, GormMotion motion)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (motion.State != GormState.Roaring)
        {
            return 0f;
        }

        return SoleHeight(rig, motion with { Progress = 0f }) - SoleHeight(rig, motion);
    }

    /// <summary>The lowest point of his boots (height above the figure's origin) in the pose of <paramref name="motion"/>.</summary>
    public static float SoleHeight(Rig rig, GormMotion motion)
    {
        Span<GormJoint> joints = stackalloc GormJoint[GormPose.Parts.Count];
        GormPose.Joints(motion, joints);
        return SoleHeight(rig, joints);
    }

    /// <summary>The lowest point of his boots (height above the figure's origin) with the parts turned as <paramref name="joints"/> say.</summary>
    public static float SoleHeight(Rig rig, ReadOnlySpan<GormJoint> joints)
    {
        ArgumentNullException.ThrowIfNull(rig);
        Span<Matrix4x4> turns = stackalloc Matrix4x4[GormPose.Parts.Count];
        Span<Matrix4x4> frames = stackalloc Matrix4x4[GormPose.Parts.Count];
        GormPose.Turns(joints, turns);
        rig.Pose(turns, Matrix4x4.Identity, frames);

        var low = float.MaxValue;
        foreach (var (name, mirror) in new[] { (GormPose.ShinClubSide, 1f), (GormPose.ShinChainSide, -1f) })
        {
            var frame = frames[GormPose.IndexOf(name)];
            foreach (var sole in SoleClubSide)
            {
                low = MathF.Min(low, Vector3.Transform(new Vector3(sole.X * mirror, sole.Y, sole.Z), frame).Y);
            }
        }

        return low;
    }

    private static void Fill(Span<GormJoint> joints, IReadOnlyDictionary<string, GormJoint> from, IReadOnlyDictionary<string, GormJoint> to, float amount)
    {
        for (var i = 0; i < GormPose.Parts.Count; i++)
        {
            var name = GormPose.Parts[i].Name;
            joints[i] = GormJoint.Blend(from.GetValueOrDefault(name), to.GetValueOrDefault(name), amount);
        }
    }

    private static float Ease(Run run, float u) => run switch
    {
        Run.Smooth => u * u * (3f - (2f * u)),
        Run.Out => 1f - MathF.Pow(1f - u, 3f),
        _ => 1f,
    };

    // The body trembles while he roars: torso, head, arms and jaw shake at 12 Hz, the jaw rattles; it fades in at the
    // start and out before he goes back, and is weaker towards the end.
    private static void Shake(Span<GormJoint> joints, float ticks, float u)
    {
        var strength = (1f - (0.6f * u)) *
            MathF.Min(1f, ticks / TremorFadeIn) * MathF.Min(1f, (RoarWeight - ticks) / TremorFadeOut);
        var a = MathF.Sin(2f * MathF.PI * ticks / TremorPeriod);
        var b = MathF.Sin((2f * MathF.PI * ticks / TremorSecondPeriod) + 1f);
        AddLift(joints, GormPose.Torso, 2.56f * strength * a);
        AddLift(joints, GormPose.Head, 1.92f * strength * b);
        AddLift(joints, GormPose.Jaw, -5.6f * strength * (0.5f + (0.5f * b)));
        AddLift(joints, GormPose.ClubUpperArm, 4f * strength * b);
        AddLift(joints, GormPose.ChainUpperArm, 4f * strength * a);
        var club = GormPose.IndexOf(GormPose.ClubUpperArm);
        var chain = GormPose.IndexOf(GormPose.ChainUpperArm);
        joints[club] = joints[club] with { Spread = joints[club].Spread + (3f * strength * a) };
        joints[chain] = joints[chain] with { Spread = joints[chain].Spread + (3f * strength * b) };
    }

    private static void AddLift(Span<GormJoint> joints, string name, float lift)
    {
        var index = GormPose.IndexOf(name);
        joints[index] = joints[index] with { Lift = joints[index].Lift + lift };
    }
}
