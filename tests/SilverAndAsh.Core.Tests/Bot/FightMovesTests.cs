using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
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

    // Gorm stands where he is and only charges: the hall is his, the player chooses the distance.
    private static readonly Balance Rooted = Sturdy with
    {
        Gorm = Sturdy.Gorm with { Speed = 0f, NearRange = 0f, FarRange = 0f },
    };

    // He stands and only throws his hook.
    private static readonly Balance Thrower = Sturdy with { Gorm = Sturdy.Gorm with { Speed = 0f, NearRange = 0f } };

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

    // Issue #1404: in a dodge the bot asks for no dangers, the reaction time runs on all the same. The ring of light
    // shows, the player dodges late in its warning - afterwards the bot still knows it and gets over it.
    [Fact]
    public void ARingThatShowedThroughADodge_IsStillKnownAfterIt()
    {
        var (world, play) = Hall(Kind.Warden, Sturdy, 2);
        var warden = world.CryptWardens.Single();
        var bot = new FightBot(play, WeaponKind.SilverBlade, Sturdy, reaction: 0.25f);
        Fight(play, bot, 60, () => warden.IsAnnouncingRing && (1f - warden.RingProgress) * Sturdy.CryptWarden.RingWindUpTime <= 0.65f);
        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, 1.6f, 0f));
        var ahead = PlayerInput.None with { Move = new Vector2(0f, 1f) };

        bot.Next();
        play.Tick(ahead with { Dash = true });
        Assert.True(world.Player.IsDodging);
        while (world.Player.IsDodging)
        {
            bot.Next();
            play.Tick(ahead);
        }

        Assert.Empty(play.Events.OfType<CryptWardenRingReleased>());
        Fight(play, bot, 2, () => Count<CryptWardenRingReleased>(play) >= 1);

        Assert.Equal(0, play.Events.OfType<CryptWardenRingReleased>().First().PlayersHit);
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

    // Review of PR #1549: while Gorm warns he turns with the player every tick and starts towards where the player is
    // then. The bot plays from the first tick of the warning, tick for tick, from close up and from farther off.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, 3f)]
    [InlineData(WeaponKind.Pistol, 3f)]
    [InlineData(WeaponKind.HuntersAxe, 4f)]
    [InlineData(WeaponKind.SilverBlade, 8f)]
    [InlineData(WeaponKind.Pistol, 8f)]
    public void GormsWarnedCharge_Misses(WeaponKind weapon, float metres)
    {
        var world = GormHallWorld(balance: Rooted);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        for (var tick = 0; tick < 300 && Vector2.Distance(new(world.Player.Position.X, world.Player.Position.Z), new(gorm.Position.X, gorm.Position.Z)) > metres; tick++)
        {
            world.Tick(Core.Input.PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        gorm.BeginPhase2([]);
        for (var tick = 0; tick < 600 && !(gorm.State == GormState.WindingUp && gorm.Attack == GormAttack.Charge); tick++)
        {
            world.Tick(Core.Input.PlayerInput.None);
        }

        Assert.Equal(GormState.WindingUp, gorm.State);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, weapon, Rooted);

        Fight(play, bot, 5, () => gorm.State == GormState.Recovering);

        Assert.Single(play.Events.OfType<GormChargeStarted>());
        Assert.True(gorm.ChargeWarned);
        Assert.Empty(play.Events.OfType<GormChargeHit>());
    }

    [Fact]
    public void GormsFlyingHook_IsRead_AndMisses()
    {
        var world = GormHallWorld(balance: Thrower);
        EnterGormHall(world);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.Pistol, Thrower);
        var threats = new FightThreats(world, Thrower);

        Fight(play, bot, 60, () => world.Gorm!.Hook is not null);
        var danger = threats.Read(world.Player, []).OfType<FlyerDanger>().SingleOrDefault();

        Assert.NotNull(danger);
        Assert.Equal(Thrower.Gorm.HookSpeed, danger.Velocity.Length(), 3);
        Assert.Equal(world.Gorm!.Hook!.Value.Y - world.Player.Position.Y, danger.Height, 3);
        Fight(play, bot, 60, () => Count<GormThrew>(play) >= 4 && world.Gorm!.Hook is null);
        Assert.True(Count<GormThrew>(play) >= 4, $"{Count<GormThrew>(play)} throws");
        Assert.Empty(play.Events.OfType<HookHit>());
    }

    [Fact]
    public void GormsFallingStones_AreRead_AndMiss()
    {
        var world = GormHallWorld(balance: Sturdy);
        EnterGormHall(world);
        world.Gorm!.BeginPhase2([]);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.SilverBlade, Sturdy);
        var threats = new FightThreats(world, Sturdy);

        Fight(play, bot, 120, () => world.Gorm!.Stones.Any());
        var zones = threats.Read(world.Player, []).OfType<BlowDanger>().ToList();

        Assert.NotEmpty(zones);
        Assert.All(zones, each => Assert.Equal(world.Gorm!.StoneReach, each.Zone.Reach, 3));
        Assert.All(zones, each => Assert.InRange(each.In, 1f, Sturdy.Gorm.StoneWarning));
        Fight(play, bot, 120, () => Count<StoneFalling>(play) >= 30);
        Fight(play, bot, 3, () => !world.Gorm!.Stones.Any());
        Assert.True(Count<StoneFalling>(play) >= 12, $"{Count<StoneFalling>(play)} stones");
        Assert.Empty(play.Events.OfType<StoneHit>());
    }

    // Heights of dangers count from the floor, also while the player is in the air: the ring has to be cleared from there.
    [Fact]
    public void InTheAir_TheRingsHeight_CountsFromTheFloor()
    {
        var (world, play) = Hall(Kind.Warden, Sturdy, 2);
        var warden = world.CryptWardens.Single();
        for (var tick = 0; tick < 1200 && !warden.IsAnnouncingRing; tick++)
        {
            play.Tick(Core.Input.PlayerInput.None);
        }

        Assert.True(warden.IsAnnouncingRing);
        for (var tick = 0; tick < 12; tick++)
        {
            play.Tick(Core.Input.PlayerInput.None with { Jump = true });
        }

        Assert.False(world.Player.IsGrounded);
        var ring = new FightThreats(world, Sturdy).Read(world.Player, [warden]).OfType<BlowDanger>().Single(each => each.IsJumpable);

        Assert.Equal(Sturdy.CryptWarden.RingHeight + 0.1f, ring.ClearAbove, 3);
    }

    [Theory]
    [InlineData(0f, 1f, 3f, true)] // straight at it
    [InlineData(0f, 1f, 0.5f, false)] // stops short of it
    [InlineData(0f, -1f, 3f, false)] // away from it
    [InlineData(1f, 0f, 3f, false)] // past it
    public void AWayIntoABody_IsNotFree(float x, float z, float distance, bool blocked)
    {
        var foe = new Foe(new Vector2(0f, 2f), 0.9f, null);

        Assert.Equal(blocked, FightBot.RunsInto(Vector2.Zero, new Vector2(x, z), distance, foe));
    }

    // Diagonally off a pillar's corner the round body is clear of it, the square round the body is not (issue #1514):
    // without this every way counted as a wall and the bot stood still under Gorm's charge.
    [Fact]
    public void BesideTheCornerOfAWall_TheWaysAway_AreFree()
    {
        var level = LevelParser.Parse("#####\n#.P.#\n#.#.#\n#...#\n#####");
        var beside = new Vector3(3.7f, 0f, 3.7f);

        Assert.True(FightBot.IsFreeWay(level, beside, new Vector3(2.5f, 0f, 3.7f)));
        Assert.True(FightBot.IsFreeWay(level, beside, new Vector3(3.7f, 0f, 2.5f)));
        Assert.False(FightBot.IsFreeWay(level, beside, new Vector3(5f, 0f, 5f)));
        Assert.False(FightBot.IsFreeWay(level, new Vector3(3f, 0f, 3f), new Vector3(1.5f, 0f, 3f)));
    }

    [Fact]
    public void ADodgeWithoutAWalkingDirection_DoesNotGoForward()
    {
        var forward = Vector2.UnitY;

        Assert.Equal(-forward, FightBot.DodgeWay(Vector2.Zero, Vector2.Zero, forward));
        Assert.Equal(Vector2.UnitX, FightBot.DodgeWay(Vector2.Zero, Vector2.UnitX, forward));
        Assert.Equal(-Vector2.UnitX, FightBot.DodgeWay(-Vector2.UnitX, Vector2.UnitX, forward));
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
