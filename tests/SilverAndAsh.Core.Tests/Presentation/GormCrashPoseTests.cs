using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1253: a charge that ends on a wall has a pose of its own, not the skid of a charge that ran out.</summary>
public class GormCrashPoseTests
{
    private static GormJoint[] Joints(GormChargeEnding ending, float progress)
    {
        var motion = new GormMotion(GormState.Recovering, GormAttack.Charge, progress, true, 0f, 0f, null, 30, true, ending);
        var joints = new GormJoint[GormPose.Parts.Count];
        GormPose.Joints(motion, joints);
        return joints;
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.2f)]
    [InlineData(0.3f)]
    public void The_crash_into_a_wall_is_not_posed_like_running_out(float progress) =>
        Assert.False(Joints(GormChargeEnding.Crashed, progress).SequenceEqual(Joints(GormChargeEnding.RanOut, progress)));

    [Fact]
    public void The_crash_ends_in_his_rest_like_every_other_end()
    {
        var last = Joints(GormChargeEnding.Crashed, 1f);
        var rest = Joints(GormChargeEnding.RanOut, 1f);

        Assert.Equal(rest, last);
    }
}
