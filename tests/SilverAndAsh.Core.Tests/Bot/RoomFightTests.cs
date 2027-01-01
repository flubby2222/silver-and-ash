using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1404: "fight --room" fights a room template three ways - melee alone, ranged alone, both with the combo - over the
// same seeds. Real rooms (assets/rooms), real worlds, tick by tick, with Balance.Default.
public class RoomFightTests
{
    private static readonly string Rooms = RepositoryFiles.Find("assets/rooms");

    private static RoomFights Set(string choice, int parallel = 1, params int[] seeds)
    {
        var rooms = new RoomFights { Choice = choice, Parallel = parallel };
        Assert.Null(rooms.Load(Rooms));
        rooms.Seeds.AddRange(seeds);
        return rooms;
    }

    private static RoomResult Fight(FightWay way, int seed = 1, float reaction = 0f, Balance? balance = null)
    {
        var rooms = Set("combat/pillars");
        var report = new Report();
        var result = rooms.Fight(rooms.Templates.Single(), way, reaction, seed, balance ?? Balance.Default, report);
        Assert.Equal(0, report.Findings);
        return result;
    }

    [Theory]
    [InlineData((int)FightWay.Melee)]
    [InlineData((int)FightWay.Ranged)]
    [InlineData((int)FightWay.Both)]
    public void TheSameSeed_GivesTheSameFight(int way) => Assert.Equal(Fight((FightWay)way), Fight((FightWay)way));

    [Fact]
    public void FightsSideBySide_GiveWhatFightsOneByOneGive()
    {
        var one = Set("combat/pillars,combat/niches", 1, 1, 2).FightAll(Balance.Default, [0f, 0.25f], new Report());
        var four = Set("combat/pillars,combat/niches", 4, 1, 2).FightAll(Balance.Default, [0f, 0.25f], new Report());

        Assert.Equal(2 * 3 * 2 * 2, one.Count);
        Assert.Equal(one, four);
    }

    // One hand makes no combo; changing hands does - that is what tells the three ways apart.
    [Fact]
    public void OnlyTheWayWithBothHands_BuildsACombo()
    {
        // With the combo switched to experience, so the experience of its kills can be seen (issue #1797).
        var experience = Balance.Default with { Combo = Balance.Default.Combo with { BonusIsDamage = false } };
        var melee = Fight(FightWay.Melee, balance: experience);
        var ranged = Fight(FightWay.Ranged, balance: experience);
        var both = Fight(FightWay.Both, balance: experience);

        Assert.Equal(1, melee.Kills.LongestCombo);
        Assert.Equal(1, ranged.Kills.LongestCombo);
        Assert.Equal(0, melee.HighestTier + ranged.HighestTier);
        Assert.True(both.Kills.LongestCombo >= Balance.Default.Combo.FirstTierHits, $"longest combo {both.Kills.LongestCombo}");
        Assert.True(both.HighestTier >= 1);
        Assert.True(both.Kills.Combo > 0);

        // As shipped the combo gives damage: the tiers are reached all the same, without experience for them.
        var shipped = Fight(FightWay.Both);
        Assert.True(shipped.HighestTier >= 1);
        Assert.Equal(0, shipped.Kills.Combo);
    }

    // The ranged weapon asked for is the one in the other hand, not the pistol every player starts with.
    [Fact]
    public void WithBothHands_TheBotDrawsTheRangedWeaponAskedFor()
    {
        var world = new RoomPreview(RoomPreview.Load("combat/pillars.txt", Rooms)).NewWorld(1, Balance.Default);
        FightMode.GiveStartWeapon(world, WeaponKind.Rifle);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.SilverBlade, Balance.Default, bothHands: true, ranged: WeaponKind.Rifle);
        Assert.Equal(WeaponKind.Pistol, world.Player.Ranged.Kind);

        play.Tick(bot.Next());

