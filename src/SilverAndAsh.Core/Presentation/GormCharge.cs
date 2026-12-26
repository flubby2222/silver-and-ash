using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The picture of Gorm's charge (issue #1241 part 2): the turns of all parts of the figure and how far it must move so the
/// lowest boot stays on the floor. The poses and their times are <see cref="GormChargePose"/>'s, where the rules read his
/// head from, too (issue #1562) - here they are only laid onto the parts of the model.
/// </summary>
public static class GormCharge
{
    /// <summary>Ticks of one double step of the run.</summary>
    public const int StrideTicks = GormChargePose.StrideTicks;

    /// <summary>Ticks of one step (one foot lands every step).</summary>
    public const int StepTicks = GormChargePose.StepTicks;

    /// <summary>Ticks over which the pose of the run takes over from the walk (or the load).</summary>
    public const int RampTicks = GormChargePose.RampTicks;

    /// <summary>Whether the pose of <paramref name="motion"/> is this class's: the warning, the run, the rest after a run.</summary>
    public static bool Handles(GormMotion motion) => GormChargePose.Handles(motion.Attack, motion.State, motion.ChargeEnding);

    /// <summary>
    /// The angle of every part (order of <see cref="GormPose.Parts"/>) for <paramref name="motion"/>, which
    /// <see cref="Handles"/> must say yes to.
    /// </summary>
    public static void Joints(GormMotion motion, Span<GormJoint> joints)
    {
        Span<GormJoint> walk = stackalloc GormJoint[GormPose.Parts.Count];
        GormPose.Walking(motion with { State = GormState.Walking, Attack = null }, walk);
        GormPose.Lay(GormChargePose.At(MomentOf(motion), GormPose.BodyOf(walk)), joints);
    }

    /// <summary>
    /// How far the figure moves up (negative: down), metres, so the lowest point of his boots stays where it is at rest:
    /// crouched and in his stride the hips sink, in the flight of every step they rise. Zero when he does not charge.
    /// </summary>
    public static float FigureLift(Rig rig, GormMotion motion)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return Handles(motion) ? GormChargePose.HipLift(MomentOf(motion), SkeletonOf(rig)) : 0f;
    }

    /// <summary>How far the hips are up in the flight of this tick of the run, metres.</summary>
    public static float HopAt(int chargeTicks) => GormChargePose.HopAt(chargeTicks);

    /// <summary>How deep the body sags at this tick of the run (0..1): fast down in the landing, slowly up again.</summary>
    public static float SagAt(int chargeTicks) => GormChargePose.SagAt(chargeTicks);

    /// <summary>
    /// The turn of a thigh (lift, spread, turn) that puts it where <paramref name="lift"/> and <paramref name="spread"/>
    /// would put it in the world - whatever the torso <paramref name="torso"/> does to the leg it hangs from.
    /// </summary>
    public static GormJoint Held(float lift, float spread, float side, GormJoint torso) => GormChargePose.Held(lift, spread, side, torso);

    /// <summary>The line from his boots to his head as the model file has it.</summary>
    internal static GormSkeleton SkeletonOf(Rig rig)
    {
        Vector3 Pivot(string part) => rig.Pivots[GormPose.IndexOf(part)];
        return new(
            Pivot(GormPose.Torso), Pivot(GormPose.Head),
            Pivot(GormPose.ThighClubSide), Pivot(GormPose.ShinClubSide), Pivot(GormPose.ThighChainSide), Pivot(GormPose.ShinChainSide));
    }

    private static GormChargePose.Moment MomentOf(GormMotion motion) =>
        new(motion.State, motion.Progress, motion.Phase2, motion.ChargeTicks, motion.ChargeWarned, motion.ChargeEnding);
}
