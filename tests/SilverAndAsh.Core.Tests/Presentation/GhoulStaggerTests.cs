using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The stagger of the ghoul as it is drawn (issue #1089, variant B): a player charges and strikes a ghoul in a real world, which is ticked
/// and posed the way the game's view does it (<see cref="HitReactionPlay"/>), hit-stop and late arrival of the blow included.
/// </summary>
public class GhoulStaggerTests
{
    private const float FromFront = 0f;
    private const float FromLeft = 90f;
    private const float FromBehind = 180f;
    private const float FromRight = -90f;

    // Long enough for the blow to arrive, the stagger and the way back.
    private const int Watched = 60;

    public static TheoryData<bool, WeaponKind, float> Blows()
    {
        var blows = new TheoryData<bool, WeaponKind, float>();
        foreach (var strong in new[] { false, true })
        {
            foreach (var weapon in new[] { WeaponKind.SilverBlade, WeaponKind.HuntersAxe, WeaponKind.Club, WeaponKind.Whip })
            {
                foreach (var from in new[] { FromFront, FromLeft, FromBehind, FromRight })
                {
                    blows.Add(strong, weapon, from);
                }
            }
        }

        return blows;
    }

    [Theory]
    [MemberData(nameof(Blows))]
    public void Every_blow_that_staggers_shows_the_pose_once_and_never_ahead_of_the_rule(bool strong, WeaponKind weapon, float from)
    {
        var play = Struck(strong, weapon, from);
        var (began, ended, peak) = (0, 0, 0f);
        for (var tick = 0; tick < Watched; tick++)
        {
            var was = play.Stagger.Active;
            var stagger = play.Ghoul.Stagger;
            play.Tick();
            began += !was && play.Stagger.Active ? 1 : 0;
            peak = MathF.Max(peak, play.Stagger.Body);
            if (was && !play.Stagger.Active)
            {
                ended = tick;
                Assert.False(stagger.IsActive, "The picture was done before the stagger.");
            }

            // On its way back only when half of the stagger is over.
            Assert.False(play.Stagger.Back > 0f && stagger.Elapsed < stagger.Ticks / 2, $"On its way back at {stagger.Elapsed}.");
        }

        Assert.True(began <= 1, $"It began {began} times.");
        Assert.InRange(peak, 0.9f, 1f);
        Assert.True(ended > 0, "It never ended.");
    }

    // Blade and axe are seen to arrive after the swing and then hold the picture; the pose hurries, but still ends a little late.
    [Theory]
    [MemberData(nameof(Blows))]
    public void The_pose_ends_at_most_a_few_ticks_after_the_stagger(bool strong, WeaponKind weapon, float from)
    {
        var play = Struck(strong, weapon, from);
        while (play.Ghoul.Stagger.IsActive)
        {
            play.Tick();
        }

        var late = 0;
        for (; late < Watched && play.Stagger.Active; late++)
        {
            play.Tick();
        }

        Assert.InRange(late, 0, weapon is WeaponKind.Club or WeaponKind.Whip ? 1 : 10);
    }

    [Fact]
    public void The_pose_lasts_as_long_as_the_balance_lets_it_stagger()
    {
        var shipped = Balance.Default.Stagger.Light.Seconds;

        var longer = ShownTicks(2f * shipped) - ShownTicks(shipped);

        Assert.InRange(longer, SimulationClock.SecondsToTicks(shipped) - 2, SimulationClock.SecondsToTicks(shipped) + 2);

        static int ShownTicks(float seconds)
        {
            var play = new HitReactionPlay(unaware: true, staggerSeconds: seconds);
            play.World.Player.EquipMelee(WeaponKind.Club);
            play.ChargedBlow(FromLeft);
            var shown = 0;
            for (var tick = 0; tick < 2 * Watched; tick++)
            {
                shown += play.Stagger.Active ? 1 : 0;
                play.Tick();
            }

            return shown;
        }
    }

    // The attacker stands at that shoulder: it is thrown back, its arm flies out and its claw leaves the floor, the head turns with it.
    [Theory]
    [InlineData(false, FromLeft, 1)]
    [InlineData(false, FromRight, 0)]
    [InlineData(true, FromLeft, 1)]
    [InlineData(true, FromRight, 0)]
    public void The_struck_side_is_the_one_the_blow_came_from(bool strong, float from, int struck)
    {
        var play = Struck(strong, WeaponKind.Whip, from);
        while (play.Stagger.Body < 0.95f)
        {
            play.Tick();
        }

        var side = struck == 0 ? -1f : 1f;
        var claw = Claw(play, struck);
        Assert.InRange(claw.Y, 0.3f, 0.6f);
        Assert.InRange(claw.X * side, 0.55f, 1f);
        Assert.InRange(Claw(play, 1 - struck).Y, -0.05f, 0.08f);
        var snout = Vector3.TransformNormal(Vector3.UnitZ, play.Shown[GhoulBody.Head]);
        Assert.InRange(snout.X * side, 0.5f, 1f);
    }

    // What makes it readable: in the full pose trunk and head are leaned, turned and tilted, the jaw is torn open and the body is thrown
    // aside. Only that each of these is clearly there, not how far: the pose may still be tuned.
    [Theory]
    [InlineData(false, FromLeft)]
    [InlineData(false, FromRight)]
    [InlineData(true, FromLeft)]
    [InlineData(true, FromRight)]
    public void In_the_full_pose_trunk_head_and_jaw_are_clearly_elsewhere(bool strong, float from)
    {
        const float Clearly = 4f; // degrees
        var play = Struck(strong, WeaponKind.Whip, from);
        var headFollows = false;
        while (play.Stagger.Body < 0.95f || play.Stagger.Head < 0.95f)
        {
            headFollows |= play.Stagger.Body > play.Stagger.Head + 0.2f;
            play.Tick();
        }

        foreach (var (part, on) in new (int, int?)[] { (GhoulBody.Torso, null), (GhoulBody.Head, GhoulBody.Torso) })
        {
            var lies = Turned(play, part, on);
            Assert.True(MathF.Abs(lies.X) > Clearly, $"Part {part} is not leaned: {lies}.");
            Assert.True(MathF.Abs(lies.Y) > Clearly, $"Part {part} is not turned: {lies}.");
            Assert.True(lies.Z * MathF.Sign(lies.Y) > Clearly, $"Part {part} is not tilted along with its turn: {lies}.");
        }

        Assert.True(MathF.Abs(Turned(play, 2, GhoulBody.Head).X) > Clearly, "The jaw is not torn open.");
        Assert.True(Vector3.Distance(play.Shown[GhoulBody.Torso].Translation, play.Unhit[GhoulBody.Torso].Translation) > 0.04f, "The body is not thrown aside.");
        Assert.True(headFollows, "The head does not follow the trunk.");
    }

    // Dead it has its own fall: from the frame of its death on nothing of the stagger is left.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_ghoul_killed_in_the_stagger_drops_the_pose_at_once(bool strong)
    {
        var play = Struck(strong, WeaponKind.Whip, FromLeft);
        while (play.Stagger.Body < 0.95f)
        {
            play.Tick();
        }

        play.Ghoul.TakeDamage(play.Ghoul.Health, []);
        Assert.True(play.Ghoul.IsDead, "It lives.");
        for (var tick = 0; tick < Watched; tick++)
        {
            play.Tick();
            Assert.False(play.Stagger.Active, $"It still staggers {tick} ticks after its death.");
        }
    }

    [Fact]
    public void A_blow_from_behind_throws_it_forward_and_one_from_the_front_back()
    {
        Assert.InRange(FrontOf(FromBehind), 0.95f, 1f);
        Assert.InRange(FrontOf(FromFront), -1f, -0.95f);

        static float FrontOf(float from)
        {
            var play = Struck(false, WeaponKind.Whip, from);
            while (!play.Stagger.Active)
            {
                play.Tick();
            }

            return play.Stagger.Front;
        }
    }

    // The blow itself throws it round within three ticks; after that it hangs and goes back into the crawl or into an attack without a cut.
    [Theory]
    [MemberData(nameof(Blows))]
    public void Only_the_blow_itself_jumps(bool strong, WeaponKind weapon, float from)
    {
        var play = Struck(strong, weapon, from);
        var sinceBlow = play.Stagger.Active ? 0 : -1;
        for (var tick = 0; tick < Watched; tick++)
        {
            var (before, was) = (play.Shown, play.Stagger.Active);
            play.Tick();
            sinceBlow = sinceBlow >= 0 || play.Stagger.Active ? sinceBlow + 1 : -1;
            if (sinceBlow >= 0 && !was && !play.Stagger.Active)
            {
                return; // over: from here on it is the attack that moves it
            }

            var way = play.Farthest(before, play.Shown);
            Assert.True(way < (sinceBlow is >= 0 and < 3 ? 0.65f : 0.32f), $"{way} m, {sinceBlow} ticks after the blow, {play.Ghoul.State}.");
        }
    }

    // A shot threw it a moment before: the blow takes over from that reaction, and what is left of it fades under the stagger.
    // Measured without the pose under it: the attack it goes into is quicker than that.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, 1)]
    [InlineData(WeaponKind.SilverBlade, 8)]
    [InlineData(WeaponKind.Whip, 3)]
    [InlineData(WeaponKind.Whip, 12)]
    public void It_takes_over_from_a_running_hit_reaction_without_a_cut(WeaponKind weapon, int before)
    {
        var play = new HitReactionPlay(unaware: true);
        play.World.Player.EquipMelee(weapon);
        play.ApplyStun(); // or the shot wakes it and it winds up
        play.ChargedBlow(FromFront, before);
        Assert.True(play.Ghoul.Stagger.IsActive, "The blow did not stagger it.");
        Assert.True(play.Recoil.Active, "The shot no longer shows.");

        var (seen, sinceBlow) = (play.Stagger.Active, play.Stagger.Active ? 0 : -1);
        for (var tick = 0; tick < Watched; tick++)
        {
            var (shown, unhit) = (play.Shown, play.Unhit);
            play.Tick();
            seen |= play.Stagger.Active;
            sinceBlow = sinceBlow >= 0 || play.Stagger.Active ? sinceBlow + 1 : -1;
            Assert.InRange(HitReactionTests.Change(play, shown, unhit), 0f, sinceBlow is >= 0 and < 3 ? 0.65f : 0.32f);
        }

        Assert.True(seen, "The stagger did not show.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_crawl_stands_still_in_the_stagger_and_goes_on_from_there(bool strong)
    {
        var play = new HitReactionPlay(strong);
        play.World.Player.PlaceAt(play.World.Player.Position - new Vector3(0f, 0f, 2f)); // time enough for a full charge
        play.ChargedBlowWhen(ghoul => ghoul.State == GhoulState.Chasing && Distance(play) < 2.6f);
        Assert.True(play.Ghoul.Stagger.IsActive, "The blow did not stagger it.");
        var (phase, crawl) = (play.Gait.CrawlPhase, play.Gait.Crawl);
        Assert.True(crawl > 0.5f, "It did not crawl.");

        play.Tick();
        while (play.Ghoul.Stagger.IsActive)
        {
            Assert.Equal((phase, crawl), (play.Gait.CrawlPhase, play.Gait.Crawl));
            play.Tick();
        }

        play.Tick();
        play.Tick();
        Assert.NotEqual(phase, play.Gait.CrawlPhase);
    }

    // The rules let an attack under way run on, and the opening after it is what the player waits for (issue #1022): both keep their pose.
    [Theory]
    [InlineData(GhoulState.WindingUp)]
    [InlineData(GhoulState.Recovering)]
    public void An_attack_under_way_and_the_opening_after_it_keep_their_pose(GhoulState state)
    {
        var play = new HitReactionPlay();
        // Before the window of the counter (#1087): in it the charged blow would break the attack off.
        play.ChargedBlowWhen(ghoul => ghoul.State == state && !ghoul.CounterWindow.IsOpen);
        Assert.True(play.Ghoul.Stagger.IsActive && play.Ghoul.State == state, "The blow did not stagger it.");

        while (play.Ghoul.Stagger.IsActive && play.Ghoul.State != GhoulState.Chasing)
        {
            Assert.False(play.Stagger.Active);
            play.Tick();
        }
    }

    [Theory]
    [InlineData(false, WeaponKind.SilverBlade)]
    [InlineData(true, WeaponKind.SilverBlade)]
    [InlineData(false, WeaponKind.HuntersAxe)]
    public void An_attack_announced_after_the_stagger_shows_nothing_of_it_in_its_second_half(bool strong, WeaponKind weapon)
    {
        var (overlapped, wound) = (0, false);
        foreach (var from in new[] { FromFront, FromLeft, FromBehind, FromRight })
        {
            var play = Struck(strong, weapon, from);
            var announced = 0;
            for (var tick = 0; tick < 2 * Watched; tick++)
            {
                play.Tick();
                if (play.Ghoul.State == GhoulState.WindingUp)
                {
                    announced++;
                    overlapped = play.Stagger.Active ? Math.Max(overlapped, announced) : overlapped;
                    // It gives way at once: long before it would have come back by itself most of it is gone.
                    Assert.False(play.Stagger.Active && announced > 6 && play.Stagger.Weight > 0.5f, $"Still {play.Stagger.Weight} of it after {announced} ticks.");
                    wound |= play.Ghoul.WindUpProgress > 0.5f;
                    Assert.False(play.Stagger.Active && play.Ghoul.WindUpProgress > 0.5f, $"Still there at {play.Ghoul.WindUpProgress}.");
                }
            }
        }

        Assert.True(overlapped > 6 && wound, "No announcement took over from a stagger: nothing was tested.");
    }

    // A stun stands still and shows sparks; nothing of the stagger.
    [Fact]
    public void A_stun_alone_does_not_look_like_it()
    {
        var play = new HitReactionPlay();
        play.ApplyStun();
        for (var tick = 0; tick < Watched; tick++)
        {
            play.Tick();
            Assert.True(play.Ghoul.Status.Has(StatusKind.Stun));
            Assert.False(play.Stagger.Active);
        }
    }

    [Fact]
    public void A_shot_and_a_blow_that_does_not_stagger_keep_the_hit_reaction()
    {
        var play = new HitReactionPlay(unaware: true);
        play.Struck(0f);
        Assert.True(play.Recoil.Took && !play.Stagger.Active);

        play = new HitReactionPlay(unaware: true);
        play.Struck(0f, Weapon.Club);
        Assert.True(play.Recoil.Took && !play.Stagger.Active);
    }

    // What carries does not slide: a claw or a toe that moves over the floor is lifted.
    [Theory]
    [MemberData(nameof(Blows))]
    public void What_stands_on_the_floor_does_not_slide(bool strong, WeaponKind weapon, float from)
    {
        var play = Struck(strong, weapon, from);
        for (var tick = 0; tick < Watched; tick++)
        {
            var before = Contacts(play);
            var facing = play.Ghoul.Facing;
            var still = play.Ghoul.Stagger.IsActive;
            play.Tick();
            if (!play.Stagger.Active || !still || !play.Ghoul.Stagger.IsActive || Vector3.Distance(facing, play.Ghoul.Facing) > 1e-4f)
            {
                continue;
            }

            var after = Contacts(play);
            for (var i = 0; i < 4; i++)
            {
                if (MathF.Max(before[i].Y, after[i].Y) < 0.03f)
                {
                    var way = new Vector2(after[i].X - before[i].X, after[i].Z - before[i].Z).Length();
                    Assert.True(way < 0.03f, $"Limb {i} slides {way} m in tick {tick}.");
                }
            }
        }
    }

    // As for the hit reaction: the claws of the stronger ghoul go deepest.
    [Theory]
    [MemberData(nameof(Blows))]
    public void Hardly_anything_goes_under_the_floor(bool strong, WeaponKind weapon, float from)
    {
        var play = Struck(strong, weapon, from);
        for (var tick = 0; tick < Watched; tick++)
        {
            play.Tick();
            if (play.Stagger.Active)
            {
                var under = MathF.Min(0f, play.Lowest(play.Unhit)) - play.Lowest(play.Shown);
                Assert.True(under < (strong ? 0.035f : 0.015f), $"{under} m under in tick {tick}.");
            }
        }
    }

    // Blade and axe arrive ticks after the swing: until then nothing shows. Then it is torn round, hangs through its flight (the whip
    // pulls it back in, too) and comes back only where it landed.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void A_counter_shows_from_the_blow_through_the_flight_to_the_end_of_the_stagger(WeaponKind weapon)
    {
        var play = new HitReactionPlay();
        play.World.Player.EquipMelee(weapon);
        play.ChargedBlowWhen(ghoul => ghoul.CounterWindow.IsOpen);
        Assert.True(play.Ghoul.Stagger.IsActive && play.Ghoul.State == GhoulState.Chasing, "It was no counter.");

        var landed = play.World.Events.OfType<CounterLanded>().Any();
        for (var tick = 0; tick < Watched && !landed; tick++)
        {
            Assert.False(play.Stagger.Active, "It shows before the blow has arrived.");
            play.Tick();
            landed = play.World.Events.OfType<CounterLanded>().Any();
        }

        Assert.True(landed, "The blow never arrived.");
        var way = Vector3.Normalize((play.Ghoul.Position - play.World.Player.Position) with { Y = 0f });
        Assert.InRange(Vector3.Distance(way, play.Ghoul.Stagger.Way), 0f, 0.05f);
        for (var tick = 0; tick < 4; tick++)
        {
            play.Tick();
        }

        Assert.True(play.Ghoul.Stagger.Elapsed < 0, "It does not fly.");
        while (play.Ghoul.Stagger.Elapsed < play.Ghoul.Stagger.Ticks / 2)
        {
            Assert.InRange(play.Stagger.Body, 0.9f, 1f);
            play.Tick();
        }
    }

    [Fact]
    public void What_burns_on_its_body_moves_with_it()
    {
        var play = Struck(false, WeaponKind.Whip, FromLeft);
        while (play.Stagger.Head < 0.9f)
        {
            play.Tick();
        }

        var head = GhoulBody.RestPivots[GhoulBody.Head];
        var snout = new Vector3(0f, 0f, 0.2f);
        var drawn = Vector3.Transform(snout, play.Shown[GhoulBody.Head]);

        Assert.InRange(Vector3.Distance(GhoulBody.Of(play.Ghoul, play.Gait).Carry(head + snout, GhoulBody.Head), drawn), 0f, 0.01f);
    }

    // What the picture reads from the rules: a push comes first and counts below zero, then the stagger runs tick by tick to its end.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, false)]
    [InlineData(WeaponKind.Club, true)]
    public void The_stagger_tells_how_far_it_is_and_which_way_the_blow_went(WeaponKind weapon, bool pushes)
    {
        var play = Struck(false, weapon, FromLeft);
        var stagger = play.Ghoul.Stagger;
        var way = Vector3.Normalize((play.Ghoul.Position - play.World.Player.Position) with { Y = 0f });

        Assert.Equal(SimulationClock.SecondsToTicks(Balance.Default.Stagger.Light.Seconds), stagger.Ticks);
        Assert.Equal(pushes, stagger.Elapsed < 0);
        Assert.InRange(Vector3.Distance(way, stagger.Way), 0f, 0.05f);
        for (var elapsed = stagger.Elapsed; stagger.IsActive; elapsed++)
        {
            Assert.Equal(elapsed, stagger.Elapsed);
            play.Tick();
        }

        play.Tick();
        Assert.Equal(stagger.Ticks, stagger.Elapsed);
    }

    // The game has no tests with a window: this holds only WHERE the stagger is wired in.
    [Fact]
    public void The_view_of_the_game_draws_it_as_the_tests_do()
    {
        var view = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "Rendering", "GhoulViews.cs"));

        Assert.Contains("_staggers.Hit(hit.TargetId, hit.Weapon);", view, StringComparison.Ordinal);
        Assert.Contains("_staggers.Forget(ghoul.Id);", view, StringComparison.Ordinal);
        Assert.Contains("GhoulGait.SecondsOf(ghoul, state.Seconds)", view, StringComparison.Ordinal);
        var shown = view.IndexOf("_staggers.Show(ghoul, worldYaw, state.Seconds, state.FrameSeconds)", StringComparison.Ordinal);
        var dismissed = view.IndexOf("_recoils.Dismiss(ghoul.Id);", StringComparison.Ordinal);
        var recoil = view.IndexOf("_recoils.Show(", StringComparison.Ordinal);
        Assert.True(shown >= 0 && dismissed > shown && recoil > dismissed, "The stagger does not come before the hit reaction.");
        Assert.Contains("GhoulRecoilPose.Pose(posture, recoil, model.Rig.Pivots, _turns, stagger)", view, StringComparison.Ordinal);
        Assert.Contains("_leapSteps.Forget(ghoul.Id);   // torn away", view, StringComparison.Ordinal);
    }

    private static HitReactionPlay Struck(bool strong, WeaponKind weapon, float from)
    {
        var play = new HitReactionPlay(strong, unaware: true);
        play.World.Player.EquipMelee(weapon);
        play.ChargedBlow(from);
        Assert.True(play.Ghoul.Stagger.IsActive, "The blow did not stagger it.");
        return play;
    }

    // How the part lies against the pose without the stagger, seen from the part it hangs on, in degrees: X how far its front is raised or
    // lowered (leaned), Y how far it looks aside (turned), Z how far its shoulders or ears are out of level (tilted).
    private static Vector3 Turned(HitReactionPlay play, int part, int? on)
    {
        return Lie(play.Shown) - Lie(play.Unhit);

        Vector3 Lie(Matrix4x4[] frames)
        {
            var toParent = on is { } parent && Matrix4x4.Invert(frames[parent], out var inverse) ? inverse : Matrix4x4.Identity;
            var (front, side) = (Vector3.TransformNormal(Vector3.UnitZ, frames[part] * toParent), Vector3.TransformNormal(Vector3.UnitX, frames[part] * toParent));
            return new Vector3(MathF.Asin(Math.Clamp(front.Y, -1f, 1f)), MathF.Atan2(front.X, front.Z), MathF.Asin(Math.Clamp(side.Y, -1f, 1f))) * (180f / MathF.PI);
        }
    }

    private static float Distance(HitReactionPlay play) =>
        Vector3.Distance(play.Ghoul.Position with { Y = 0f }, play.World.Player.Position with { Y = 0f });

    private static Vector3 Claw(HitReactionPlay play, int hand) => Contacts(play)[hand];

    private static Vector3[] Contacts(HitReactionPlay play) =>
    [
        .. Enumerable.Range(0, 4).Select(limb => Vector3.Transform(
            limb < 2 ? GhoulCrawlTable.HandContact[limb] : GhoulCrawlTable.ToeContact[limb - 2],
            play.Shown[new[] { GhoulBody.ForearmLeft, GhoulBody.ForearmRight, 8, 10 }[limb]])),
    ];
}