        Assert.Equal(WeaponKind.Rifle, world.Player.Ranged.Kind);
    }

    // The reaction time reaches the bot that plays: with 2 s nothing announced is dodged any more. Seeds 1..4 together.
    [Fact]
    public void WithALongReactionTime_TheBotTakesMoreDamage()
    {
        var seeds = Enumerable.Range(1, 4).ToList();

        var atOnce = seeds.Sum(seed => Fight(FightWay.Melee, seed).DamageTaken);
        var late = seeds.Sum(seed => Fight(FightWay.Melee, seed, reaction: 2f).DamageTaken);

        Assert.True(late > atOnce, $"damage taken {atOnce} at once, {late} with 2 s");
    }

    [Fact]
    public void TheWholeFight_IsCountedFromTheSealingOfTheRoom()
    {
        var result = Fight(FightWay.Melee);
        var world = new RoomPreview(RoomPreview.Load("combat/pillars.txt", Rooms)).NewWorld(1, Balance.Default);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.SilverBlade, Balance.Default);
        var sealedAt = 0L;
        while (!world.Rooms[0].IsCleared && world.Ticks < 3600)
        {
            play.Tick(bot.Next());
            sealedAt = world.Events.OfType<RoomSealed>().Any() ? world.Ticks : sealedAt;
        }

        Assert.Equal(FightEnd.Won, result.End);
        Assert.True(sealedAt > 1, $"sealed in tick {sealedAt}: the bot walks in first");
        Assert.Equal(world.Ticks - sealedAt, result.Ticks);
    }

    [Fact]
    public void WithOneHealthPoint_AFightIsLost()
    {
        var frail = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1 } };

        var result = Fight(FightWay.Melee, seed: 1, reaction: 2f, balance: frail);

        Assert.Equal(FightEnd.Died, result.End);
        Assert.Equal(1, result.DamageTaken);
    }

    [Fact]
    public void TheDepth_GivesTheBudgetAndMixOfAFartherRoom()
    {
        var difficulty = Balance.Default.Difficulty;

        var near = new RoomFights().Deepened(Balance.Default).Difficulty;
        var far = new RoomFights { Depth = 1f }.Deepened(Balance.Default).Difficulty;

        Assert.Equal(difficulty.BudgetNear, near.BudgetNear);
        Assert.Equal(difficulty.BudgetFar, far.BudgetNear);
        Assert.Equal(difficulty.GhoulWeightFar, far.GhoulWeightNear);
        Assert.Equal(difficulty.BatWeightFar, far.BatWeightNear);
    }

    // Issue #334: crossbow skeletons stand only from a share of the way on. A room on its own has no way, so its depth stands
    // for it - just below that share there is none, from it on the seeds bring some.
    [Fact]
    public void FromTheShareOfTheWayOn_ARoomOnItsOwnHasCrossbowSkeletons()
    {
        var from = Balance.Default.Difficulty.CrossbowSkeletonFromShare;
        static int Skeletons(float depth)
        {
            var values = new RoomFights { Depth = depth }.Deepened(Balance.Default);
            var room = new RoomPreview(RoomPreview.Load("combat/pillars.txt", Rooms));
            return Enumerable.Range(1, 30).Sum(seed => room.NewWorld(seed, values).CrossbowSkeletons.Count);
        }

        Assert.Equal(0, Skeletons(0f));
        Assert.Equal(0, Skeletons(from - 0.01f));
        Assert.True(Skeletons(from) > 0, $"no skeleton at depth {from}");
        Assert.True(Skeletons(1f) > 0, "no skeleton at depth 1");
    }

    // --depth reaches the fight that is played: a farther room brings more enemies to beat.
    [Fact]
    public void AFartherRoom_IsFoughtWithMoreEnemies()
    {
        static int Beaten(float depth)
        {
            var rooms = Set("combat/pillars");
            rooms.Depth = depth;
            var result = rooms.Fight(rooms.Templates.Single(), FightWay.Melee, 0f, 1, Balance.Default, new Report());
            Assert.Equal(FightEnd.Won, result.End);
            return result.Kills.KillsAtTier.None;
        }

        var near = Beaten(0f);
        var far = Beaten(1f);

        Assert.True(far > near, $"{near} enemies at depth 0, {far} at depth 1");
    }

    // A fight that fails writes into a report of its own; the finding must reach the report of the run - its exit code
    // hangs on it.
    [Fact]
    public void AFightThatFails_IsAFindingOfTheRun()
    {
        var rooms = Set("combat/pillars", 2, 1);
        rooms.Ranged = WeaponKind.Club; // no ranged weapon (--ranged refuses it): the bot with both hands cannot draw it
        var report = new Report();

        var results = rooms.FightAll(Balance.Default, [0f], report);

        Assert.Equal(1, report.Findings);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void AllRooms_AreEveryCombatAndBossRoom()
    {
        var rooms = Set("all");

        var expected = new[] { "combat", "boss" }.Sum(kind => Directory.GetFiles(Path.Combine(Rooms, kind), "*.txt").Length);
        Assert.Equal(expected, rooms.Templates.Count);
        Assert.All(rooms.Templates, room => Assert.True(room.Kind is RoomKind.Combat or RoomKind.Boss, room.Name));
    }

    [Theory]
    [InlineData("combat/nothing", "nothing")]
    [InlineData("start/nothing", "nothing")]
    public void ARoomThatIsNotThere_IsNamedInTheMessage(string choice, string name) =>
        Assert.Contains(name, new RoomFights { Choice = choice }.Load(Rooms));

    [Fact]
    public void ARoomWithoutEnemies_IsNoFightRoom()
    {
        var start = Directory.GetFiles(Path.Combine(Rooms, "start"), "*.txt")[0];

        Assert.Contains("no fight room", new RoomFights { Choice = "start/" + Path.GetFileName(start) }.Load(Rooms));
    }

    [Fact]
    public void TheTable_HasARowPerRoomAndWay_AndOneOverAllRooms()
    {
        static RoomResult Result(string room, FightEnd end, long ticks, int damage) => new(
            room, FightWay.Both, 0.25f, 1, end, ticks, damage, 2,
            new KillExperience(10, 0, 1, 4, (1, 2, 3, 0)), new AttackTally());

        var table = RoomFights.Table(
            [Result("a", FightEnd.Won, 600, 10), Result("a", FightEnd.Died, 90, 100), Result("b", FightEnd.Stuck, 60, 0)]).ToList();

        Assert.Contains("| a | both | 0.25 | 1/2 (50%) | 1/2 | 10.0 | 55.0 | 4 | 2/2/0 | 2/4/6/0 |", table);
        Assert.Contains("| b | both | 0.25 | 1/1 (100%) | 0/1 | - | 0.0 | 4 | 1/1/0 | 1/2/3/0 |", table);
        Assert.Contains("| all rooms | both | 0.25 | 2/3 (67%) | 1/3 | 10.0 | 36.7 | 4 | 3/3/0 | 3/6/9/0 |", table);
    }
}
