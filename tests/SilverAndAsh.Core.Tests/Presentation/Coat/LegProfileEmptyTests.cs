using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>The profile of a leg without any corner (issue #1135, mutation testing of #1374).</summary>
public class LegProfileEmptyTests
{
    private static readonly Joints Leg = new(new Point3d(0.1, 1.0, 0.05), new Point3d(0.02, 0.6, -0.03), new Point3d(-0.05, 0.1, 0.1));

    [Fact]
    public void A_leg_without_a_corner_reaches_nowhere_and_moves_nothing()
    {
        var profile = new LegProfile([], Leg);
        var inside = new Point3d(0.02, 0.6, -0.03);

        Assert.Equal(0.0, profile.Widest);
        Assert.Equal(0.0, profile.ReachAt(0.6, 1.0, 0.0));
        Assert.Equal(0.0, profile.ReachAt(0.4, 0.0, -1.0));
        Assert.Equal(inside, profile.PushOut(inside, 0.0, 1.0, 0.0));
    }
}
