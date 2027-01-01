using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1035: an enemy a blow hurls back takes damage where it hits stone, and where it flies into another enemy both do
/// and the other one is shoved. The tests charge and swing the club like a player and run the flight tick by tick with the
/// values of <see cref="Balance.Default"/> (only health and the attacks that would get in the way are changed).
/// </summary>
public class ImpactTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly ImpactBalance Values = Balance.Default.Impact;

    /// <summary>Metres the charged and the plain club push a ghoul.</summary>
    private static readonly float Charged = Balance.Default.Club.ChargedKnockback;
    private static readonly float Plain = Balance.Default.Club.Knockback;

    /// <summary>The ticks of a push of the club; a flight is over well within a second.</summary>
    private static readonly int Flight = SimulationClock.TicksPerSecond;

    /// <summary>
    /// Everybody survives everything, nobody attacks (so no blow of a player is a counter) and nobody walks: what moves them
    /// here is a push.
    /// </summary>
    private static readonly Balance Calm = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000, AttackReach = 0.01f, Speed = 0.001f },
        Bat = Tough.Bat with { MaxHealth = 1_000_000, SightRange = 0.01f, FlySpeed = 0.001f, CircleSpeed = 0.001f, ClimbSpeed = 0.001f },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000, AttackReach = 0.01f, RingTriggerRange = 0.01f, Speed = 0.001f },
        Gorm = Tough.Gorm with { MaxHealth = 1_000_000 },
    };

    private const float GhoulRadius = BodySizes.Ghoul.Radius;

    private const int Size = 17;
    private const int Middle = 8;

    /// <summary>An open hall with the player in its middle, looking along +Z, with a wall across the row <paramref name="wallRow"/>.</summary>
    private static Level Hall(int? wallRow = null) => LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Size).Select(z =>
        z == wallRow ? new string('#', Size) : new string('.', Middle) + (z == Middle ? 'P' : '.') + new string('.', Size - Middle - 1))));

    /// <summary>The near face of the wall in <paramref name="row"/>, as a distance ahead of the player.</summary>
    private static float WallAt(int row) => (row - Middle - 0.5f) * Level.CellSize;

    private static GameWorld World(Level level, int ghouls = 1, int bats = 0, int wardens = 0, Balance? balance = null)
    {
        var cells = Enumerable.Range(0, ghouls).Select(i => (2 + i, 1)).ToList();
        var flying = Enumerable.Range(0, bats).Select(i => (2 + i, 2)).ToList();
        var guarding = Enumerable.Range(0, wardens).Select(i => (2 + i, 3)).ToList();
        var world = new GameWorld(level.WithEnemies(cells, flying, null, guarding), 1, balance ?? Calm);
        world.Player.EquipMelee(WeaponKind.Club);
        return world;
    }

    private static Vector3 Ahead(GameWorld world, float metres, float aside = 0f) => world.Player.Position + new Vector3(aside, 0f, metres);

    private static void Put(GameWorld world, IEnemy enemy, float ahead, float aside = 0f) =>
        enemy.PlaceAt(Ahead(world, ahead, aside) with { Y = enemy.Body.Position.Y });

    private static float AheadOf(GameWorld world, IEnemy enemy) => enemy.Body.Position.Z - world.Player.Position.Z;

    /// <summary>
    /// Holds the button until the club is charged (or one tick: <paramref name="charged"/> false), then <paramref name="place"/>s
    /// the enemies and lets go, looking along +Z. Returns the events of that tick and of the second after it.
    /// </summary>
    private static List<GameEvent> Swing(GameWorld world, Action place, bool charged = true, float aside = 0f)
    {
        var hold = charged ? SimulationClock.SecondsToTicks(Balance.Default.Club.ChargeTime) + 2 : 1;
        for (var tick = 0; tick < hold; tick++)
        {
            world.Tick(Melee);
        }

        place();
        PhotoStudio.Face(world.Player, Ahead(world, 1.5f, aside) + new Vector3(0f, 0.5f, 0f));
        world.Tick(PlayerInput.None);
        List<GameEvent> events = [.. world.Events];
        Assert.Contains(events, e => e is MeleeSwung);
        events.AddRange(Run(world, PlayerInput.None, Flight));
        return events;
    }

    private static List<EnemyImpact> Impacts(IEnumerable<GameEvent> events) => events.OfType<EnemyImpact>().ToList();

    private static List<int> DamageTo(IEnumerable<GameEvent> events, IEnemy enemy) => events.Select(e => e switch
    {
        GhoulHit hit when hit.GhoulId == enemy.Id => hit.Damage,
        BatHit hit when hit.BatId == enemy.Id => hit.Damage,
        CryptWardenHit hit when hit.WardenId == enemy.Id => hit.Damage,
        GormHit hit when hit.GormId == enemy.Id => hit.Damage,
        _ => (int?)null,
    }).OfType<int>().ToList();

    // ---- Stone -------------------------------------------------------------------------------------------------------

    [Fact]
    public void Hurled_into_a_wall_it_takes_the_wall_damage_once()
    {
        var world = World(Hall(wallRow: 11));
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        var impact = Assert.Single(Impacts(events));
        Assert.Equal(new EnemyImpact(ghoul.Id, world.Player.Id, ImpactKind.Stone) { Place = impact.Place }, impact);
        var damage = DamageTo(events, ghoul);
        Assert.Equal(2, damage.Count);
        Assert.Equal(Values.WallDamage, damage[1]);
        Assert.Equal(ghoul.MaxHealth - damage[0] - Values.WallDamage, ghoul.Health);
        Assert.InRange(AheadOf(world, ghoul), WallAt(11) - GhoulRadius - 0.05f, WallAt(11) - GhoulRadius + 0.001f);
        Assert.Equal(events.FindIndex(e => e is EnemyImpact) + 1, events.FindLastIndex(e => e is GhoulHit));
    }

    [Fact]
    public void Hurled_into_a_column_it_takes_the_wall_damage()
    {
        var world = World(Hall().WithColumns([Column.AtCell(Middle, Middle + 2)]));
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Equal(ImpactKind.Stone, Assert.Single(Impacts(events)).Against);
        Assert.Equal(Values.WallDamage, DamageTo(events, ghoul)[1]);
    }

    [Fact]
    public void Without_anything_in_the_way_there_is_no_impact()
    {
        var world = World(Hall());
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Empty(Impacts(events));
        Assert.Single(DamageTo(events, ghoul));
        Assert.InRange(AheadOf(world, ghoul), 1.5f + Charged - 0.05f, 1.5f + Charged + 0.05f);
    }

    [Theory]
    [InlineData(0.2f, false)]
    [InlineData(-0.2f, true)]
    public void It_takes_damage_only_if_enough_of_the_push_was_still_to_come(float short_, bool hurt)
    {
        // The wall stands where so much of the push is left as the least that counts, less or more than that.
        var world = World(Hall(wallRow: 10));
        var ghoul = world.Ghouls[0];
        var way = Plain - Values.MinPathLeft + short_;

        var events = Swing(world, () => Put(world, ghoul, WallAt(10) - GhoulRadius - way), charged: false);

        Assert.Equal(hurt ? 1 : 0, Impacts(events).Count);
        Assert.Equal(hurt ? 2 : 1, DamageTo(events, ghoul).Count);
    }

    [Fact]
    public void Leaning_on_the_wall_it_is_hurt_by_a_hard_blow_but_not_by_a_push_too_short_to_count()
    {
        var short_ = Calm with { Club = Calm.Club with { Knockback = Values.MinPathLeft - 0.1f } };
        foreach (var (balance, hurt) in new[] { (Calm, 1), (short_, 0) })
        {
            var world = World(Hall(wallRow: 10), balance: balance);
            var ghoul = world.Ghouls[0];
            var wall = world.Player.Position.Z + WallAt(10);

            // The player steps one metre closer to the wall, so that the club reaches who stands at it.
            var events = Swing(
                world,
                () =>
                {
                    world.Player.PlaceAt(world.Player.Position + Vector3.UnitZ);
                    Put(world, ghoul, wall - world.Player.Position.Z - GhoulRadius);
                },
                charged: false);

            Assert.Equal(hurt, Impacts(events).Count);
        }
    }

    [Theory]
    [InlineData(3f, false)]
    [InlineData(10f, true)]
    public void A_graze_along_a_wall_does_not_hurt(float degrees, bool hurt)
    {
        // The wall runs along the flight, the ghoul beside it is hurled into it at a small angle and slides along: of the six
        // metres it was to fly, only the share of the angle points into the wall.
        var rows = Enumerable.Range(0, Size).Select(z => new string('.', Middle) + (z == Middle ? 'P' : '.') + "#" + new string('.', Size - Middle - 2));
        var world = World(LevelParser.Parse(string.Join('\n', rows)));
        var ghoul = world.Ghouls[0];
        var aside = (Level.CellSize / 2f) - GhoulRadius - 0.01f;   // beside the wall, to the side of the player
        Put(world, ghoul, 1.5f, aside);
        var angle = float.DegreesToRadians(degrees);
        var thrower = PlayerAt(
            new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 },
            ghoul.Position - new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)));

        world.KnockBack(ghoul, thrower, Charged, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(hurt ? 1 : 0, Impacts(events).Count);
        Assert.True(AheadOf(world, ghoul) > 1.5f + (Charged / 2f), "It did not slide along the wall.");
    }

    [Fact]
    public void A_prop_that_stops_the_flight_hurts_nobody()
    {
        var level = Hall();
        var at = level.CellCenter(Middle, Middle + 2);
        var world = World(level.WithProps([new Prop(PropLibrary.LargeCrate, at.X, at.Z)]));
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Empty(Impacts(events));
        Assert.Single(DamageTo(events, ghoul));
        Assert.True(AheadOf(world, ghoul) < 4f, "The crate did not stop it.");
        Assert.DoesNotContain(events, e => e is PropBroken or PropDamaged);
    }

    [Fact]
    public void The_damage_is_fixed_whatever_the_boons_and_marks_say()
    {
        var world = World(Hall(wallRow: 11));
        var ghoul = world.Ghouls[0];
        for (var i = 0; i < 5; i++)
        {
            world.Player.Choose(Boon.Damage, []);
        }

        var events = Swing(world, () =>
        {
            Put(world, ghoul, 1.5f);
            world.ApplyStatus(ghoul, StatusKind.Marked, world.Player);
        });

        Assert.Equal(Values.WallDamage, DamageTo(events, ghoul)[^1]);
        Assert.False(events.OfType<GhoulHit>().Last().Critical);
    }

    [Fact]
    public void An_impact_counts_no_hit_for_the_combo_and_starts_no_stagger_or_effect()
    {
        var world = World(Hall(wallRow: 11));
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Single(events, e => e is EnemyImpact);
        Assert.Single(events, e => e is ComboCounted);
        Assert.Single(events, e => e is TargetHitBy);
        Assert.Single(events, e => e is EnemyStaggered);
        Assert.DoesNotContain(events, e => e is StatusApplied);
    }

    [Fact]
    public void With_no_wall_damage_in_the_balance_a_wall_does_nothing()
    {
        var world = World(Hall(wallRow: 11), balance: Calm with { Impact = Values with { WallDamage = 0 } });
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Empty(Impacts(events));
        Assert.Single(DamageTo(events, ghoul));
    }

    // ---- Another enemy -----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Flying_into_another_enemy_both_are_hurt_once_and_the_other_one_is_shoved(bool swapped)
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, struck) = swapped ? (world.Ghouls[1], world.Ghouls[0]) : (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, 4f);
        });

        Assert.Equal(
            new[] { (flyer.Id, ImpactKind.Enemy), (struck.Id, ImpactKind.Enemy) }.Order(),
            Impacts(events).Select(impact => (impact.TargetId, impact.Against)).Order());
        Assert.Equal(Values.EnemyDamage, DamageTo(events, flyer)[1]);
        Assert.Equal([Values.EnemyDamage], DamageTo(events, struck));
        Assert.True(AheadOf(world, struck) > 4f + (Values.Shove / 2f), $"It was not shoved: {AheadOf(world, struck)}.");
        Assert.True(AheadOf(world, flyer) > 3f, "The one in flight was shoved back.");
        Assert.True(FlatDistance(flyer.Position, struck.Position) >= (2f * GhoulRadius) - 0.01f, "They stand in each other.");
    }

    [Fact]
    public void The_shove_ends_at_a_wall_and_hurls_nobody()
    {
        // The one that is shoved stands right at the wall; the flight itself ends on it.
        var world = World(Hall(wallRow: 11), ghouls: 2);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);
        var atWall = WallAt(11) - GhoulRadius;

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, atWall - 0.3f);
        });

        Assert.Equal(1, Impacts(events).Count(impact => impact.TargetId == struck.Id));
        Assert.DoesNotContain(Impacts(events), impact => impact.TargetId == struck.Id && impact.Against == ImpactKind.Stone);
        Assert.True(AheadOf(world, struck) <= atWall + 0.001f, "It was shoved into the wall.");
    }

    [Fact]
    public void A_shoved_enemy_sets_nothing_off()
    {
        // The third one stands in the way of the shove but beside the flight of the first.
        var world = World(Hall(), ghouls: 3);
        var (flyer, struck, third) = (world.Ghouls[0], world.Ghouls[1], world.Ghouls[2]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, 3.5f, aside: 0.5f);
            Put(world, third, 4.0f, aside: 1.3f);
        });

        Assert.Equal([flyer.Id, struck.Id], Impacts(events).Select(impact => impact.TargetId).Order());
        Assert.Empty(DamageTo(events, third));
    }

    [Fact]
    public void Two_hit_by_one_swing_and_flying_side_by_side_do_not_collide()
    {
        var world = World(Hall(), ghouls: 2);
        var (near, far) = (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, near, 1.2f, aside: -0.405f);
            Put(world, far, 1.2f, aside: 0.405f);
        });

        Assert.Equal(2, events.OfType<GhoulHit>().Count());
        Assert.Empty(Impacts(events));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_flying_one_behind_the_other_do_not_collide_whichever_acts_first(bool swapped)
    {
        var world = World(Hall(), ghouls: 2);
        var (front, rear) = swapped ? (world.Ghouls[1], world.Ghouls[0]) : (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, rear, 1.0f);
            Put(world, front, 1.0f + (2f * GhoulRadius) + 0.005f);
        });

        Assert.Equal(2, events.OfType<GhoulHit>().Count());
        Assert.Empty(Impacts(events));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_struck_by_one_swing_do_not_hurt_each_other_when_the_wall_stops_the_front_one(bool swapped)
    {
        const int Row = 10;
        var world = World(Hall(wallRow: Row), ghouls: 2);
        var (front, rear) = swapped ? (world.Ghouls[1], world.Ghouls[0]) : (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, rear, 1.0f);
            Put(world, front, 1.0f + (2f * GhoulRadius) + 0.1f);
        });

        // Only the wall: the rear one ends right against the front one.
        var impact = Assert.Single(Impacts(events));
        Assert.Equal((front.Id, ImpactKind.Stone), (impact.TargetId, impact.Against));
        Assert.Equal(AheadOf(world, front) - (2f * GhoulRadius), AheadOf(world, rear), 0.02f);
    }

    [Fact]
    public void One_struck_by_the_same_swing_as_the_flying_one_takes_nothing_from_it_but_is_shoved()
    {
        // The club does not push the warden (only a counter does): the ghoul before it flies into it.
        var world = World(Hall(), ghouls: 1, wardens: 1);
        var (flyer, warden) = (world.Ghouls[0], world.CryptWardens[0]);
        var behind = 1.0f + GhoulRadius + warden.Body.Radius + 0.05f;

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.0f);
            Put(world, warden, behind);
        });

        Assert.Single(events.OfType<GhoulHit>());
        Assert.Single(events.OfType<CryptWardenHit>());
        Assert.Empty(Impacts(events));
        Assert.True(AheadOf(world, warden) > behind + 0.1f, "The warden was not shoved.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Struck_by_the_same_blow_the_one_standing_takes_nothing_whichever_has_the_lower_number(int thrown)
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, standing) = (world.Ghouls[thrown], world.Ghouls[1 - thrown]);
        Put(world, flyer, 1.5f);
        Put(world, standing, 4f);

        world.KnockBack(flyer, world.Player, Charged, Balance.Default.Club.KnockbackTime, new HashSet<int> { standing.Id });
        var events = Run(world, PlayerInput.None, Flight);

        Assert.Empty(Impacts(events));
        Assert.True(AheadOf(world, standing) > 4.1f, "It was not shoved.");
    }

    [Theory]
    [InlineData(WeaponKind.Club)]        // hurls as far as its own charged push
    [InlineData(WeaponKind.SilverBlade)] // hurls as far as every counter does
    public void Countered_into_one_struck_by_the_same_swing_neither_is_hurt(WeaponKind weapon)
    {
        // The ghoul draws back and is countered: its flight begins only when the weapon arrives, into the warden behind it.
        var attacking = Calm with { Ghoul = Calm.Ghoul with { AttackReach = Balance.Default.Ghoul.AttackReach } };
        var world = World(Hall(), ghouls: 1, wardens: 1, balance: attacking);
        world.Player.EquipMelee(weapon);
        var (flyer, warden) = (world.Ghouls[0], world.CryptWardens[0]);
        Put(world, flyer, 1.1f);
        Put(world, warden, 1.1f + GhoulRadius + warden.Body.Radius + 0.05f);
        // Looking nearly level: looking down at the ghoul, the narrow cone of the blade would pass under the warden.
        PhotoStudio.Face(world.Player, Ahead(world, 1.5f) + new Vector3(0f, 1f, 0f));
        for (var tick = 0; tick < 600 && !(world.Player.MeleeCharge.Fraction >= 1f && flyer.CounterWindow is { IsOpen: true, Progress: > 0.3f }); tick++)
        {
            world.Tick(Melee);
        }

        world.Tick(PlayerInput.None);
        List<GameEvent> events = [.. world.Events];
        Assert.Single(events.OfType<EnemyCountered>());
        Assert.Single(events.OfType<CryptWardenHit>()); // the swing struck both
        var stood = AheadOf(world, warden);
        events.AddRange(Run(world, PlayerInput.None, Flight));

        Assert.Single(events.OfType<CounterLanded>());
        Assert.Empty(Impacts(events));
        Assert.True(AheadOf(world, warden) > stood + 0.1f, "The ghoul did not fly into it.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_hurled_into_each_other_are_hurt_once_each_whichever_acts_first(bool swapped)
    {
        var world = World(Hall(), ghouls: 2);
        var (near, far) = swapped ? (world.Ghouls[1], world.Ghouls[0]) : (world.Ghouls[0], world.Ghouls[1]);
        var other = new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 };
        Put(world, near, 2f);
        Put(world, far, 4f);
        var events = new List<GameEvent>();

        // Hurled towards each other: the near one away from the player here, the far one away from somebody behind it.
        world.KnockBack(near, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        world.KnockBack(far, PlayerAt(other, Ahead(world, 8f)), Charged, Balance.Default.Club.KnockbackTime);
        events.AddRange(Run(world, PlayerInput.None, Flight));

        Assert.Equal([near.Id, far.Id], Impacts(events).OrderBy(i => i.PlayerId).Select(i => i.TargetId));
        Assert.Equal([0, 1], Impacts(events).Select(i => i.PlayerId).Order());
        Assert.Equal([Values.EnemyDamage], DamageTo(events, near));
        Assert.Equal([Values.EnemyDamage], DamageTo(events, far));
    }

    [Fact]
    public void A_dead_enemy_in_the_way_is_no_collision()
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, corpse) = (world.Ghouls[0], world.Ghouls[1]);
        corpse.TakeDamage(corpse.MaxHealth, []);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, corpse, 4f);
        });

        Assert.Empty(Impacts(events));
        Assert.Single(DamageTo(events, flyer));
    }

    [Fact]
    public void With_no_enemy_damage_and_no_shove_in_the_balance_a_collision_does_nothing()
    {
        var quiet = Calm with { Impact = Values with { EnemyDamage = 0, Shove = 0f } };
        var world = World(Hall(), ghouls: 2, balance: quiet);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, 4f);
        });

        Assert.Empty(Impacts(events));
        Assert.Empty(DamageTo(events, struck));
        Assert.Equal(4f, AheadOf(world, struck), 0.1f);
    }

    [Fact]
    public void A_heavy_one_is_shoved_no_further_than_its_weight_allows()
    {
        var world = World(Hall(), ghouls: 1, wardens: 1);
        var (flyer, warden) = (world.Ghouls[0], world.CryptWardens[0]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, warden, 4f);
        });

        // The front of the warden guards it against weapons, not against an impact.
        Assert.Equal([Values.EnemyDamage], DamageTo(events, warden));
        var most = Values.Shove * Balance.Default.Weight.HeavyKnockbackMax;
        Assert.InRange(AheadOf(world, warden), 4f + most - 0.05f, 4f + most + 0.05f);
    }

    [Fact]
    public void With_no_least_path_in_the_balance_still_only_a_push_that_brings_two_together_hurts()
    {
        // Two stand against each other far from a third one in flight: nothing pushes them together.
        var any = Calm with { Impact = Values with { MinPathLeft = 0f } };
        var world = World(Hall(), ghouls: 3, balance: any);
        var (flyer, one, other) = (world.Ghouls[0], world.Ghouls[1], world.Ghouls[2]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, one, 2f, aside: 5f);
            Put(world, other, 2f, aside: 5f + (2f * GhoulRadius));
        });

        Assert.Empty(Impacts(events));
    }

    [Theory]
    [InlineData(0.6f, true)]
    [InlineData(0.815f, false)]
    public void Brushing_past_another_one_does_not_hurt(float aside, bool hurt)
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);

        var events = Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, 5f, aside);
        });

        Assert.Equal(hurt ? 2 : 0, Impacts(events).Count);
    }

    [Fact]
    public void One_held_for_a_counter_is_hurt_but_not_moved()
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, held) = (world.Ghouls[0], world.Ghouls[1]);
        Put(world, flyer, 1.5f);
        Put(world, held, 4f);
        held.Knockback.Hold(Flight);
        world.KnockBack(flyer, world.Player, Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal([Values.EnemyDamage], DamageTo(events, held));
        Assert.Equal(4f, AheadOf(world, held), 0.01f);
    }

    [Fact]
    public void Struck_by_two_at_once_it_is_hurt_once_and_stays_between_them()
    {
        var world = World(Hall(), ghouls: 3);
        var (near, between, far) = (world.Ghouls[0], world.Ghouls[1], world.Ghouls[2]);
        var other = new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 };
        Put(world, near, 2f);
        Put(world, between, 4f);
        Put(world, far, 6f);
        world.KnockBack(near, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        world.KnockBack(far, PlayerAt(other, Ahead(world, 8f)), Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal([Values.EnemyDamage], DamageTo(events, between));
        Assert.Equal(4f, AheadOf(world, between), 0.05f);
    }

    [Fact]
    public void Struck_from_two_sides_at_right_angles_it_is_shoved_between_the_two_directions()
    {
        var world = World(Hall(), ghouls: 3);
        var (ahead, between, aside) = (world.Ghouls[0], world.Ghouls[1], world.Ghouls[2]);
        var other = new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 };
        Put(world, ahead, 2f);
        Put(world, between, 4f);
        Put(world, aside, 4f, aside: -2f);
        world.KnockBack(ahead, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        world.KnockBack(aside, PlayerAt(other, Ahead(world, 4f, aside: -4f)), Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        // Half a right angle: the same way along both axes.
        Assert.Equal([Values.EnemyDamage], DamageTo(events, between));
        var each = Values.Shove / MathF.Sqrt(2f);
        Assert.Equal(4f + each, AheadOf(world, between), 0.15f);
        Assert.Equal(each, between.Body.Position.X - world.Player.Position.X, 0.15f);
    }

    [Fact]
    public void The_shove_takes_the_factor_of_the_body()
    {
        var sturdy = Calm with { Ghoul = Calm.Ghoul with { KnockbackFactor = 0.5f } };
        var world = World(Hall(), ghouls: 2, balance: sturdy);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);

        Swing(world, () =>
        {
            Put(world, flyer, 1.5f);
            Put(world, struck, 3f);
        });

        Assert.Equal(3f + (Values.Shove * 0.5f), AheadOf(world, struck), 0.1f);
    }

    [Fact]
    public void Dying_of_one_impact_it_takes_no_second_one_in_the_same_tick()
    {
        // The other one stands at the wall, a little to the side: the flyer reaches it and the wall in the same tick.
        foreach (var dies in new[] { false, true })
        {
            var health = dies ? BlowOfTheChargedClub() + 1 : 1_000_000;
            var world = World(Hall(wallRow: 11), ghouls: 2, balance: Calm with { Ghoul = Calm.Ghoul with { MaxHealth = health } });
            var (flyer, standing) = (world.Ghouls[0], world.Ghouls[1]);

            var events = Swing(world, () =>
            {
                Put(world, flyer, 1.5f);
                Put(world, standing, WallAt(11) - GhoulRadius, aside: 0.77f);
            });

            var ofTheFlyer = Impacts(events).Where(impact => impact.TargetId == flyer.Id).Select(impact => impact.Against);
            Assert.Equal(dies ? [ImpactKind.Stone] : [ImpactKind.Stone, ImpactKind.Enemy], ofTheFlyer);
        }
    }

    // ---- The bat -----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_bat_hurled_into_a_wall_is_hurt_and_flies_over_a_ghoul_on_the_floor()
    {
        var world = World(Hall(wallRow: 12), ghouls: 1, bats: 1);
        var (ghoul, bat) = (world.Ghouls[0], world.Bats[0]);

        var events = Swing(world, () =>
        {
            bat.PlaceAt(Ahead(world, 1.5f) with { Y = 1.3f });
            Put(world, ghoul, 4f);
        });

        Assert.True(bat.Position.Y >= ghoul.Body.Height, "The bat did not fly above the ghoul.");
        Assert.Equal((bat.Id, ImpactKind.Stone), Assert.Single(Impacts(events).Select(i => (i.TargetId, i.Against))));
        Assert.Equal(Values.WallDamage, DamageTo(events, bat)[^1]);
        Assert.Empty(DamageTo(events, ghoul));
    }

    [Fact]
    public void A_bat_flying_into_a_bat_hurts_both_and_shoves_it_no_further_than_the_next_body()
    {
        var world = World(Hall(), bats: 3);
        var (flyer, struck, behind) = (world.Bats[0], world.Bats[1], world.Bats[2]);
        const float Height = 1.3f;
        var gap = (2f * BodySizes.Bat.Radius) + 0.1f;
        flyer.PlaceAt(Ahead(world, 1.5f) with { Y = Height });
        struck.PlaceAt(Ahead(world, 4f) with { Y = Height });
        behind.PlaceAt(Ahead(world, 4f + gap) with { Y = Height });

        // The flight (2.4 m) ends short of the third one: it is not hit, it only stands in the way of the shove.
        world.KnockBack(flyer, world.Player, 2.4f / Balance.Default.Bat.KnockbackFactor, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal([flyer.Id, struck.Id], Impacts(events).Select(impact => impact.TargetId).Order());
        Assert.Equal([Values.EnemyDamage], DamageTo(events, struck));
        Assert.True(struck.Position.Z - world.Player.Position.Z > 4.05f, "It was not shoved.");
        Assert.True(struck.Position.Z <= behind.Position.Z - (2f * BodySizes.Bat.Radius) + 0.01f, "It was shoved into the next one.");
    }

    [Fact]
    public void A_bat_that_reaches_into_another_one_is_still_shoved_away_from_it()
    {
        // Bats pass through each other: the third one already reaches into the struck one, from behind and aside.
        var world = World(Hall(), bats: 3);
        var (flyer, struck, beside) = (world.Bats[0], world.Bats[1], world.Bats[2]);
        const float Height = 1.3f;

        Swing(world, () =>
        {
            flyer.PlaceAt(Ahead(world, 1.5f) with { Y = Height });
            struck.PlaceAt(Ahead(world, 4f) with { Y = Height });
            beside.PlaceAt(Ahead(world, 3.8f, aside: 0.5f) with { Y = Height });
        });

        Assert.True(struck.Position.Z - world.Player.Position.Z > 4.3f, "It was not shoved.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bat_shoved_above_a_ghoul_is_not_held_back_by_it(bool ghoulBelow)
    {
        // The struck bat is shoved over the floor where the ghoul crouches: they are not at the same height.
        var world = World(Hall(), ghouls: 1, bats: 2);
        var (flyer, struck, ghoul) = (world.Bats[0], world.Bats[1], world.Ghouls[0]);
        const float Height = 2f;
        flyer.PlaceAt(Ahead(world, 1.5f) with { Y = Height });
        struck.PlaceAt(Ahead(world, 4f) with { Y = Height });
        Put(world, ghoul, 5f, aside: ghoulBelow ? 0f : 6f);   // else well out of the way
        world.KnockBack(flyer, world.Player, 2.4f / Balance.Default.Bat.KnockbackFactor, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal([flyer.Id, struck.Id], Impacts(events).Select(impact => impact.TargetId).Order());
        var shove = Values.Shove * MathF.Min(Balance.Default.Bat.KnockbackFactor, Balance.Default.Weight.KnockbackMax(WeightClasses.Of(struck)));
        Assert.Equal(4f + shove, struck.Position.Z - world.Player.Position.Z, 0.02f);
    }

    // ---- Gorm --------------------------------------------------------------------------------------------------------

    [Fact]
    public void Gorm_takes_the_damage_of_what_flies_into_him_and_does_not_move()
    {
        var level = Hall().WithEnemies([(2, 1)], [], [(Middle, Middle + 3)]);
        var world = new GameWorld(level, 1, Calm with { Gorm = Calm.Gorm with { Speed = 0.001f, NearRange = 0f, FarRange = 0f, ChargeRange = 0f, ChaseThrowTime = 0f } });
        world.Player.EquipMelee(WeaponKind.Club);
        var (ghoul, gorm) = (world.Ghouls[0], world.Gorm!);
        var at = gorm.Position;

        var events = Swing(world, () => Put(world, ghoul, 1.5f));

        Assert.Equal([Values.EnemyDamage], DamageTo(events, gorm));
        Assert.Equal(Values.EnemyDamage, DamageTo(events, ghoul)[1]);
        Assert.Equal(at.X, gorm.Position.X, 0.05f);
        Assert.Equal(at.Z, gorm.Position.Z, 0.05f);
    }

    [Fact]
    public void A_roaring_Gorm_takes_nothing_from_what_flies_into_him()
    {
        var level = Hall().WithEnemies([(2, 1)], [], [(Middle, Middle + 3)]);
        var world = new GameWorld(level, 1, Calm);
        var (ghoul, gorm) = (world.Ghouls[0], world.Gorm!);
        Put(world, ghoul, 1.5f);
        gorm.BeginPhase2(new List<GameEvent>());
        world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(GormState.Roaring, gorm.State);
        Assert.Equal([Values.EnemyDamage], DamageTo(events, ghoul));
        Assert.Empty(DamageTo(events, gorm));
        Assert.DoesNotContain(Impacts(events), impact => impact.TargetId == gorm.Id);
    }

    // ---- The least path, to the tick ---------------------------------------------------------------------------------

    /// <summary>Just less and just more of a push than the least that counts (<see cref="ImpactBalance.MinPathLeft"/>).</summary>
    private static float Left(bool hurt) => Values.MinPathLeft + (hurt ? 0.05f : -0.05f);

    /// <summary>Hurls <paramref name="enemy"/> along +Z with the push of the charged club.</summary>
    private static void HurlAhead(GameWorld world, IEnemy enemy, int playerId = 0)
    {
        var thrower = PlayerAt(new Player(LevelParser.Parse("P"), new Random(0)) { Id = playerId }, enemy.Body.Position - Vector3.UnitZ);
        world.KnockBack(enemy, thrower, Charged, Balance.Default.Club.KnockbackTime);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_the_tick_it_reaches_the_wall_the_way_already_done_no_longer_counts(bool hurt)
    {
        // The charged club throws 0.4 m a tick: the ghoul arrives with a good part of its last tick already behind it.
        const int Row = 14;
        var world = World(Hall(wallRow: Row));
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, WallAt(Row) - GhoulRadius - (Charged - Left(hurt)), aside: 3f);
        HurlAhead(world, ghoul);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(hurt ? 1 : 0, Impacts(events).Count);
    }

    [Fact]
    public void The_impact_comes_in_the_tick_the_wall_takes_from_the_flight_not_one_before()
    {
        // 0.4 m a tick: after three ticks the ghoul stands a finger short of the wall and has lost nothing yet.
        const int Row = 14;
        var world = World(Hall(wallRow: Row));
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, WallAt(Row) - GhoulRadius - (3f * 0.4f) - 0.01f, aside: 3f);
        HurlAhead(world, ghoul);

        var ticks = new List<int>();
        for (var tick = 0; tick < Flight; tick++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.Any(gameEvent => gameEvent is EnemyImpact))
            {
                ticks.Add(tick);
            }
        }

        Assert.Equal([3], ticks);
    }

    // Two ways of one tick, of which only one end of one comes near the other way: whichever of the four ends it is.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Any_end_of_either_way_that_comes_near_the_other_way_is_a_meeting(bool swapped, bool backwards)
    {
        var height = BodySizes.Ghoul.Height;
        var reach = (2f * GhoulRadius) + ImpactGeometry.Touch;
        foreach (var (short_, hit) in new[] { (0.005f, true), (-0.005f, false) })
        {
            // One way runs along X, the other one comes from the side towards its middle and ends just within reach or not.
            var (from, to) = (new Vector3(0f, 0f, 0f), new Vector3(0.4f, 0f, 0f));
            var (far, near) = (new Vector3(0.2f, 0f, reach - short_ + 0.4f), new Vector3(0.2f, 0f, reach - short_));
            var (start, end) = backwards ? (near, far) : (far, near);
            var along = (At: new CylinderBody(from, GhoulRadius, height), End: to);
            var across = (At: new CylinderBody(start, GhoulRadius, height), End: end);
            var (one, other) = swapped ? (across, along) : (along, across);

            Assert.Equal(hit, ImpactGeometry.Met(one.At, one.End, other.At, other.End));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Flying_into_one_it_counts_what_is_left_at_the_moment_they_meet(bool hurt)
    {
        var world = World(Hall(), ghouls: 2);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);
        Put(world, flyer, 1.5f, aside: 3f);
        Put(world, struck, 1.5f + (2f * GhoulRadius) + (Charged - Left(hurt)), aside: 3f);
        HurlAhead(world, flyer);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(hurt ? 2 : 0, Impacts(events).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Flying_at_each_other_it_counts_what_both_pushes_have_left(bool hurt)
    {
        var world = World(Hall(), ghouls: 2);
        var (near, far) = (world.Ghouls[0], world.Ghouls[1]);
        var other = new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 };
        Put(world, near, -4f, aside: 3f);
        Put(world, far, -4f + (2f * GhoulRadius) + ((2f * Charged) - Left(hurt)), aside: 3f);
        HurlAhead(world, near);
        world.KnockBack(far, PlayerAt(other, far.Body.Position + Vector3.UnitZ), Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(hurt ? 2 : 0, Impacts(events).Count);
    }

    [Fact]
    public void No_hurled_enemy_is_so_fast_that_two_ways_could_cross_without_their_ends_coming_near()
    {
        // What the check of two ways takes for granted (ImpactGeometry): half of the longest step of a tick is less than the
        // smallest reach, two bats. A faster push would need a case of its own for ways that cross.
        var balance = Balance.Default;
        var push = MathF.Max(balance.Club.ChargedKnockback, MathF.Max(balance.Club.Knockback, balance.Counter.Knockback));
        var factor = MathF.Max(balance.Bat.KnockbackFactor, MathF.Max(balance.Ghoul.KnockbackFactor, balance.CryptWarden.KnockbackFactor));
        var ticks = Math.Min(
            SimulationClock.SecondsToTicks(balance.Club.KnockbackTime), SimulationClock.SecondsToTicks(balance.Counter.KnockbackTime));

        Assert.True(push * factor / ticks / 2f < 2f * BodySizes.Bat.Radius);
    }

    // ---- A column, off its middle ------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0f)]
    [InlineData(15f)]
    [InlineData(30f)]
    [InlineData(45f)]
    public void A_column_that_stops_a_flight_hurts_however_far_to_the_side_it_is_hit(float degrees)
    {
        var level = Hall().WithColumns([Column.AtCell(Middle, Middle + 2)]);
        var column = level.CellCenter(Middle, Middle + 2);
        var angle = float.DegreesToRadians(degrees);
        var along = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        var across = new Vector3(along.Z, 0f, -along.X);
        var wrong = new List<string>();

        // The share of the two radii by which the flight passes the middle of the column: from 1 on it passes it by.
        foreach (var (share, hits) in new[]
        {
            (0f, true), (0.3f, true), (0.6f, true), (0.7f, true), (0.75f, true), (0.8f, true), (0.85f, true), (0.9f, true),
            (0.97f, true), (1.05f, false),
        })
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var world = World(level);
                var ghoul = world.Ghouls[0];
                var start = column - (along * 2f) + (across * (side * share * (Column.Radius + GhoulRadius)));
                ghoul.PlaceAt(start with { Y = ghoul.Body.Position.Y });
                var thrower = PlayerAt(new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 }, ghoul.Body.Position - along);
                world.KnockBack(ghoul, thrower, Charged, Balance.Default.Club.KnockbackTime);

                var impacts = Impacts(Run(world, PlayerInput.None, Flight)).Count;

                if (impacts != (hits ? 1 : 0))
                {
                    wrong.Add($"share {side * share}: {impacts} impacts");
                }
            }
        }

        Assert.Empty(wrong);
    }

    [Fact]
    public void A_flight_that_slides_over_the_seams_of_a_wall_hurts_nobody()
    {
        // The flight slides along one of the four walls of a room, either way; where one cell ends and the next begins it can
        // be nudged off the stone. What points into the wall stays under the least path: a graze like any other.
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Size).Select(z => z is 0 or Size - 1
            ? new string('#', Size)
            : "#" + new string('.', Middle - 1) + (z == Middle ? 'P' : '.') + new string('.', Size - Middle - 2) + "#")));
        const float Near = Level.CellSize + GhoulRadius + 0.002f;
        const float Far = ((Size - 1) * Level.CellSize) - GhoulRadius - 0.002f;
        var wrong = new List<string>();

        // The wall the ghoul touches, the way it slides along it (degrees from +Z towards +X) and the turn into the wall.
        foreach (var (wall, along, into) in new (char, float, float)[]
        {
            ('E', 0f, 1f), ('E', 180f, -1f), ('W', 0f, -1f), ('W', 180f, 1f),
            ('S', 90f, -1f), ('S', 270f, 1f), ('N', 90f, 1f), ('N', 270f, -1f),
        })
        {
            for (var degrees = 6f; degrees <= 9f; degrees++)
            {
                for (var step = 0; step < 20; step++)
                {
                    var world = World(level);
                    var ghoul = world.Ghouls[0];
                    var from = along is 0f or 90f ? 10f + (step * 0.1f) : 24f - (step * 0.1f);
                    var spot = wall switch
                    {
                        'E' => new Vector3(Far, 0f, from),
                        'W' => new Vector3(Near, 0f, from),
                        'N' => new Vector3(from, 0f, Far),
                        _ => new Vector3(from, 0f, Near),
                    };
                    ghoul.PlaceAt(spot with { Y = ghoul.Body.Position.Y });

                    var impacts = Impacts(Hurl(world, ghoul, along + (into * degrees), push: 3f)).Count;

                    if (impacts != 0)
                    {
                        wrong.Add($"wall {wall}, {degrees} degrees from {from:0.0}: {impacts} impacts");
                    }
                }
            }
        }

        Assert.Empty(wrong);
    }

    // ---- Which stone -------------------------------------------------------------------------------------------------

    [Fact]
    public void The_jambs_of_a_boss_portal_are_stone_like_walls_and_columns_but_not_props()
    {
        // The world itself puts the portals into the boss doors, so the geometry is asked directly: a ghoul just short of
        // the thing, pushed towards +Z.
        var level = Hall();
        var at = level.CellCenter(Middle, Middle + 2);
        static bool Stone(Level with, float x, float z) => ImpactGeometry.StoneAt(
            with, new CylinderBody(new Vector3(x, 0f, z), GhoulRadius, BodySizes.Ghoul.Height), Vector3.UnitZ, 0.3f);
        var portal = level.WithPortals([new BossPortal(at.X, at.Z, 0f, PassesAlongZ: true)]);
        var before = at.Z - BossPortalShape.Buttress.AlongTo - GhoulRadius;

        Assert.True(Stone(portal, at.X + BossPortalShape.HalfWidth - 0.14f, before), "The stone beside the opening.");
        Assert.False(Stone(portal, at.X, before), "The opening.");
        Assert.True(Stone(level.WithColumns([Column.AtCell(Middle, Middle + 2)]), at.X, at.Z - Column.Radius - GhoulRadius), "The column.");
        Assert.False(Stone(level.WithProps([new Prop(PropLibrary.LargeCrate, at.X, at.Z)]), at.X, at.Z - 0.9f), "The crate.");
        Assert.False(Stone(level, at.X, at.Z), "Open floor.");
    }

    [Fact]
    public void The_invisible_wall_of_a_safe_room_is_no_stone()
    {
        // The rows from 11 on are a treasure room: no enemy gets in, as if a wall stood there.
        const int Door = 11;
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Corridor, "corridor", 0, 0, Size, Door, 0, [], [], []),
            new(1, RoomKind.Treasure, "treasure", 0, Door, Size, Size - Door, 1,
                [.. Enumerable.Range(Door, Size - Door).SelectMany(z => Enumerable.Range(0, Size).Select(x => (x, z)))], [], []),
        ];
        var world = new GameWorld(Hall().WithEnemies([(2, 1)], []), 1, Calm, [], rooms);
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, 1.5f);
        world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Empty(Impacts(events));
        Assert.Equal(WallAt(Door) - GhoulRadius, AheadOf(world, ghoul), 0.05f);
    }

    [Fact]
    public void A_push_in_the_showroom_that_moves_nobody_hurts_nobody()
    {
        var world = new GameWorld(Hall(wallRow: 11).WithEnemies([(2, 1)], []), 1, Calm)
        {
            Showroom = new ShowroomExhibits(null, [], [], [], []),
        };
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, WallAt(11) - GhoulRadius);
        world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);

        var events = Run(world, PlayerInput.None, Flight);

        Assert.Empty(Impacts(events));
        Assert.Equal(ghoul.MaxHealth, ghoul.Health);
    }

    // ---- Stone beside something else that stops the flight -----------------------------------------------------------

    /// <summary>A hall with a wall along the flight, one metre to the side of the player, and maybe one across it.</summary>
    private static Level Alley(int? wallRow = null) => LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Size).Select(z =>
        z == wallRow ? new string('#', Size) : new string('.', Middle) + (z == Middle ? 'P' : '.') + "#" + new string('.', Size - Middle - 2))));

    /// <summary>How far to the side of the player a ghoul stands just short of touching the wall of the <see cref="Alley"/>.</summary>
    private const float Beside = (Level.CellSize / 2f) - GhoulRadius - 0.002f;

    /// <summary>Hurls along +Z, turned by <paramref name="degrees"/> towards +X, and runs the flight.</summary>
    private static List<GameEvent> Hurl(GameWorld world, IEnemy enemy, float degrees, float push)
    {
        var angle = float.DegreesToRadians(degrees);
        var thrower = PlayerAt(
            new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 },
            enemy.Body.Position - new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)));
        world.KnockBack(enemy, thrower, push, Balance.Default.Club.KnockbackTime);
        return Run(world, PlayerInput.None, Flight);
    }

    /// <summary>A large crate against the wall of the alley, <paramref name="ahead"/> of the player.</summary>
    private static Prop CrateAtTheWall(Level level, float ahead)
    {
        var start = level.CellCenter(Middle, Middle);
        var half = PropLibrary.LargeCrate.Body.HalfSize.X;
        return new Prop(PropLibrary.LargeCrate, start.X + (Level.CellSize / 2f) - half, start.Z + ahead);
    }

    [Theory]
    [InlineData(0.5f, false)]
    [InlineData(3f, false)]
    [InlineData(5f, false)]
    [InlineData(1f, true)]
    [InlineData(4f, true)]
    public void A_wall_only_grazed_while_a_prop_stops_the_flight_hurts_nobody(float degrees, bool charged)
    {
        var level = Alley();
        var world = World(level.WithProps([CrateAtTheWall(level, 3.5f)]));
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, 1.5f, Beside);

        var events = Hurl(world, ghoul, degrees, charged ? Charged : Balance.Default.Counter.Knockback);

        Assert.Empty(Impacts(events));
        Assert.Equal(ghoul.MaxHealth, ghoul.Health);
        Assert.InRange(AheadOf(world, ghoul), 2.5f, 3.5f - GhoulRadius);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(4f)]
    public void A_wall_only_grazed_while_an_enemy_stops_the_flight_does_no_damage_of_its_own(float degrees)
    {
        var world = World(Alley(), ghouls: 2);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);
        Put(world, flyer, 1.5f, Beside);
        Put(world, struck, 3.5f, Beside);

        var events = Hurl(world, flyer, degrees, Charged);

        Assert.Equal([ImpactKind.Enemy, ImpactKind.Enemy], Impacts(events).Select(impact => impact.Against));
        Assert.Equal([Values.EnemyDamage], DamageTo(events, flyer));
        Assert.Equal([Values.EnemyDamage], DamageTo(events, struck));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(4f)]
    public void Stopped_by_the_wall_it_is_hurt_with_a_prop_beside_it(float degrees)
    {
        // The crate stands against the far wall, right beside the flight: turned towards it, the ghoul brushes it as it arrives.
        const int Row = 11;
        var level = Alley(Row);
        var crate = CrateAtTheWall(level, WallAt(Row) - PropLibrary.LargeCrate.Body.HalfSize.Y);
        var world = World(level.WithProps([crate]));
        var ghoul = world.Ghouls[0];
        var aside = crate.Centre.X - world.Player.Position.X - PropLibrary.LargeCrate.Body.HalfSize.X - GhoulRadius - 0.002f;
        Put(world, ghoul, 1.5f, aside);

        var events = Hurl(world, ghoul, degrees, Charged);

        Assert.Equal(ImpactKind.Stone, Assert.Single(Impacts(events)).Against);
        Assert.Equal([Values.WallDamage], DamageTo(events, ghoul));
        Assert.InRange(AheadOf(world, ghoul), WallAt(Row) - GhoulRadius - 0.05f, WallAt(Row) - GhoulRadius + 0.001f);
    }

    [Fact]
    public void A_thin_prop_before_the_far_wall_that_stops_the_flight_beside_a_wall_hurts_nobody()
    {
        // A grille stands against the far wall, thinner than what the ghoul flies in a tick: stone alone would let it reach the
        // wall in the very tick the grille stops it, while it grazes the wall beside it.
        const int Row = 11;
        const float Degrees = 3f;
        const float ShortOfTheGrille = 0.04f; // where its last free tick leaves it
        var level = Alley(Row);
        var start = level.CellCenter(Middle, Middle);
        var thick = PropLibrary.GrilleDoor.Body.HalfSize.Y;
        var grille = new Prop(PropLibrary.GrilleDoor, start.X, start.Z + WallAt(Row) - thick - 0.001f);
        var world = World(level.WithProps([grille]));
        var ghoul = world.Ghouls[0];
        var tick = Charged / SimulationClock.SecondsToTicks(Balance.Default.Club.KnockbackTime);
        var stops = grille.Centre.Y - start.Z - thick - GhoulRadius;
        Put(world, ghoul, stops - ShortOfTheGrille - (7 * tick * MathF.Cos(float.DegreesToRadians(Degrees))), Beside);

        var events = Hurl(world, ghoul, Degrees, Charged);

        Assert.Empty(Impacts(events));
        Assert.Equal(ghoul.MaxHealth, ghoul.Health);
        Assert.InRange(AheadOf(world, ghoul), stops - 0.05f, stops + 0.001f);
    }

    // ---- What is no hurl ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_a_hurl_hurts_a_push_of_another_kind_ends_it(bool hurledBefore)
    {
        // Start is what the pull of the whip and a shove use.
        var world = World(Hall(wallRow: 11));
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, 1.5f);
        if (hurledBefore)
        {
            world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        }

        ghoul.Knockback.Start(Vector3.UnitZ, Charged, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, Flight);

        Assert.Empty(Impacts(events));
        Assert.InRange(AheadOf(world, ghoul), WallAt(11) - GhoulRadius - 0.05f, WallAt(11) - GhoulRadius + 0.001f);
    }

    [Fact]
    public void Holding_it_for_a_counter_ends_a_hurl()
    {
        var world = World(Hall());
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, 1.5f);
        world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        Assert.NotNull(ghoul.Knockback.Hurl);

        ghoul.Knockback.Hold(SimulationClock.SecondsToTicks(Balance.Default.Counter.KnockbackTime));

        Assert.Null(ghoul.Knockback.Hurl);
    }

    [Fact]
    public void A_hit_that_does_not_push_leaves_the_flight_as_it_was()
    {
        // The blade does not push: it must not start a flight anew, or the wall would hurt a second time.
        var world = World(Hall(wallRow: 10));
        var ghoul = world.Ghouls[0];
        Put(world, ghoul, 1.5f);
        world.KnockBack(ghoul, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, 5);
        Assert.Single(Impacts(events));

        world.KnockBack(ghoul, world.Player, 0f, Balance.Default.Blade.KnockbackTime);
        events.AddRange(Run(world, PlayerInput.None, Flight));

        Assert.Single(Impacts(events));
    }

    // ---- Death -------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_death_by_the_wall_pays_experience_with_the_bonus_of_the_combo()
    {
        // The experience of the combo, where it is switched to that (issue #1797: as shipped it gives damage).
        var experienceCombo = Calm.Combo with { BonusIsDamage = false };
        foreach (var withCombo in new[] { false, true })
        {
            var blow = BlowOfTheChargedClub();
            var frail = Calm with { Combo = experienceCombo, Ghoul = Calm.Ghoul with { MaxHealth = blow + 1 } };
            var world = World(Hall(wallRow: 11), balance: frail);
            var ghoul = world.Ghouls[0];
            var bonus = 0f;

            var events = Swing(world, () =>
            {
                Put(world, ghoul, 1.5f);
                for (var hit = 0; withCombo && hit < Balance.Default.Combo.FirstTierHits; hit++)
                {
                    var last = Balance.Default.Combo.FirstTierHits - 1 - hit;
                    world.Player.Combo.Count(last % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee, []);
                }

                bonus = world.Player.Combo.Bonus;
            });

            Assert.Equal(withCombo, bonus > 0f);
            Assert.True(ghoul.IsDead);
            Assert.Single(events, e => e is GhoulDied);
            var experience = (int)Math.Round(Balance.Default.Experience.Ghoul * (1f + world.Player.Combo.Bonus), MidpointRounding.AwayFromZero);
            Assert.Equal(experience, world.Player.Experience);
            Assert.Equal(withCombo ? 1 : 0, events.Count(e => e is ComboKill));
            Assert.DoesNotContain(events, e => e is MultiKill);
        }
    }

    [Fact]
    public void An_impact_takes_no_damage_from_the_combo()
    {
        // Issue #1797, variant B: the blow has the bonus of its tier, what the wall does to the enemy then has not.
        var plain = BlowOfTheChargedClub();
        var damage = Calm with { Combo = Calm.Combo with { BonusIsDamage = true } };
        var world = World(Hall(wallRow: 11), balance: damage);
        var ghoul = world.Ghouls[0];

        var events = Swing(world, () =>
        {
            Put(world, ghoul, 1.5f);
            for (var hit = 0; hit < damage.Combo.ThirdTierHits; hit++)
            {
                var last = damage.Combo.ThirdTierHits - 1 - hit;
                world.Player.Combo.Count(last % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee, []);
            }
        });

        Assert.Equal(3, world.Player.Combo.Tier);
        var blow = (int)MathF.Round(plain * (1f + damage.Combo.ThirdTierDamage), MidpointRounding.AwayFromZero);
        Assert.True(blow > plain);
        Assert.Equal([blow, Values.WallDamage], DamageTo(events, ghoul));
    }

    [Fact]
    public void An_enemy_that_dies_in_its_flight_hits_nothing_any_more()
    {
        var world = World(Hall(wallRow: 11), ghouls: 2);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);
        Put(world, flyer, 1.5f);
        Put(world, struck, 4f);
        world.KnockBack(flyer, world.Player, Charged, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, 2);

        flyer.TakeDamage(flyer.MaxHealth, []);
        events.AddRange(Run(world, PlayerInput.None, Flight));

        Assert.Empty(Impacts(events));
        Assert.Empty(DamageTo(events, struck));
    }

    [Fact]
    public void A_hurl_of_another_player_counts_for_them()
    {
        var frail = Calm with { Ghoul = Calm.Ghoul with { MaxHealth = Values.WallDamage } };
        var world = World(Hall(wallRow: 11), balance: frail);
        var ghoul = world.Ghouls[0];
        var other = new Player(LevelParser.Parse("P"), new Random(0)) { Id = 1 };
        Put(world, ghoul, 1.5f);

        world.KnockBack(ghoul, PlayerAt(other, world.Player.Position), Charged, Balance.Default.Club.KnockbackTime);
        var events = Run(world, PlayerInput.None, Flight);

        Assert.Equal(1, Assert.Single(Impacts(events)).PlayerId);
        Assert.True(ghoul.IsDead);
        Assert.Equal(Balance.Default.Experience.Ghoul, other.Experience);
        Assert.Equal(0, world.Player.Experience);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_death_by_an_impact_leaves_loot_where_it_happens(bool byACollision)
    {
        // Sure drops, and a ghoul with no more health than an impact takes: the one at the wall, or the one flown into.
        var certain = Calm with
        {
            Drops = Calm.Drops with { GhoulChance = 1f },
            Silver = Calm.Silver with { GhoulChance = 1f },
            Ghoul = Calm.Ghoul with { MaxHealth = byACollision ? Values.EnemyDamage : Values.WallDamage },
        };
        var world = World(Hall(wallRow: byACollision ? null : 11), ghouls: byACollision ? 2 : 1, balance: certain);
        var dies = world.Ghouls[byACollision ? 1 : 0];
        Put(world, world.Ghouls[0], 1.5f);
        if (byACollision)
        {
            Put(world, dies, 4f);
        }

        HurlAhead(world, world.Ghouls[0]);
        var events = Run(world, PlayerInput.None, Flight);

        Assert.True(dies.IsDead);
        var vial = Assert.Single(events.OfType<PickupDropped>(), drop => FlatDistance(drop.Position, dies.Position) < 0.01f);
        Assert.Single(events.OfType<SilverDropped>(), drop => FlatDistance(drop.Position, dies.Position) < 0.01f);
        Assert.True(events.FindIndex(e => e is EnemyImpact) < events.IndexOf(vial), "The loot came before the impact.");
    }

    // What the fully charged club takes off a ghoul, as the world deals it.
    private static int BlowOfTheChargedClub()
    {
        var world = World(Hall());
        var ghoul = world.Ghouls[0];
        return DamageTo(Swing(world, () => Put(world, ghoul, 1.5f)), ghoul)[0];
    }

    private static Player PlayerAt(Player player, Vector3 position)
    {
        player.PlaceAt(position);
        return player;
    }
}
