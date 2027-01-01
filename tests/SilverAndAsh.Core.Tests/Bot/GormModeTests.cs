using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1877: "gorm" measures a player who stands in front of Gorm and keeps the combo going. The real boss room
// (assets/rooms/boss/great-hall), tick by tick, with Balance.Default.
public class GormModeTests
{
    private static readonly string Rooms = RepositoryFiles.Find("assets/rooms");

    private static readonly GormSet BladeAndPistol = new(WeaponKind.SilverBlade, WeaponKind.Pistol);

    private static RoomTemplate Room => RoomPreview.Load(GormMode.Room, Rooms);

    private static GormResult Fight(GormWay way, bool mortal = false, float reaction = 0f, Action<string>? trace = null)
    {
        var report = new Report();
        var result = GormFight.Play(Room, way, BladeAndPistol, reaction, 1, mortal, Balance.Default, report, trace);
        Assert.Equal(0, report.Findings);
        return result;
    }

    // Plays the bot in front of Gorm for some seconds and gives back every tick: its input and what happened.
    private static List<(PlayerInput Input, float Edge, List<GameEvent> Events, int Hits)> Front(bool evades, int seconds)
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };
        var world = new RoomPreview(Room).NewWorld(1, balance);
        var play = new Play(world, new Report(), "test");
        var bot = new FrontBot(world, balance, 0f, evades);
        var ticks = new List<(PlayerInput, float, List<GameEvent>, int)>();
        for (var i = 0; i < seconds * SimulationClock.TicksPerSecond; i++)
        {
            var input = bot.Next();
            play.Tick(input);
            var edge = Play.Distance(world.Player.Position, world.Gorm!.Position) - BodySizes.Gorm.Radius;
            ticks.Add((input, edge, [.. world.Events], world.Player.Combo.Hits));
        }

        return ticks;
    }

    // What the measurement rests on: it stands right in front of him and its hands take turns.
    [Fact]
    public void TheStandingBot_StaysInFrontOfGorm_AndItsCombo_NeverBreaksOnTheSameHand()
    {
        var ticks = Front(evades: false, seconds: 60);

        var reach = Balance.Default.Melee(WeaponKind.SilverBlade).Range * FightPolicy.MeleeShare;
        var near = ticks.Count(each => each.Edge <= reach);
        Assert.True(near > ticks.Count * 0.8, $"near Gorm on {near} of {ticks.Count} ticks");
        Assert.DoesNotContain(ticks.SelectMany(each => each.Events).OfType<ComboEnded>(), ended => ended.Reason == ComboEnd.SameHand);
        Assert.True(ticks.Max(each => each.Hits) >= Balance.Default.Combo.FirstTierHits, $"longest combo {ticks.Max(each => each.Hits)}");
        Assert.DoesNotContain(ticks, each => each.Input.Jump || each.Input.Dash);
    }

    // It swings and shoots, and standing at him it does not walk.
    [Fact]
    public void TheStandingBot_UsesBothHands_AndDoesNotGoRoundHim()
    {
        var ticks = Front(evades: false, seconds: 60);

        Assert.Contains(ticks, each => each.Input.Melee);
        Assert.Contains(ticks, each => each.Input.Shoot);
        var standing = ticks.Count(each => each.Input.Move == Vector2.Zero);
        Assert.True(standing > ticks.Count * 0.8, $"standing on {standing} of {ticks.Count} ticks");
    }

    [Fact]
    public void TheBotThatEvadesOnTheSpot_JumpsAndDodges_AndTakesLessThanTheOneThatDoesNot()
    {
        var standing = Front(evades: false, seconds: 30);
        var evading = Front(evades: true, seconds: 30);

        Assert.Contains(evading, each => each.Input.Jump);
        static int Taken(List<(PlayerInput, float, List<GameEvent> Events, int)> ticks) =>
            ticks.SelectMany(each => each.Events).OfType<PlayerHit>().Sum(hit => hit.Damage);
        Assert.True(Taken(evading) < Taken(standing), $"evading took {Taken(evading)}, standing {Taken(standing)}");
        var reach = Balance.Default.Melee(WeaponKind.SilverBlade).Range * FightPolicy.MeleeShare;
        Assert.True(evading.Count(each => each.Edge <= reach) > evading.Count * 0.8);
    }

    // A slow player too sees the raised club early enough: the reaction time runs from there, not from the wave.
    [Fact]
    public void WithAReactionTimeOfFourTenths_TheHammerIsStillJumped()
    {
        var result = Fight(GormWay.InPlace, reaction: 0.4f);

        Assert.True(result.Whole.Stucks > 0, "his club never stuck: the wave always hit");
        Assert.True(result.Whole.StuckDealt > 0);
    }

    [Theory]
    [InlineData((int)GormWay.Stand)]
    [InlineData((int)GormWay.InPlace)]
    [InlineData((int)GormWay.Step)]
    [InlineData((int)GormWay.Late)]
    [InlineData((int)GormWay.Bot)]
    [InlineData((int)GormWay.Strict)]
    public void TheSameSeed_GivesTheSameFight(int way) =>
        Assert.Equal(Fight((GormWay)way, mortal: true), Fight((GormWay)way, mortal: true));

    // The two readings of the hammer: from the raised club the wave is jumped even slowly, from the rolling wave it is not.
    [Fact]
    public void ReadingTheHammerOnlyAtTheWave_WithFourTenths_TakesItsHits()
    {
        var late = Fight(GormWay.Late, reaction: 0.4f);
        var early = Fight(GormWay.InPlace, reaction: 0.4f);

        Assert.Contains("Gorm (shockwave)", late.Taken);
        Assert.DoesNotContain("Gorm (shockwave)", early.Taken);
    }

    // The one step out of line: out from under a falling stone.
    [Fact]
    public void SteppingOutOfTheStones_TakesNoStoneDamage_WhereStandingFastDoes()
    {
        static int Stones(GormResult result) => result.Taken.Split(';')
            .Where(each => each.StartsWith("Gorm (stone)=", StringComparison.Ordinal))
            .Sum(each => int.Parse(each.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture));

        var still = Fight(GormWay.InPlace);
        var stepping = Fight(GormWay.Step);

        Assert.True(Stones(still) > 0, "no stone hit the one that does not step");
        Assert.True(Stones(stepping) < Stones(still), $"stepping {Stones(stepping)}, still {Stones(still)}");
    }

    // The trace is what a reader checks the bot by: a line for every button press, with both hands in it.
    [Fact]
    public void TheTrace_ShowsBothHands()
    {
        var lines = new List<string>();

        Fight(GormWay.Stand, mortal: true, trace: lines.Add);

        Assert.Contains(lines, line => line.Contains("| Melee"));
        Assert.Contains(lines, line => line.Contains("| Shoot"));
    }

    [Fact]
    public void TheMortalStandingPlayer_Dies_TheOtherOneFightsToTheEnd()
    {
        var mortal = Fight(GormWay.Stand, mortal: true);
        var whole = Fight(GormWay.Stand);

        Assert.Equal(FightEnd.Died, mortal.End);
        Assert.Equal(FightEnd.Won, whole.End);
        Assert.True(whole.Whole.Taken > Balance.Default.Player.MaxHealth);
        Assert.True(whole.Whole.Dealt >= Balance.Default.Gorm.MaxHealth);
        Assert.True(whole.Phase2.Ticks > 0);
    }

    // The strict way: once the ranged hand is next, the blade is not swung, and an empty pistol is reloaded.
    [Fact]
    public void KeepingTheCombo_SwingsNoBlade_WhileTheRangedHandIsNext()
    {
        var world = new RoomPreview(Room).NewWorld(1, Balance.Default);
        var play = new Play(world, new Report(), "test");
        var bot = new FrontBot(world, Balance.Default, 0f, evades: true);
        var player = world.Player;
        var swing = PlayerInput.None with { Melee = true };
        Assert.True(ComboHands.Keep(player, swing).Melee);
        Assert.False(ComboHands.Keep(player, swing).Reload);

        var reached = play.TicksUntil(
            60 * SimulationClock.TicksPerSecond, PlayerInput.None,
            () =>
            {
                if (player.Combo.NextHand == WeaponHand.Ranged && !player.MeleeCharge.IsCharging)
                {
                    return true;
                }

                play.Tick(bot.Next());
                return false;
            });

        Assert.True(reached, "the ranged hand was never next");
        Assert.False(ComboHands.Keep(player, swing).Melee);
        Assert.True(ComboHands.Keep(player, PlayerInput.None with { Shoot = true }).Shoot);
    }

    // On the spot: what can be got clear of and is close is jumped, what lies ahead is waited for, what neither jump nor
    // dodge clears is taken, and without stamina nothing is done.
    [Fact]
    public void InPlace_JumpsTheWaveThatIsClose_AndNothingElse()
    {
        var mover = FightMover.From(Balance.Default.Player);
        var zone = new StrikeZone(Vector2.Zero, 12f, Vector2.UnitY, -1f);
        var wave = Balance.Default.Gorm.ShockwaveHeight + 0.1f;
        EvadeKind? Choose(float due, float clearAbove, bool canJump = true, bool canDodge = true) =>
            FrontBot.InPlace([new BlowDanger(zone, due, clearAbove)], mover, new Vector2(1f, 0f), 0f, 0f, canJump, canDodge);

        Assert.Equal(EvadeKind.Jump, Choose(0.3f, wave));
        Assert.Null(Choose(1f, wave));
        Assert.Null(Choose(0.3f, 10f));
        Assert.Null(Choose(0.3f, wave, canJump: false, canDodge: false));
    }

    [Fact]
    public void TheTable_HasARowPerWayPairAndReaction_AndOneForTheStandingPlayer()
    {
        var mode = new GormMode { Sets = [BladeAndPistol], Reactions = [0f, 0.25f], Ways = [GormWay.Stand, GormWay.InPlace], Parallel = 2 };
        mode.Load(Rooms);
        mode.Seeds.Add(1);
        var report = new Report();

        var results = mode.FightAll(report);
        var lines = GormMode.Table(results).ToList();

        Assert.Equal(0, report.Findings);
        Assert.Equal((1 + 2) * 2, results.Count);
        Assert.Equal(3 * 3, lines.Count(line => line.StartsWith("| Stand ", StringComparison.Ordinal) || line.StartsWith("| InPlace ", StringComparison.Ordinal)));
        Assert.Contains(lines, line => line.StartsWith("| Stand | SilverBlade+Pistol | - |", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("--ways", "stand,bot", null)]
    [InlineData("--ways", "fly", "--ways takes")]
    [InlineData("--sets", "axe+pistol,blade+crossbow", null)]
    [InlineData("--sets", "pistol+blade", "--sets takes")]
    [InlineData("--sets", "blade", "--sets takes")]
    [InlineData("--reaction", "0,0.4", null)]
    [InlineData("--reaction", "3", "--reaction takes")]
    [InlineData("--parallel", "0", "--parallel takes")]
    public void Options_TakeWhatTheyName(string name, string value, string? refusal)
    {
        var index = 0;

        var error = GormOptions.Read(new GormMode(), [name, value], ref index);

        Assert.Equal(1, index);
        if (refusal is null)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.StartsWith(refusal, error);
        }
    }

    [Fact]
    public void Options_BelongToModeGormOnly()
    {
        Assert.True(GormOptions.Claims("gorm", "--reaction"));
        Assert.False(GormOptions.Claims("fight", "--reaction"));
    }
}
