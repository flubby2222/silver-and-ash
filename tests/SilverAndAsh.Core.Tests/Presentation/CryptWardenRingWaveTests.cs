using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The wave of light of the crypt warden's ring (issue #1566): where its front and its sparks are, tick by tick.</summary>
public class CryptWardenRingWaveTests
{
    private static readonly float RingRadius = Balance.Default.CryptWarden.RingRadius;

    [Fact]
    public void The_front_runs_from_the_warden_to_the_edge_of_the_circle_that_hurts_and_no_further()
    {
        var last = -1f;
        for (var age = 0; age < CryptWardenRingWave.SpreadTicks + CryptWardenRingWave.FadeTicks; age++)
        {
            var radius = CryptWardenRingWave.Radius(age, RingRadius);

            Assert.InRange(radius, MathF.Max(0f, last), RingRadius);
            last = radius;
        }

        Assert.Equal(0f, CryptWardenRingWave.Radius(0, RingRadius));
        Assert.Equal(RingRadius, CryptWardenRingWave.Radius(CryptWardenRingWave.SpreadTicks, RingRadius));
    }

    [Fact]
    public void The_wall_of_light_rises_holds_and_sinks_away()
    {
        var sunk = CryptWardenRingWave.SpreadTicks + CryptWardenRingWave.FadeTicks;

        Assert.InRange(CryptWardenRingWave.Height(1), 0.01f, CryptWardenRingWave.FullHeight - 0.01f);
        Assert.Equal(CryptWardenRingWave.FullHeight, CryptWardenRingWave.Height(CryptWardenRingWave.SpreadTicks - 1));
        Assert.InRange(CryptWardenRingWave.Height(sunk - 1), 0.01f, 0.05f);
        Assert.Equal(0f, CryptWardenRingWave.Height(sunk));
        Assert.False(CryptWardenRingWave.IsShowing(sunk));
        Assert.False(CryptWardenRingWave.IsShowing(-1));
        Assert.True(CryptWardenRingWave.IsShowing(1));
    }

    [Fact]
    public void Sparks_come_off_the_front_stay_above_the_floor_and_all_go_out()
    {
        var centre = new Vector3(3f, 1f, 5f);
        Span<RingSpark> sparks = stackalloc RingSpark[CryptWardenRingWave.MostSparks];
        var most = 0;
        for (var age = 1; CryptWardenRingWave.IsActive(age); age++)
        {
            var count = CryptWardenRingWave.Sparks(age, centre, RingRadius, sparks);
            most = Math.Max(most, count);
            foreach (var spark in sparks[..count])
            {
                Assert.True(spark.Centre.Y > centre.Y, $"Tick {age}: a spark below the floor, {spark.Centre}.");
                Assert.InRange(Vector2.Distance(new(spark.Centre.X, spark.Centre.Z), new(centre.X, centre.Z)), 0f, RingRadius + 0.5f);
            }
        }

        Assert.InRange(most, CryptWardenRingWave.SparksPerBurst, CryptWardenRingWave.MostSparks);
        var after = CryptWardenRingWave.SpreadTicks + CryptWardenRingWave.SpreadTicks;
        Assert.False(CryptWardenRingWave.IsActive(after));
        Assert.Equal(0, CryptWardenRingWave.Sparks(after, centre, RingRadius, sparks));
    }
}
