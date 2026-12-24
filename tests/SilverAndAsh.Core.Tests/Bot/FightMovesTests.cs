using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1514: the fight bot in real worlds, tick by tick - whether it gets hit by the attack that follows an enemy's
// announcement. The player has health to spare, the enemies too.
public class FightMovesTests
{
    private const int HallSide = 15;

    private const int Middle = 7;

    private static readonly Balance Sturdy = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 100_000 },
        Bat = Tough.Bat with { MaxHealth = 100_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 100_000 },
        Gorm = Tough.Gorm with { MaxHealth = 100_000 },
    };

    // Ghouls and wardens that keep up with the player (6 m/s): a bot with a ranged weapon cannot just stay out of reach.
    private static readonly Balance Quick = Sturdy with
    {
        Ghoul = Sturdy.Ghoul with { Speed = 7f },
        CryptWarden = Sturdy.CryptWarden with { Speed = 7f },
    };

    private enum Kind
    {
        Ghoul,
        Bat,
        Warden,
    }

    // A square hall with the player in the middle, one enemy some cells in front of him and a closed boss room on the
    // right (the route needs one).
    private static (GameWorld World, Play Play) Hall(Kind enemy, Balance balance, int cellsAway)
    {
        var cells = new Cell[HallSide + 5, HallSide];
        List<(int X, int Z)> hall = [];
        List<(int X, int Z)> boss = [];
        for (var x = 0; x < cells.GetLength(0); x++)
        {
            for (var z = 0; z < HallSide; z++)
            {
                var inHall = x is > 0 and < HallSide - 1 && z is > 0 and < HallSide - 1;
                var inBoss = x is > HallSide and < HallSide + 4 && z is >= 1 and <= 3;
                cells[x, z] = inHall || inBoss ? new Cell(false, Cell.DefaultFloorHeight, Cell.DefaultCeilingHeight) : Cell.Wall;
                (inHall ? hall : inBoss ? boss : null)?.Add((x, z));
            }
        }

        (int X, int Z)[] spot = [(Middle, Middle + cellsAway)];
        var level = new Level(
            cells, Middle, Middle,
            ghoulCells: enemy == Kind.Ghoul ? spot : null,
            batCells: enemy == Kind.Bat ? spot : null,
            wardenCells: enemy == Kind.Warden ? spot : null);
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "hall", 0, 0, HallSide, HallSide, 0, hall, [], []),
            new(1, RoomKind.Boss, "boss", HallSide, 0, 5, HallSide, 1, boss, [], []),
        ];
        var world = new GameWorld(level, 1, balance, [], rooms);
        return (world, new Play(world, new Report(), "test"));
    }

    // Lets the bot play until `enough` holds, at most `seconds`; counts the ticks it asks for a dodge.
    private static int Fight(Play play, FightBot bot, int seconds, Func<bool> enough)
    {
        var dodges = 0;
        for (var tick = 0; tick < seconds * 60 && !enough(); tick++)
        {
            var input = bot.Next();
            dodges += input.Dash ? 1 : 0;
            play.Tick(input);
        }

        return dodges;
    }

    private static int Count<T>(Play play) where T : GameEvent => play.Events.OfType<T>().Count();

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    public void TheGhoulsBlows_Miss_AndCostNoDodge(WeaponKind weapon)
    {
        var (_, play) = Hall(Kind.Ghoul, Quick, 2);

        var dodges = Fight(play, new FightBot(play, weapon, Quick), 60, () => Count<GhoulStruck>(play) >= 5);

        Assert.True(Count<GhoulStruck>(play) >= 3, $"the ghoul struck {Count<GhoulStruck>(play)} times");
        Assert.DoesNotContain(play.Events.OfType<GhoulStruck>(), each => each.Hit);
        Assert.Equal(0, dodges);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    public void TheBatsDives_Miss(WeaponKind weapon)
    {
        var (_, play) = Hall(Kind.Bat, Sturdy, 4);

        Fight(play, new FightBot(play, weapon, Sturdy), 120, () => Count<BatScreeched>(play) >= 6);

        Assert.True(Count<BatScreeched>(play) >= 4, $"the bat screeched {Count<BatScreeched>(play)} times");
        Assert.Empty(play.Events.OfType<BatBit>());
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    public void TheCryptWardensBlowsAndRings_Miss(WeaponKind weapon)
    {
        var (_, play) = Hall(Kind.Warden, Quick, 3);

        Fight(play, new FightBot(play, weapon, Quick), 120, () => Count<CryptWardenRingReleased>(play) >= 4);

        Assert.True(Count<CryptWardenRingReleased>(play) >= 3, $"{Count<CryptWardenRingReleased>(play)} rings");
        Assert.All(play.Events.OfType<CryptWardenRingReleased>(), each => Assert.Equal(0, each.PlayersHit));
        Assert.DoesNotContain(play.Events.OfType<CryptWardenStruck>(), each => each.Hit);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    public void TheBot_GoesRoundItsTarget_InsteadOfStanding(WeaponKind weapon)
    {
        var still = Sturdy with { Ghoul = Sturdy.Ghoul with { Speed = 0f, HitReach = 0.1f, AttackReach = 0.1f } };
        var (world, play) = Hall(Kind.Ghoul, still, 3);
        var bot = new FightBot(play, weapon, still);
        var ghoul = world.Ghouls.Single();
        var turned = 0f;
        var before = Bearing(ghoul.Position, world.Player.Position);

        for (var tick = 0; tick < 600; tick++)
        {
            play.Tick(bot.Next());
            var now = Bearing(ghoul.Position, world.Player.Position);
            turned += MathF.Abs(MathF.IEEERemainder(now - before, MathF.Tau));
            before = now;
        }

        Assert.True(turned > MathF.Tau, $"went {turned:0.0} radians round in 10 s");
    }

    private static float Bearing(Vector3 centre, Vector3 point) => MathF.Atan2(point.X - centre.X, point.Z - centre.Z);

    [Fact]
    public void TheCryptWardensHits_AreNamedAsTheLastDamage()
    {
        Assert.Equal("warden (swing)", DamageSource.Of([new PlayerHit(0, 40), new CryptWardenStruck(1, true)]));
        Assert.Equal("warden (ring)", DamageSource.Of([new PlayerHit(0, 25), new CryptWardenRingReleased(1, 1, 0)]));
        Assert.Equal("Gorm (charge)", DamageSource.Of([new PlayerHit(0, 30), new GormChargeHit(1, 0)]));
        Assert.Equal("unknown", DamageSource.Of([new PlayerHit(0, 25), new CryptWardenRingReleased(1, 0, 1)]));
    }

    [Fact]
    public void GormsSwingingChain_IsNamed_AtTheTickItHits()
    {
        var world = GormHallWorld(balance: Sturdy);
        EnterGormHall(world);
        var play = new Play(world, new Report(), "test");

        // The player stands still until the chain catches him.
        for (var tick = 0; tick < 120 * 60 && !(world.Gorm!.State == GormState.Swinging && world.Events.OfType<PlayerHit>().Any()); tick++)
        {
            play.Tick(Core.Input.PlayerInput.None);
        }

        // The game reports the swing only when it is over: the tick of the hit names no source.
        Assert.Single(world.Events.OfType<PlayerHit>());
        Assert.Empty(world.Events.OfType<GormSwung>());
        Assert.Equal("Gorm (swing)", DamageSource.Of(world));
    }

    [Fact]
    public void TheCryptWardenInSight_IsATarget()
    {
        var (world, _) = Hall(Kind.Warden, Sturdy, 3);
        var memory = new FightMemory(world);

        memory.Look(world.Player, world.Rooms[0]);

        Assert.Same(world.CryptWardens.Single(), memory.Seen.Single());
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    public void GormsBlows_Miss(WeaponKind weapon)
    {
        var world = GormHallWorld(balance: Sturdy);
        EnterGormHall(world);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, weapon, Sturdy);

        Fight(play, bot, 120, () => Count<GormSlammed>(play) >= 3 && Count<GormSwung>(play) >= 3);

        Assert.True(Count<GormSlammed>(play) >= 2, $"{Count<GormSlammed>(play)} hammer blows");
        Assert.True(Count<GormSwung>(play) >= 2, $"{Count<GormSwung>(play)} swings");
        Assert.Empty(play.Events.OfType<ShockwaveHit>());
        Assert.DoesNotContain(play.Events.OfType<GormSwung>(), each => each.Hit);
    }

    [Fact]
    public void AGhoulThatDrawsBack_IsReadAsItsBlow_AtTheTimeItLands()
    {
        var (world, play) = Hall(Kind.Ghoul, Sturdy, 2);
        var ghoul = world.Ghouls.Single();
        for (var tick = 0; tick < 300 && !ghoul.IsAnnouncingBlow; tick++)
        {
            play.Tick(Core.Input.PlayerInput.None);
        }

        var danger = Assert.IsType<BlowDanger>(Assert.Single(new FightThreats(world, Sturdy).Read(world.Player, [ghoul])));

        Assert.Equal(Sturdy.Ghoul.HitReach, danger.Zone.Reach, 3);
        Assert.InRange(danger.In, 0.4f, Sturdy.Ghoul.WindUpTime);
    }

    [Fact]
    public void TheBigGhoulsArm_ReachesFarther()
    {
        var always = Sturdy.Variants.Ghoul with { Chance = 1f, MaxChance = 1f, MinDistance = 0 };
        var variants = Sturdy with { Variants = Sturdy.Variants with { Ghoul = always } };
        var (world, play) = Hall(Kind.Ghoul, variants, 2);
        var ghoul = world.Ghouls.Single();
        for (var tick = 0; tick < 300 && !ghoul.IsAnnouncingBlow; tick++)
        {
            play.Tick(Core.Input.PlayerInput.None);
        }

        var danger = Assert.IsType<BlowDanger>(Assert.Single(new FightThreats(world, variants).Read(world.Player, [ghoul])));

        Assert.True(ghoul.IsVariant);
        Assert.Equal(variants.Ghoul.HitReach * variants.Variants.Ghoul.ReachFactor, danger.Zone.Reach, 3);
    }
}
