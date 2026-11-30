using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The kick of the rifle and the blunderbuss and their muzzle blast (issue #878): the curves of the approved probe (round 4 of
/// issue #839), the clock that runs them in the real time of the frames, the muzzle point against the model file, and the
/// blast and smoke the two weapons now make. The reach in a real course of play is checked in
/// <see cref="LongWeaponRealMotionTests"/>.
/// </summary>
public class LongWeaponRecoilTests
{
    public static TheoryData<WeaponKind> Weapons => new(LongWeaponPose.Kinds);

    private static LongWeaponKick Kick(WeaponKind kind) => LongWeaponPose.Hold(kind)!.Kick;

    [Fact]
    public void The_rifle_kicks_for_12_ticks_without_settling_and_the_blunderbuss_for_30_ticks_swinging_past_rest()
    {
        // The two approved versions (docs/design/abnahmen.md): "Gewehr, Rückstoß: A, 12 Ticks" and "Donnerbüchse, Rückstoß: B, 30 Ticks".
        Assert.Equal(12, Kick(WeaponKind.Rifle).Ticks);
        Assert.Equal(0f, Kick(WeaponKind.Rifle).Settle);
        Assert.Equal(30, Kick(WeaponKind.Blunderbuss).Ticks);
        Assert.True(Kick(WeaponKind.Blunderbuss).Settle > 0f);
    }

    [Fact]
    public void The_kicks_push_the_hand_back_and_up_and_lift_the_muzzle_by_the_approved_values()
    {
        // Pinned (issue #881): the approved kicks of round 4 of issue #839 - the rifle 45 mm back, 6 mm up, 5 degrees; the
        // blunderbuss 55 mm back, 16 mm up, 12 degrees. The reach tests would also pass with a weaker kick, but that is not the
        // approved picture.
        var rifle = Kick(WeaponKind.Rifle);
        Assert.Equal(new Vector3(0f, 0.006f, -0.045f), rifle.Shift);
        Assert.Equal(5f, rifle.LiftDegrees);

        var blunderbuss = Kick(WeaponKind.Blunderbuss);
        Assert.Equal(new Vector3(0f, 0.016f, -0.055f), blunderbuss.Shift);
        Assert.Equal(12f, blunderbuss.LiftDegrees);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_kick_is_full_at_the_shot_and_gone_after_its_ticks(WeaponKind kind)
    {
        var kick = Kick(kind);

        Assert.Equal(1f, kick.Amount(0f), 1e-6f);
        Assert.Equal(0f, kick.Amount(kick.Ticks));
        Assert.Equal(0f, kick.Amount(kick.Ticks + 40));
        Assert.Equal(0f, kick.Amount(-1f));
    }

    [Fact]
    public void The_rifle_only_eases_back_and_the_blunderbuss_swings_a_little_past_rest()
    {
        var rifle = Kick(WeaponKind.Rifle);
        for (var tick = 0; tick < rifle.Ticks; tick++)
        {
            Assert.True(rifle.Amount(tick) >= rifle.Amount(tick + 1), $"The rifle's kick rises at tick {tick}.");
            Assert.True(rifle.Amount(tick) >= 0f, $"The rifle's kick swings past rest at tick {tick}.");
        }

        var blunderbuss = Kick(WeaponKind.Blunderbuss);
        var lowest = Enumerable.Range(0, blunderbuss.Ticks).Min(tick => blunderbuss.Amount(tick));
        Assert.True(lowest < 0f, "The blunderbuss swings past its place.");
        Assert.True(lowest > -0.1f, "...but only a little.");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_hand_is_where_it_rests_without_a_kick_and_pushed_back_and_lifted_at_the_shot(WeaponKind kind)
    {
        var hold = LongWeaponPose.Hold(kind)!;
        var rest = Vector3.Transform(Vector3.Zero, LongWeaponPose.Hand(kind));
        var shot = Vector3.Transform(Vector3.Zero, LongWeaponPose.Hand(kind, 1f));
        var muzzleAtRest = Vector3.Transform(new Vector3(0f, 0f, 0.3f), LongWeaponPose.Weapon(kind));
        var muzzleAtShot = Vector3.Transform(new Vector3(0f, 0f, 0.3f), LongWeaponPose.Weapon(kind, 1f));

        Assert.Equal(hold.Grip, rest);
        Assert.Equal(hold.Grip + hold.Kick.Shift, shot);
        Assert.True(shot.Z < rest.Z, "The kick pushes the hand back.");
        Assert.True(muzzleAtShot.Y > muzzleAtRest.Y, "The kick lifts the muzzle.");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_sleeve_follows_the_kicking_hand_and_rests_when_the_kick_is_over(WeaponKind kind)
    {
        var pivot = new Vector3(0f, 0f, 0.05f);

        Assert.Equal(Matrix4x4.Identity, LongWeaponPose.Forearm(kind, pivot), new MatrixComparer());
        Assert.NotEqual(Matrix4x4.Identity, LongWeaponPose.Forearm(kind, pivot, 1f), new MatrixComparer());
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_muzzle_is_the_front_of_the_gun_in_the_file(WeaponKind kind)
    {
        var gun = WeaponPoseTests.Triangles(LongWeaponPose.Hold(kind)!.File).Single(part => part.Name == LongWeaponPose.Gun);
        var front = gun.Corners.Max(corner => corner.Z);
        var tip = gun.Corners.Where(corner => corner.Z > front - 0.006f).ToArray();
        var middle = new Vector3(tip.Average(c => c.X), tip.Average(c => c.Y), tip.Average(c => c.Z));
        var muzzle = LongWeaponPose.Hold(kind)!.Muzzle;

        Assert.True(Vector3.Distance(middle, muzzle) < 0.001f, $"{kind}: the muzzle {muzzle} lies {Vector3.Distance(middle, muzzle) * 1000f:0.0} mm from the front of the file {middle}.");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_clock_gives_the_full_kick_in_the_frame_of_the_shot_however_short_it_is(WeaponKind kind)
    {
        var clock = new LongWeaponRecoilClock();
        clock.Fire(kind);
        clock.Step(0.0001f);

        Assert.Equal(1f, clock.Amount(kind), 1e-6f);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_clock_runs_the_kick_in_ticks_and_stops_after_its_last(WeaponKind kind)
    {
        var kick = Kick(kind);
        var clock = new LongWeaponRecoilClock();
        clock.Fire(kind);
        clock.Step(SimulationClock.SecondsPerTick);   // the frame of the shot
        for (var tick = 1; tick < kick.Ticks; tick++)
        {
            clock.Step(SimulationClock.SecondsPerTick);
            Assert.Equal(kick.Amount(tick), clock.Amount(kind), 1e-3f);
        }

        clock.Step(SimulationClock.SecondsPerTick);
        Assert.Equal(0f, clock.Amount(kind));
    }

    [Fact]
    public void A_new_shot_starts_the_kick_over_and_another_weapon_in_hand_shows_none()
    {
        var clock = new LongWeaponRecoilClock();
        clock.Fire(WeaponKind.Rifle);
        clock.Step(0.001f);
        for (var tick = 0; tick < 5; tick++)
        {
            clock.Step(SimulationClock.SecondsPerTick);
        }

        Assert.True(clock.Amount(WeaponKind.Rifle) < 1f);
        Assert.Equal(0f, clock.Amount(WeaponKind.Blunderbuss));

        clock.Fire(WeaponKind.Rifle);
        clock.Step(0.001f);
        Assert.Equal(1f, clock.Amount(WeaponKind.Rifle), 1e-6f);
    }

    [Fact]
    public void A_shot_of_a_weapon_without_a_kick_starts_nothing()
    {
        var clock = new LongWeaponRecoilClock();
        clock.Fire(WeaponKind.Pistol);
        clock.Step(0.001f);

        Assert.Equal(0f, clock.Amount(WeaponKind.Pistol));
        Assert.Equal(0f, clock.Amount(WeaponKind.Rifle));
    }

    [Theory]
    [InlineData(WeaponKind.Pistol, true)]
    [InlineData(WeaponKind.Rifle, true)]
    [InlineData(WeaponKind.Blunderbuss, true)]
    [InlineData(WeaponKind.SilverBlade, false)]
    [InlineData(WeaponKind.StakeCrossbow, false)]
    [InlineData(WeaponKind.ThrowingKnives, false)]
    public void Only_the_guns_make_a_muzzle_blast(WeaponKind weapon, bool expected)
    {
        Assert.Equal(expected, MuzzleBlast.Has(weapon));
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void A_shot_of_a_long_weapon_leaves_a_cloud_at_its_muzzle(WeaponKind kind)
    {
        var smoke = new MuzzleSmoke();
        var muzzle = new Vector3(0.12f, -0.07f, 0.466f);
        smoke.Fire(new ShotFired(0, Vector3.Zero, Vector3.UnitZ, false, kind), muzzle, new Vector2(-0.8821f, 0.4711f));

        Assert.Single(smoke.Clouds);
        Assert.False(smoke.Clouds[0].Consecrated);
    }

    private sealed class MatrixComparer : IEqualityComparer<Matrix4x4>
    {
        public bool Equals(Matrix4x4 a, Matrix4x4 b)
        {
            return Math.Abs(a.M11 - b.M11) < 1e-5f && Math.Abs(a.M12 - b.M12) < 1e-5f && Math.Abs(a.M13 - b.M13) < 1e-5f &&
                   Math.Abs(a.M21 - b.M21) < 1e-5f && Math.Abs(a.M22 - b.M22) < 1e-5f && Math.Abs(a.M23 - b.M23) < 1e-5f &&
                   Math.Abs(a.M31 - b.M31) < 1e-5f && Math.Abs(a.M32 - b.M32) < 1e-5f && Math.Abs(a.M33 - b.M33) < 1e-5f &&
                   Math.Abs(a.M41 - b.M41) < 1e-5f && Math.Abs(a.M42 - b.M42) < 1e-5f && Math.Abs(a.M43 - b.M43) < 1e-5f;
        }

        public int GetHashCode(Matrix4x4 value) => 0;
    }
}
