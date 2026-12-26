using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The hit reaction of the bat (issue #1022, variant A: the wings flip over like an umbrella).</summary>
public class BatRecoilPoseTests
{
    private const float Tick = SimulationClock.SecondsPerTick;

    private static readonly Level Hall = LevelParser.Parse(string.Join('\n',
        "#######", "#..P..#", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#..B..#", "#######"));

    private static readonly BatAngles Flying = BatPose.Posture(BatStance.Hovering, 1.3f).Angles;

    [Fact]
    public void In_the_tick_of_the_hit_the_wings_are_flipped_and_it_is_thrown_back()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Bat);
        recoils.Hit(1, Weapon.Pistol, new Vector3(0f, 0f, 3f), 0f);
        var (turns, thrown) = Pose(Show(recoils));
        var unhit = Unhit();

        // The inner wing: up and back by far more than a tick of the wing beat.
        var tip = new Vector3(0.4f, 0f, 0f);
        Assert.Contains(Enumerable.Range(0, turns.Length), part => Vector3.Distance(
            Vector3.Transform(tip, turns[part]), Vector3.Transform(tip, unhit[part])) > 0.15f);
        Assert.InRange(thrown.Move.Z, -0.08f, -0.06f);
        Assert.InRange(thrown.Move.Y, -0.05f, -0.03f);
    }

    [Fact]
    public void It_goes_back_into_its_wing_beat_without_a_jump()
    {
        var recoils = new HitRecoils(HitRecoilProfile.Bat);
        recoils.Hit(1, Weapon.Pistol, new Vector3(3f, 0f, 0f), 0f);
        var (turns, thrown) = Pose(Show(recoils));
        var tick = 1;
        for (; tick < 40; tick++)
        {
            var frame = Show(recoils);
            if (!frame.Active)
            {
                break;
            }

            var (next, nextThrown) = Pose(frame);
            Assert.True(Farthest(turns, next) < 0.13f, $"Tick {tick}: {Farthest(turns, next)} m.");
            Assert.InRange(MathF.Abs(nextThrown.RollDegrees - thrown.RollDegrees), 0f, 8f);
            Assert.InRange(Vector3.Distance(nextThrown.Move, thrown.Move), 0f, 0.02f);
            (turns, thrown) = (next, nextThrown);
        }

        Assert.InRange(tick, 14, 20);
        Assert.True(Farthest(turns, Unhit()) < 0.05f, "It ends away from the wing beat.");
    }

    // Screeching, diving and spitting it announces or does something: no reaction then.
    [Fact]
    public void Only_while_it_hovers_does_it_react()
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 100_000 } };
        var seen = new HashSet<string>();
        for (var seed = 1; seed <= 6 && seen.Count < 4; seed++)
        {
            var world = new GameWorld(Hall, seed, balance);
            var bat = world.Bats[0];
            for (var tick = 0; tick < 1800; tick++)
            {
                world.Tick(PlayerInput.None);
                var doing = bat.State == BatState.Screeching ? "screeching"
                    : bat.State == BatState.Diving ? "diving"
                    : bat.SpitWindUpProgress > 0f ? "spitting"
                    : "hovering";
                seen.Add(doing);
                Assert.Equal(doing == "hovering", BatRecoilPose.Reacts(bat));
            }

            bat.TakeDamage(10_000, []);
            Assert.False(BatRecoilPose.Reacts(bat));
        }

        Assert.Equal(["diving", "hovering", "screeching", "spitting"], seen.Order());
    }

    // A blow of the axe or the blade on its way has killed it (issue #1541): in the picture it hangs as it was, its reaction with it.
    [Fact]
    public void A_bat_killed_by_a_blow_on_its_way_keeps_its_reaction_until_its_death_is_told()
    {
        var world = new GameWorld(Hall, 1, Balance.Default);
        var bat = world.Bats[0];
        var motion = new BatMotion();
        var recoils = new HitRecoils(HitRecoilProfile.Bat);
        motion.Tick(world.Bats, 0f);
        recoils.Hit(bat.Id, Weapon.Pistol, bat.Position + new Vector3(3f, 0f, 0f), 0f);
        BatRecoilPose.Show(recoils, bat, motion.Look(bat, 0f), 0f, Tick, deathTold: false);
        var before = BatRecoilPose.Show(recoils, bat, motion.Look(bat, Tick), 0f, Tick, deathTold: false);
        Assert.True(before.Active);

        motion.Doom(bat.Id, Tick);
        bat.TakeDamage(10_000, []);
        for (var tick = 0; tick < 9; tick++)
        {
            var hanging = BatRecoilPose.Show(recoils, bat, motion.Look(bat, Tick), 0f, Tick, deathTold: false);
            Assert.Equal(before with { Took = false }, hanging with { Took = false });
        }

        Assert.False(BatRecoilPose.Show(recoils, bat, motion.Look(bat, Tick), 0f, Tick, deathTold: true).Active);
    }

    // The same for the bat: it begins to glow for a spit (or to screech) while the blade or the axe is still on its way. The blow was
    // first, so it throws the bat when it arrives, without a turn, and is gone before the second half of the warning.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, false)]
    [InlineData(WeaponKind.HuntersAxe, false)]
    [InlineData(WeaponKind.SilverBlade, true)]
    [InlineData(WeaponKind.HuntersAxe, true)]
    public void A_blow_struck_before_a_bat_warns_still_throws_it(WeaponKind weapon, bool screech)
    {
        // For the screech it does not spit, so the screech is its first warning.
        var balance = Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 100_000 },
            Bat = Balance.Default.Bat with { MaxHealth = 100_000, SpitInterval = screech ? 1000f : Balance.Default.Bat.SpitInterval },
        };
        var ahead = new GameWorld(Hall, 1, balance);
        for (var tick = 0; tick < 1800 && BatRecoilPose.WarningOf(ahead.Bats[0]) is null; tick++)
        {
            ahead.Tick(PlayerInput.None);
        }

        Assert.NotNull(BatRecoilPose.WarningOf(ahead.Bats[0]));
        Assert.Equal(screech, ahead.Bats[0].State == BatState.Screeching);
        var world = new GameWorld(Hall, 1, balance);
        world.Player.EquipMelee(weapon);
        var bat = world.Bats[0];
        var blows = new HeldBlows(world.Player.Id);
        var motion = new BatMotion();
        var recoils = new HitRecoils(HitRecoilProfile.Bat);
        var secondsToImpact = HitStop.SecondsToImpact(weapon, world.Player.MeleeCooldown.DurationTicks * Tick);
        RecoilFrame Frame(PlayerInput input)
        {
            world.Tick(input);
            blows.Read(world, secondsToImpact);
            motion.Tick(world.Bats, world.Ticks * Tick);
            foreach (var hit in blows.Shown.OfType<TargetHitBy>())
            {
                var lead = HitRecoils.LeadSeconds(hit.Weapon, blows.Waits(hit), secondsToImpact);
                recoils.Hit(hit.TargetId, hit.Weapon, world.Player.Position, lead, blows.CameBeforeWarning(hit));
            }

            return BatRecoilPose.Show(recoils, bat, motion.Look(bat, world.Ticks * Tick), 0f, Tick, deathTold: false);
        }

        for (var tick = 0; tick < ahead.Ticks - 6; tick++)
        {
            Assert.False(Frame(PlayerInput.None).Active);
        }

        // Right under it, facing it: the blow lands.
        world.Player.PlaceAt(new Vector3(bat.Position.X, 0f, bat.Position.Z - 0.9f));
        var toBat = Vector3.Normalize(bat.Centre - world.Player.EyePosition);
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(toBat.X, toBat.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(toBat.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
        Assert.Null(BatRecoilPose.WarningOf(bat));
        var shown = new List<(float Body, float Yaw, float Warning)>();
        Frame(PlayerInput.None with { Melee = true });
        for (var tick = 0; tick < 30; tick++)
        {
            var frame = Frame(PlayerInput.None);
            if (frame.Active)
            {
                shown.Add((frame.Body, frame.Yaw, BatRecoilPose.WarningOf(bat) ?? -1f));
            }
        }

        Assert.NotEmpty(shown);
        Assert.Equal(1f, shown[0].Body);
        Assert.InRange(shown[0].Warning, 0f, 0.5f);
        Assert.All(shown, frame => Assert.InRange(frame.Warning, 0f, 0.55f));
        Assert.All(shown, frame => Assert.Equal(0f, frame.Yaw));
    }

    private static RecoilFrame Show(HitRecoils recoils) =>
        recoils.Show(1, Vector3.Zero, 0f, Tick, free: true, canTurn: true, dead: false);

    private static (Matrix4x4[] Turns, BatRecoil Recoil) Pose(RecoilFrame frame)
    {
        var turns = new Matrix4x4[BatPose.Parts.Count];
        var recoil = BatRecoilPose.Pose(Flying, frame, turns);
        return (turns, recoil);
    }

    private static Matrix4x4[] Unhit()
    {
        var turns = new Matrix4x4[BatPose.Parts.Count];
        BatPose.Turns(Flying, turns);
        return turns;
    }

    private static float Farthest(Matrix4x4[] from, Matrix4x4[] to)
    {
        var tip = new Vector3(0.4f, 0f, 0f);
        return Enumerable.Range(0, from.Length).Max(part => Vector3.Distance(Vector3.Transform(tip, from[part]), Vector3.Transform(tip, to[part])));
    }
}
