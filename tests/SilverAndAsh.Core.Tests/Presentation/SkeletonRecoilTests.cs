using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using static SilverAndAsh.Core.Tests.Presentation.SkeletonRecoilPlay;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1686: the crossbow skeleton is thrown back by a weapon hit like a stiff board. The fight is played tick by tick
/// (<see cref="SkeletonRecoilPlay"/>); what the reaction adds is read against the same fight it is not told of.
/// </summary>
public class SkeletonRecoilTests
{
    private const float Long = 100f;

    private static readonly int Skull = Array.FindIndex([.. CrossbowSkeletonLook.Parts], part => part.Name == "schaedel");

    private static HitRecoilProfile Profile => HitRecoilProfile.Skeleton;

    [Fact]
    public void The_times_are_those_of_the_probe()
    {
        Assert.Equal(new HitRecoilProfile(7f, 16f, RecoilFall.Eased, 16f, 16f, 0f, 2f) { RestartAfterTicks = 8f, KickTicks = 8f }, Profile);
        Assert.Equal(18f, Profile.EndTicks);
        Assert.Equal(1.4f, SkeletonRecoilPose.HeavyStrength);
    }

    // There in the tick of the hit, held for 7, back without a swing, gone after 18.
    [Theory]
    [InlineData(0f)]
    [InlineData(90f)]
    [InlineData(180f)]
    [InlineData(-90f)]
    public void Standing_it_is_thrown_back_at_once_and_is_back_after_18_ticks(float from)
    {
        var (play, calm) = Standing();
        var start = play.Frames.Count;
        play.Struck(from);
        calm.Struck(from);

        Assert.InRange(Farthest(calm.Shown, play.Shown), 0.2f, 1.2f);
        var atTheHit = play.StepAway(calm, start);
        Assert.InRange(atTheHit, 0.2f, 1.2f);
        play.Wait(30);
        calm.Wait(30);

        for (var tick = 1; tick <= 30; tick++)
        {
            var off = Farthest(calm.Frames[start + tick], play.Frames[start + tick]);
            if (tick <= Profile.HoldTicks)
            {
                Assert.True(off > 0.15f, $"Tick {tick}: only {off:F3} m.");
            }
            else if (tick > Profile.EndTicks)
            {
                Assert.True(off < 0.005f, $"Tick {tick}: still {off:F3} m off.");
            }

            Assert.True(play.StepAway(calm, start + tick) < 0.25f, $"Tick {tick}: jumps by {play.StepAway(calm, start + tick):F3} m.");
        }
    }

    // In every phase in which it announces nothing.
    [Theory]
    [InlineData(CrossbowSkeletonState.Ready)]
    [InlineData(CrossbowSkeletonState.Settling)]
    [InlineData(CrossbowSkeletonState.BreakingOff)]
    [InlineData(CrossbowSkeletonState.Evading)]
    [InlineData(CrossbowSkeletonState.Regrouping)]
    [InlineData(CrossbowSkeletonState.Cornered)]
    public void It_reacts_in_every_phase_but_its_announcement(CrossbowSkeletonState state)
    {
        SkeletonRecoilPlay Until(Told told)
        {
            var play = new SkeletonRecoilPlay(told, deadEnd: state == CrossbowSkeletonState.Cornered);
            if (state is CrossbowSkeletonState.BreakingOff or CrossbowSkeletonState.Evading or CrossbowSkeletonState.Regrouping)
            {
                play.Until(CrossbowSkeletonState.Announcing, 10);
                play.PlayerAt(3f);
                if (state == CrossbowSkeletonState.Regrouping)
                {
                    play.Until(CrossbowSkeletonState.Evading, 30);
                    play.PlayerAt(12f);
                }
            }
            else if (state == CrossbowSkeletonState.Cornered)
            {
                play.Until(CrossbowSkeletonState.Ready);
                play.PlayerAt(2f);
            }

            play.Until(state, 3);
            return play;
        }

        var (play, calm) = (Until(Told.All), Until(Told.Nothing));
        var start = play.Frames.Count;
        play.Struck(180f);
        calm.Struck(180f);
        Assert.Equal(state, play.Skeleton.State);
        Assert.InRange(Farthest(calm.Shown, play.Shown), 0.15f, 1.2f);
        play.Wait(40);
        calm.Wait(40);
        for (var tick = 1; tick <= 40; tick++)
        {
            // What it does meanwhile (lowering the crossbow, turning to run) moves under the reaction and counts in this step.
            Assert.True(play.StepAway(calm, start + tick) < 0.35f, $"Tick {tick}: jumps by {play.StepAway(calm, start + tick):F3} m.");
        }
    }

