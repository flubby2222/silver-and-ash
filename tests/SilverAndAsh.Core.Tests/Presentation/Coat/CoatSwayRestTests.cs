using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// Where the coat swings and where it rests (issue #1135, mutation testing of #1374): a coat made or reset hangs at rest, its
/// corners follow every tick, a standing hunter's coat glides back to rest exactly when it has stopped swinging, and the
/// corners at rest are the hanging ones. Every test drives the showroom's loop tick by tick, as the game draws it.
/// </summary>
public class CoatSwayRestTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    // The ticks where the parts of the loop end (Balance.Default: walks of 24 ticks).
    private static readonly long TurnedRight = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks;

    [Fact]
    public void A_new_coat_hangs_at_rest_on_a_hunter_at_the_origin_looking_along_z()
    {
        var sway = new CoatSway(coat.Rig);

        Assert.True(sway.AtRest);
        AssertAtRest(sway);
        Assert.Equal(coat.Rig.Hanging.Select(c => c.ToVector3()), coat.CornersOf(sway));

        sway.Step(Vector3.Zero, 0f);

        Assert.True(sway.AtRest);
        AssertAtRest(sway);
    }

    [Fact]
    public void Reset_hangs_a_swinging_coat_at_rest_again()
    {
        var sway = coat.AtLoopStart();
        HunterCoat.Run(sway, 0, TurnedRight + 12);
        var swinging = coat.CornersOf(sway);
        Assert.False(sway.AtRest);
        Assert.NotEqual(coat.Rig.Hanging.Select(c => c.ToVector3()), swinging);

        var start = ShowroomHunterCycle.Pose(0, HunterCoat.Hunter, HunterCoat.Player);
        sway.Reset(start.Position, start.Yaw);

        Assert.True(sway.AtRest);
        AssertAtRest(sway);
        Assert.Equal(coat.Rig.Hanging.Select(c => c.ToVector3()), coat.CornersOf(sway));
    }

    [Fact]
    public void The_corners_follow_the_links_every_tick_of_a_walk()
    {
        var sway = coat.AtLoopStart();
        var hanging = coat.Rig.Hanging.Select(c => c.ToVector3()).ToArray();
        HunterCoat.Run(sway, 0, TurnedRight);
        var before = coat.CornersOf(sway);
        var still = new List<long>();
        var farthest = 0f;
        for (var t = TurnedRight + 1; t <= TurnedRight + 24; t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            var corners = coat.CornersOf(sway);
            if (corners.SequenceEqual(before))
            {
                still.Add(t);
            }

            farthest = Math.Max(farthest, corners.Select((corner, c) => Vector3.Distance(corner, hanging[c])).Max());
            before = corners;
        }

        Assert.Empty(still);
        Assert.True(farthest > 0.05f, $"the corners moved {farthest:F4} m off the hanging coat");
    }

    [Fact]
    public void Walking_drags_the_lowest_corners_of_the_coat_behind_the_hunter()
    {
        var sway = coat.AtLoopStart();
        var hanging = coat.Rig.Hanging.Select(c => c.ToVector3()).ToArray();
        HunterCoat.Run(sway, 0, TurnedRight + 12);

        // The hunter walks along its own +z after the quarter turn: the hem hangs back, towards -z, in the corners as in the links.
        var corners = coat.CornersOf(sway);
        var lowest = Enumerable.Range(0, corners.Length).OrderBy(c => hanging[c].Y).Take(corners.Length / 10).ToArray();
        var lag = lowest.Average(c => corners[c].Z - hanging[c].Z);

        Assert.True(lag < -0.03, $"the lowest corners moved {lag:F4} m along the walk");
    }

    [Fact]
    public void A_coat_that_strays_less_than_a_tenth_of_a_millimetre_counts_as_at_rest_and_is_drawn_as_it_hangs()
    {
        // The hunter shifts 2/100 mm: the links follow a little, not yet 1e-4 m, so the coat is at rest although its links are not
        // exactly home - and its corners are the hanging ones, not the links' tiny shift.
        var sway = new CoatSway(coat.Rig);

        sway.Step(new Vector3(2e-5f, 0f, 0f), 0f);

        Assert.True(sway.AtRest);
        Assert.Contains(Enumerable.Range(0, CoatRig.Points), p => sway.Link(p) != coat.Rig.RestPoints[p]);
        Assert.Equal(coat.Rig.Hanging.Select(c => c.ToVector3()), coat.CornersOf(sway));
    }

    [Fact]
    public void A_standing_coat_glides_back_to_rest_exactly_once_it_has_stopped_swinging()
    {
        // Every tick of two loops where the hunter has kept its place and its way for three ticks (so the link moves of the two
        // ticks before are moves in the hunter's frame, too): while the coat is still swinging it swings, from the first tick where
        // no link moved more than the quiet tolerance it glides, and once it glides it goes on until it is at rest.
        var sway = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        var share = Balance.Default.Coat.Settle;
        var (poseTwoBefore, poseBefore) = (ShowroomHunterCycle.Pose(0, HunterCoat.Hunter, HunterCoat.Player), ShowroomHunterCycle.Pose(0, HunterCoat.Hunter, HunterCoat.Player));
        var (linksTwoBefore, linksBefore) = (Links(sway), Links(sway));
        var (gliding, swung, glided, wrong) = (false, 0, 0, new List<string>());
        for (var t = 1; t <= 2 * length; t++)
        {
            var pose = ShowroomHunterCycle.Pose(t, HunterCoat.Hunter, HunterCoat.Player);
            var wasAtRest = sway.AtRest;
            sway.Step(pose.Position, pose.Yaw);
            var links = Links(sway);
            var still = pose.Position == poseBefore.Position && pose.Yaw == poseBefore.Yaw;
            var steady = still && poseTwoBefore.Position == poseBefore.Position && poseTwoBefore.Yaw == poseBefore.Yaw;
            AssertAnchorsHome(links);
            if (!still)
            {
                gliding = false;
            }
            else if (!wasAtRest)
            {
                var glides = links.SequenceEqual(Glide(linksBefore, share));
                if (steady)
                {
                    var quiet = Enumerable.Range(0, CoatRig.Points).All(p => (linksBefore[p] - linksTwoBefore[p]).MaxAbs <= CoatSway.QuietTolerance);
                    if (glides != (gliding || quiet))
                    {
                        wrong.Add($"tick {t}: {(glides ? "glides" : "swings")}, {(gliding ? "was gliding" : quiet ? "quiet" : "not quiet")}");
                    }

                    swung += glides ? 0 : 1;
                    glided += glides ? 1 : 0;
                }

                gliding |= glides;
            }

            (poseTwoBefore, poseBefore, linksTwoBefore, linksBefore) = (poseBefore, pose, linksBefore, links);
        }

        Assert.Empty(wrong);
        Assert.True(swung > 0, "the coat never swung while the hunter stood");
        Assert.True(glided > 0, "the coat never glided back to rest");
    }

    [Fact]
    public void The_links_on_the_body_never_move()
    {
        var sway = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        for (var t = 1; t <= 2 * length; t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            AssertAnchorsHome(Links(sway));
        }
    }

    [Fact]
    public void Corners_need_room_for_every_corner_and_say_so()
    {
        var sway = new CoatSway(coat.Rig);
        var tooFew = new Vector3[coat.Rig.CornerCount - 1];

        var thrown = Assert.Throws<ArgumentException>(() => sway.Corners(tooFew));

        Assert.Equal("into", thrown.ParamName);
        Assert.StartsWith($"The coat has {coat.Rig.CornerCount} corners, the span {tooFew.Length}.", thrown.Message, StringComparison.Ordinal);
    }

    // Every link of the coat in the hunter's frame.
    private static Point3d[] Links(CoatSway sway) => [.. Enumerable.Range(0, CoatRig.Points).Select(sway.Link)];

    // What one tick of gliding does to the links of a standing hunter: a share of the way home, home once closer than a tenth of a millimetre.
    private Point3d[] Glide(Point3d[] links, double share) =>
    [
        .. links.Select((link, p) =>
        {
            var home = coat.Rig.RestPoints[p];
            var at = p % CoatRig.PerLane == 0 ? home : link + ((home - link) * share);
            return (at - home).MaxAbs < 1e-4 ? home : at;
        }),
    ];

    private void AssertAnchorsHome(Point3d[] links)
    {
        for (var p = 0; p < CoatRig.Points; p += CoatRig.PerLane)
        {
            Assert.Equal(coat.Rig.RestPoints[p], links[p]);
        }
    }

    private void AssertAtRest(CoatSway sway)
    {
        for (var p = 0; p < CoatRig.Points; p++)
        {
            Assert.Equal(coat.Rig.RestPoints[p], sway.Link(p));
        }
    }
}
