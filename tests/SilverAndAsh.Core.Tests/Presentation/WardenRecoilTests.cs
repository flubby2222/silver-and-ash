using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1686: the crypt warden, braced on his staff, gives way to a weapon hit. The fight is played tick by tick and drawn
/// as the game draws it (<see cref="WardenRecoilPlay"/>).
/// </summary>
public class WardenRecoilTests
{
    // Parts, in the order of CryptWardenLook.Parts.
    private const int Torso = 0, Head = 1, ForeL = 11, FootL = 6, FootR = 9, Pole = 16;

    private static readonly (int From, int To)[] Joints =
        [(4, 5), (5, 6), (7, 8), (8, 9), (10, 11), (11, 12), (13, 14), (14, 15)];

    private static HitRecoilProfile Profile => HitRecoilProfile.Warden;

    [Fact]
    public void The_times_are_those_of_the_probe()
    {
        Assert.Equal(new HitRecoilProfile(4f, 26f, RecoilFall.Eased, 22f, 36f, 0.16f, 9f) { RestartAfterTicks = 12f, KickTicks = 10f }, Profile);
        Assert.Equal(45f, Profile.EndTicks);
    }

    // Hold 4, back by 26, past rest to 36, the head 9 behind, all over at 45.
    [Fact]
    public void Tick_by_tick_the_pose_runs_by_the_wardens_clock()
    {
        var play = new WardenRecoilPlay();
        play.Struck(180f);

        for (var tick = 0; tick < 45; tick++)
        {
            Assert.True(play.Recoil.Frame.Active, $"At rest at tick {tick}.");
            Assert.Equal(Profile.Envelope(tick), play.Recoil.Frame.Body, 0.001f);
            Assert.Equal(Profile.Envelope(MathF.Max(0f, tick - 9f)), play.Recoil.Frame.Head, 0.001f);
            play.Tick();
        }

        Assert.False(play.Recoil.Frame.Active);
        Assert.Equal(0f, WardenRecoilPlay.Farthest(play.Unhit, play.Shown), 0.0001f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(90f)]
    [InlineData(180f)]
    [InlineData(-90f)]
    public void The_pose_is_there_in_the_tick_of_the_hit_then_the_weight_arrives_and_it_swings_past(float from)
    {
        var play = new WardenRecoilPlay();
        play.Struck(from);
        var atTheHit = play.Shown;

        // There at once, held.
        Assert.InRange(WardenRecoilPlay.Farthest(play.Unhit, atTheHit), 0.15f, 1f);
        play.Wait((int)Profile.HoldTicks);
        Assert.Equal(0f, WardenRecoilPlay.Farthest(atTheHit, play.Shown, Torso), 0.001f);

        // Then he sinks as the chest comes back.
        var lowest = atTheHit[Torso].Translation.Y;
        for (var tick = 0; tick < 12; tick++)
        {
            play.Tick();
            lowest = MathF.Min(lowest, play.Shown[Torso].Translation.Y);
        }

        Assert.True(lowest < atTheHit[Torso].Translation.Y - 0.01f, $"Sinks only to {lowest} from {atTheHit[Torso].Translation.Y}.");

        // Past rest, then at rest.
        play.Wait(13);
        Assert.True(play.Recoil.Frame.Body < -0.05f, $"Does not swing past: {play.Recoil.Frame.Body}.");
        play.Wait(16);
        Assert.False(play.Recoil.Frame.Active);
    }

    [Fact]
    public void The_flash_stays_and_the_pose_takes_the_place_of_the_old_jerk()
    {
        var play = new WardenRecoilPlay();
        play.Struck(180f);

        Assert.Equal(1f, play.Flash, 0.2f);
        Assert.Equal(0f, play.Flinch);
        Assert.True(play.Reactions.Of(play.Warden.Id).Flinch > 0f, "The reaction itself still has its jerk; the pose stands in for it.");
    }

    [Theory]
    [InlineData(Weapon.Pistol, 0f, 1f)]
    [InlineData(Weapon.Blade, 0f, 1f)]
    [InlineData(Weapon.Blade, 1f, 1.45f)]
    [InlineData(Weapon.Club, 0f, 1.45f)]
    [InlineData(Weapon.HuntersAxe, 0f, 1.45f)]
    [InlineData(Weapon.Rifle, 0f, 1.45f)]
    public void A_heavy_blow_throws_him_further(Weapon weapon, float charge, float strength)
    {
        var play = new WardenRecoilPlay();
        play.Struck(180f, weapon, charge);

        Assert.Equal(strength, play.Recoil.Strength, 0.001f);
    }

    [Fact]
    public void A_heavy_blow_moves_him_visibly_further_than_a_light_one()
    {
        var light = new WardenRecoilPlay();
        var heavy = new WardenRecoilPlay();
        light.Struck(90f);
        heavy.Struck(90f, Weapon.Rifle);

        Assert.True(
            WardenRecoilPlay.Farthest(heavy.Unhit, heavy.Shown) > 1.2f * WardenRecoilPlay.Farthest(light.Unhit, light.Shown));
    }

    // Variant B: a blow from within sixty degrees of his front lands on the armour and he gives way only half.
    [Theory]
    [InlineData(0f, Weapon.Pistol, 0.5f)]
    [InlineData(55f, Weapon.Pistol, 0.5f)]
    [InlineData(-55f, Weapon.Pistol, 0.5f)]
    [InlineData(65f, Weapon.Pistol, 1f)]
    [InlineData(-65f, Weapon.Pistol, 1f)]
    [InlineData(90f, Weapon.Pistol, 1f)]
    [InlineData(180f, Weapon.Pistol, 1f)]
    [InlineData(0f, Weapon.Rifle, 0.725f)]
    public void A_blow_on_his_armour_from_the_front_throws_him_only_half(float from, Weapon weapon, float strength)
    {
        var play = new WardenRecoilPlay();
        play.Struck(from, weapon);

        Assert.Equal(strength, play.Recoil.Strength, 0.001f);
    }

    [Fact]
    public void Without_armour_the_front_gives_way_like_any_side()
    {
        var play = new WardenRecoilPlay(front: 1f);
        play.Struck(0f);

        Assert.Equal(1f, play.Recoil.Strength, 0.001f);
    }

    // Feet and the foot of the staff stand, nothing goes into the floor, no limb comes apart.
    [Theory]
    [InlineData(0f, Weapon.Pistol)]
    [InlineData(90f, Weapon.Pistol)]
    [InlineData(180f, Weapon.Pistol)]
    [InlineData(-90f, Weapon.Pistol)]
    [InlineData(0f, Weapon.Club)]
    [InlineData(90f, Weapon.Club)]
    [InlineData(180f, Weapon.Club)]
    [InlineData(-90f, Weapon.Club)]
    public void His_feet_and_the_foot_of_his_staff_stand(float from, Weapon weapon)
    {
        var play = new WardenRecoilPlay();
        play.Struck(from, weapon);

        while (play.Recoil.Frame.Active)
        {
            AssertStands(play);
            play.Tick();
        }
    }

    // Where it counts in a fight: he has struck and rests, the pose of his own blow is under the reaction.
    [Theory]
    [InlineData(105f, Weapon.Pistol, 0)]
    [InlineData(105f, Weapon.Rifle, 0)]
    [InlineData(-105f, Weapon.Rifle, 6)]
    [InlineData(180f, Weapon.Rifle, 10)]
    [InlineData(90f, Weapon.Rifle, 30)]
    public void Over_the_recovery_of_his_own_blow_he_still_stands_on_his_feet(float from, Weapon weapon, int into)
    {
        var play = new WardenRecoilPlay(blows: true);
        play.Until(CryptWardenState.Recovering);
        play.Wait(into);
        play.Struck(from, weapon);

        Assert.True(play.Recoil.Frame.Active);
        for (var tick = 0; tick < 45; tick++)
        {
            Assert.True(
                WardenRecoilPlay.Farthest(play.Unhit, play.Shown, FootL, FootR) < 0.001f || !play.Recoil.Frame.Active, $"A foot moves at {tick}.");
            Assert.True(WardenRecoilPlay.Lowest(play.Shown) > WardenRecoilPlay.Lowest(play.Unhit) - 0.01f, $"Under the floor at {tick}.");
            play.Tick();
        }
    }

    // At rest it lays nothing over any pose of his blow: the reaction ends and gives way without a cut.
    [Fact]
    public void Faded_out_it_leaves_every_pose_of_his_blow_as_it_is()
    {
        var faded = new WardenRecoil(new RecoilFrame(true, 0f, 0f, 0f, 0f, 1f, 0f, -Vector3.UnitZ, false), 1f, 1f, true);
        for (var tick = -24f; tick <= 168f; tick += 0.5f)
        {
            var swing = new Matrix4x4[CryptWardenLook.Parts.Count];
            CryptWardenSwing.Pose(tick, WardenRecoilPlay.Pivots, swing);
            foreach (var push in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var posed = (Matrix4x4[])swing.Clone();
                WardenRecoilPose.Apply(faded with { Frame = faded.Frame with { Push = push } }, WardenRecoilPlay.Pivots, posed);

                var moved = WardenRecoilPlay.Farthest(swing, posed);
                Assert.True(moved < 0.001f, $"Swing tick {tick}: moved {moved} m.");
            }
        }
    }

    // Only the tick of the hit throws him; after it the figure changes only a little from tick to tick.
    [Theory]
    [InlineData(0f, Weapon.Pistol)]
    [InlineData(90f, Weapon.Pistol)]
    [InlineData(180f, Weapon.Pistol)]
    [InlineData(-90f, Weapon.Rifle)]
    [InlineData(180f, Weapon.Rifle)]
    public void Only_the_tick_of_the_hit_jumps(float from, Weapon weapon)
    {
        var play = new WardenRecoilPlay();
        var before = play.Shown;
        play.Struck(from, weapon);
        Assert.True(WardenRecoilPlay.Farthest(before, play.Shown) > 0.15f);

        for (var tick = 0; tick < 70; tick++)
        {
            before = play.Shown;
            play.Tick();
            var moved = WardenRecoilPlay.Farthest(before, play.Shown);
            Assert.True(moved < 0.09f, $"Tick {tick}: {moved} m.");
        }
    }

    // Hits in a row: another shoulder, another side, a heavy after a light one. No tick may throw him as far as the first
    // hit from rest does, and between the hits he swings over to the new blow instead of snapping there.
    [Theory]
    [InlineData(12, 0f, Weapon.Pistol, 36, 0f, Weapon.Blade)]
    [InlineData(5, -90f, Weapon.Pistol, 30, 90f, Weapon.Pistol)]
    [InlineData(6, 0f, Weapon.Pistol, 13, -90f, Weapon.Pistol)]
    [InlineData(12, 0f, Weapon.Pistol, 24, 180f, Weapon.Pistol)]
    [InlineData(4, 180f, Weapon.Pistol, 8, 180f, Weapon.Pistol)]
    public void Hits_in_a_row_never_make_him_jump(int second, float secondFrom, Weapon secondWeapon, int third, float thirdFrom, Weapon thirdWeapon)
    {
        foreach (var (firstFrom, firstWeapon) in new[] { (0f, Weapon.Pistol), (90f, Weapon.Pistol), (90f, Weapon.Rifle), (180f, Weapon.Pistol) })
        {
            var furthest = new[] { (firstFrom, firstWeapon), (secondFrom, secondWeapon), (thirdFrom, thirdWeapon) }
                .Max(hit => Thrown(hit.Item1, hit.Item2));
            var play = new WardenRecoilPlay();
            var before = play.Shown;
            play.Struck(firstFrom, firstWeapon);

            for (var tick = 1; tick < 90; tick++)
            {
                before = play.Shown;
                // A hit may throw him as far as the furthest of these blows would from rest; between the hits he only swings.
                var most = tick == second || tick == third ? furthest : 0.3f;
                if (tick == second)
                {
                    play.Struck(secondFrom, secondWeapon);
                }
                else if (tick == third)
                {
                    play.Struck(thirdFrom, thirdWeapon);
                }
                else
                {
                    play.Tick();
                }

                var moved = WardenRecoilPlay.Farthest(before, play.Shown);
                Assert.True(moved < most, $"First from {firstFrom} with {firstWeapon}: tick {tick} moves {moved} m, at most {most} m.");
            }
        }
    }

    // A heavy blow from elsewhere on a running reaction is the widest swing over: measured 46 cm in a tick at most.
    [Theory]
    [InlineData(4)]
    [InlineData(13)]
    [InlineData(30)]
    public void A_heavy_blow_in_a_row_keeps_to_the_measured_way_between_the_blows(int after)
    {
        float[] ways = [0f, 90f, 180f, -90f];
        foreach (var (first, weapon) in from first in ways from weapon in new[] { Weapon.Pistol, Weapon.Rifle } select (first, weapon))
        {
            foreach (var second in ways)
            {
                var furthest = MathF.Max(Thrown(first, weapon), Thrown(second, Weapon.Rifle));
                var play = new WardenRecoilPlay();
                play.Struck(first, weapon);
                play.Wait(after - 1);
                var before = play.Shown;
                play.Struck(second, Weapon.Rifle);
                var what = $"{weapon} from {first}, after {after} the rifle from {second}";
                Assert.True(WardenRecoilPlay.Farthest(before, play.Shown) <= furthest + 0.001f, $"{what}: thrown further than from rest.");

                for (var tick = 1; tick < 60; tick++)
                {
                    before = play.Shown;
                    play.Tick();
                    var moved = WardenRecoilPlay.Farthest(before, play.Shown);
                    Assert.True(moved < 0.48f, $"{what}: {tick} ticks later he moves {moved} m.");
                }
            }
        }
    }

    [Theory]
    [InlineData(CryptWardenState.WindingUp)]
    [InlineData(CryptWardenState.WindingUpRing)]
    [InlineData(CryptWardenState.WindingUpSummon)]
    public void What_he_announces_reads_as_ever(CryptWardenState state)
    {
        foreach (var from in new[] { 0f, 90f, 180f })
        {
            var calls = state == CryptWardenState.WindingUpSummon;
            var play = new WardenRecoilPlay(blows: !calls, calls: calls);
            play.Until(state);

            play.Struck(from, Weapon.Rifle);

            Assert.Equal(state, play.Warden.State);
            Assert.False(play.Recoil.Frame.Active);

            // Today's look and nothing else: the flash and the jerk of the whole figure.
            var jerk = play.Reactions.Of(play.Warden.Id).Jerk;
            Assert.Equal(0f, WardenRecoilPlay.Farthest([.. play.Unhit.Select(frame => frame * jerk)], play.Shown), 0.0001f);
            Assert.True(play.Flinch > 0f);
        }
    }

    // A blade blow struck before he draws back and seen only after that begins: the announcement wins as well.
    [Fact]
    public void A_reaction_gives_way_within_a_few_ticks_when_he_draws_back()
    {
        var unhit = new WardenRecoilPlay(blows: true);
        var windUpAfter = 0;
        while (unhit.Warden.State != CryptWardenState.WindingUp)
        {
            unhit.Tick();
            windUpAfter++;
        }

        var play = new WardenRecoilPlay(blows: true);
        play.Wait(windUpAfter - 10);
        play.Struck(90f, Weapon.Rifle);
        while (play.Warden.State != CryptWardenState.WindingUp)
        {
            Assert.True(play.Recoil.Frame.Active);
            play.Tick();
        }

        var ticks = 0;
        while (play.Recoil.Frame.Active)
        {
            var before = play.Shown;
            play.Tick();
            Assert.True(WardenRecoilPlay.Farthest(before, play.Shown) < 0.3f, "Cut off instead of giving way.");
            ticks++;
        }

        Assert.InRange(ticks, 2, (int)Profile.ReleaseTicks + 1);
        Assert.Equal(0f, WardenRecoilPlay.Farthest(play.Unhit, play.Shown), 0.0001f);
    }

    [Fact]
    public void The_blow_that_kills_him_adds_no_pose()
    {
        var play = new WardenRecoilPlay();
        play.Struck(180f, damage: int.MaxValue / 2);

        Assert.True(play.Warden.IsDead);
        Assert.False(play.Recoil.Frame.Active);
        Assert.True(play.Flinch > 0f, "The killing blow keeps today's jerk.");
    }

    // His fall blends out of the pose he died in, so a reaction cut down by a later blow stays as it was.
    [Fact]
    public void A_reaction_running_at_his_death_stays_as_it_was()
    {
        var play = new WardenRecoilPlay();
        play.Struck(90f);
        play.Wait(2);
        var last = play.Recoil.Frame;

        play.Struck(-90f, damage: int.MaxValue / 2);

        for (var tick = 0; tick < 60; tick++)
        {
            Assert.Equal(last, play.Recoil.Frame);
            play.Tick();
        }
    }

    // A blade kill shows only at the impact (issue #1583): until then the warden stands as he was, his reaction with him.
    [Fact]
    public void Until_the_killing_blade_arrives_he_stands_as_he_was()
    {
        var play = new WardenRecoilPlay();
        play.Warden.TakeDamage(play.Warden.Health - 2, []);
        play.World.Player.PlaceAt((play.Warden.Position with { Y = play.World.Player.Position.Y }) + (play.Warden.Facing * 1.6f));
        play.Struck(180f);
        play.Wait(2);
        play.Swing();
        Assert.True(play.Warden.IsDead);

        Assert.True(play.Recoil.Frame.Active);
        var last = play.Recoil.Frame;
        var standing = 0;
        while (play.Reactions.StillStands(play.Warden.Id))
        {
            Assert.Equal(last, play.Recoil.Frame);
            standing++;
            play.Tick();
        }

        Assert.InRange(standing, 5, 15);
        for (var tick = 0; tick < 30; tick++)
        {
            Assert.Equal(last, play.Recoil.Frame);
            play.Tick();
        }
    }

    // A blade hit shows when the blade arrives, and the pose holds as long as the hit-stop does.
    [Fact]
    public void A_blade_blow_throws_him_when_it_arrives()
    {
        var play = new WardenRecoilPlay();
        play.World.Player.PlaceAt((play.Warden.Position with { Y = play.World.Player.Position.Y }) + (play.Warden.Facing * 1.6f));
        var health = play.Warden.Health;
        play.Swing();
        Assert.True(play.Warden.Health < health);
        Assert.False(play.Recoil.Frame.Active);

        var ticks = 0;
        while (!play.Recoil.Frame.Active && ticks < 30)
        {
            play.Tick();
            ticks++;
        }

        Assert.InRange(ticks, 5, 12);
        Assert.Equal(0.5f, play.Recoil.Strength, 0.001f);
        var atImpact = play.Shown;
        play.Tick();
        Assert.Equal(0f, WardenRecoilPlay.Farthest(atImpact, play.Shown, Torso, Pole), 0.001f);
    }

    // A stun has no pose of its own (issue #509): the blow still shows.
    [Fact]
    public void Stunned_he_gives_way_as_ever()
    {
        var play = new WardenRecoilPlay(blows: true);
        play.Until(CryptWardenState.WindingUp);
        play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
        play.Tick();
        Assert.NotEqual(CryptWardenState.WindingUp, play.Warden.State);

        play.Struck(90f);

        Assert.True(play.Recoil.Frame.Active);
        Assert.True(WardenRecoilPlay.Farthest(play.Unhit, play.Shown) > 0.15f);
    }

    // A stagger has no pose of its own either (issue #1086): it only stops him, and the blow that staggers him shows.
    [Fact]
    public void The_charged_blow_that_staggers_him_shows_on_him()
    {
        var play = new WardenRecoilPlay();
        play.World.Player.PlaceAt((play.Warden.Position with { Y = play.World.Player.Position.Y }) + (play.Warden.Facing * 1.6f));
        var full = SimulationClock.SecondsToTicks(play.World.Balance.Melee(play.World.Player.Melee).ChargeTime) + 1;
        play.Swing(full);

        for (var tick = 0; tick < 30 && !(play.Recoil.Frame.Active && play.Recoil.Strength > 0.6f); tick++)
        {
            play.Tick();
        }

        Assert.True(play.Warden.Stagger.IsActive, "No stagger: the test proves nothing.");
        Assert.True(play.Recoil.Frame.Active);
        Assert.Equal(0.725f, play.Recoil.Strength, 0.001f);
    }

    // He does not tremble (issue #1529): the reaction is all that moves him.
    [Fact]
    public void He_does_not_tremble_under_a_heavy_blow()
    {
        var play = new WardenRecoilPlay();
        var tremble = new EnemyTremble(Balance.Default.Tremble);
        tremble.OnEvent(new TargetHitBy(play.Warden.Id, play.World.Player.Id, Weapon.HuntersAxe));
        tremble.Step(SimulationClock.SecondsPerTick);

        Assert.Equal(Vector3.Zero, tremble.OffsetOf(play.Warden.Id));
        Assert.DoesNotContain("tremble", Source("Rendering/CryptWardenViews.cs"), StringComparison.OrdinalIgnoreCase);
    }

    // The same fight with and without the picture: health, places and what he does are the same, and his hit body stays
    // the upright one of the rules while the figure is bent.
    [Fact]
    public void The_hit_body_and_the_rules_stay_those_of_the_warden_without_a_reaction()
    {
        var shown = new WardenRecoilPlay(blows: true);
        var bare = new WardenRecoilPlay(blows: true, picture: false);
        var bent = 0f;
        for (var tick = 0; tick < 600; tick++)
        {
            foreach (var play in new[] { shown, bare })
            {
                if (tick % 40 == 0)
                {
                    play.Attack();
                }
                else
                {
                    play.Tick();
                }
            }

            bent = MathF.Max(bent, WardenRecoilPlay.Farthest(shown.Unhit, shown.Shown, Head));
            Assert.Equal(bare.Warden.Health, shown.Warden.Health);
            Assert.Equal(bare.Warden.Position, shown.Warden.Position);
            Assert.Equal(bare.Warden.Facing, shown.Warden.Facing);
            Assert.Equal(bare.Warden.State, shown.Warden.State);
            Assert.Equal(bare.Warden.Body, shown.Warden.Body);
            Assert.Equal(shown.Warden.Position, shown.Warden.Body.Position);
        }

        Assert.True(shown.Warden.Health < shown.Warden.MaxHealth, "Never hit: the test proves nothing.");
        Assert.True(bent > 0.15f, $"Never bent ({bent} m): the test proves nothing.");
    }

    // The game has no tests with a window: these hold only WHERE the pose is wired in.
    [Fact]
    public void The_game_hands_on_the_hits_and_lays_the_pose_over_the_living_and_the_dying()
    {
        Assert.Contains("session.WardenReactions.OnHit(hit, attacker.Position, lead);", Source("RunEvents.cs"), StringComparison.Ordinal);

        var views = Source("Rendering/CryptWardenViews.cs");
        var recoil = views.IndexOf("reactions.RecoilOf(warden)", StringComparison.Ordinal);
        Assert.True(recoil > 0 && recoil < views.IndexOf("view.MaySee(shown", StringComparison.Ordinal), "The pose must run on out of sight.");
        Assert.Contains("WardenRecoilPose.Apply(recoil, _pivots, _posed);", views, StringComparison.Ordinal);
        Assert.Contains("recoil.Under(reaction)", views, StringComparison.Ordinal);

        var dying = Source("Rendering/CryptWardenDeathViews.cs");
        Assert.Contains("WardenRecoilPose.Apply(recoil, _pivots, _posed);", dying, StringComparison.Ordinal);
        Assert.Contains("recoil.Under(reactions.Of(warden.Id))", dying, StringComparison.Ordinal);
    }

    // Issue #1087 beside #1686: the star flashes, the charged blade counters, the star goes out with the swing and he gives
    // way only when the blade arrives - once, without a second jump. With a second player's shot in between, the blade
    // throws a pose that is already running.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_countered_warden_gives_way_once_when_the_weapon_arrives(bool shotInBetween)
    {
        var play = new WardenRecoilPlay(blows: true);
        play.Until(CryptWardenState.WindingUp);
        for (var tick = 0; tick < 100 && !play.Warden.CounterWindow.IsOpen; tick++)
        {
            play.Attack(melee: true);
        }

        Assert.True(play.Reactions.StarOf(play.Warden) > 0f);
        var health = play.Warden.Health;

        play.Tick();   // the key let go: the swing

        Assert.Contains(play.World.Events, e => e is EnemyCountered);
        Assert.True(play.Warden.Health < health);
        Assert.Equal(CryptWardenState.Advancing, play.Warden.State);
        Assert.Equal(0f, play.Reactions.StarOf(play.Warden));
        Assert.False(play.Recoil.Frame.Active, "He gave way before the blade was there.");

        if (shotInBetween)
        {
            play.Struck(90f);
            Assert.True(play.Recoil.Frame.Active);
        }

        var took = new List<int>();
        for (var tick = 1; tick <= 60; tick++)
        {
            var before = play.Shown;
            play.Tick();
            var moved = WardenRecoilPlay.Farthest(before, play.Shown);
            if (play.Recoil.Frame.Took)
            {
                took.Add(tick);
                Assert.True(play.Flash > 0f);
            }
            else
            {
                var most = shotInBetween ? 0.3f : 0.09f;
                Assert.True(moved < most, $"Tick {tick} after the swing moves {moved} m.");
            }

            AssertEyesStayInTheHead(play);
        }

        var arrival = Assert.Single(took);
        Assert.InRange(arrival, 1, 30);
    }

    // A hit that does not counter, while the star flashes: he twitches as a whole, the star stays in his eyes and what he
    // announces keeps its pose.
    [Theory]
    [InlineData(CryptWardenState.WindingUp)]
    [InlineData(CryptWardenState.WindingUpRing)]
    public void A_hit_while_the_star_flashes_leaves_it_in_his_eyes(CryptWardenState state)
    {
        var play = new WardenRecoilPlay(blows: true);
        play.Until(state);
        for (var tick = 0; tick < 200 && !play.Warden.CounterWindow.IsOpen; tick++)
        {
            play.Tick();
        }

        play.Struck(0f);

        Assert.True(play.Reactions.StarOf(play.Warden) > 0f);
        Assert.True(play.Flinch > 0f);
        var jerk = play.Reactions.Of(play.Warden.Id).Jerk;
        Assert.True(WardenRecoilPlay.Farthest(play.Shown, [.. play.Unhit.Select(frame => frame * jerk)]) < 0.0001f);
        AssertEyesStayInTheHead(play);
    }

    // The star is drawn before the part "eyes": that part keeps its place in the head in every pose.
    private static void AssertEyesStayInTheHead(WardenRecoilPlay play)
    {
        var parts = CryptWardenLook.Parts.Select(part => part.Name).ToList();
        var (head, eyes) = (parts.IndexOf(CryptWardenLook.Head), parts.IndexOf(CryptWardenLook.Eyes));
        var (shown, unhit) = (InHead(play.Shown), InHead(play.Unhit));
        var apart = WardenRecoilPlay.Corners[eyes].Max(corner => Vector3.Distance(Vector3.Transform(corner, shown), Vector3.Transform(corner, unhit)));
        Assert.True(apart < 0.001f, $"The eyes left the head by {apart} m.");

        Matrix4x4 InHead(Matrix4x4[] frames)
        {
            Assert.True(Matrix4x4.Invert(frames[head], out var back));
            return frames[eyes] * back;
        }
    }

    // From straight behind he looks round over the free shoulder, from a little aside over that side: the two meet softly.
    [Fact]
    public void Round_the_back_of_him_his_head_follows_the_blow_without_a_cut()
    {
        var head = CryptWardenLook.Parts.Select(part => part.Name).ToList().IndexOf(CryptWardenLook.Head);
        var takes = Enumerable.Range(0, 41).Select(step => Heads(140f + (2f * step))).ToList();

        for (var i = 1; i < takes.Count; i++)
        {
            var apart = takes[i].Zip(takes[i - 1], (now, before) => WardenRecoilPlay.Farthest(before, now, head)).Max();
            Assert.True(apart < 0.05f, $"Two degrees more at {140 + (2 * i)} turn the head {apart} m away.");
        }

        var across = takes[0].Zip(takes[^1], (left, right) => WardenRecoilPlay.Farthest(left, right, head)).Max();
        Assert.True(across > 0.1f, $"His head does not turn to the blow: {across} m.");

        static List<Matrix4x4[]> Heads(float from)
        {
            var play = new WardenRecoilPlay();
            play.Struck(from);
            var frames = new List<Matrix4x4[]> { play.Shown };
            for (var tick = 0; tick < 40; tick++)
            {
                play.Tick();
                frames.Add(play.Shown);
            }

            return frames;
        }
    }

    [Fact]
    public void After_a_heavy_blow_a_light_one_lets_the_pose_sink_instead_of_dropping()
    {
        var play = new WardenRecoilPlay();
        play.Struck(90f, Weapon.Club);
        play.Wait(6);
        var last = play.Recoil.Strength;
        Assert.Equal(CryptWardenReactions.HeavyStrength, last);

        play.Struck(90f);

        var most = 1f / CryptWardenReactions.SwingOverTicks;
        for (var tick = 0; tick < 12; tick++)
        {
            Assert.True(play.Recoil.Frame.Active);
            Assert.True(last - play.Recoil.Strength <= most + 0.001f, $"Drops from {last} to {play.Recoil.Strength} at {tick}.");
            last = play.Recoil.Strength;
            play.Tick();
        }

        Assert.Equal(1f, last);
    }

    // The pose took his jerk; the blow that kills him adds no pose, so it has today's jerk again.
    [Fact]
    public void The_killing_blow_still_jerks_him_while_he_is_giving_way()
    {
        var play = new WardenRecoilPlay();
        play.Struck(90f);
        play.Wait(2);
        Assert.True(play.Recoil.Frame.Active);
        Assert.Equal(0f, play.Flinch);

        play.Struck(-90f, damage: int.MaxValue / 2);

        Assert.True(play.Warden.IsDead);
        Assert.True(play.Flinch > 0f, "No jerk at his death.");
    }

    [Theory]
    [InlineData(-90f)]
    [InlineData(90f)]
    [InlineData(0f)]
    [InlineData(180f)]
    public void Falling_out_of_a_reaction_his_staff_goes_no_deeper_into_the_floor_than_without_one(float from)
    {
        var table = CryptWardenDeathTable.TryLoad(RepositoryFiles.Find("assets/models/" + CryptWardenDeathTable.FileName), null)!;
        var staff = CryptWardenLook.Parts.Select(part => part.Name).ToList();
        int[] parts = [staff.IndexOf("pole"), staff.IndexOf("lantern")];
        foreach (var into in new[] { 0, 3, 8, 14, 22 })
        {
            var play = new WardenRecoilPlay();
            play.Struck(from, Weapon.Rifle);
            play.Wait(into);
            play.Struck(180f, damage: int.MaxValue / 2);
            Assert.True(play.Warden.IsDead);

            var without = new Matrix4x4[CryptWardenLook.Parts.Count];
            CryptWardenSwing.Pose(CryptWardenSwing.TickOf(play.Warden), WardenRecoilPlay.Pivots, without);
            var with = (Matrix4x4[])without.Clone();
            WardenRecoilPose.Apply(play.Recoil, WardenRecoilPlay.Pivots, with);

            var frames = new Matrix4x4[without.Length];
            for (var ticks = 0f; ticks <= CryptWardenDeathLook.BlendTicks + 4f; ticks += 0.5f)
            {
                CryptWardenDeathLook.Pose(table, ticks, without, frames);
                var free = Math.Min(0f, Low(frames));
                CryptWardenDeathLook.Pose(table, ticks, with, frames);
                WardenRecoilPose.KeepStaffUp(play.Recoil, table, ticks, frames);
                Assert.True(Low(frames) > free - 0.01f, $"Shot {into} ticks ago, {ticks} ticks dead: {Low(frames)} m.");
            }
        }

        Assert.Contains("WardenRecoilPose.KeepStaffUp(recoil, death, ticks, _frames);", Source("Rendering/CryptWardenDeathViews.cs"));

        float Low(Matrix4x4[] frames) =>
            parts.Min(part => WardenRecoilPlay.Corners[part].Min(corner => Vector3.Transform(corner, frames[part]).Y));
    }

    // The pose takes no blow while he draws back, also not for a warden that has given way before.
    [Fact]
    public void A_blow_while_he_draws_back_jerks_him_also_after_an_earlier_pose()
    {
        var play = new WardenRecoilPlay(blows: true);
        play.Struck(90f);
        Assert.Equal(0f, play.Flinch);
        play.Until(CryptWardenState.WindingUp);

        play.Struck(90f, Weapon.Blade);

        Assert.Equal(CryptWardenState.WindingUp, play.Warden.State);
        Assert.False(play.Recoil.Frame.Active);
        Assert.True(play.Flinch > 0f, "Neither pose nor jerk.");
    }

    // Hits in a row from changing directions swing him over in one go (PR 1723: the free hand flicked out and back for a tick).
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(9)]
    [InlineData(14)]
    public void After_a_blow_from_elsewhere_no_point_of_him_goes_out_and_back(int apart)
    {
        float[] ways = [0f, 90f, 180f, -90f];
        Weapon[] weapons = [Weapon.Pistol, Weapon.Rifle];
        foreach (var (first, second) in weapons.SelectMany(first => weapons.Select(second => (first, second))))
        {
            foreach (var from in ways)
            {
                foreach (var then in ways.Where(way => way != from))
                {
                    var back = WayBack((1, from, first), (1 + apart, then, second));
                    Assert.True(back <= 0.05f, $"{first} {from} then {second} {then}: {back} m back.");
                }
            }
        }
    }

