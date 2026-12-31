using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// How the crypt warden swings from the pose of one blow into that of the next one (issue #1686), looked at in the class the rules
/// ask where his wound is (issue #1802).
/// </summary>
public class WardenBearingTests
{
    private const float Tick = SimulationClock.SecondsPerTick;

    // As WardenBearing: below so much of the pose there is nothing to swing from.
    private const float NearlyRest = 0.25f;

    private static readonly Vector3 Behind = new(0.3f, 0f, -2f);
    private static readonly Vector3 Beside = new(2f, 0f, -0.3f);

    [Theory]
    [InlineData(Weapon.Pistol, Weapon.HuntersAxe)]
    [InlineData(Weapon.HuntersAxe, Weapon.Pistol)]
    [InlineData(Weapon.Pistol, Weapon.Pistol)]
    public void The_harder_the_next_blow_is_than_what_he_shows_the_more_of_it_is_there_at_once(Weapon first, Weapon second)
    {
        var (swings, whole) = (0, 0);
        for (var wait = 13; wait < 36; wait++)
        {
            var (warden, bearing) = Struck(first, wait, out var last);
            if (!last.Frame.Active)
            {
                break;
            }

            bearing.OnHit(warden.Id, second, 0f, Beside, 0f);
            var next = bearing.RecoilOf(warden, Tick);
            Assert.True(next.Frame.Took);
            if (Reach(last) < NearlyRest)
            {
                whole++;
                Assert.Null(next.Swung);
                Assert.Equal(Weapons.StrikesHeavily(second, 0f) ? WardenBearing.HeavyStrength : 1f, next.Strength);
                continue;
            }

            swings++;
            var (from, to) = (last.Stance.Twist, WardenStance.Of(next).Twist);
            var harder = 1f - (last.Strength * Reach(last) / (next.Strength * Reach(next)));
            Assert.Equal(Math.Clamp(harder, 1f / WardenBearing.SwingOverTicks, 0.5f), (next.Stance.Twist - from) / (to - from), 0.01f);
            Assert.Equal(WardenBearing.SwingOverTicks, next.SwingLeft);
        }

        Assert.True(swings > 3 && whole > 0, $"{swings} swings, {whole} from rest: the test proves nothing.");
    }

    [Fact]
    public void After_its_ticks_the_swing_is_over_and_the_pose_is_the_one_of_the_last_blow()
    {
        var (warden, bearing) = Struck(Weapon.HuntersAxe, 14, out _);
        bearing.OnHit(warden.Id, Weapon.HuntersAxe, 0f, Beside, 0f);
        var now = bearing.RecoilOf(warden, Tick);
        for (var tick = 1; tick <= (int)WardenBearing.SwingOverTicks; tick++)
        {
            now = bearing.RecoilOf(warden, Tick);

            Assert.Equal(WardenBearing.SwingOverTicks - tick, now.SwingLeft, 0.01f);
        }

        Assert.True(now.Frame.Active, "The pose is gone already: the test proves nothing.");
        Assert.Equal(WardenStance.Of(now).Twist, now.Stance.Twist, 0.0001f);
        Assert.Equal(WardenStance.Of(now).Lean, now.Stance.Lean, 0.0001f);
    }

    [Fact]
    public void What_he_announces_ends_the_swing_with_the_pose()
    {
        // The same world twice: first when he begins to draw back, then with two blows shortly before.
        var (world, begins) = (Approach(), 0);
        while (world.CryptWardens[0].State != CryptWardenState.WindingUp)
        {
            world.Tick(PlayerInput.None);
            Assert.True(++begins < 600, "He never drew back.");
        }

        world = Approach();
        var warden = world.CryptWardens[0];
        var (bearing, announced, swinging) = (new WardenBearing(), 0, false);
        for (var tick = 1; tick <= begins + 5; tick++)
        {
            world.Tick(PlayerInput.None);
            if (tick == begins - 17 || tick == begins - 3)
            {
                var side = tick == begins - 3 ? new Vector3(2f, 0f, 0f) : new Vector3(0f, 0f, -2f);
                bearing.OnHit(warden.Id, Weapon.HuntersAxe, 0f, warden.Position + side, 0f);
            }

            var now = bearing.RecoilOf(warden, Tick);
            swinging |= now.SwingLeft > HitRecoilProfile.Warden.ReleaseTicks;
            if (warden.State == CryptWardenState.WindingUp)
            {
                announced++;
                Assert.True(now.SwingLeft <= MathF.Max(0f, HitRecoilProfile.Warden.ReleaseTicks - announced), $"tick {announced}: {now.SwingLeft}");
            }
        }

        Assert.True(swinging && announced > 3, "No swing was running: the test proves nothing.");
    }

    [Theory]
    [InlineData(-0.03f, -0.05f, 0.02f)]   // as deep as the fall itself lays it, no higher
    [InlineData(-0.03f, -0.03f, 0f)]
    [InlineData(0.4f, -0.05f, 0.05f)]     // the fall holds it in the air: up to the floor
    [InlineData(0.4f, 0.1f, 0f)]
    public void Falling_the_staff_is_lifted_only_as_far_as_the_fall_wants_it(float fallen, float shown, float lifted)
    {
        const int Pole = 16;
        Struck(Weapon.HuntersAxe, 3, out var recoil);
        var frames = Enumerable.Repeat(Matrix4x4.Identity, CryptWardenSwing.PartCount).ToArray();
        frames[Pole] = Lying(shown);

        WardenRecoilPose.KeepStaffUp(recoil, new Fall(fallen), 5f, frames);

        Assert.True(recoil.Frame.Active);
        Assert.Equal(shown + lifted, frames[Pole].Translation.Y, 0.0001f);
    }

    private static Matrix4x4 Lying(float height) => Matrix4x4.CreateRotationX(MathF.PI / 2f) * Matrix4x4.CreateTranslation(0f, height, 0f);

    private static float Reach(WardenRecoil recoil) => MathF.Max(MathF.Abs(recoil.Frame.Body), MathF.Abs(recoil.Frame.Head));

    // A warden struck from behind, so many ticks later.
    private static (CryptWarden Warden, WardenBearing Bearing) Struck(Weapon weapon, int ticks, out WardenRecoil last)
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Balance.Default);
        var bearing = new WardenBearing();
        bearing.OnHit(warden.Id, weapon, 0f, Behind, 0f);
        last = default;
        for (var tick = 0; tick < ticks; tick++)
        {
            last = bearing.RecoilOf(warden, Tick);
        }

        return (warden, bearing);
    }

    private static GameWorld Approach()
    {
        var hall = string.Join('\n', Enumerable.Range(0, 11).Select(row => row == 4 ? ".....P....." : "..........."));
        return new GameWorld(LevelParser.Parse(hall).WithEnemies([], [], null, [(5, 7)]), 3, Balance.Default);
    }

    private sealed class Fall(float height) : IWardenFall
    {
        public void Frames(float ticks, Span<Matrix4x4> frames) => frames.Fill(Lying(height));
    }
}
