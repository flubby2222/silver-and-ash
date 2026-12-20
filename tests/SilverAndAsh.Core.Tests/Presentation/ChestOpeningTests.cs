using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The opening of the chest (issue #1338). The expected numbers come from the motion study's own script (version B,
/// issue #1336: design/proben/animation/kiste-entriegeln-1336/probe.py), evaluated at these ticks; the tests drive the
/// table tick by tick.
/// </summary>
public class ChestOpeningTests
{
    private const float Tolerance = 0.0002f;
    private static readonly Vector3 PadlockRest = new(0f, 0.375f, 0.4f);
    private static readonly Vector3 HaspRest = new(0f, 0.36f, 0.4f);

    [Fact]
    public void A_locked_chest_takes_42_ticks_to_unlatch_and_24_for_the_lid_an_unlocked_one_only_the_lid()
    {
        Assert.Equal(66, ChestOpening.TotalTicks(hadLock: true));
        Assert.Equal(24, ChestOpening.TotalTicks(hadLock: false));
    }

    [Fact]
    public void The_lid_of_a_locked_chest_stays_shut_while_the_lock_goes_and_ends_at_113_degrees()
    {
        for (var tick = 0; tick <= ChestOpening.LockTicks; tick++)
        {
            Assert.Equal(0f, ChestOpening.LidDegrees(tick, hadLock: true), Tolerance);
        }

        Assert.Equal(1.4f, ChestOpening.LidDegrees(ChestOpening.LockTicks + 7, hadLock: true), Tolerance); // the crack
        Assert.Equal(0f, ChestOpening.LidDegrees(ChestOpening.LockTicks + 10, hadLock: true), Tolerance); // falls back
        Assert.Equal(113f, ChestOpening.LidDegrees(ChestOpening.TotalTicks(true), hadLock: true), Tolerance);
        Assert.Equal(113f, ChestOpening.LidDegrees(ChestOpening.TotalTicks(true) + 50, hadLock: true), Tolerance);
    }

    [Fact]
    public void An_unlocked_chests_lid_starts_at_once_and_follows_the_same_curve()
    {
        Assert.Equal(24.5931f, ChestOpening.LidDegrees(17, hadLock: false), 0.001f);
        Assert.Equal(24.5931f, ChestOpening.LidDegrees(ChestOpening.LockTicks + 17, hadLock: true), 0.001f);
        Assert.Equal(113f, ChestOpening.LidDegrees(24, hadLock: false), Tolerance);
    }

    [Fact]
    public void The_lid_never_goes_back_down_once_it_slams_open()
    {
        var before = 0f;
        for (var tick = 10; tick <= ChestOpening.LidTicks; tick++)
        {
            var now = ChestOpening.LidDegrees(tick, hadLock: false);
            Assert.True(now >= before, $"Tick {tick}: {now} < {before}");
            before = now;
        }
    }

    [Fact]
    public void The_lock_is_gone_after_42_ticks_not_before()
    {
        Assert.True(ChestOpening.LockVisible(41));
        Assert.False(ChestOpening.LockVisible(42));
        Assert.False(ChestOpening.LockVisible(66));
    }

    [Theory]
    [InlineData(0, 0f, 0.375f, 0.4f)]
    [InlineData(3, 0f, 0.375f, 0.415f)]
    [InlineData(9, 0f, 0.375f, 0.445f)]
    [InlineData(13, 0f, 0.375f, 0.45f)]
    [InlineData(30, 0.05f, 0.34097f, 0.48269f)]
    [InlineData(38, 0.13f, 0.10245f, 0.535f)]
    public void The_padlock_sits_where_the_study_puts_it(int tick, float x, float y, float z)
    {
        var pivot = Vector3.Transform(Vector3.Zero, ChestOpening.PadlockTurn(tick)) + PadlockRest;

        Assert.Equal(x, pivot.X, Tolerance);
        Assert.Equal(y, pivot.Y, Tolerance);
        Assert.Equal(z, pivot.Z, Tolerance);
    }

    [Theory]
    [InlineData(0, 0f)]
    [InlineData(13, 31.8525f)]
    [InlineData(30, 73.1693f)]
    [InlineData(38, 89.1693f)]
    public void The_padlock_turns_about_the_depth_axis_by_the_study_angle(int tick, float degrees)
    {
        var turn = ChestOpening.PadlockTurn(tick);
        var side = Vector3.Transform(Vector3.UnitX, turn) - Vector3.Transform(Vector3.Zero, turn);

        Assert.Equal(MathF.Cos(degrees * MathF.PI / 180f), side.X, Tolerance);
        Assert.Equal(MathF.Sin(degrees * MathF.PI / 180f), side.Y, Tolerance);
        Assert.Equal(0f, side.Z, Tolerance);
    }

    [Theory]
    [InlineData(0, 0f, 0.36f, 0.4f)]
    [InlineData(3, 0f, 0.375f, 0.415f)]
    [InlineData(13, 0f, 0.375f, 0.45f)]
    [InlineData(30, 0.05f, 0.34097f, 0.48269f)]
    [InlineData(38, 0.13f, 0.10245f, 0.535f)]
    public void The_hasp_sits_where_the_study_puts_it(int tick, float x, float y, float z)
    {
        var pivot = Vector3.Transform(Vector3.Zero, ChestOpening.HaspTurn(tick)) + HaspRest;

        Assert.Equal(x, pivot.X, Tolerance);
        Assert.Equal(y, pivot.Y, Tolerance);
        Assert.Equal(z, pivot.Z, Tolerance);
    }

    [Fact]
    public void The_hasp_tips_outwards_up_to_74_degrees_and_then_back_a_little()
    {
        // Its upper end (0, 0.14, 0 from the pivot) starts straight up; tipped about x by 74 degrees it leans towards +z.
        var top = new Vector3(0f, 0.14f, 0f);
        var at9 = Vector3.Transform(top, ChestOpening.HaspTurn(9)) - Vector3.Transform(Vector3.Zero, ChestOpening.HaspTurn(9));
        var at13 = Vector3.Transform(top, ChestOpening.HaspTurn(13)) - Vector3.Transform(Vector3.Zero, ChestOpening.HaspTurn(13));

        Assert.Equal(0.14f * MathF.Cos(74f * MathF.PI / 180f), at9.Y, Tolerance);
        Assert.Equal(0.14f * MathF.Sin(74f * MathF.PI / 180f), at9.Z, Tolerance);
        Assert.True(at13.Z < at9.Z, "After tick 9 the hasp falls back a little.");
    }
}
