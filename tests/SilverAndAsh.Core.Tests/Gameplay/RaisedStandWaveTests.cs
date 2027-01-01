using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.RaisedStandPlay;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1780, second part: Gorm's shock waves and the light ring of the crypt warden pass under a jump - and passed
/// under everybody who just stood on a bucket, too. The same rule as for a ghoul's blow: whoever stands is hit, whoever jumps gets away.
/// </summary>
public class RaisedStandWaveTests
{
    /// <summary>Gorm stands and uses hammer and chain swing in turn: no hook that pulls the player off, and nobody dies.</summary>
    private static readonly Balance Hammering = Tough with
    {
        Gorm = Tough.Gorm with { NearRange = 30f, FarRange = 31f, StopDistance = 30f, SwingReach = 0.1f },
    };

    /// <summary>The warden stands and only sends out its ring.</summary>
    private static readonly Balance Ringing = Tough with
    {
        CryptWarden = Tough.CryptWarden with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f, SummonMax = 0 },
    };

    private static Balance Before(Balance balance) => balance with { RaisedStand = new RaisedStandBalance { Reach = 0f } };

    public static TheoryData<string> PropsAboveTheWave => new(PropLibrary.Bucket.Name, PropLibrary.Barrel.Name, PropLibrary.Chair.Name);

    public static TheoryData<string> PropsAboveTheRing => new(PropLibrary.Urn.Name, PropLibrary.Barrel.Name, PropLibrary.Chair.Name);

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // ---- Standing ---------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(PropsAboveTheWave))]
    public void The_shock_wave_hits_a_player_who_stands_on_a_prop(string name)
    {
        var (world, prop) = AgainstGorm(Kind(name), Hammering);

        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, WaveHits), "No wave ever hit the player up there.");

        Assert.True(StandsOn(world.Player, prop!), "The player must still stand up there - else the test proves nothing.");
    }

    [Theory]
    [MemberData(nameof(PropsAboveTheWave))]
    public void Without_the_rule_every_shock_wave_passes_under_the_prop(string name)
    {
        var (world, prop) = AgainstGorm(Kind(name), Before(Hammering));

        var events = Run(world, PlayerInput.None, 30 * Second);

        Assert.True(StandsOn(world.Player, prop!));
        Assert.Contains(events, e => e is ClubStuck);
        Assert.DoesNotContain(events, e => e is ShockwaveHit);
    }

    [Theory]
    [MemberData(nameof(PropsAboveTheRing))]
    public void The_light_ring_hits_a_player_who_stands_on_a_prop(string name)
    {
        foreach (var (balance, hit) in new[] { (Ringing, 1), (Before(Ringing), 0) })
        {
            var (world, prop) = AgainstAWarden(Kind(name), balance);

            Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, RingGoesOut), "The ring never went out.");

            Assert.True(StandsOn(world.Player, prop!), "The player must still stand up there - else the test proves nothing.");
            Assert.Equal(hit, world.Events.OfType<CryptWardenRingReleased>().Single().PlayersHit);
        }
    }

    [Theory]
    [InlineData(1.5f, 1)]
    [InlineData(0f, 0)]
    public void The_small_wave_of_a_charge_that_ends_on_the_wall_hits_a_player_on_a_prop_too(float reach, int hits)
    {
        // As in GormCrashWaveTests: the target runs across, he runs on straight into the wall; a second player stands on a barrel beside it.
        var balance = Tough with
        {
            Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f, ChargeTurnRate = 0f },
            RaisedStand = new RaisedStandBalance { Reach = reach },
        };
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 25).Select(row => row == 3 ? ".......P......." : "...............")));
        var target = new Player(level, new Random(0), balance: balance);
        var side = target.Position.X + balance.Gorm.ChargeClubReach + BodySizes.Player.Radius + 0.2f;
        var barrel = new Prop(PropLibrary.Barrel, side, BodySizes.Gorm.Radius);
        var above = new Player(level, new Random(2), boxes: () => [new BoxBody(new Vector3(barrel.Ground.Min.X, 0f, barrel.Ground.Min.Y), new Vector3(barrel.Ground.Max.X, barrel.Top, barrel.Ground.Max.Y))], balance: balance) { Id = 1 };
        above.TeleportTo(new Vector3(side, barrel.Top + 0.05f, BodySizes.Gorm.Radius));
        var gorm = new Gorm(9, target.Position + new Vector3(0f, 0f, 16f), new Random(1), -Vector3.UnitZ, balance);
        Player[] players = [target, above];
        var events = new List<GameEvent>();
        gorm.TakeDamage(balance.Gorm.MaxHealth / 2, events);
        gorm.BeginPhase2(events);

        for (var tick = 0; tick < 20 * Second && !(events.Any(e => e is GormChargeCrashed) && gorm.CrashWave is null); tick++)
        {
            target.Tick(gorm.State == GormState.Charging ? PlayerInput.None with { Move = new Vector2(1f, 0f) } : PlayerInput.None);
            above.Tick(PlayerInput.None);
            gorm.Act(level, players, [.. players.Select(player => player.Body)], events);
        }

        Assert.Contains(events, e => e is GormChargeCrashed);
        Assert.DoesNotContain(events, e => e is GormChargeHit);
        Assert.True(StandsOn(above, barrel), "The player must still stand up there - else the test proves nothing.");
        Assert.Equal(hits, events.OfType<ShockwaveHit>().Count(hit => hit.PlayerId == above.Id));
    }

    [Fact]
    public void Higher_than_the_reach_neither_wave_nor_ring_gets_at_the_player()
    {
        var reach = new RaisedStandBalance { Reach = PropLibrary.Chair.Body.Height - 0.01f };
        var (hall, _) = AgainstGorm(PropLibrary.Chair, Hammering with { RaisedStand = reach });
        var (room, _) = AgainstAWarden(PropLibrary.Chair, Ringing with { RaisedStand = reach });

        Assert.DoesNotContain(Run(hall, PlayerInput.None, 30 * Second), e => e is ShockwaveHit);
        Assert.DoesNotContain(Run(room, PlayerInput.None, 30 * Second), e => e is CryptWardenRingReleased { PlayersHit: > 0 });
    }

    // ---- Jumping ----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_jump_on_the_floor_gets_over_the_shock_wave_at_the_same_moments_as_without_the_rule()
    {
        var with = OverTheWave(null, Hammering);

        Assert.NotEmpty(with);
        Assert.Equal(OverTheWave(null, Before(Hammering)), with);
    }

    [Fact]
    public void A_jump_on_the_floor_gets_over_the_ring_at_the_same_moments_as_without_the_rule()
    {
        var with = OverTheRing(null, Ringing);

        Assert.NotEmpty(with);
        Assert.Equal(OverTheRing(null, Before(Ringing)), with);
    }

    [Theory]
    [MemberData(nameof(PropsAboveTheWave))]
    public void A_jump_off_a_prop_gets_over_wave_and_ring_at_the_same_moments_as_on_the_floor(string name)
    {
        Assert.Equal(OverTheWave(null, Hammering), OverTheWave(Kind(name), Hammering));
        Assert.Equal(OverTheRing(null, Ringing), OverTheRing(Kind(name), Ringing));
    }

    // ---- Steps and podium in the hall -------------------------------------------------------------------------------

    [Theory]
    [InlineData('1')]
    [InlineData('3')]
    [InlineData('8')]   // 2 m, higher than the reach: even there the wave was measured from the floor under the feet
    public void On_a_podium_in_the_hall_standing_is_hit_and_a_jump_gets_over_the_wave_as_before(char height)
    {
        // The floor itself is higher there: the wave was always measured from it. The rule must not change that.
        GameWorld OnThePodium(Balance balance)
        {
            var level = HallOfGorm(height);
            return new GameWorld(level, 1, balance);
        }

        Assert.True(OnThePodium(Hammering).Player.Position.Y > 0.2f, "The player must start on the podium.");
        var with = TakeOffsThatDodge(() => OnThePodium(Hammering), WaveHits, WaveHits);

        Assert.DoesNotContain(0, with);   // jumping in the very tick it arrives is too late
        Assert.NotEmpty(with);
        Assert.Equal(TakeOffsThatDodge(() => OnThePodium(Before(Hammering)), WaveHits, WaveHits), with);
    }

    [Theory]
    [InlineData(0.25f, true)]
    [InlineData(1f, false)]
    public void On_a_chair_on_a_podium_the_reach_counts_from_the_floor_of_gorm(float podium, bool hit)
    {
        // The chair alone is within reach of the wave; on the high podium it stands too high above the floor Gorm hammers on.
        var level = HallOfGorm('.');
        var flat = InFrontOfTheStart(PropLibrary.Chair);
        var chair = new Prop(PropLibrary.Chair, flat.Centre.X, flat.Centre.Y, podium);
        var raised = level.WithCells(
            from x in Enumerable.Range(0, level.Width)
            from z in Enumerable.Range(0, 5)
            where !level[x, z].IsSolid
            select (x, z, level[x, z] with { FloorHeight = podium }));
        var world = new GameWorld(raised.WithProps([chair]), 1, Hammering);
        Climb(world, chair);

        var events = Run(world, PlayerInput.None, 30 * Second);

        Assert.True(StandsOn(world.Player, chair), "The player must still stand up there - else the test proves nothing.");
        Assert.Equal(0f, world.Gorm!.Position.Y, 2);
        Assert.Contains(events, e => hit ? e is ShockwaveHit : e is ClubStuck);
        Assert.Equal(hit, events.Any(e => e is ShockwaveHit));
    }

    [Fact]
    public void Whoever_falls_off_a_podium_is_hit_and_whoever_jumps_off_it_is_not()
    {
        // The player walks or jumps off the podium; the wave arrives while they are in the air, 0.4 m or more above the floor below.
        var level = AsHighAsARoom(LevelParser.Parse("3.\nP."));
        foreach (var (jumps, hit) in new[] { (false, true), (true, false) })
        {
            var start = level.WithCells([(0, 1, level[0, 1] with { FloorHeight = 0.75f })]);
            var player = new Player(start, new Random(0), balance: Hammering);
            Assert.Equal(0.75f, player.LastStoodAt);   // from the start, before the first tick
            var inTheAir = 0;
            for (var tick = 0; tick < Second && inTheAir < 6; tick++)
            {
                player.Tick(PlayerInput.None with { Move = new Vector2(-1f, 0f), Jump = jumps && player.Position.X > 1.5f });
                inTheAir = player.IsGrounded ? 0 : inTheAir + 1;
            }

            Assert.Equal(6, inTheAir);
            Assert.True(player.Position.Y > Hammering.Gorm.ShockwaveHeight, "Too low already: the old rule would have hit, too.");
            Assert.Equal(hit, RaisedStand.IsStruck(player, 0f, Hammering.Gorm.ShockwaveHeight, Hammering.RaisedStand));
        }
    }

    [Fact]
    public void Whoever_falls_from_higher_than_the_reach_is_hit_by_the_ring_once_low_enough_as_before()
    {
        // The player walks off a podium 2 m high; the ring goes out when they are nearly down.
        static GameWorld World() => new(WithStartAt(Hall(), 2f).WithEnemies([], [], [], [(4, 5)]), 1, Ringing);

        var goesOut = TickOf(World(), RingGoesOut);
        var low = 0;
        for (var lead = 20; lead < 60; lead++)
        {
            var world = World();
            for (var tick = 0; tick <= goesOut; tick++)
            {
                world.Tick(tick >= goesOut - lead ? PlayerInput.None with { Move = new Vector2(0f, 1f) } : PlayerInput.None);
            }

            var player = world.Player;
            if (player.IsGrounded || player.LastStoodAt < 2f)
            {
                continue;
            }

            var hit = player.Position.Y < Ringing.CryptWarden.RingHeight;
            low += hit ? 1 : 0;
            Assert.Equal(hit ? 1 : 0, world.Events.OfType<CryptWardenRingReleased>().Single().PlayersHit);
        }

        Assert.True(low > 0, "Nobody was low enough in the air when the ring went out - the test proves nothing.");
    }

    // ---- Setting up -------------------------------------------------------------------------------------------------

    private static bool WaveHits(GameWorld world) => world.Events.Any(e => e is ShockwaveHit);

    private static bool RingGoesOut(GameWorld world) => world.Events.Any(e => e is CryptWardenRingReleased);

    private static List<int> OverTheWave(PropKind? kind, Balance balance) =>
        TakeOffsThatDodge(() => AgainstGorm(kind, balance).World, WaveComesBy, WaveHits);

    private static List<int> OverTheRing(PropKind? kind, Balance balance) => TakeOffsThatDodge(
        () => AgainstAWarden(kind, balance).World, RingGoesOut, world => world.Events.Any(e => e is CryptWardenRingReleased { PlayersHit: > 0 }), after: 0);

    // The wave has reached the player, whether it hits or passes under them.
    private static bool WaveComesBy(GameWorld world) =>
        world.Gorm!.Shockwave is var (origin, radius) && FlatDistance(origin, world.Player.Position) <= radius;

    private static Level HallOfGorm(char start) => AsHighAsARoom(LevelParser.Parse(
        string.Join('\n', Enumerable.Range(0, 12).Select(row => row == 3 ? "....P...." : ".........")))) is var level && start == '.'
        ? level.WithEnemies([], [], [(4, 7)])
        : WithStartAt(level, (start - '0') * LevelParser.PlatformStep).WithEnemies([], [], [(4, 7)]);

    private static Level WithStartAt(Level level, float height) => level.WithCells([(4, 3, level[4, 3] with { FloorHeight = height })]);

    private static (GameWorld World, Prop? Prop) AgainstGorm(PropKind? kind, Balance balance) =>
        OnTheProp(kind, prop => HallOfGorm('.').WithProps(prop), balance);

    private static (GameWorld World, Prop? Prop) AgainstAWarden(PropKind? kind, Balance balance) =>
        OnTheProp(kind, prop => Hall().WithProps(prop).WithEnemies([], [], [], [(4, 5)]), balance);

    private static (GameWorld World, Prop? Prop) OnTheProp(PropKind? kind, Func<Prop[], Level> level, Balance balance)
    {
        var prop = kind is null ? null : InFrontOfTheStart(kind);
        var world = new GameWorld(level(prop is null ? [] : [prop]), 1, balance);
        if (prop is not null)
        {
            Climb(world, prop);
        }

        return (world, prop);
    }
}