    [Fact]
    public void Through_a_row_of_blows_from_changing_directions_no_point_of_him_goes_out_and_back()
    {
        var back = WayBack((1, 0f, Weapon.Pistol), (5, 90f, Weapon.Rifle), (39, -90f, Weapon.Rifle), (51, 90f, Weapon.Rifle), (63, 180f, Weapon.Rifle));

        Assert.True(back <= 0.05f, $"{back} m back.");
    }

    // The furthest any corner of him takes back, within three ticks, of the way it has just gone. A way back that a new blow
    // begins is that blow, and so is one out of two blows at once: those are left out. So is the kick of a further hit, a
    // jolt of his head that goes out and back by its nature.
    private static float WayBack(params (int Tick, float From, Weapon Weapon)[] blows)
    {
        var play = new WardenRecoilPlay();
        var shown = new List<Matrix4x4[]> { play.Shown };
        for (var tick = 1; tick < blows[^1].Tick + 36; tick++)
        {
            var blow = Array.FindIndex(blows, blow => blow.Tick == tick);
            if (blow >= 0)
            {
                play.Struck(blows[blow].From, blows[blow].Weapon);
            }
            else
            {
                play.Tick();
            }

            var frames = new Matrix4x4[CryptWardenLook.Parts.Count];
            CryptWardenSwing.Pose(CryptWardenSwing.TickOf(play.Warden), WardenRecoilPlay.Pivots, frames);
            var recoil = play.Recoil;
            WardenRecoilPose.Apply(recoil with { Frame = recoil.Frame with { Kick = 0f } }, WardenRecoilPlay.Pivots, frames);
            shown.Add(frames);
        }

        var worst = 0f;
        for (var part = 0; part < CryptWardenLook.Parts.Count; part++)
        {
            foreach (var corner in WardenRecoilPlay.Corners[part])
            {
                var way = shown.Select(frames => Vector3.Transform(corner, frames[part])).ToArray();
                for (var a = 0; a < way.Length; a++)
                {
                    for (var b = a + 1; b <= a + 2; b++)
                    {
                        for (var c = b + 1; c <= a + 3 && c < way.Length; c++)
                        {
                            var gone = way[b] - way[a];
                            var far = gone.Length();
                            if (far <= worst || blows.Any(blow => blow.Tick > b && blow.Tick <= c)
                                || blows.Count(blow => blow.Tick > a && blow.Tick <= b) > 1)
                            {
                                continue;
                            }

                            worst = MathF.Max(worst, MathF.Min(far, -Vector3.Dot(way[c] - way[b], gone) / far));
                        }
                    }
                }
            }
        }

        return worst;
    }

