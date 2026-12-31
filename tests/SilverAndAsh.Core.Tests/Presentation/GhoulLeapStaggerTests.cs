using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A stronger ghoul struck in the air of its leap (issue #1581) staggers when it has landed, and so does its picture: the pose begins with the
/// landing, once and in full length, and nothing is left of a blow from which no stagger comes. Played as the game does it: first the tick of
/// the rules, then the blow reaches the picture (<see cref="HitReactionPlay"/>).
/// </summary>
public class GhoulLeapStaggerTests
{
    // Long enough for the rest of the flight, the stagger and the way back.
    private const int Watched = 60;

    private static readonly int Whole = SimulationClock.SecondsToTicks(Balance.Default.Stagger.Heavy.Seconds);

    private static HitReactionPlay At(int tick)
    {
        var play = new HitReactionPlay(strong: true, leaps: true);
        for (var i = 0; !(play.Ghoul.State == GhoulState.Leaping && play.Ghoul.Leap!.Ticks == tick); i++)
        {
            Assert.True(i < 900, "It never leapt.");
            play.Tick();
        }

        return play;
    }

    // A blow that staggers it, as a second player deals it.
    private static HitReactionPlay StruckAt(int tick)
    {
        var play = At(tick);
        Blow(play);
        return play;
    }

    private static void Blow(HitReactionPlay play, PlayerInput? input = null)
    {
        play.Ghoul.Stagger.TryStart(play.World.Balance.Stagger.Heavy, 0, play.Ghoul.Facing);
        play.Struck(0f, Weapon.Whip, input: input);
    }

    // Plays on; how often the pose began, in how many frames it showed and how many of them were in the air.
    private static (int Began, int Shown, int InTheAir, float Peak) Watch(HitReactionPlay play)
    {
        var (began, shown, flying, peak, was) = (0, 0, 0, 0f, false);
        for (var i = 0; i < Watched; i++)
        {
            var active = play.Stagger.Active;
            began += active && !was ? 1 : 0;
            shown += active ? 1 : 0;
            flying += active && play.Ghoul.Leap!.Phase == GhoulLeapPhase.Flying ? 1 : 0;
            peak = MathF.Max(peak, play.Stagger.Body);
            was = active;
            play.Tick();
        }

        return (began, shown, flying, peak);
    }

    /// <summary>Just after the take-off, in the middle, at the strike and shortly before the landing.</summary>
    public static TheoryData<int> InTheAir => [44, 56, 66, 68];

    [Theory]
    [MemberData(nameof(InTheAir))]
    public void Struck_in_the_air_it_shows_the_whole_stagger_from_the_landing_on(int tick)
    {
        var play = StruckAt(tick);
        Assert.Equal(GhoulLeapPhase.Flying, play.Ghoul.Leap!.Phase);

        // It hangs in no pose of a stagger until it is down; from the tick of the landing on it does.
        for (var i = 0; play.Ghoul.Leap!.Phase == GhoulLeapPhase.Flying; i++)
        {
            Assert.True(i < Watched, "It never landed.");
            Assert.False(play.Stagger.Active, "It staggers in the air.");
            play.Tick();
        }

        Assert.True(play.Stagger is { Active: true, Took: true }, "It staggers, but does not look like it.");

        // As long as a blow on the floor shows, from the first frame to the last.
        var onTheFloor = StruckAt(10);
        Assert.True(onTheFloor.Stagger.Active);
        var floor = Watch(onTheFloor);
        Assert.InRange(floor.Shown, Whole - 1, Whole + 1);
        Assert.Equal(floor, Watch(play));
        Assert.Equal((1, 0), (floor.Began, floor.InTheAir));
        Assert.True(floor.Peak > 0.9f);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void A_charged_blow_of_the_player_in_the_air_shows_after_the_landing(WeaponKind weapon)
    {
        // Its claw has struck: from here on a blow is no counter any more. Blade and axe are seen to arrive ticks later.
        var play = new HitReactionPlay(strong: true, leaps: true);
        play.World.Player.EquipMelee(weapon);
        play.ChargedBlowWhen(ghoul => ghoul.Leap is { Phase: GhoulLeapPhase.Flying, Ticks: GhoulLeapMotion.StrikesAt });
        Assert.True(play.Ghoul.Stagger.IsActive && play.Ghoul.Leap!.Phase == GhoulLeapPhase.Flying, "The blow did not stagger it in the air.");
        var (began, shown, flying, peak) = Watch(play);
        Assert.Equal((1, 0), (began, flying));
        Assert.True(peak > 0.9f, $"The pose came to {peak:0.00} only.");
        Assert.True(shown > Whole / 2, $"The pose showed in {shown} frames.");
    }

    [Theory]
    [MemberData(nameof(InTheAir))]
    public void It_goes_from_the_landing_into_the_stagger_and_on_into_the_crawl_without_a_cut(int tick)
    {
        var play = StruckAt(tick);
        var since = -1;
        for (var i = 0; i < Watched; i++)
        {
            var before = play.Shown;
            play.Tick();
            since = since >= 0 || play.Stagger.Active ? since + 1 : -1;
            var way = play.Farthest(before, play.Shown);
            var most = since is >= 0 and < 3 ? 0.65f : 0.32f;   // as for a blow on the floor: only the blow itself throws it round
            Assert.True(way < most, $"{way:0.00} m, {since} ticks after the pose began, {play.Ghoul.State}.");
        }

        Assert.True(since > 0, "The stagger did not show.");
    }

    // Torn off its feet it does not go back to where they stood in the leap: it crawls on from where it is.
    [Fact]
    public void After_the_stagger_nothing_of_the_leap_holds_its_hands_and_feet()
    {
        var held = 0;
        foreach (var tick in new[] { 12, 24, 36, 74, 82 })
        {
            var play = At(tick);
            held += play.LeapHolds ? 1 : 0;
            Blow(play);
            Assert.True(play.Stagger.Active);
            for (var i = 0; i < Watched && (i < 2 || play.Ghoul.State != GhoulState.Leaping); i++)
            {
                play.Tick();
                Assert.True(!play.LeapHolds || play.Ghoul.State == GhoulState.Leaping, $"Struck in tick {tick}: held {i} ticks after.");
            }
        }

        Assert.True(held > 0, "It held nothing before: nothing was tested.");
    }

    [Fact]
    public void Struck_twice_in_the_air_it_staggers_once()
    {
        var play = StruckAt(50);
        for (var i = 0; i < 5; i++)
        {
            play.Tick();
        }

        Blow(play);
        Assert.Equal(GhoulLeapPhase.Flying, play.Ghoul.Leap!.Phase);
        var (began, shown, flying, _) = Watch(play);
        Assert.Equal((1, 0), (began, flying));
        Assert.InRange(shown, Whole - 1, Whole + 1);
    }

    [Fact]
    public void Dead_or_stunned_in_the_air_it_shows_nothing_of_the_blow_later()
    {
        foreach (var dies in new[] { true, false })
        {
            var play = StruckAt(50);
            if (dies)
            {
                play.Ghoul.TakeDamage(10_000_000, []);
            }
            else
            {
                play.ApplyStun();
            }

            Assert.Equal(0, Watch(play).Began);
        }
    }

    [Fact]
    public void A_blow_whose_stagger_is_over_or_never_came_leaves_nothing_for_the_next_one()
    {
        // It did not stagger: a stagger that comes in the same flight without a blow (there is none in the game) shows nothing of it.
        var play = At(50);
        play.Struck(0f, Weapon.Whip);
        play.Ghoul.Stagger.Start(play.World.Balance.Stagger.Heavy, 0);
        Assert.Equal(0, Watch(play).Began);
    }

    [Fact]
    public void Countered_in_the_air_it_waits_for_that_blow_and_not_for_the_one_before()
    {
        // The axe is seen to arrive ticks after its swing: until then nothing shows, whatever hit it before.
        var play = new HitReactionPlay(strong: true, leaps: true);
        play.World.Player.EquipMelee(WeaponKind.HuntersAxe);
        var struck = false;
        play.ChargedBlowWhen(ghoul =>
        {
            if (!struck && ghoul.Leap!.Phase == GhoulLeapPhase.Flying)
            {
                struck = true;
                Blow(play, PlayerInput.None with { Melee = true });   // the player goes on drawing back
            }

            return struck && ghoul.CounterWindow.IsOpen && ghoul.Leap!.TicksToStrike <= 4;
        });
        Assert.True(play.Ghoul.Leap!.IsFalling, "It was no counter.");
        Assert.True(play.TicksToImpact > 1);
        for (var tick = 1; tick < play.TicksToImpact; tick++)
        {
            Assert.False(play.Stagger.Active, "It shows before the blow has arrived.");
            play.Tick();
        }

        Assert.Equal(1, Watch(play).Began);
    }
}
