using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The strike of the hunter's axe (<see cref="AxeStrike"/>, issues #1103 and #1541): a blow that lands bites and sticks, a blow that
/// misses runs on - and until the impact nobody can tell which. Checked in the frames the game draws, one per tick of the swing.
/// </summary>
public class AxeStrikeTests
{
    private const float Tolerance = 0.0001f;

    // The middle of the head, in the axe's file.
    private static readonly Vector3 Head = new(0f, 0.05f, 0.30f);

    /// <summary>The poses of one swing, one per tick, from tick 0 to its end.</summary>
    private static List<FistPose> Frames(bool lands, float windUp = 0f)
    {
        var strike = DrawnAxe.Begun(windUp, lands);
        var frames = new List<FistPose>();
        for (var tick = 0; tick <= 34; tick++)
        {
            strike.Step(MathF.Min(1f, tick / AxeStrike.SwingTicks), tick == 0 ? windUp : 0f);
            frames.Add(strike.Pose);
        }

        return frames;
    }

    private static List<float> HeadSteps(List<FistPose> frames)
    {
        var places = frames.Select(pose => Vector3.Transform(Head, DrawnAxe.Axe(pose))).ToList();
        return places.Zip(places.Skip(1), Vector3.Distance).ToList();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.6f)]
    [InlineData(1f)]
    public void Until_the_impact_a_blow_that_lands_and_one_that_misses_look_the_same(float windUp)
    {
        var (hit, miss) = (Frames(lands: true, windUp), Frames(lands: false, windUp));

        Assert.Equal(miss[..9], hit[..9]);      // ticks 0 to 8, the impact is at 8.4
        Assert.NotEqual(miss[10], hit[10]);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void The_axe_that_lands_sticks_and_the_one_that_misses_never_stands_still(float windUp)
    {
        // "It only waves the axe about" was the last refusal before round 6. From tick 10 to 15 the axe sticks in what it hit.
        var (hit, miss) = (HeadSteps(Frames(lands: true, windUp)), HeadSteps(Frames(lands: false, windUp)));

        Assert.All(hit[10..15], step => Assert.True(step < 0.012f, $"The stuck axe moves {step:0.0000} m in a tick."));
        Assert.True(miss[8..11].Min() > 0.015f, $"The axe that misses stops at the impact: {miss[8..11].Min():0.0000} m in a tick.");
        Assert.True(miss[10..20].Sum() > 3f * hit[10..15].Sum(), $"through {miss[10..20].Sum():0.000} m, into {hit[10..15].Sum():0.000} m");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void The_axe_comes_down_onto_the_height_of_the_crosshair_from_above(float windUp)
    {
        var strike = DrawnAxe.Begun(windUp, lands: true);
        strike.Step(4.2f / AxeStrike.SwingTicks, 0f);
        var raised = Vector3.Transform(Head, DrawnAxe.Axe(strike.Pose));
        strike.Step(AxeStrike.ImpactTick / AxeStrike.SwingTicks, 0f);
        var down = Vector3.Transform(Head, DrawnAxe.Axe(strike.Pose));

        Assert.True(raised.Y / raised.Z > (down.Y / down.Z) + 0.3f, $"raised {raised}, impact {down}");
        Assert.True(MathF.Abs(MathF.Atan2(down.X, down.Z)) < 15f * MathF.PI / 180f, $"The head comes down {down}, beside the line of sight.");
        Assert.True(MathF.Abs(MathF.Atan2(down.Y, down.Z)) < 15f * MathF.PI / 180f, $"The head comes down {down}, over or under the line of sight.");
        Assert.True(down.Z > raised.Z + 0.05f, "The blow goes forward, away from the eye.");
    }

    [Fact]
    public void The_fully_charged_strike_goes_further_down_than_the_quick_one()
    {
        var (quick, charged) = (DrawnAxe.Begun(0f, true), DrawnAxe.Begun(1f, true));
        foreach (var strike in (AxeStrike[])[quick, charged])
        {
            strike.Step(9.8f / AxeStrike.SwingTicks, 0f);
        }

        Assert.Equal(51f, quick.Pose.Pitch, 0.1f);
        Assert.Equal(55f, charged.Pose.Pitch, 0.1f);
    }

    [Fact]
    public void A_new_swing_forgets_that_the_last_one_landed()
    {
        var strike = DrawnAxe.Begun(0f, lands: true);
        Assert.True(strike.Landed);
        strike.Step(1f, 0f);
        strike.Begin(0f);

        Assert.False(strike.Landed);
        strike.Step(11.4f / AxeStrike.SwingTicks, 0f);
        Assert.Equal(64f, strike.Pose.Pitch, 0.1f);
    }

    [Fact]
    public void The_swing_and_its_impact_are_those_of_the_weapon()
    {
        // The table is written for the axe's cooldown of today; the impact is where the hit-stop puts it for every weapon.
        var seconds = WeaponPose.SwingSeconds(WeaponKind.HuntersAxe, Balance.Default.HuntersAxe.Cooldown);

        Assert.Equal(AxeStrike.SwingTicks, seconds * SimulationClock.TicksPerSecond, 0.01f);
        Assert.Equal(AxeStrike.ImpactTick, HitStop.SecondsToImpact(WeaponKind.HuntersAxe, Balance.Default.HuntersAxe.Cooldown) * SimulationClock.TicksPerSecond, 0.01f);
    }
}
