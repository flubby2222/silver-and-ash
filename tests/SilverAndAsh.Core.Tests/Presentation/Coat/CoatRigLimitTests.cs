using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// How close the coat's corners may come to the body, and how freely they follow the links (issue #1135): checked for
/// every corner of the hunter's coat.
/// </summary>
public class CoatRigLimitTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    // Below this a limit is the rest distance itself: a corner at rest must not be pushed by its own limit.
    private const double Below = 1e-6;

    [Fact]
    public void A_corner_may_come_as_close_to_sheath_and_hand_as_at_rest_but_never_closer_than_the_margin()
    {
        var rig = coat.Rig;
        var margin = (double)rig.Values.CornerMargin;
        var kept = 0;
        for (var c = 0; c < rig.CornerCount; c++)
        {
            var corner = rig.Corners[c];
            var limits = rig.CornerLimits[c];
            foreach (var (limit, rest) in new[] { (limits.Sheath, CoatBody.Sheath.Distance(corner)), (limits.Hand, CoatBody.Hand.Distance(corner)) })
            {
                var allowed = Math.Min(margin, rest);
                Assert.InRange(limit, allowed - Below, allowed);
                Assert.NotEqual(allowed, limit);
                kept += rest < margin ? 1 : 0;
            }
        }

        Assert.True(kept > 0, "No corner lies closer to sheath or hand than the margin.");
    }

    [Fact]
    public void A_corner_may_come_as_close_to_a_standing_leg_as_at_rest_and_one_in_the_leg_goes_to_its_surface()
    {
        var rig = coat.Rig;
        var margin = (double)rig.Values.CornerMargin;
        var cases = new int[3];
        for (var c = 0; c < rig.CornerCount; c++)
        {
            var corner = rig.Corners[c];
            for (var side = 0; side < 2; side++)
            {
                var leg = rig.Legs[side];
                var limit = side == 0 ? rig.CornerLimits[c].Left : rig.CornerLimits[c].Right;
                var (dx, dz, r) = leg.Around(corner);
                Assert.Equal(LegProfile.Covers(corner) && corner.Y < CoatBody.LegTopY, limit.Tested);
                Assert.Equal(dx / r, limit.WayX, 1e-9);
                Assert.Equal(dz / r, limit.WayZ, 1e-9);
                if (!limit.Tested)
                {
                    continue;
                }

                var gap = r - leg.ReachAt(corner.Y, dx, dz);
                var allowed = Math.Max(Math.Min(gap, margin), 0.0);
                var kind = gap <= 0 ? 0 : gap < margin ? 1 : 2;
                cases[kind]++;
                Assert.InRange(limit.Margin, Math.Max(allowed - Below, 0.0), allowed);
                if (kind > 0)
                {
                    Assert.NotEqual(allowed, limit.Margin);
                }
            }
        }

        Assert.All(cases, n => Assert.True(n > 0, "Each case (in the leg, closer than the margin, farther) needs a corner."));
    }

    [Fact]
    public void A_corner_follows_the_links_less_the_closer_it_lies_to_sheath_belt_and_hand()
    {
        var rig = coat.Rig;
        var values = rig.Values;
        var holding = coat.Shape.Holding.Select(Point3d.From).ToArray();
        var (above, clear) = (0, 0);
        for (var c = 0; c < rig.CornerCount; c++)
        {
            var corner = rig.Corners[c];
            var sheath = Math.Clamp(CoatBody.Sheath.Distance(corner) / values.SheathBlend, 0.0, 1.0);
            var belt = Math.Clamp((CoatBody.BeltY - corner.Y) / values.BeltBlend, 0.0, 1.0);
            var hand = Math.Clamp(holding.Min(h => (h - corner).Length) / values.HandBlend, 0.0, 1.0);
            Assert.Equal(Math.Min(sheath, Math.Min(belt, hand)), rig.Free[c], 1e-12);
            if (corner.Y >= CoatBody.BeltY)
            {
                above++;
                Assert.Equal(0.0, rig.Free[c]);
            }
            else if (sheath >= 1 && belt >= 1 && hand >= 1)
            {
                clear++;
                Assert.Equal(1.0, rig.Free[c]);
            }
        }

        Assert.True(above > 0 && clear > 0, $"Corners above the belt: {above}, clear of everything: {clear}.");
    }
}
