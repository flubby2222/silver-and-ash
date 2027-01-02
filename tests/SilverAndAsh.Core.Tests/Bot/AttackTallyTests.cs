using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// PR #1689: "announced / hit" counts every hit a player took, in real fights, tick by tick. Each fight is played twice:
// once by the tool, once more by hand (same seed, same bot, same fight) to count the player's hits.
public class AttackTallyTests
{
    private static int Hits(AttackTally tally) => AttackTally.Names.Sum(name => tally.Of(name).Hit);

    // Gorm's chain reports its hit only when the swing is over: a fight that ends with that blow never gets there.
    [Fact]
    public void AChainBlowThatKills_IsCounted()
    {
        var folder = RepositoryFiles.Find("assets/rooms");
        var rooms = new RoomFights { Choice = "boss/great-hall" };
        Assert.Null(rooms.Load(folder));
        var result = rooms.Fight(rooms.Templates.Single(), FightWay.Melee, 1f, 1, Balance.Default, new Report());

        var world = new RoomPreview(rooms.Templates.Single()).NewWorld(1, Balance.Default);
        FightMode.GiveStartWeapon(world, WeaponKind.SilverBlade);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.SilverBlade, Balance.Default, reaction: 1f);
        while (!world.Player.IsDead && world.Ticks < RoomFights.TickLimit)
        {
            play.Tick(bot.Next());
        }

        Assert.Equal(FightEnd.Died, result.End);
        Assert.Equal(GormState.Swinging, world.Gorm!.State); // he dies in the middle of a swing
        Assert.Empty(world.Events.OfType<GormSwung>());
        Assert.Equal(play.Events.OfType<PlayerHit>().Count(), Hits(result.Attacks));
    }

    // Issue #334: the bolt of a crossbow skeleton hits with the same event as the spit of a bat, but counts for the skeleton.
    // A player who stands still, 8 m in front of one: every announced shot flies, all but the last ones hit in time.
    [Fact]
    public void TheBoltsOfACrossbowSkeleton_AreCountedForIt_AndNotForTheBat()
    {
        var level = LevelParser.Parse("P\n.\n.\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 4)]);
        var world = new GameWorld(level, 0, Balance.Default) { PlayersCannotDie = true };
        var play = new Play(world, new Report(), "test");
        var tally = new AttackTally();
        for (var tick = 0; tick < 900; tick++)
        {
            play.Tick(PlayerInput.None);
            tally.Add(world);
        }

        var announced = play.Events.OfType<CrossbowSkeletonWindUp>().Count();
        var hits = play.Events.OfType<PlayerHit>().Count();
        Assert.True(hits >= 3, $"only {hits} hits - the test would prove little");
        Assert.Equal(new AttackCount(announced, hits), tally.Of("skeleton shot"));
        Assert.Equal(default, tally.Of("bat spit"));
        Assert.Equal(hits, Hits(tally));
        Assert.Equal($"skeleton shot {announced}/{hits}", tally.Text());
    }

    // The way to Gorm, with a player who lasts: hits of the chain in the middle of a swing, of the bat's spit and of a
    // crossbow bolt. Whether a bolt hits depends on the seed: none did with seed 1 (issue #1012).
    [Fact]
    public void OnTheWayToGorm_EveryHitIsCounted_ForTheOneThatDealtIt()
    {
        const int seed = 8;
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        var mode = new FightMode { Balance = Tough, Reactions = [2f] };
        var result = mode.Fight(zero, seed, WeaponKind.Pistol, new Report());

        var world = zero.NewRun(seed, Tough);
        FightMode.GiveStartWeapon(world, WeaponKind.Pistol);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.Pistol, Tough, reaction: 2f);
        while (world.Ticks < result.Ticks)
        {
            play.Tick(bot.Next());
        }

        Assert.True(result.Attacks.Of("Gorm swing").Hit > 0, result.Attacks.Text());
        Assert.True(result.Attacks.Of("bat spit").Hit > 0, result.Attacks.Text());
        Assert.True(result.Attacks.Of("skeleton shot").Hit > 0, result.Attacks.Text());
        // Issue #334: the bolt of a crossbow skeleton is a projectile too, and counts for the skeleton (see the test above).
        Assert.Equal(play.Events.OfType<ProjectileHitPlayer>().Count(hit => hit.Kind == ProjectileKind.BloodBolt), result.Attacks.Of("bat spit").Hit);
        Assert.Equal(play.Events.OfType<ProjectileHitPlayer>().Count(hit => hit.Kind == ProjectileKind.CrossbowBolt), result.Attacks.Of("skeleton shot").Hit);
        Assert.Equal(play.Events.OfType<ProjectileHitPlayer>().Count(), result.Attacks.Of("bat spit").Hit + result.Attacks.Of("skeleton shot").Hit);
        Assert.Equal(play.Events.OfType<PlayerHit>().Count(), Hits(result.Attacks));
    }
}
