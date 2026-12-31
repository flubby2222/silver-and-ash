using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1404: the reaction time of the fight bot, the counting of announced and landed attacks, and the options that set
// them.
public class FightReactionTests
{
    private const float Quarter = 0.25f;

    private static readonly int QuarterTicks = SimulationClock.SecondsToTicks(Quarter);

    [Fact]
    public void WithoutADelay_AThreatCountsAtOnce() =>
        Assert.True(new FightReaction(0f).Notices(new object(), ThreatKind.Blow, 100));

    [Fact]
    public void WithADelay_AThreatCountsOnceItHasShownThatLong()
    {
        var reaction = new FightReaction(Quarter);
        var ghoul = new object();

        var noticed = Enumerable.Range(100, QuarterTicks + 2).Select(tick => reaction.Notices(ghoul, ThreatKind.Blow, tick)).ToList();

        Assert.Equal(QuarterTicks, noticed.IndexOf(true));
        Assert.All(noticed.Skip(QuarterTicks), Assert.True);
    }

    [Fact]
    public void AThreatThatWasGone_IsNewAgain_AndEveryKindAndSourceWaitsOnItsOwn()
    {
        var reaction = new FightReaction(Quarter);
        var warden = new object();
        for (var tick = 0; tick <= QuarterTicks; tick++)
        {
            reaction.Notices(warden, ThreatKind.Blow, tick);
        }

        Assert.True(reaction.Notices(warden, ThreatKind.Blow, QuarterTicks + 1));
        Assert.False(reaction.Notices(warden, ThreatKind.Ring, QuarterTicks + 1));
        Assert.False(reaction.Notices(new object(), ThreatKind.Blow, QuarterTicks + 1));
        Assert.False(reaction.Notices(warden, ThreatKind.Blow, QuarterTicks + 3));
    }

    // A real room, played until the first ghoul draws back for a blow.
    private static (GameWorld World, Play Play) AtTheFirstDrawnBackArm()
    {
        var zero = new RoomPreview(RoomPreview.Load("combat/pillars.txt", RepositoryFiles.Find("assets/rooms")));
        var world = zero.NewWorld(1, Balance.Default);
        var play = new Play(world, new Report(), "test");
        var walker = new FightBot(play, WeaponKind.SilverBlade, Balance.Default);
        while (!world.Ghouls.Any(ghoul => ghoul.IsAnnouncingBlow) && world.Ticks < 1800)
        {
            play.Tick(walker.Next());
        }

        return (world, play);
    }

    // A real ghoul in a real room: from the tick it draws back, the bot's eyes give the blow only after the reaction time.
    [Fact]
    public void ADrawnBackArm_IsADangerOnlyAfterTheReactionTime()
    {
        var (world, _) = AtTheFirstDrawnBackArm();
        var drawing = world.Ghouls.First(ghoul => ghoul.IsAnnouncingBlow);
        var atOnce = new FightThreats(world, Balance.Default);
        var late = new FightThreats(world, Balance.Default, Quarter);

        var waited = 0;
        while (late.Read(world.Player, [drawing]).Count == 0 && waited < 120)
        {
            Assert.Single(atOnce.Read(world.Player, [drawing]));
            Assert.False(late.Notices(drawing));
            world.Tick(PlayerInput.None);
            waited++;
        }

        Assert.Equal(QuarterTicks, waited);
        Assert.True(late.Notices(drawing));
    }

    // The bot's step back waits for the reaction time too: in the tick the arm goes back it still attacks.
    [Fact]
    public void ADrawnBackArm_DrivesTheBotBackOnlyAfterTheReactionTime()
    {
        static PlayerInput FirstAnswer(float reaction)
        {
            var (_, play) = AtTheFirstDrawnBackArm();
            return new FightBot(play, WeaponKind.SilverBlade, Balance.Default, reaction: reaction).Next();
        }

        var atOnce = FirstAnswer(0f);
        var late = FirstAnswer(Quarter);

        Assert.True(!atOnce.Melee && atOnce.Move.Y < -0.5f, $"at once: {atOnce}");
        Assert.True(late.Melee, $"with a reaction time: {late}");
    }

    [Fact]
    public void TheTally_CountsWhatIsAnnouncedAndWhatHits_ByKind()
    {
        var tally = new AttackTally();

        tally.Add([new GhoulWindUp(1), new GhoulWindUp(2), new BatScreeched(3), new CryptWardenRingWindUp(4)]);
        tally.Add([new GhoulStruck(1, Hit: true), new GhoulStruck(2, Hit: false), new CryptWardenRingReleased(4, 0, 1)]);
        tally.Add([new GormWindUp(5, GormAttack.Hammer), new GormWindUp(5, GormAttack.Swing), new PlayerHit(0, 10), new GormSwung(5, Hit: true)]);

        Assert.Equal(new AttackCount(2, 1), tally.Of("ghoul"));
        Assert.Equal(new AttackCount(1, 0), tally.Of("bat dive"));
        Assert.Equal(new AttackCount(1, 0), tally.Of("warden ring"));
        Assert.Equal(new AttackCount(1, 0), tally.Of("Gorm wave"));
        Assert.Equal(new AttackCount(1, 1), tally.Of("Gorm swing"));
        Assert.Equal("ghoul 2/1, bat dive 1/0, warden ring 1/0, Gorm swing 1/1, Gorm wave 1/0", tally.Text());
        Assert.Equal("none", new AttackTally().Text());
    }

