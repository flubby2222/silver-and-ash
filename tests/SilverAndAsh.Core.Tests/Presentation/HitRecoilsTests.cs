using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The clock and the turn of the hit reaction (issue #1022), the same for every kind of enemy.</summary>
public class HitRecoilsTests
{
    private const float Tick = SimulationClock.SecondsPerTick;

    // The attacker stands in front of an enemy at the origin that faces +z, and behind it.
    private static readonly Vector3 InFront = new(0f, 0f, 3f);
    private static readonly Vector3 Behind = new(0f, 0f, -3f);

    // The tables of the two judged variants (design probe #1022), tick by tick: ghoul B, bat A.
    [Theory]
    [InlineData(false, 0, 1f)]
    [InlineData(false, 2, 1f)]
    [InlineData(false, 3, 0.73f)]
    [InlineData(false, 4, 0.51f)]
    [InlineData(false, 6, 0.18f)]
    [InlineData(false, 8, 0.02f)]
    [InlineData(false, 9, -0.16f)]
    [InlineData(false, 10, -0.22f)]
    [InlineData(true, 0, 1f)]
    [InlineData(true, 3, 1f)]
    [InlineData(true, 4, 0.98f)]
    [InlineData(true, 6, 0.82f)]
    [InlineData(true, 8, 0.57f)]
    [InlineData(true, 10, 0.30f)]
    [InlineData(true, 13, -0.10f)]
    [InlineData(true, 16, 0f)]
    public void The_pose_goes_back_as_in_the_judged_table(bool bat, int tick, float expected)
    {
        var profile = bat ? HitRecoilProfile.Bat : HitRecoilProfile.Ghoul;
        Assert.Equal(expected, profile.Envelope(tick), 0.01f);
    }

    [Fact]
    public void The_head_of_the_ghoul_follows_three_ticks_later_and_both_end_at_rest()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        var frames = Play(recoils, InFront, 20);

        Assert.Equal(1f, frames[0].Body);
        Assert.Equal(1f, frames[0].Head);
        Assert.Equal(frames[3].Body, frames[6].Head, 0.001f);
        Assert.True(frames[14].Active);
        Assert.False(frames[15].Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_pose_is_full_in_the_very_frame_of_the_hit(bool bat)
    {
        var recoils = new HitRecoils(bat ? HitRecoilProfile.Bat : HitRecoilProfile.Ghoul);
        Assert.False(Show(recoils).Active);

        recoils.Hit(1, Weapon.Pistol, InFront, 0f);
        var frame = Show(recoils);

        Assert.True(frame.Active);
        Assert.True(frame.Took);
        Assert.Equal(1f, frame.Body);
        // Thrown away from the attacker: in the enemy's own space to the back.
        Assert.Equal(-1f, frame.Push.Z, 0.001f);
    }

    // A melee swing needs a moment to arrive: the pose stands from the hit on and comes back only from the impact.
    [Fact]
    public void In_melee_the_pose_holds_until_the_swing_arrives()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Club, InFront, 10f * Tick);
        var frames = Enumerable.Range(0, 30).Select(_ => Show(recoils)).ToList();

        Assert.All(frames.Take(11), frame => Assert.Equal(1f, frame.Body, 0.001f));
        Assert.InRange(frames[16].Body, 0.01f, 0.7f);
    }

    [Fact]
    public void A_hit_stop_holds_the_pose()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        Play(recoils, InFront, 4);
        var held = Show(recoils, seconds: 0f);

        Assert.Equal(held.Body, Show(recoils, seconds: 0f).Body);
        Assert.True(Show(recoils).Body < held.Body);
    }

    [Fact]
    public void Three_quick_hits_move_it_in_every_tick_and_each_further_one_kicks()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        var frames = new List<RecoilFrame>();
        for (var tick = 0; tick < 40; tick++)
        {
            // Hits at ticks 0, 11 and 22: within the length of the reaction of the one before.
            if (tick is 0 or 11 or 22)
            {
                recoils.Hit(1, Weapon.Pistol, InFront, 0f);
            }

            frames.Add(Show(recoils));
        }

        Assert.Equal(1f, frames[11].Body, HitRecoilProfile.Ghoul.FollowUpStrength == 1f ? 0.001f : 0.26f);
        Assert.Equal(1f, frames[11].Kick);
        Assert.Equal(1f, frames[22].Kick);
        Assert.NotEqual(frames[11].Side, frames[22].Side);
        // No stretch of the reaction stands still.
        for (var tick = 1; tick < 34; tick++)
        {
            var (a, b) = (frames[tick - 1], frames[tick]);
            var stands = a.Body == b.Body && a.Head == b.Head && a.Kick == b.Kick;
            // Only the hold at full right after a hit, and the last hit's hold.
            Assert.True(!stands || b.Body > 0.99f * HitRecoilProfile.Ghoul.FollowUpStrength, $"Frozen at tick {tick}.");
        }
    }

    // A second hit that comes at once does not throw the body again: it only kicks.
    [Fact]
    public void A_hit_right_after_one_only_kicks()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        Play(recoils, InFront, 4);
        recoils.Hit(1, Weapon.Pistol, InFront, 0f);
        var frame = Show(recoils);

        Assert.Equal(HitRecoilProfile.Ghoul.Envelope(4f), frame.Body, 0.001f);
        Assert.Equal(1f, frame.Kick);
    }

    [Fact]
    public void Only_a_blow_moves_it_not_what_burns()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.CleansingFlame, InFront, 0f);
        var frame = Show(recoils);

        Assert.False(frame.Active);
        Assert.False(frame.Took);
    }

    [Fact]
    public void It_turns_to_an_attacker_behind_it_and_lets_go_again()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var yaws = Enumerable.Range(0, 40).Select(_ => Show(recoils).Yaw).ToList();

        Assert.Equal(0f, yaws[0]);
        Assert.Equal(MathF.PI, MathF.Abs(yaws[14]), 0.01f);
        Assert.Equal(0f, yaws[39], 0.001f);
        AssertNoFlip(yaws, 0.65f);
    }

    // The world turns on while the enemy is turned half round: the shown yaw must not jump from one side to the other.
    [Fact]
    public void Half_a_turn_off_the_world_it_does_not_flip_sides()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var yaws = new List<float>();
        for (var tick = 0; tick < 40; tick++)
        {
            // Wobbling about the facing, so the offset wobbles about half a turn.
            yaws.Add(Show(recoils, worldYaw: tick % 2 == 0 ? 0.02f : -0.02f).Yaw);
        }

        AssertNoFlip(yaws, 0.65f);
    }

    [Fact]
    public void A_stunned_enemy_is_thrown_but_does_not_turn()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var frames = Enumerable.Range(0, 20).Select(_ => Show(recoils, canTurn: false)).ToList();

        Assert.True(frames[0].Active);
        Assert.All(frames, frame => Assert.Equal(0f, frame.Yaw));
        Assert.Equal(1f, frames[0].Push.Z, 0.001f);
    }

    [Fact]
    public void While_it_announces_something_a_hit_does_not_move_it()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var frame = Show(recoils, free: false);

        Assert.False(frame.Active);
        Assert.False(frame.Took);
        Assert.Equal(0f, frame.Yaw);
    }

    // What is still running when the announcement begins gives way within a few ticks - and not in one.
    [Fact]
    public void A_running_reaction_gives_way_to_an_announcement()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        Play(recoils, InFront, 2);
        var frames = Enumerable.Range(0, 8).Select(_ => Show(recoils, free: false)).ToList();

        Assert.InRange(frames[0].Body, 0.2f, 0.95f);
        Assert.True(frames[1].Body < frames[0].Body);
        Assert.All(frames.Skip((int)HitRecoilProfile.Ghoul.ReleaseTicks), frame => Assert.False(frame.Active));
    }

    // A turn goes back to the world's facing slower than the pose: half a turn in four ticks would be a jump.
    [Fact]
    public void A_turned_enemy_wheels_back_over_the_ticks_of_a_turn_back()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var yaws = Enumerable.Range(0, 16).Select(_ => Show(recoils).Yaw).ToList();
        yaws.AddRange(Enumerable.Range(0, 14).Select(_ => Show(recoils, free: false).Yaw));

        Assert.Equal(0f, yaws[^1], 0.001f);
        AssertNoFlip(yaws, 0.65f);
    }

    [Fact]
    public void A_dead_enemy_stays_turned_as_it_was()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Pistol, Behind, 0f);
        var turned = Enumerable.Range(0, 8).Select(_ => Show(recoils).Yaw).ToList()[^1];
        Assert.InRange(MathF.Abs(turned), 0.3f, 3f);

        var after = Enumerable.Range(0, 20).Select(_ => Show(recoils, dead: true)).ToList();

        Assert.All(after, frame => Assert.False(frame.Active));
        Assert.All(after, frame => Assert.Equal(turned, frame.Yaw, 0.001f));
    }

    private static void AssertNoFlip(IReadOnlyList<float> yaws, float most)
    {
        for (var i = 1; i < yaws.Count; i++)
        {
            var step = MathF.Abs(MathF.IEEERemainder(yaws[i] - yaws[i - 1], MathF.Tau));
            Assert.True(step < most, $"Tick {i} turns by {step} radians.");
        }
    }

    private static List<RecoilFrame> Play(HitRecoils recoils, Vector3 attacker, int ticks)
    {
        recoils.Hit(1, Weapon.Pistol, attacker, 0f);
        return Enumerable.Range(0, ticks).Select(_ => Show(recoils)).ToList();
    }

    private static RecoilFrame Show(
        HitRecoils recoils, float worldYaw = 0f, float seconds = Tick, bool free = true, bool canTurn = true, bool dead = false) =>
        recoils.Show(1, Vector3.Zero, worldYaw, seconds, free, canTurn, dead);
}