    // How far a single blow throws him from rest, in its tick.
    private static float Thrown(float from, Weapon weapon)
    {
        var play = new WardenRecoilPlay();
        var before = play.Shown;
        play.Struck(from, weapon);
        return WardenRecoilPlay.Farthest(before, play.Shown);
    }

    private static void AssertStands(WardenRecoilPlay play)
    {
        Assert.InRange(WardenRecoilPlay.Farthest(play.Unhit, play.Shown, FootL, FootR), 0f, 0.001f);
        var staff = Vector3.Distance(
            Vector3.Transform(WardenRecoilPose.StaffFoot, play.Shown[Pole]), Vector3.Transform(WardenRecoilPose.StaffFoot, play.Unhit[Pole]));
        Assert.InRange(staff, 0f, 0.012f);
        Assert.True(WardenRecoilPlay.Lowest(play.Shown) > WardenRecoilPlay.Lowest(play.Unhit) - 0.01f, "Under the floor.");
        foreach (var (from, to) in Joints)
        {
            var onParent = Vector3.Transform(WardenRecoilPlay.Pivots[to] - WardenRecoilPlay.Pivots[from], play.Shown[from]);
            Assert.InRange(Vector3.Distance(onParent, play.Shown[to].Translation), 0f, 0.012f);
        }
    }

    private static string Source(string file) => File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), file));
}
