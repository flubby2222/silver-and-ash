using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hit reaction of the ghoul as it is drawn (issue #1022, variant B): a ghoul in a real world, ticked and posed with all corners of
/// its model the way the game's view does it (<see cref="HitReactionPlay"/>). "The reaction" below is the difference between the figure as
/// drawn and as it would be drawn without it.
/// </summary>
public class HitReactionTests
{
    private const float FromFront = 0f;
    private const float FromLeft = MathF.PI / 2f;
    private const float FromBehind = MathF.PI;
    private const float FromRight = -MathF.PI / 2f;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_pose_is_full_in_the_tick_of_a_pistol_shot(bool strong)
    {
        var play = new HitReactionPlay(strong);
        var before = play.Shown;
        Assert.False(play.Recoil.Active);

        play.Attack();

        Assert.True(play.Flash > 0f, "The shot missed.");
        Assert.Equal(1f, play.Recoil.Body);
        Assert.Equal(1f, play.Recoil.Head);
        Assert.InRange(play.Farthest(before, play.Shown), 0.14f, 0.5f);
        // The old jerk of the whole figure is gone: what is there is the pose.
        Assert.Equal(0f, play.Flinch);
    }

    [Fact]
    public void In_melee_the_pose_is_there_at_once_and_stands_until_the_blow_arrives()
    {
        var play = new HitReactionPlay();
        // The club shows its hit in the tick of the swing; the axe and the blade wait for the impact (below).
        play.World.Player.EquipMelee(WeaponKind.Club);
        for (var tick = 0; tick < 900 && Vector3.Distance(play.Ghoul.Position, play.World.Player.Position) > 1.7f; tick++)
        {
            play.Tick();
        }

        // Stunned it stays where it is and does not begin a wind-up before the blow is there.
        play.ApplyStun();
        play.Attack(melee: true);
        for (var tick = 0; tick < 30 && !play.Recoil.Active; tick++)
        {
            play.Tick();
        }

        Assert.True(play.Recoil.Active, "The blow missed.");
        Assert.Equal(1f, play.Recoil.Body);
        play.Tick();
        play.Tick();
        play.Tick();
        Assert.Equal(1f, play.Recoil.Body, 0.001f);
    }

    // The axe and the blade show their hit when they arrive (issues #1541, #1583): the body is thrown then, not in the tick of the swing,
    // and does not wait a second time for the swing.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void A_blow_that_shows_with_its_impact_throws_the_body_when_it_arrives_and_no_later(WeaponKind weapon)
    {
        var play = new HitReactionPlay();
        play.World.Player.EquipMelee(weapon);
        for (var tick = 0; tick < 900 && Vector3.Distance(play.Ghoul.Position, play.World.Player.Position) > 1.7f; tick++)
        {
            play.Tick();
        }

        play.ApplyStun();
        play.Attack(melee: true);
        var swung = play.World.Events.OfType<MeleeSwung>().Any();
        for (var tick = 0; tick < 30 && !swung; tick++)
        {
            play.Tick();
            swung = play.World.Events.OfType<MeleeSwung>().Any();
        }

        Assert.Contains(play.World.Events, gameEvent => gameEvent is GhoulHit);
        for (var tick = 0; tick < play.TicksToImpact; tick++)
        {
            Assert.False(play.Recoil.Active, $"Thrown {play.TicksToImpact - tick} ticks before the impact.");
            play.Tick();
        }

        Assert.True(play.Recoil.Active, "Nothing at the impact.");
        Assert.Equal(1f, play.Recoil.Body);
        var full = 0f;
        for (var tick = 0; tick < 40 && play.Recoil.Body >= 1f; tick++)
        {
            play.Tick();
            full += play.Seconds * SimulationClock.TicksPerSecond;
        }

        // The hit-stop holds the pose on top; of the ghoul's own time only the hold of the profile passes at full.
        Assert.InRange(full, 0.5f, HitRecoilProfile.Ghoul.HoldTicks + 1.5f);
    }

    // Blade and axe show their hit 8 or 9 ticks after the swing, and a ghoul that runs at a player is then often winding up. The blow was
    // first, so it shows all the same - and is gone before the second half of the warning. No stun here: the ghoul does as it likes.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void A_blow_struck_before_the_wind_up_shows_on_the_running_ghoul(WeaponKind weapon)
    {
        var overAWindUp = 0;
        for (var tenths = 30; tenths >= 17; tenths--)
        {
            var play = new HitReactionPlay();
            play.World.Player.EquipMelee(weapon);
            for (var tick = 0; tick < 900 && Vector3.Distance(play.Ghoul.Position, play.World.Player.Position) > tenths / 10f; tick++)
            {
                play.Tick();
            }

            Assert.Equal(GhoulState.Chasing, play.Ghoul.State);
            play.Attack(melee: true);
            var (hit, shown) = (false, false);
            for (var tick = 0; tick < 40; tick++)
            {
                hit |= play.World.Events.OfType<GhoulHit>().Any();
                if (play.Recoil.Active)
                {
                    if (!shown)
                    {
                        Assert.Equal(1f, play.Recoil.Body);
                        overAWindUp += play.Ghoul.IsAnnouncingBlow ? 1 : 0;
                        shown = true;
                    }

                    Assert.True(play.Ghoul.WindUpProgress < 0.5f, $"From {tenths / 10f} m the pose is in the wind-up at {play.Ghoul.WindUpProgress}.");
                }

                play.Tick();
            }

            Assert.True(hit, $"From {tenths / 10f} m the blow missed.");
            Assert.True(shown, $"From {tenths / 10f} m the hit shows nothing.");
        }

        // From most of these places the wind-up runs by the time the blow arrives: without that the test would say nothing.
        Assert.InRange(overAWindUp, 8, 14);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void A_blow_struck_into_the_wind_up_stays_without_a_reaction(WeaponKind weapon)
    {
        var play = new HitReactionPlay();
        play.World.Player.EquipMelee(weapon);
        play.Until(GhoulState.WindingUp);

        play.Attack(melee: true);
        var hit = false;
        for (var tick = 0; tick < 24; tick++)
        {
            hit |= play.World.Events.OfType<GhoulHit>().Any();
            Assert.False(play.Recoil.Active);
            play.Tick();
        }

        Assert.True(hit, "The blow missed.");
    }

    // A fully charged blow staggers (issue #1086), and while it does the rules hold the ghoul's facing. The picture must not wheel to the
    // attacker, back again and round once more: all its turning is what the rules do.
    [Theory]
    [InlineData(WeaponKind.Club, 90f)]
    [InlineData(WeaponKind.Club, 180f)]
    [InlineData(WeaponKind.Whip, 90f)]
    [InlineData(WeaponKind.Whip, 180f)]
    [InlineData(WeaponKind.SilverBlade, 180f)]
    [InlineData(WeaponKind.HuntersAxe, 180f)]
    public void A_blow_that_staggers_from_the_side_or_behind_does_not_turn_the_picture_to_and_fro(WeaponKind weapon, float degrees)
    {
        var play = new HitReactionPlay(unaware: true);
        play.World.Player.EquipMelee(weapon);
        var (shown, world) = (play.Recoil.Yaw, WorldYaw(play));
        var (shownWay, worldWay) = (0f, 0f);
        void Add()
        {
            shownWay += MathF.Abs(MathF.IEEERemainder(play.Recoil.Yaw - shown, MathF.Tau));
            worldWay += MathF.Abs(MathF.IEEERemainder(WorldYaw(play) - world, MathF.Tau));
            (shown, world) = (play.Recoil.Yaw, WorldYaw(play));
        }

        play.ChargedBlow(degrees);
        Assert.True(play.Ghoul.Stagger.IsActive, "The blow did not stagger it.");
        Add();
        // Such a blow shows as the stagger, no longer as a hit reaction (issue #1089).
        var reacted = play.Stagger.Active;
        for (var tick = 0; tick < 60; tick++)
        {
            play.Tick();
            reacted |= play.Stagger.Active;
            Add();
        }

        Assert.True(reacted, "Nothing showed.");
        Assert.InRange(worldWay, 0.9f * degrees * MathF.PI / 180f, 1.1f * degrees * MathF.PI / 180f);
        Assert.InRange(shownWay, 0f, worldWay + 0.02f);
    }

    // The blow that staggers shows as the stagger (issue #1089); a shot into the running stagger still shows as a hit reaction, and it must
    // not wheel the picture either. Blade and axe have not even arrived then: the shot does not set off their stagger early.
    [Theory]
    [InlineData(WeaponKind.Club, 0f, 90f)]
    [InlineData(WeaponKind.Club, 0f, 180f)]
    [InlineData(WeaponKind.SilverBlade, 0f, 90f)]
    [InlineData(WeaponKind.SilverBlade, 0f, 180f)]
    [InlineData(WeaponKind.Whip, 90f, 180f)]
    public void A_shot_into_a_running_stagger_does_not_turn_the_picture_to_and_fro(WeaponKind weapon, float blow, float shot)
    {
        var play = new HitReactionPlay(unaware: true);
        play.World.Player.EquipMelee(weapon);
        play.ChargedBlow(blow);
        play.Tick();
        play.Tick();
        var (shows, shown, world) = (play.Stagger.Active, play.Recoil.Yaw, WorldYaw(play));
        var (shownWay, worldWay) = (0f, 0f);

        play.Struck(shot * MathF.PI / 180f);
        Assert.True(play.Ghoul.Stagger.IsActive && play.Recoil.Took, "The shot did not show in the stagger.");
        Assert.Equal(shows, play.Stagger.Active);
        for (var tick = 0; tick < 60; tick++)
        {
            shownWay += MathF.Abs(MathF.IEEERemainder(play.Recoil.Yaw - shown, MathF.Tau));
            worldWay += MathF.Abs(MathF.IEEERemainder(WorldYaw(play) - world, MathF.Tau));
            (shown, world) = (play.Recoil.Yaw, WorldYaw(play));
            play.Tick();
        }

        Assert.InRange(shownWay, 0f, worldWay + 0.02f);
    }

    // Over a warning the pose comes without a turn, and only for a blow that was first and only in the first half of the warning.
    [Theory]
    [InlineData(true, 0.2f, true)]
    [InlineData(false, 0.2f, false)]
    [InlineData(true, 0.6f, false)]
    [InlineData(true, null, false)]
    public void Over_a_warning_only_an_earlier_blow_shows_and_it_does_not_turn(bool beforeWarning, float? warning, bool shows)
    {
        var recoils = new HitRecoils(HitRecoilProfile.Ghoul);
        recoils.Hit(1, Weapon.Blade, new Vector3(0f, 0f, -3f), 0f, beforeWarning);

        var frames = Enumerable.Range(0, 20).Select(_ => recoils.Show(
            1, Vector3.Zero, 0f, SimulationClock.SecondsPerTick, free: false, canTurn: true, dead: false, warning)).ToList();

        Assert.Equal(shows, frames[0].Active);
        Assert.Equal(shows, frames[0].Took);
        Assert.All(frames, frame => Assert.Equal(0f, frame.Yaw));
        // Nothing of it stays behind the pose: no turn that would still be on its way back.
        Assert.InRange(frames.Count(frame => frame.Active), shows ? 1 : 0, shows ? 5 : 0);
    }

    [Theory]
    [InlineData(Weapon.Club, false, 0.15f)]
    [InlineData(Weapon.Whip, false, 0.15f)]
    [InlineData(Weapon.Blade, false, 0.15f)]
    [InlineData(Weapon.Blade, true, 0f)]
    [InlineData(Weapon.HuntersAxe, true, 0f)]
    [InlineData(Weapon.Pistol, false, 0f)]
    public void The_pose_waits_only_for_a_swing_that_is_still_on_its_way(Weapon weapon, bool hasArrived, float lead) =>
        Assert.Equal(lead, HitRecoils.LeadSeconds(weapon, hasArrived, 0.15f));

    // The game has no tests with a window: this holds only WHERE the reaction is wired in.
    [Fact]
    public void The_game_throws_the_bodies_with_what_HeldBlows_shows()
    {
        var events = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "RunEvents.cs"));
        // What HeldBlows shows, and of that the hits of impacts only when the drawn figure is there (issue #1035).
        var source = events.IndexOf(": session.HeldImpacts.Read(session.HeldBlows.Shown);", StringComparison.Ordinal);
        var shown = events.IndexOf("foreach (var gameEvent in shown)", StringComparison.Ordinal);
        var call = events.IndexOf("ShowRecoil(gameEvent);", StringComparison.Ordinal);

        Assert.True(source >= 0 && shown > source && call > shown, "The reaction is not fed from the shown events.");
        Assert.Equal(call, events.LastIndexOf("ShowRecoil(gameEvent);", StringComparison.Ordinal));
        Assert.Contains("session.HeldBlows.Waits(hit)", events, StringComparison.Ordinal);
        Assert.Contains("session.HeldBlows.CameBeforeWarning(hit)", events, StringComparison.Ordinal);
        var ghouls = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "Rendering", "GhoulViews.cs"));
        Assert.Contains("canTurn: GhoulRecoilPose.MayTurn(ghoul)", ghouls, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_rules_of_the_world_are_the_same_with_and_without_it(bool strong)
    {
        var drawn = new HitReactionPlay(strong);
        var bare = new HitReactionPlay(strong);
        var health = drawn.Ghoul.Health;
        for (var tick = 0; tick < 240; tick++)
        {
            // One is shot every half second and drawn with its reaction, the other only ticked.
            var shoot = tick % 30 == 0;
            if (shoot)
            {
                drawn.Attack();
            }
            else
            {
                drawn.Tick();
            }

            var player = bare.World.Player;
            var aim = drawn.World.Player.View;
            player.Look(PlayerInput.None with
            {
                Look = new Vector2(
                    -(aim.YawRadians - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                    -(aim.PitchRadians - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
            });
            bare.World.Tick(shoot ? PlayerInput.None with { Shoot = true } : PlayerInput.None);

            Assert.Equal(bare.Ghoul.Position, drawn.Ghoul.Position);
            Assert.Equal(bare.Ghoul.Facing, drawn.Ghoul.Facing);
            Assert.Equal(bare.Ghoul.State, drawn.Ghoul.State);
            Assert.Equal(bare.Ghoul.Health, drawn.Ghoul.Health);
            Assert.Equal(bare.World.Player.Health, drawn.World.Player.Health);
        }

        Assert.True(drawn.Ghoul.Health < health, "Nothing was ever hit.");
    }

    // Stunned it neither crawls nor turns, so the claws and toes can be held against their places without the hit (art bible rule 35).
    [Theory]
    [InlineData(false, FromLeft)]
    [InlineData(false, FromBehind)]
    [InlineData(false, FromRight)]
    [InlineData(true, FromLeft)]
    [InlineData(true, FromBehind)]
    [InlineData(true, FromRight)]
    public void Struck_from_the_side_or_behind_claws_and_toes_stay_where_they_are(bool strong, float from)
    {
        foreach (var wait in new[] { 0, 30, 37, 45 })
        {
            var play = Stunned(strong, wait, from);
            while (play.Recoil.Active)
            {
                Assert.All(Contacts(play), contact =>
                {
                    Assert.InRange(new Vector2(contact.Shown.X - contact.Unhit.X, contact.Shown.Z - contact.Unhit.Z).Length(), 0f, 0.02f);
                    Assert.InRange(MathF.Abs(contact.Shown.Y - contact.Unhit.Y), 0f, 0.025f);
                });
                play.Tick();
            }
        }
    }

    // From the front the trunk goes up and back and the arms are stretched: a carrying claw then comes off the floor a little, as in the
    // judged film. What stays on the floor does not slide, and the toes do not move at all.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Struck_from_the_front_the_claws_on_the_floor_do_not_slide(bool strong)
    {
        foreach (var wait in new[] { 0, 30, 37, 45 })
        {
            var play = Stunned(strong, wait, FromFront);
            while (play.Recoil.Active)
            {
                var contacts = Contacts(play);
                foreach (var (shown, unhit) in contacts.Take(2).Where(contact => contact.Unhit.Y <= 0.05f))
                {
                    Assert.InRange(shown.Y - unhit.Y, -0.02f, 0.09f);
                    if (shown.Y < unhit.Y + 0.025f)
                    {
                        Assert.InRange(new Vector2(shown.X - unhit.X, shown.Z - unhit.Z).Length(), 0f, 0.025f);
                    }
                }

                Assert.All(contacts.Skip(2), toe => Assert.InRange(Vector3.Distance(toe.Shown, toe.Unhit), 0f, 0.02f));
                play.Tick();
            }
        }
    }

    // The model itself dips up to 2 cm into the floor at some crawl phases. The reaction adds little to that; the claw tips of the
    // stronger ghoul, struck from the side, go deepest.
    [Theory]
    [InlineData(false, 0.015f)]
    [InlineData(true, 0.035f)]
    public void The_reaction_hardly_takes_anything_under_the_floor(bool strong, float most)
    {
        foreach (var from in new[] { FromFront, FromLeft, FromBehind, FromRight })
        {
            foreach (var wait in new[] { 0, 30, 37, 45 })
            {
                var play = Stunned(strong, wait, from);
                while (play.Recoil.Active)
                {
                    var floor = MathF.Min(0f, play.Lowest(play.Unhit));
                    Assert.True(play.Lowest(play.Shown) >= floor - most, $"{floor - play.Lowest(play.Shown)} m under, from {from}, wait {wait}.");
                    play.Tick();
                }
            }
        }
    }

    // The hit tick throws the figure; after it the reaction changes only a little from tick to tick.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_the_tick_of_the_hit_jumps(bool strong)
    {
        foreach (var from in new[] { FromFront, FromLeft, FromBehind, FromRight })
        {
            var play = new HitReactionPlay(strong);
            play.ApplyStun();
            var (shown, unhit) = (play.Shown, play.Unhit);
            play.Struck(from);
            Assert.InRange(Change(play, shown, unhit), 0.14f, 0.5f);

            while (play.Recoil.Active)
            {
                (shown, unhit) = (play.Shown, play.Unhit);
                play.Tick();
                Assert.InRange(Change(play, shown, unhit), 0f, 0.09f);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Three_quick_hits_do_not_freeze_it(bool strong)
    {
        var play = new HitReactionPlay(strong);
        play.ApplyStun();
        var still = 0;
        for (var tick = 0; tick < 34; tick++)
        {
            var before = play.Shown;
            if (tick is 0 or 11 or 22)
            {
                play.Struck(FromFront);
                Assert.True(play.Farthest(before, play.Shown) > 0.04f, $"The hit of tick {tick} does not show.");
            }
            else
            {
                play.Tick();
            }

            // Only the short hold at the full pose right after a hit stands.
            still = play.Farthest(before, play.Shown) < 0.001f ? still + 1 : 0;
            Assert.True(still <= (int)HitRecoilProfile.Ghoul.HoldTicks, $"Stands since {still} ticks at tick {tick}.");
        }
    }

    // What the ghoul announces reads as ever: no pose, no turn - only the flash and the old jerk, which the stronger ghoul
    // trades for its tremble.
    [Theory]
    [InlineData(GhoulState.WindingUp, false)]
    [InlineData(GhoulState.WindingUp, true)]
    [InlineData(GhoulState.Recovering, false)]
    public void A_hit_leaves_the_wind_up_and_the_opening_after_it_alone(GhoulState state, bool strong)
    {
        var play = new HitReactionPlay(strong);
        play.Until(state);

        play.Struck(FromBehind);

        Assert.Equal(state, play.Ghoul.State);
        Assert.False(play.Recoil.Active);
        Assert.Equal(0f, play.Farthest(play.Unhit, play.Shown), 0.0001f);
        if (!strong)
        {
            Assert.True(play.Flinch > 0f);
            return;
        }

        // The stronger ghoul does not jerk, it trembles instead - also while it winds up (issue #1529).
        for (var tick = 0; tick < 5; tick++)
        {
            Assert.Equal(0f, play.Flinch);
            Assert.True(play.Shake.Length() > 0f, $"Stands still {tick} ticks after the hit.");
            play.Tick();
        }
    }

    // The probe's weakness: a reaction cut off the moment the wind-up begins. Here it gives way over a few ticks.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_wind_up_that_begins_in_the_reaction_takes_it_over_without_a_cut(bool strong)
    {
        var soft = GivesWay(strong, HitRecoilProfile.Ghoul);
        var cut = GivesWay(strong, HitRecoilProfile.Ghoul with { ReleaseTicks = 0.001f });

        Assert.InRange(soft.Ticks, 2, (int)HitRecoilProfile.Ghoul.ReleaseTicks + 1);
        Assert.True(soft.Most < 0.7f * cut.Most, $"Gives way by up to {soft.Most} m a tick, cut off {cut.Most} m.");
    }

    // The flames and the frost sit on the body as drawn (GhoulBody takes the frames of the reaction).
    [Fact]
    public void What_burns_on_its_body_moves_with_the_reaction()
    {
        var play = new HitReactionPlay();
        play.ApplyStun();
        play.Struck(FromFront);
        var head = GhoulBody.RestPivots[GhoulBody.Head];
        var snout = new Vector3(0f, 0f, 0.2f);
        var drawn = Vector3.Transform(snout, play.Shown[GhoulBody.Head]);

        var carried = GhoulBody.Of(play.Ghoul, play.Gait).Carry(head + snout, GhoulBody.Head);
        var without = GhoulBody.Of(play.Ghoul, play.Gait with { Recoil = null }).Carry(head + snout, GhoulBody.Head);

        Assert.InRange(Vector3.Distance(carried, drawn), 0f, 0.01f);
        Assert.InRange(Vector3.Distance(without, drawn), 0.06f, 1f);
    }

    private static float WorldYaw(HitReactionPlay play) => MathF.Atan2(play.Ghoul.Facing.X, play.Ghoul.Facing.Z);

    private static HitReactionPlay Stunned(bool strong, int wait, float from)
    {
        var play = new HitReactionPlay(strong);
        for (var tick = 0; tick < wait; tick++)
        {
            play.Tick();
        }

        play.ApplyStun();
        play.Struck(from);
        Assert.True(play.Recoil.Active, $"No reaction after {wait} ticks.");
        return play;
    }

    // Hands, then toes: where the point that carries is, as drawn and as without the reaction.
    private static List<(Vector3 Shown, Vector3 Unhit)> Contacts(HitReactionPlay play) =>
    [
        .. Enumerable.Range(0, 4).Select(limb =>
        {
            var part = new[] { GhoulBody.ForearmLeft, GhoulBody.ForearmRight, 8, 10 }[limb];
            var point = limb < 2 ? GhoulCrawlTable.HandContact[limb] : GhoulCrawlTable.ToeContact[limb - 2];
            return (Vector3.Transform(point, play.Shown[part]), Vector3.Transform(point, play.Unhit[part]));
        }),
    ];

    // How far the reaction itself goes in one tick, not what the pose under it does.
    internal static float Change(HitReactionPlay play, Matrix4x4[] shown, Matrix4x4[] unhit) =>
        Enumerable.Range(0, shown.Length).Max(part => play.Body.Corners[part].Max(corner =>
            (Vector3.Transform(corner, play.Shown[part]) - Vector3.Transform(corner, play.Unhit[part])
                - (Vector3.Transform(corner, shown[part]) - Vector3.Transform(corner, unhit[part]))).Length()));

    // Struck two ticks before the ghoul begins its wind-up: how long the reaction stays in it, and how far it goes in one tick.
    private static (int Ticks, float Most) GivesWay(bool strong, HitRecoilProfile profile)
    {
        var ahead = new HitReactionPlay(strong);
        var windUp = 0;
        for (; ahead.Ghoul.State != GhoulState.WindingUp; windUp++)
        {
            Assert.True(windUp < 900, "It never wound up.");
            ahead.Tick();
        }

        var play = new HitReactionPlay(strong, profile);
        for (var tick = 0; tick < windUp - 3; tick++)
        {
            play.Tick();
        }

        play.Struck(FromFront);
        Assert.Equal(GhoulState.Chasing, play.Ghoul.State);
        var (ticks, most) = (0, 0f);
        while (play.Recoil.Active)
        {
            var (shown, unhit) = (play.Shown, play.Unhit);
            play.Tick();
            if (play.Ghoul.State == GhoulState.WindingUp)
            {
                ticks++;
                most = MathF.Max(most, Change(play, shown, unhit));
            }
        }

        return (ticks, most);
    }
}