    // Making ready, spanning, aiming: the announcement reads as before the reaction, with the little jerk alone.
    [Theory]
    [InlineData(2)]
    [InlineData(20)]
    [InlineData(50)]
    public void While_it_announces_its_shot_it_takes_no_new_pose(int tick)
    {
        SkeletonRecoilPlay Until(Told told)
        {
            var play = new SkeletonRecoilPlay(told);
            play.Until(CrossbowSkeletonState.Announcing, tick);
            return play;
        }

        var (play, before) = (Until(Told.All), Until(Told.Hit));
        play.Struck(180f);
        before.Struck(180f);
        for (var i = 0; i < 40; i++)
        {
            Assert.Equal(before.Shown, play.Shown);
            play.Tick();
            before.Tick();
        }
    }

    // The same with a shot of the world itself, heard through HeldBlows as the game hears it (review of PR #1776): a blow
    // struck before the warning still shows a little into it (issue #1022), one struck during the warning does not.
    [Theory]
    [InlineData(2)]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(17)]
    [InlineData(21)]
    public void A_shot_in_the_first_half_of_its_announcement_leaves_the_pose_alone(int tick)
    {
        SkeletonRecoilPlay Until(Told told)
        {
            var play = new SkeletonRecoilPlay(told);
            play.Until(CrossbowSkeletonState.Announcing, tick);
            return play;
        }

        var (play, before) = (Until(Told.All), Until(Told.Hit));
        var health = play.Skeleton.Health;
        play.Shoot();
        before.Shoot();
        Assert.True(play.Skeleton.Health < health, "The shot missed.");
        Assert.Equal(CrossbowSkeletonState.Announcing, play.Skeleton.State);
        Assert.True(play.Skeleton.WindUpProgress < 0.5f, $"Not in the first half: {play.Skeleton.WindUpProgress}.");
        for (var i = 0; i < 40; i++)
        {
            Assert.Equal(before.Shown, play.Shown);
            play.Tick();
            before.Tick();
        }
    }

    // A warning that begins while it is thrown back takes over at once: the announcement is that of one never hit.
    [Fact]
    public void A_reaction_gives_way_when_it_makes_ready()
    {
        var probe = new SkeletonRecoilPlay(Told.Nothing);
        probe.Until(CrossbowSkeletonState.Settling);
        probe.Until(CrossbowSkeletonState.Ready);
        var pause = 0;
        for (; probe.Skeleton.State == CrossbowSkeletonState.Ready; pause++)
        {
            probe.Tick();
        }

        SkeletonRecoilPlay Until(Told told)
        {
            var play = new SkeletonRecoilPlay(told);
            play.Until(CrossbowSkeletonState.Settling);
            play.Until(CrossbowSkeletonState.Ready);
            play.Wait(pause - 4);
            return play;
        }

        var (play, calm) = (Until(Told.All), Until(Told.Nothing));
        play.Struck(180f);
        calm.Struck(180f);
        Assert.Equal(CrossbowSkeletonState.Ready, play.Skeleton.State);
        Assert.True(Farthest(calm.Shown, play.Shown) > 0.2f);
        play.Until(CrossbowSkeletonState.Announcing);
        calm.Until(CrossbowSkeletonState.Announcing);
        play.Wait((int)Profile.ReleaseTicks);
        calm.Wait((int)Profile.ReleaseTicks);
        for (var i = 0; i < 30; i++)
        {
            Assert.True(Farthest(calm.Shown, play.Shown) < 0.005f, $"Still {Farthest(calm.Shown, play.Shown):F3} m off, tick {i}.");
            play.Tick();
            calm.Tick();
        }
    }

    // Where the reaction takes a blow, the jerk of before is not shown on top.
    [Fact]
    public void The_reaction_stands_in_for_the_little_jerk()
    {
        var (play, alone) = (Standing(Told.All), Standing(Told.Dealer));
        play.Struck(180f);
        alone.Struck(180f);
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(alone.Shown, play.Shown);
            play.Tick();
            alone.Tick();
        }

        static SkeletonRecoilPlay Standing(Told told)
        {
            var play = new SkeletonRecoilPlay(told, pause: Long);
            play.Until(CrossbowSkeletonState.Ready, 60);
            return play;
        }
    }

    // One blow after the other from all round: the pose swings over, no part of the figure jumps.
    [Theory]
    [InlineData(3)]
    [InlineData(9)]
    [InlineData(12)]
    public void Blows_from_all_round_do_not_make_it_jump(int apart)
    {
        var (play, calm) = Standing();
        var start = play.Frames.Count;
        float[] from = [0f, 180f, 90f, -90f, 180f, -90f, 90f, 0f];
        foreach (var degrees in from)
        {
            play.Struck(degrees);
            calm.Struck(degrees);
            play.Wait(apart - 1);
            calm.Wait(apart - 1);
        }

        play.Wait(30);
        calm.Wait(30);
        var most = 0f;
        for (var tick = start + 1; tick < play.Frames.Count; tick++)
        {
            most = MathF.Max(most, play.StepAway(calm, tick));
        }

        Assert.True(most < 0.2f, $"Jumps by {most:F3} m.");
        Assert.True(Farthest(calm.Shown, play.Shown) < 0.005f, "It is not over.");
    }

    [Theory]
    [InlineData(Weapon.Rifle, 0f)]
    [InlineData(Weapon.Club, 0f)]
    [InlineData(Weapon.Blade, 1f)]
    public void A_heavy_blow_or_the_rifle_throws_it_further(Weapon weapon, float charge)
    {
        static float Thrown(Weapon with, float charged)
        {
            var (play, calm) = Standing();
            play.Struck(180f, with, charged);
            calm.Struck(180f, with, charged);
            return Vector3.Distance(Top(calm), Top(play));
        }

        var light = Thrown(Weapon.Pistol, 0f);
        var heavy = Thrown(weapon, charge);
        Assert.InRange(heavy / light, 1.2f, 1.6f);
    }

    [Fact]
    public void What_only_burns_throws_nothing()
    {
        var (play, calm) = Standing();
        play.Struck(180f, Weapon.CleansingFlame);
        calm.Struck(180f, Weapon.CleansingFlame);
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(calm.Shown, play.Shown);
            play.Tick();
            calm.Tick();
        }
    }

    // Killed while thrown back: it falls apart out of that pose; a dead one is thrown no more.
    [Fact]
    public void Killed_in_the_reaction_it_falls_out_of_that_pose()
    {
        var (play, _) = Standing();
        play.Struck(180f);
        play.Wait(3);
        var before = play.Shown;
        play.Struck(180f, damage: 200_000);
        Assert.True(play.Skeleton.IsDead);
        Assert.True(Farthest(before, play.Shown) < 0.15f, $"Jumps by {Farthest(before, play.Shown):F3} m into its fall.");
    }

    // The reaction is picture only: the fight goes the same with and without it.
    [Fact]
    public void The_rules_know_nothing_of_it()
    {
        var (play, calm) = (new SkeletonRecoilPlay(Told.All), new SkeletonRecoilPlay(Told.Nothing));
        for (var i = 0; i < 400; i++)
        {
            if (i % 37 == 0)
            {
                play.Struck(i % 3 * 90f);
                calm.Struck(i % 3 * 90f);
            }

            play.Tick();
            calm.Tick();
            Assert.Equal((calm.Skeleton.State, calm.Skeleton.Position, calm.Skeleton.Facing, calm.Skeleton.Health), (play.Skeleton.State, play.Skeleton.Position, play.Skeleton.Facing, play.Skeleton.Health));
            Assert.Equal(calm.World.Player.Health, play.World.Player.Health);
        }
    }

    // Two fights with a skeleton that stands and does not span: one is told of the blows, one not.
    private static (SkeletonRecoilPlay Play, SkeletonRecoilPlay Calm) Standing()
    {
        static SkeletonRecoilPlay One(Told told)
        {
            var play = new SkeletonRecoilPlay(told, pause: Long);
            play.Until(CrossbowSkeletonState.Settling);
            play.Until(CrossbowSkeletonState.Ready, 60);
            return play;
        }

        return (One(Told.All), One(Told.Nothing));
    }

    private static Vector3 Top(SkeletonRecoilPlay play) => play.Shown[Skull].Of(new Vector3(0f, 0.12f, 0.05f));
}
