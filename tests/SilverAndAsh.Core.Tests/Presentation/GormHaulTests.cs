using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issues #1513 and #1534: after the throw he hauls the chain back from where the flight of the hook left him. Head and
/// picture both count the ticks the hook flew - one tick more or less and they would start from somewhere else. Real
/// flights of a few ticks, where every tick of the follow-through still moves him.
/// </summary>
public class GormHaulTests
{
    // What one tick of a throw looks like: to the rules (the head, seen from where he stands) and in the picture.
    private sealed record Moment(GormState State, float Progress, Vector3? Head, GormStrikeRun.Sample Drawn);

    private static List<Moment> Throw(float hookSpeed, bool phase2)
    {
        var moments = new List<Moment>();
        GormStrikeRun.Record(
            GormAttack.Throw,
            phase2,
            20f,
            Tough with { Gorm = Tough.Gorm with { HookSpeed = hookSpeed } },
            during: run =>
            {
                var gorm = run.Gorm;
                Vector3? head = gorm.ShotBodies.Count > 1 ? gorm.ShotBodies[1].Position - gorm.Position : null;
                moments.Add(new(gorm.State, gorm.StateProgress, head, run.Samples[^1]));
            });
        return moments;
    }

    [Theory]
    [InlineData(400f, false)]
    [InlineData(400f, true)]
    [InlineData(200f, false)]
    [InlineData(200f, true)]
    [InlineData(100f, false)]
    public void In_the_first_tick_of_the_haul_head_and_picture_are_where_the_last_tick_of_the_flight_left_them(float hookSpeed, bool phase2)
    {
        var moments = Throw(hookSpeed, phase2);
        var first = moments.FindIndex(moment => moment.State == GormState.Recovering);
        var (flying, hauling) = (moments[first - 1], moments[first]);

        Assert.Equal(GormState.Throwing, flying.State);
        Assert.Equal(0f, hauling.Progress);
        Assert.True(
            Vector3.Distance(flying.Head!.Value, hauling.Head!.Value) < 0.001f,
            $"Head from {flying.Head} to {hauling.Head}.");
        var jump = hauling.Drawn.Jump(flying.Drawn);
        Assert.True(jump < 0.001f, $"The picture moved {jump:0.0000} m.");
    }

    // The haul ends a fifth into the pause: until its last tick the way the hook flew still shows, from then on it does
    // not matter any more where the flight left him.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_last_tick_of_the_haul_still_comes_from_the_flight_and_the_next_one_no_more(bool phase2)
    {
        const float HaulEnds = 0.2f;
        var shortFlight = Throw(400f, phase2);
        var longFlight = Throw(100f, phase2);
        var last = shortFlight.FindLastIndex(moment => moment.State == GormState.Recovering && moment.Progress < HaulEnds);
        var lastOfLong = longFlight.FindLastIndex(moment => moment.State == GormState.Recovering && moment.Progress < HaulEnds);

        Assert.Equal(shortFlight[last].Progress, longFlight[lastOfLong].Progress);
        Assert.NotEqual(shortFlight[last].Head!.Value, longFlight[lastOfLong].Head!.Value);
        Assert.True(shortFlight[last].Drawn.Jump(longFlight[lastOfLong].Drawn) > 0f, "The picture forgot the flight early.");

        var (after, afterLong) = (shortFlight[last + 1], longFlight[lastOfLong + 1]);
        Assert.True(Vector3.Distance(after.Head!.Value, afterLong.Head!.Value) < 0.001f, $"{after.Head} and {afterLong.Head}.");
        var apart = after.Drawn.Jump(afterLong.Drawn);
        Assert.True(apart < 0.001f, $"The pictures are {apart:0.0000} m apart.");
    }
}
