using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The light ring of the crypt warden (issue #1332): announced for a fixed time, then it hurts every player in the circle
/// who is not in the air and heals every other living enemy in it. Everything runs tick by tick, with the warden's own
/// <c>Act</c> as the world calls it; the last test goes through <see cref="GameWorld"/>. The blow is out of the way (a
/// tiny reach and speed) so that only the ring is at work.
/// </summary>
public class CryptWardenRingTests
{
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.RingWindUpTime);
    private static readonly int IntervalTicks = SimulationClock.SecondsToTicks(Values.RingInterval);
    private static readonly int HurtIntervalTicks = SimulationClock.SecondsToTicks(Values.RingIntervalHurtAllies);

    // Only the ring: the blow never starts (tiny reach), the warden hardly moves.
    private static readonly Balance RingOnly = Balance.Default with
    {
        CryptWarden = Values with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f },
    };

    // A warden, a player at <playerDistance> metres from it, and the others it may heal.
    private sealed class Rig
    {
        private readonly Level _level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 15).Select(row => row == 7 ? "-------P-------" : "---------------").Select(row => row.Replace('-', '.'))));
        private readonly List<IEnemy> _enemies = [];
        private int _tick;

        public Rig(float playerDistance, Balance? balance = null)
        {
            Player = new Player(_level, new Random(0), balance: balance ?? RingOnly);
            Warden = new CryptWarden(1, Player.Position + new Vector3(0f, 0f, playerDistance), -Vector3.UnitZ, balance ?? RingOnly);
            _enemies.Add(Warden);
        }

        public Player Player { get; }

        public Level Level => _level;

        public CryptWarden Warden { get; }

        public List<GameEvent> All { get; } = [];

        public int Tick => _tick;

        public Ghoul AddGhoul(int id, float metresFromWarden, int hurtBy)
        {
            var ghoul = new Ghoul(id, Warden.Position + new Vector3(metresFromWarden, 0f, 0f), balance: RingOnly);
            ghoul.TakeDamage(hurtBy, []);
            _enemies.Add(ghoul);
            return ghoul;
        }

        public void Add(IEnemy enemy) => _enemies.Add(enemy);

        // One tick as the world does it; the events of this tick.
        public List<GameEvent> Step()
        {
            var events = new List<GameEvent>();
            Warden.Act(_level, [Player], [], events, null, _enemies);
            Warden.Tick(events);
            _tick++;
            All.AddRange(events);
            return events;
        }

        // Runs until an event of type T comes; the tick it came in (counted from 1, the warden's first act). Fails if it never does.
        public int RunUntil<T>(int maxTicks) where T : GameEvent
        {
            for (var step = 0; step < maxTicks; step++)
            {
                if (Step().Any(e => e is T))
                {
                    return _tick;
                }
            }

            throw new Xunit.Sdk.XunitException($"No {typeof(T).Name} within {maxTicks} ticks.");
        }

        public int RingsHeard<T>() where T : GameEvent => All.Count(e => e is T);
    }

    [Fact]
    public void The_ring_is_announced_when_the_pause_is_over_and_goes_out_after_the_fixed_wind_up()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);

        var announcedAt = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        var releasedAt = rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);

        Assert.Equal(IntervalTicks, announcedAt);
        Assert.Equal(WindUpTicks, releasedAt - announcedAt);
        Assert.True(Values.RingWindUpTime > Values.WindUpTime, "The ring's warning is longer than the blow's.");
        Assert.Equal(CryptWardenState.Recovering, rig.Warden.State);
    }

    [Fact]
    public void The_announcement_shows_its_progress_and_nothing_else_does()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        Assert.Equal(0f, rig.Warden.RingProgress);
        Assert.False(rig.Warden.IsAnnouncingRing);

        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        Assert.True(rig.Warden.IsAnnouncingRing);
        Assert.Equal(0f, rig.Warden.RingProgress);
        for (var tick = 0; tick < WindUpTicks / 2; tick++)
        {
            rig.Step();
        }

        Assert.InRange(rig.Warden.RingProgress, 0.45f, 0.55f);
        rig.RunUntil<CryptWardenRingReleased>(WindUpTicks);
        Assert.False(rig.Warden.IsAnnouncingRing);
        Assert.Equal(0f, rig.Warden.RingProgress);
    }

    [Theory]
    [InlineData(-0.2f, true)]
    [InlineData(0.2f, false)]
    public void Only_a_player_inside_the_circle_is_hurt(float metresFromEdge, bool hurt)
    {
        var rig = new Rig(Values.RingRadius + metresFromEdge);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(hurt ? rig.Player.MaxHealth - Values.RingDamage : rig.Player.MaxHealth, rig.Player.Health);
        Assert.Contains(rig.All, e => e is CryptWardenRingReleased { PlayersHit: var count } && count == (hurt ? 1 : 0));
        Assert.Equal(hurt ? 1 : 0, rig.RingsHeard<PlayerHit>());
    }

    [Theory]
    [InlineData(-0.1f, true)]
    [InlineData(0.1f, false)]
    public void A_player_who_jumped_above_the_ring_is_not_hurt(float metresAboveRingHeight, bool hurt)
    {
        var rig = new Rig(Values.RingRadius - 1f);
        rig.Player.PlaceAt(rig.Player.Position + new Vector3(0f, Values.RingHeight + metresAboveRingHeight, 0f));

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(hurt ? rig.Player.MaxHealth - Values.RingDamage : rig.Player.MaxHealth, rig.Player.Health);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_wall_between_covers_the_player_who_stepped_behind_it_during_the_announcement(bool wallsStand, bool hurt)
    {
        var rows = new[] { ".........", "...P.....", ".........", ".........", "........." };
        if (wallsStand)
        {
            rows[1] = rows[1][..4] + "#" + rows[1][5..];
            rows[3] = rows[3][..4] + "#" + rows[3][5..];
        }

        var level = LevelParser.Parse(string.Join('\n', rows));
        var player = new Player(level, new Random(0), balance: RingOnly);
        var wardenAt = level.CellCenter(4, 2);
        var warden = new CryptWarden(1, wardenAt, -Vector3.UnitZ, RingOnly);
        var events = new List<GameEvent>();
        for (var tick = 0; tick < IntervalTicks + 10 && !events.Any(e => e is CryptWardenRingWindUp); tick++)
        {
            warden.Act(level, [player], [], events, null, [warden]);
        }

        Assert.Contains(events, e => e is CryptWardenRingWindUp);
        // Behind the wall, still well inside the circle.
        player.PlaceAt(wardenAt + new Vector3(0f, 0f, -3.05f));
        for (var tick = 0; tick < WindUpTicks + 10 && !events.Any(e => e is CryptWardenRingReleased); tick++)
        {
            warden.Act(level, [player], [], events, null, [warden]);
        }

        Assert.Contains(events, e => e is CryptWardenRingReleased);
        Assert.Equal(hurt ? player.MaxHealth - Values.RingDamage : player.MaxHealth, player.Health);
    }

    [Fact]
    public void An_ally_in_the_circle_gets_the_healing_never_above_its_maximum()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var badlyHurt = rig.AddGhoul(2, 1f, hurtBy: Values.RingHeal + 30);
        var slightlyHurt = rig.AddGhoul(3, -1f, hurtBy: 10);
        var unhurt = rig.AddGhoul(4, 2f, hurtBy: 0);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(badlyHurt.MaxHealth - 30, badlyHurt.Health);
        Assert.Equal(slightlyHurt.MaxHealth, slightlyHurt.Health);
        Assert.Equal(unhurt.MaxHealth, unhurt.Health);
        Assert.Contains(rig.All, e => e is CryptWardenRingHealed { WardenId: 1, AllyId: 2 } healed && healed.Amount == Values.RingHeal && healed.Place == badlyHurt.Position);
        Assert.Contains(rig.All, e => e is CryptWardenRingHealed { AllyId: 3, Amount: 10 });
        Assert.DoesNotContain(rig.All, e => e is CryptWardenRingHealed { AllyId: 4 });
        Assert.Contains(rig.All, e => e is CryptWardenRingReleased { AlliesHealed: 2 });
    }

    [Fact]
    public void An_ally_outside_the_circle_a_dead_one_and_the_warden_itself_get_nothing()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var far = rig.AddGhoul(2, Values.RingRadius + 0.3f, hurtBy: 50);
        var near = rig.AddGhoul(3, Values.RingRadius - 0.3f, hurtBy: 50);
        var dead = rig.AddGhoul(4, 1f, hurtBy: 0);
        dead.TakeDamage(dead.MaxHealth, []);
        rig.Warden.TakeDamage(80, rig.All);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(far.MaxHealth - 50, far.Health);
        Assert.Equal(Math.Min(near.MaxHealth, near.MaxHealth - 50 + Values.RingHeal), near.Health);
        Assert.True(dead.IsDead);
        Assert.Equal(0, dead.Health);
        Assert.Equal(Values.MaxHealth - 80, rig.Warden.Health);
        Assert.DoesNotContain(rig.All, e => e is CryptWardenRingHealed { AllyId: 1 or 2 or 4 });
    }

    [Fact]
    public void Another_warden_is_healed_too()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var other = new CryptWarden(9, rig.Warden.Position + new Vector3(1.5f, 0f, 0f), balance: RingOnly);
        other.TakeDamage(100, []);
        rig.Add(other);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(Values.MaxHealth - 100 + Values.RingHeal, other.Health);
    }

    [Fact]
    public void Without_any_ally_the_ring_still_hurts_the_player_and_heals_nobody()
    {
        var rig = new Rig(Values.RingRadius - 1f);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Contains(rig.All, e => e is CryptWardenRingReleased { PlayersHit: 1, AlliesHealed: 0 });
        Assert.DoesNotContain(rig.All, e => e is CryptWardenRingHealed);
        Assert.Equal(rig.Player.MaxHealth - Values.RingDamage, rig.Player.Health);
    }

    [Fact]
    public void The_next_ring_comes_exactly_one_interval_after_the_last()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        var first = rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);

        var second = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);

        Assert.Equal(IntervalTicks, second - first);
        Assert.Equal(1, rig.RingsHeard<CryptWardenRingReleased>());
    }

    [Fact]
    public void While_a_hurt_ally_stands_in_the_circle_the_next_ring_comes_sooner()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var ghoul = rig.AddGhoul(2, 1f, hurtBy: 0);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        var first = rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);
        Assert.True(HurtIntervalTicks < IntervalTicks, "The hurt pause is the shorter one - else the test proves nothing.");

        ghoul.TakeDamage(10, []);
        var second = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);

        Assert.Equal(HurtIntervalTicks, second - first);
    }

    [Fact]
    public void A_hurt_ally_outside_the_circle_does_not_shorten_the_pause()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var ghoul = rig.AddGhoul(2, Values.RingRadius + 0.5f, hurtBy: 10);

        var announcedAt = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);

        Assert.Equal(IntervalTicks, announcedAt);
        Assert.Equal(ghoul.MaxHealth - 10, ghoul.Health);
    }

    [Theory]
    [InlineData(0.3f, true)]
    [InlineData(-0.3f, false)]
    public void The_ring_is_only_planted_when_the_player_it_goes_after_is_close_enough(float metresBeyondTrigger, bool never)
    {
        var rig = new Rig(Values.RingTriggerRange + metresBeyondTrigger);

        for (var tick = 0; tick < (IntervalTicks * 2) + WindUpTicks; tick++)
        {
            rig.Step();
        }

        Assert.Equal(never ? 0 : 2, rig.RingsHeard<CryptWardenRingWindUp>());
    }

    [Fact]
    public void A_warden_that_dies_during_the_announcement_lets_no_ring_out()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        var ghoul = rig.AddGhoul(2, 1f, hurtBy: 50);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        for (var tick = 0; tick < WindUpTicks / 2; tick++)
        {
            rig.Step();
        }

        rig.Warden.TakeDamage(rig.Warden.Health, rig.All);
        for (var tick = 0; tick < WindUpTicks * 2; tick++)
        {
            rig.Step();
        }

        Assert.True(rig.Warden.IsDead);
        Assert.False(rig.Warden.IsAnnouncingRing);
        Assert.Equal(0, rig.RingsHeard<CryptWardenRingReleased>());
        Assert.Equal(rig.Player.MaxHealth, rig.Player.Health);
        Assert.Equal(ghoul.MaxHealth - 50, ghoul.Health);
    }

    [Fact]
    public void A_stun_breaks_the_announcement_off_and_no_ring_comes_from_it()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        rig.Step();

        rig.Warden.Status.Apply(StatusKind.Stun, WindUpTicks * 2, sourcePlayerId: 1);
        rig.Step();

        Assert.False(rig.Warden.IsAnnouncingRing);
        for (var tick = 0; tick < WindUpTicks * 2; tick++)
        {
            rig.Step();
            rig.Warden.Status.Tick(rig.Warden.Id, rig.All);
        }

        Assert.Equal(0, rig.RingsHeard<CryptWardenRingReleased>());
        Assert.Equal(rig.Player.MaxHealth, rig.Player.Health);
    }

    [Fact]
    public void With_the_only_player_dead_the_warden_plants_no_ring_and_nobody_is_healed()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        var ghoul = rig.AddGhoul(2, 1f, hurtBy: 20);
        rig.Player.TakeDamage(rig.Player.MaxHealth, []);
        rig.All.Clear();

        // A dead player is no target: the warden never goes after it, so no ring is planted at all.
        for (var tick = 0; tick < IntervalTicks + WindUpTicks + 10; tick++)
        {
            rig.Step();
        }

        Assert.Equal(0, rig.RingsHeard<PlayerHit>());
        Assert.Equal(ghoul.MaxHealth - 20, ghoul.Health);
    }

    // The level of the wall tests: the warden at (4,2) looks at P; walls at (4,1) and (4,3) when they stand; (4,0) lies behind one.
    private static (Level Level, Player Player, CryptWarden Warden, Vector3 Behind) WallRig(bool wallsStand)
    {
        var rows = new[] { ".........", "...P.....", ".........", ".........", "........." };
        if (wallsStand)
        {
            rows[1] = rows[1][..4] + "#" + rows[1][5..];
            rows[3] = rows[3][..4] + "#" + rows[3][5..];
        }

        var level = LevelParser.Parse(string.Join('\n', rows));
        var wardenAt = level.CellCenter(4, 2);
        return (level, new Player(level, new Random(0), balance: RingOnly), new CryptWarden(1, wardenAt, -Vector3.UnitZ, RingOnly), wardenAt + new Vector3(0f, 0f, -3.05f));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void An_ally_behind_a_wall_is_not_healed(bool wallsStand, bool healed)
    {
        var (level, player, warden, behind) = WallRig(wallsStand);
        var ghoul = new Ghoul(2, behind, balance: RingOnly);
        ghoul.TakeDamage(50, []);
        var events = new List<GameEvent>();

        for (var tick = 0; tick < IntervalTicks + WindUpTicks + 20 && !events.Any(e => e is CryptWardenRingReleased); tick++)
        {
            warden.Act(level, [player], [], events, null, [warden, ghoul]);
        }

        Assert.Contains(events, e => e is CryptWardenRingReleased { AlliesHealed: var count } && count == (healed ? 1 : 0));
        Assert.Equal(healed ? ghoul.MaxHealth : ghoul.MaxHealth - 50, ghoul.Health);
        Assert.Equal(healed, events.Any(e => e is CryptWardenRingHealed));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_hurt_ally_the_warden_cannot_see_does_not_shorten_the_pause(bool wallsStand, bool sooner)
    {
        var (level, player, warden, behind) = WallRig(wallsStand);
        var ghoul = new Ghoul(2, behind, balance: RingOnly);
        ghoul.TakeDamage(10, []);
        var events = new List<GameEvent>();

        var ticks = 0;
        while (ticks < IntervalTicks + 10 && !events.Any(e => e is CryptWardenRingWindUp))
        {
            warden.Act(level, [player], [], events, null, [warden, ghoul]);
            ticks++;
        }

        Assert.Equal(sooner ? HurtIntervalTicks : IntervalTicks, ticks);
    }

    [Fact]
    public void An_ally_that_is_still_coming_out_is_not_healed_and_does_not_shorten_the_pause()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var ghoul = rig.AddGhoul(2, 1f, hurtBy: 50);
        // Almost up (its top already in the warden's sight), but not out yet: one tick of 100 is left.
        ((IEnemy)ghoul).HideAt(rig.Level, ghoul.Position);
        ((IEnemy)ghoul).Emerge(100);
        for (var tick = 0; tick < 99; tick++)
        {
            ghoul.Emergence.Tick();
        }

        Assert.False(((IEnemy)ghoul).IsOut);

        var announcedAt = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);

        Assert.Equal(IntervalTicks, announcedAt);
        Assert.Equal(ghoul.MaxHealth - 50, ghoul.Health);
        Assert.DoesNotContain(rig.All, e => e is CryptWardenRingHealed);
    }

    [Fact]
    public void A_bat_in_the_circle_is_healed_never_above_its_maximum()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var bat = new Bat(5, rig.Warden.Position + new Vector3(1.5f, 0f, 0f), new Random(0), RingOnly);
        bat.TakeDamage(10, []);
        rig.Add(bat);

        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        Assert.Equal(bat.MaxHealth, bat.Health);
        Assert.Contains(rig.All, e => e is CryptWardenRingHealed { AllyId: 5, Amount: 10 });
    }

    [Fact]
    public void Gorm_in_the_circle_is_not_healed_and_does_not_shorten_the_pause()
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var gorm = new Gorm(7, rig.Warden.Position + new Vector3(1.5f, 0f, 0f), new Random(0), balance: RingOnly);
        gorm.TakeDamage(500, []);
        var hurt = gorm.Health;
        rig.Add(gorm);

        var announcedAt = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);

        Assert.Equal(IntervalTicks, announcedAt);
        Assert.Equal(hurt, gorm.Health);
        Assert.False(((IEnemy)gorm).CanBeHealed);
        Assert.Equal(0, ((IEnemy)gorm).Heal(Values.RingHeal));
        Assert.DoesNotContain(rig.All, e => e is CryptWardenRingHealed);
    }

    // Issue #1332 (review): a bat's Position is the underside of its 0.4 m body; high under a 3.5 m ceiling (up to 2.8 m,
    // Bat.CircleHeight) the line of sight must still end inside the bat, not above the ceiling.
    [Theory]
    [InlineData(2.2f)]
    [InlineData(2.75f)]
    [InlineData(2.8f)]
    public void A_bat_flying_high_under_the_ceiling_is_healed_and_shortens_the_pause(float flightHeight)
    {
        var rig = new Rig(Values.RingTriggerRange - 0.5f);
        var floor = rig.Warden.Position + new Vector3(1.5f, 0f, 0f);
        var bat = new Bat(5, floor with { Y = floor.Y + flightHeight }, new Random(0), RingOnly);
        bat.TakeDamage(10, []);
        rig.Add(bat);

        var announcedAt = rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);

        Assert.Equal(HurtIntervalTicks, announcedAt);
        Assert.Equal(bat.MaxHealth, bat.Health);
        Assert.Contains(rig.All, e => e is CryptWardenRingHealed { AllyId: 5, Amount: 10 });
    }

    private static void Hurt(IEnemy enemy)
    {
        switch (enemy)
        {
            case Ghoul ghoul: ghoul.TakeDamage(10, []); break;
            case Bat bat: bat.TakeDamage(10, []); break;
            case CryptWarden warden: warden.TakeDamage(10, []); break;
            case Gorm gorm: gorm.TakeDamage(10, []); break;
        }
    }

    // The two switches agree: a kind says "can be healed" exactly when its Heal gives something back.
    [Fact]
    public void Every_kind_that_can_be_healed_gives_health_back_and_the_others_do_not()
    {
        var ghoul = new Ghoul(2, Vector3.Zero, balance: RingOnly);
        var bat = new Bat(3, Vector3.Zero, new Random(0), RingOnly);
        var warden = new CryptWarden(4, Vector3.Zero, Vector3.UnitZ, RingOnly);
        var gorm = new Gorm(5, Vector3.Zero, new Random(5));
        foreach (var enemy in new IEnemy[] { ghoul, bat, warden, gorm })
        {
            Hurt(enemy);
            Assert.Equal(enemy.CanBeHealed, enemy.Heal(5) > 0);
        }

        Assert.True(((IEnemy)ghoul).CanBeHealed && ((IEnemy)bat).CanBeHealed && ((IEnemy)warden).CanBeHealed);
        Assert.False(((IEnemy)gorm).CanBeHealed);
    }

    [Fact]
    public void With_two_players_the_dead_one_in_the_circle_is_left_alone_and_the_living_one_is_hurt()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 4 ? "....P...." : ".........")));
        var living = new Player(level, new Random(0), balance: RingOnly);
        var dead = new Player(level, new Random(1), balance: RingOnly);
        dead.TakeDamage(dead.MaxHealth, []);
        var warden = new CryptWarden(1, living.Position + new Vector3(0f, 0f, 1f), -Vector3.UnitZ, RingOnly);
        var events = new List<GameEvent>();

        for (var tick = 0; tick < IntervalTicks + WindUpTicks + 20 && !events.Any(e => e is CryptWardenRingReleased); tick++)
        {
            warden.Act(level, [dead, living], [], events, null, [warden]);
        }

        Assert.Contains(events, e => e is CryptWardenRingReleased { PlayersHit: 1 });
        Assert.Equal(living.MaxHealth - Values.RingDamage, living.Health);
        Assert.Equal(0, dead.Health);
        Assert.Single(events, e => e is PlayerHit);
    }

    [Fact]
    public void The_announcement_of_the_ring_keeps_the_fight_awake_for_the_music()
    {
        var watch = new SilverAndAsh.Core.Audio.CombatWatch(Balance.Default.Music);

        Assert.True(watch.Step(0, [new CryptWardenRingWindUp(1)]).OfType<SilverAndAsh.Core.Audio.CombatStarted>().Any());
        Assert.True(watch.Fighting);
    }

    [Theory]
    [InlineData(0, 100, 30, 0)]
    [InlineData(40, 100, 30, 30)]
    [InlineData(80, 100, 30, 20)]
    [InlineData(100, 100, 30, 0)]
    [InlineData(70, 100, 0, 0)]
    public void Healing_gives_what_fits_under_the_maximum_and_nothing_to_the_dead(int health, int maxHealth, int amount, int expected)
    {
        Assert.Equal(expected, Healing.Amount(health, maxHealth, amount));
    }

    [Fact]
    public void Through_the_world_the_warden_heals_another_enemy_and_hurts_the_player()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : ".......")))
            .WithEnemies([], [], null, [(3, 5), (3, 6)]);
        var world = new GameWorld(level, 0, RingOnly);
        var first = world.CryptWardens[0];
        var second = world.CryptWardens[1];
        second.TakeDamage(100, []);
        var events = new List<GameEvent>();

        var released = RunUntil(world, PlayerInput.None, IntervalTicks + WindUpTicks + 20, w =>
        {
            events.AddRange(w.Events);
            return w.Events.Any(e => e is CryptWardenRingReleased);
        });

        Assert.True(released);
        Assert.Contains(events, e => e is CryptWardenRingHealed { AllyId: var id } && id == second.Id);
        Assert.Equal(Values.MaxHealth - 100 + Values.RingHeal, second.Health);
        Assert.Equal(Values.MaxHealth, first.Health);
        Assert.True(world.Player.Health < world.Player.MaxHealth);
    }

    // Issue #1566, from the playtest of 0.14.0: "its area attack should damage the player". The rule over the real ticks of
    // the world: the player at the edge and further in, a ghoul standing between, and just outside the circle.
    [Theory]
    [InlineData(-0.05f, true)]
    [InlineData(-1.1f, true)]
    [InlineData(0.05f, false)]
    public void Through_the_world_the_ring_hurts_up_to_its_edge_with_a_ghoul_between(float metresFromEdge, bool hurt)
    {
        var still = RingOnly with { Ghoul = RingOnly.Ghoul with { Speed = 0.01f, AttackDamage = 0 } };
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 2 ? "...P..." : ".......")))
            .WithEnemies([(3, 6)], [], null, [(3, 7)]);
        var world = new GameWorld(level, 0, still);
        var warden = world.CryptWardens[0];
        var distance = Values.RingRadius + metresFromEdge;
        world.Player.PlaceAt(warden.Position - new Vector3(0f, 0f, distance));
        Assert.True(RunUntil(world, PlayerInput.None, IntervalTicks + 20, w => w.Events.Any(e => e is CryptWardenRingWindUp)));

        // It stands during the announcement: set the player to the exact distance from where it stands.
        world.Player.PlaceAt(warden.Position - new Vector3(0f, 0f, distance));
        var ghoul = world.Ghouls[0];
        Assert.InRange(ghoul.Position.Z, world.Player.Position.Z + 0.5f, warden.Position.Z - 0.5f);
        var damage = 0;
        Assert.True(RunUntil(world, PlayerInput.None, WindUpTicks + 10, w =>
        {
            damage += w.Events.OfType<PlayerHit>().Sum(hit => hit.Damage);
            return w.Events.Any(e => e is CryptWardenRingReleased);
        }));

        Assert.Equal(hurt ? Values.RingDamage : 0, damage);
        Assert.Equal(world.Player.MaxHealth - damage, world.Player.Health);
    }

    // Issue #1566: the ring went out without a trace - the picture of its release needs to know when and where.
    [Fact]
    public void A_ring_that_went_out_is_remembered_and_ages_with_every_tick()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);
        Assert.Null(rig.Warden.LastRelease);

        rig.RunUntil<CryptWardenRingReleased>(WindUpTicks + 10);
        var released = rig.Warden.LastRelease;
        rig.Step();
        rig.Step();

        Assert.Equal((1, rig.Warden.Position), released);
        Assert.Equal((3, released!.Value.Place), rig.Warden.LastRelease);
    }

    [Fact]
    public void The_wave_of_a_ring_runs_on_when_the_warden_dies()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        rig.RunUntil<CryptWardenRingReleased>(IntervalTicks + WindUpTicks + 10);

        rig.Warden.TakeDamage(rig.Warden.Health, rig.All);
        rig.Step();

        Assert.True(rig.Warden.IsDead);
        Assert.Equal(2, rig.Warden.LastRelease?.Age);
    }

    [Fact]
    public void An_announcement_that_is_broken_off_leaves_no_wave()
    {
        var rig = new Rig(Values.RingRadius - 1f);
        rig.RunUntil<CryptWardenRingWindUp>(IntervalTicks + 10);

        rig.Warden.TakeDamage(rig.Warden.Health, rig.All);
        for (var tick = 0; tick < WindUpTicks * 2; tick++)
        {
            rig.Step();
        }

        Assert.Null(rig.Warden.LastRelease);
    }
}