    // Issue #1581: a leap that is announced may break off before the take-off, so both are counted.
    [Fact]
    public void TheTally_CountsTheLeapsAnnounced_AndThoseThatTookOff()
    {
        var tally = new AttackTally();

        tally.Add([new GhoulLeapAnnounced(1), new GhoulLeapAnnounced(2)]);
        tally.Add([new GhoulLeapt(1, default), new GhoulLeapBrokenOff(2)]);
        tally.Add([new GhoulStruck(1, Hit: true, InLeap: true), new PlayerHit(0, 38)]);

        Assert.Equal("ghoul leap 2/1, ghoul take-off 1/0", tally.Text());
    }

    // Every kind of attack the game announces is counted: what hurts a player in a real run shows up in the tally.
    [Fact]
    public void ARunToGorm_CountsItsAttacks_AndEveryHitHasItsAnnouncement()
    {
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        var mode = new FightMode { Balance = Balance.Default, Reactions = [2f] };

        var result = mode.Fight(zero, 3, WeaponKind.Pistol, new Report());

        var counts = AttackTally.Names.Select(result.Attacks.Of).ToList();
        Assert.True(counts.Sum(each => each.Hit) > 0, result.Attacks.Text());
        Assert.All(counts, each => Assert.True(each.Hit <= each.Announced, result.Attacks.Text()));
    }

    [Fact]
    public void TheNote_SaysTheReactionTime_AndIsTheOldOneWithout()
    {
        Assert.Equal(FightMode.ReadingNote, FightMode.NoteFor(0f));
        Assert.Contains("0.25 s", FightMode.NoteFor(Quarter));
        Assert.DoesNotContain("reacts without delay", FightMode.NoteFor(Quarter));
    }

    private static string? Apply(FightMode fight, string option, string value) => FightOptions.ByName[option](fight, value);

    [Fact]
    public void TheOptions_SetWhatTheySay()
    {
        var fight = new FightMode();

        Assert.Null(Apply(fight, "--reaction", "0,0.25"));
        Assert.Null(Apply(fight, "--room", "all"));
        Assert.Null(Apply(fight, "--melee", "axe"));
        Assert.Null(Apply(fight, "--ranged", "rifle"));
        Assert.Null(Apply(fight, "--depth", "0.5"));
        Assert.Null(Apply(fight, "--parallel", "3"));

        Assert.Equal([0f, 0.25f], fight.Reactions);
        Assert.Equal("all", fight.Rooms.Choice);
        Assert.Equal(WeaponKind.HuntersAxe, fight.Rooms.Melee);
        Assert.Equal(WeaponKind.Rifle, fight.Rooms.Ranged);
        Assert.Equal(0.5f, fight.Rooms.Depth);
        Assert.Equal(3, fight.Rooms.Parallel);
        Assert.Null(FightOptions.Check(fight));
    }

    [Theory]
    [InlineData("--reaction", "-1")]
    [InlineData("--reaction", "0,x")]
    [InlineData("--reaction", "2.5")]
    [InlineData("--melee", "pistol")]
    [InlineData("--ranged", "blade")]
    [InlineData("--melee", "blade,axe")]
    [InlineData("--depth", "1.5")]
    [InlineData("--parallel", "0")]
    [InlineData("--parallel", "33")]
    public void AWrongValue_IsRefusedByName(string option, string value) =>
        Assert.Contains(option, Apply(new FightMode(), option, value));

    // Only mode fight reads these options: another mode says so instead of playing without them.
    [Fact]
    public void AnOptionOfTheFight_IsRefusedByAnotherMode()
    {
        Assert.Contains("--room", FightOptions.Misplaced("arena", "--room"));
        Assert.Null(FightOptions.Misplaced("fight", "--room"));
        Assert.Null(FightOptions.Misplaced("arena", null));

        var program = typeof(FightOptions).Assembly.EntryPoint!;
        Assert.Equal(2, program.Invoke(null, [new[] { "arena", "--room", "all", "--seeds", "1..1" }]));
    }

    [Fact]
    public void OptionsThatDoNotFitTogether_AreRefused()
    {
        var alone = new FightMode();
        Apply(alone, "--depth", "1");
        var several = new FightMode();
        Apply(several, "--reaction", "0,0.25");
        var mixed = new FightMode { BothHands = true };
        Apply(mixed, "--room", "all");
        var one = new FightMode();
        Apply(one, "--reaction", "0.25");

        Assert.Contains("--room", FightOptions.Check(alone));
        Assert.Contains("--room", FightOptions.Check(several));
        Assert.Contains("--both-hands", FightOptions.Check(mixed));
        Assert.Null(FightOptions.Check(one));
    }
}
