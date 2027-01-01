using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The two radii of a shot (issue #1028): one for enemies, one for the level. Every shot is a player's own, fired by a tick of
/// the world along the view; the player stands so that the line passes what the test is about by a known gap.
/// </summary>
public class ShotWidthTests
{
    // Eleven cells of 2 m square; the dummy stands in the middle of its cell.
    private const int Cells = 11;

    // Long enough for a knife across the hall.
    private const int Flight = 60;

    private const float DummyX = 11f;
    private const float DummyZ = 13f;

    private static readonly (int X, int Z) DummyCell = (5, 6);

    public static TheoryData<WeaponKind> Guns =>
        [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives];

    /// <summary>All but the pistol: a starting weapon carries no effect (<see cref="WeaponEffects.CanCarry"/>).</summary>
    public static TheoryData<WeaponKind> GunsWithEffects =>
        [WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives];

    private static Level Hall(params (int X, int Z, char What)[] things) =>
        LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Cells).Select(z => string.Concat(Enumerable.Range(0, Cells).Select(
            x => things.Where(thing => (thing.X, thing.Z) == (x, z)).Select(thing => thing.What).FirstOrDefault(z == 0 && x == 0 ? 'P' : '.'))))));

    // Only the shots of `gun` have a width, all others none: each weapon has to read its own. One straight pellet, one stone.
    private static Balance Width(WeaponKind gun, float enemies, float world = 0f)
    {
        var width = new ShotWidthBalance { Enemies = enemies, World = world };
        ShotWidthBalance For(WeaponKind kind) => kind == gun ? width : new ShotWidthBalance();
        return Tough with
        {
            Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 },
            Blunderbuss = Balance.Default.Blunderbuss with { Range = 40f, Pellets = 1, Spread = 0f },
            KnifeFlight = Balance.Default.KnifeFlight with { Ricochets = 0 },
            ShotWidths = new ShotWidthsBalance
            {
                Pistol = For(WeaponKind.Pistol),
                Rifle = For(WeaponKind.Rifle),
                Blunderbuss = For(WeaponKind.Blunderbuss),
                StakeCrossbow = For(WeaponKind.StakeCrossbow),
                ThrowingKnives = For(WeaponKind.ThrowingKnives),
            },
        };
    }

    private static List<GameEvent> Shoot(GameWorld world, WeaponKind gun)
    {
        world.Player.Equip(0, gun);
        return [.. Run(world, PlayerInput.None with { Shoot = true }, 1), .. Run(world, PlayerInput.None, Flight)];
    }

    // From (x, z) straight along +Z, the way a player looks at the start.
    private static List<GameEvent> ShootAlong(Level level, Balance balance, WeaponKind gun, float x, float z = 3f)
    {
        var world = new GameWorld(level, 1, balance);
        world.Player.PlaceAt(new Vector3(x, 0f, z));
        Assert.Equal(1f, world.Player.View.Forward.Z, 0.0001f);
        return Shoot(world, gun);
    }

    // ---- Close beside an enemy -------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_just_beside_an_enemy_hits_within_its_radius_and_misses_outside(WeaponKind gun)
    {
        var level = Hall((DummyCell.X, DummyCell.Z, 'D'));
        const float side = DummyX + BodySizes.Dummy.Radius;

        Assert.Single(ShootAlong(level, Width(gun, 0.1f), gun, side + 0.08f).OfType<DummyHit>());
        Assert.Empty(ShootAlong(level, Width(gun, 0.1f), gun, side + 0.12f).OfType<DummyHit>());
        Assert.Empty(ShootAlong(level, Width(gun, 0f), gun, side + 0.01f).OfType<DummyHit>());
        Assert.Single(ShootAlong(level, Width(gun, 0f), gun, side - 0.01f).OfType<DummyHit>());
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_just_beside_the_head_is_a_hit_in_the_body(WeaponKind gun)
    {
        // The eyes of a player are as high as the head of a dummy.
        var level = Hall((DummyCell.X, DummyCell.Z, 'D'));

        var head = Assert.Single(ShootAlong(level, Width(gun, 0.1f), gun, DummyX).OfType<DummyHit>());
        var beside = Assert.Single(ShootAlong(level, Width(gun, 0.1f), gun, DummyX + BodySizes.Dummy.Radius + 0.05f).OfType<DummyHit>());

        Assert.True(head.Critical);
        Assert.False(beside.Critical);
        Assert.Equal(Width(gun, 0.1f).Ranged(gun).Damage, beside.Damage);
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void Whoever_stands_on_the_line_is_hit_before_someone_it_only_passes(WeaponKind gun)
    {
        // The line passes the near dummy by a few centimetres and goes through the far one.
        var world = new GameWorld(Hall((5, 4, 'D'), (6, 8, 'D')), 1, Width(gun, 0.1f));
        world.Player.PlaceAt(new Vector3(8.86f, 0f, 3f));
        var (near, far) = (world.Dummies[0], world.Dummies[1]);
        PhotoStudio.Face(world.Player, far.Position + new Vector3(0f, 1.2f, 0f));
        var (eye, forward) = (world.Player.EyePosition, world.Player.View.Forward);
        Assert.Null(Raycast.AgainstCylinder(eye, forward, near.Body));
        Assert.NotNull(WideShot.Past(eye, forward, 30f, near.Body, 0.1f));

        var hits = Shoot(world, gun).OfType<DummyHit>().Select(hit => hit.DummyId).ToList();

        // A weapon that goes on through enemies has a place left for the other one.
        Assert.Equal(world.Balance.Ranged(gun).Pierce > 0 ? [far.Id, near.Id] : [far.Id], hits);
    }

    [Theory]
    [InlineData(WeaponKind.Pistol, 1)]
    [InlineData(WeaponKind.Rifle, 2)]
    [InlineData(WeaponKind.StakeCrossbow, 3)]
    public void A_shot_that_passes_a_row_takes_as_many_as_it_goes_through_nearest_first(WeaponKind gun, int most)
    {
        var world = new GameWorld(Hall((5, 7, 'D'), (5, 4, 'D'), (5, 9, 'D')), 1, Width(gun, 0.1f));
        world.Player.PlaceAt(new Vector3(DummyX + BodySizes.Dummy.Radius + 0.05f, 0f, 3f));

        var events = Shoot(world, gun);

        var nearestFirst = world.Dummies.OrderBy(dummy => dummy.Position.Z).Take(most).Select(dummy => dummy.Id);
        Assert.Equal(nearestFirst, events.OfType<DummyHit>().Select(hit => hit.DummyId));
        Assert.Equal(most == 3 ? 1 : 0, events.OfType<BulletImpact>().Count());   // stopped by an enemy it leaves no mark in the wall
    }

    [Fact]
    public void Whom_a_shot_goes_through_and_whom_it_passes_share_its_places()
    {
        // A rifle bullet takes two: the bat on its line and the nearer one of the dummies beside it.
        var level = Hall((5, 4, 'D'), (5, 9, 'D')).WithEnemies([], [(5, 7)]);
        var world = new GameWorld(level, 1, Width(WeaponKind.Rifle, 0.1f));
        world.Player.PlaceAt(new Vector3(DummyX + BodySizes.Dummy.Radius + 0.05f, 0f, 3f));
        world.Bats[0].PlaceAt(world.Player.EyePosition + new Vector3(0f, -0.2f, 12f));

        var events = Shoot(world, WeaponKind.Rifle);

        Assert.Single(events.OfType<BatHit>());
        Assert.Equal(world.Dummies.MinBy(dummy => dummy.Position.Z)!.Id, Assert.Single(events.OfType<DummyHit>()).DummyId);
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void An_enemy_a_shot_passes_keeps_it_from_the_barrel_behind_him(WeaponKind gun)
    {
        // Only enemies on the line go before someone it passes: a barrel on the line, 1.5 m behind the dummy, stays whole.
        const float line = DummyX + BodySizes.Dummy.Radius + 0.04f;
        var barrel = new Prop(PropLibrary.Barrel, line, DummyZ + 1.5f);
        List<GameEvent> ShootAtTheBarrel(float enemies)
        {
            var world = new GameWorld(Hall((DummyCell.X, DummyCell.Z, 'D')).WithProps([barrel]), 1, Width(gun, enemies));
            world.Player.PlaceAt(new Vector3(line, 0f, 7f));
            PhotoStudio.Face(world.Player, new Vector3(line, 0.6f, barrel.Centre.Y));
            return Shoot(world, gun);
        }

        // Without a width the shot goes past the dummy and breaks the barrel.
        var exact = ShootAtTheBarrel(0f);
        Assert.Empty(exact.OfType<DummyHit>());
        Assert.Equal(barrel, Assert.Single(exact.OfType<PropBroken>()).Prop);

        var wide = ShootAtTheBarrel(0.05f);
        Assert.False(Assert.Single(wide.OfType<DummyHit>()).Critical);

        // A weapon that goes on through enemies breaks it as well.
        Assert.Equal(Balance.Default.Ranged(gun).Pierce > 0 ? 1 : 0, wide.OfType<PropBroken>().Count());
    }

    [Fact]
    public void Someone_who_ignores_a_shot_that_passes_him_does_not_stop_it()
    {
        // In the showroom a hit does nothing: the bullet of a pistol, good for one target, goes on into the wall.
        var world = new GameWorld(Hall((DummyCell.X, DummyCell.Z, 'D')), 1, Width(WeaponKind.Pistol, 0.1f))
        {
            Showroom = new ShowroomExhibits(null, [], [], [], []),
        };
        world.Player.PlaceAt(new Vector3(DummyX + BodySizes.Dummy.Radius + 0.05f, 0f, 3f));
        Assert.NotNull(WideShot.Past(world.Player.EyePosition, world.Player.View.Forward, 30f, world.Dummies[0].Body, 0.1f));

        var events = Shoot(world, WeaponKind.Pistol);

        Assert.Empty(events.OfType<TargetHitBy>());
        Assert.InRange(Assert.Single(events.OfType<BulletImpact>()).Point.Z, 21.9f, 22.1f);
    }

    [Theory]
    [MemberData(nameof(GunsWithEffects))]
    public void A_shot_just_beside_an_enemy_sets_off_the_effect_of_its_weapon(WeaponKind gun)
    {
        var balance = Width(gun, 0.1f);
        var world = new GameWorld(Hall((DummyCell.X, DummyCell.Z, 'G')), 1, balance with
        {
            Ghoul = balance.Ghoul with { Speed = 0f, MaxHealth = 100_000 },
            StatusEffects = balance.StatusEffects with
            {
                WeaponHitChance = new WeaponHitChanceBalance { Common = 1f, Rare = 1f, Epic = 1f, Vampiric = 1f },
            },
        });
        world.WeaponEffects.Give(gun, StatusKind.Marked);
        var ghoul = world.Ghouls[0];
        world.Player.PlaceAt(new Vector3(DummyX, 0f, 7f));
        Run(world, PlayerInput.None, 5);
        var trunk = ((ITarget)ghoul).ShotBodies[0];
        PhotoStudio.Face(world.Player, trunk.Position + new Vector3(trunk.Radius + 0.06f, 0.4f, 0f));
        Assert.Null(ThrownKnives.DistanceTo(ghoul, world.Player.EyePosition, world.Player.View.Forward));

        var events = Shoot(world, gun);

        Assert.Single(events.OfType<GhoulHit>());
        Assert.Equal(ghoul.Id, Assert.Single(events.OfType<StatusApplied>()).TargetId);
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void Nobody_behind_the_eyes_is_hit_by_a_shot_forwards(WeaponKind gun)
    {
        // Over the head, where no player's own body keeps it away: nearest to the eyes, and farther from every place before them.
        var level = Hall().WithEnemies([], [(5, 5)]);
        var world = new GameWorld(level, 1, Width(gun, 0.25f));
        world.Player.PlaceAt(new Vector3(DummyX, 0f, 11f));
        var bat = world.Bats[0];
        bat.PlaceAt(world.Player.EyePosition + new Vector3(0f, 0.2f, -bat.Body.Radius - 0.05f));

        Assert.NotNull(ThrownKnives.Passing(level, bat, world.Player.EyePosition, world.Player.EyePosition, world.Player.View.Forward, 10f, 0.25f));
        Assert.Empty(Shoot(world, gun).OfType<BatHit>());
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_passes_an_enemy_that_lies_on_the_ground(WeaponKind gun)
    {
        var world = new GameWorld(Hall((DummyCell.X, DummyCell.Z, 'D')), 1, Width(gun, 0.1f));
        world.Player.PlaceAt(new Vector3(DummyX + BodySizes.Dummy.Radius + 0.05f, 0f, 3f));
        world.Dummies[0].TakeDamage(1_000_000, new List<GameEvent>());
        Assert.True(world.Dummies[0].IsDown);

        var events = Shoot(world, gun);

        Assert.InRange(Assert.Single(events.OfType<BulletImpact>()).Point.Z, 21.9f, 22.1f);
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_just_beside_the_armour_of_a_crypt_warden_is_guarded_too(WeaponKind gun)
    {
        var balance = Width(gun, 0.1f);
        var (world, warden, facing) = EnemyWorld("warden from the front", balance with { CryptWarden = balance.CryptWarden with { Speed = 0f } });
        world.Player.PlaceAt(warden.Body.Position + (facing * 4f));
        var chest = warden.Body.Position + new Vector3(0f, 1.2f, 0f);
        PhotoStudio.Face(world.Player, chest + (new Vector3(facing.Z, 0f, -facing.X) * (warden.Body.Radius + 0.06f)));
        Assert.Null(Raycast.AgainstCylinder(world.Player.EyePosition, world.Player.View.Forward, warden.Body));

        var events = Shoot(world, gun);

        Assert.Single(events.OfType<CryptWardenHit>());
        var guarded = Assert.Single(events.OfType<HitGuarded>());
        Assert.Equal(warden.Body.Radius, Vector2.Distance(new Vector2(guarded.Point.X, guarded.Point.Z), new Vector2(chest.X, chest.Z)), 0.02f);
    }

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_just_beside_the_roaring_gorm_does_not_touch_him(WeaponKind gun)
    {
        foreach (var roars in new[] { false, true })
        {
            var (world, gorm, facing) = GormWorld(Width(gun, 0.1f));
            world.Player.PlaceAt(gorm.Body.Position + (facing * 4f));
            PhotoStudio.Face(world.Player, gorm.Body.Position + new Vector3(0f, 1.2f, 0f) + (new Vector3(facing.Z, 0f, -facing.X) * (gorm.Body.Radius + 0.08f)));
            if (roars)
            {
                world.Gorm!.BeginPhase2(new List<GameEvent>());
            }

            Assert.Equal(roars, gorm.Deflects);
            world.Player.Equip(0, gun);
            var events = Run(world, PlayerInput.None with { Shoot = true }, 12);

            Assert.Equal(roars ? 0 : 1, events.OfType<GormHit>().Count());
            Assert.Empty(events.OfType<AttackDeflected>());
        }
    }

    // ---- An exact shot stays as it is ------------------------------------------------------------------------------------

    public static TheoryData<string> Enemies => ["ghoul", "strong ghoul", "skeleton", "warden from behind", "warden from the front", "bat", "gorm"];

    /// <summary>
    /// Shots side by side across each enemy, from well beside it to well beside it, at four heights: whatever a line without
    /// width hits, the widest shot the file allows hits in the same way - heads, and the wound of the crypt warden, as ever.
    /// </summary>
    [Theory]
    [MemberData(nameof(Enemies))]
    public void What_an_exact_shot_hits_is_the_same_with_the_widest_shot(string enemy)
    {
        var (exactHits, wideOnly, criticals) = (0, 0, 0);
        foreach (var height in new[] { 0.3f, 0.6f, 0.75f, 0.9f })
        {
            for (var step = -24; step <= 24; step++)
            {
                var exact = ShootAcross(enemy, Width(WeaponKind.Pistol, 0f), height, step * 0.05f);
                var wide = ShootAcross(enemy, Width(WeaponKind.Pistol, 0.25f), height, step * 0.05f);
                if (exact.Count > 0)
                {
                    exactHits++;
                    criticals += exact.Count(hit => hit.Critical);
                    Assert.Equal(exact, wide);
                }
                else if (wide.Count > 0)
                {
                    wideOnly++;
                    Assert.False(Assert.Single(wide).Critical);
                }
            }
        }

        Assert.True(exactHits > 5 && wideOnly > 2, $"{exactHits} exact hits, {wideOnly} only wide ones: the test proves little.");
        Assert.Equal(enemy is not ("bat" or "warden from the front"), criticals > 0);
    }

    // One pistol shot at the point `height` (share of its height) up on `enemy` and `aside` metres beside its middle.
    private static List<(int Damage, bool Critical)> ShootAcross(string enemy, Balance balance, float height, float aside)
    {
        if (enemy == "strong ghoul")
        {
            balance = balance with { Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { Chance = 1f, MaxChance = 1f, MinDistance = 0 } } };
        }

        var (world, target, facing) = enemy == "gorm" ? GormWorld(balance) : EnemyWorld(enemy, balance);
        var behind = enemy == "warden from behind";
        var feet = target.Body.Position with { Y = 0f };
        world.Player.PlaceAt(feet + (facing * (behind ? -4f : 4f)));
        var across = new Vector3(facing.Z, 0f, -facing.X);
        PhotoStudio.Face(world.Player, target.Body.Position + new Vector3(0f, target.Body.Height * height, 0f) + (across * aside));
        world.Player.Equip(0, WeaponKind.Pistol);
        return Run(world, PlayerInput.None with { Shoot = true }, 1).Select(Hit).OfType<(int, bool)>().ToList();
    }

    private static (int Damage, bool Critical)? Hit(GameEvent e) => e switch
    {
        GhoulHit hit => (hit.Damage, hit.Critical),
        BatHit hit => (hit.Damage, false),
        CrossbowSkeletonHit hit => (hit.Damage, hit.Critical),
        CryptWardenHit hit => (hit.Damage, hit.Critical),
        GormHit hit => (hit.Damage, hit.Critical),
        _ => null,
    };

    private static (GameWorld World, ITarget Target, Vector3 Facing) EnemyWorld(string enemy, Balance balance)
    {
        (int, int)[] here = [(5, 5)];
        var level = enemy switch
        {
            "bat" => Hall().WithEnemies([], here),
            "skeleton" => Hall().WithEnemies([], [], skeletonCells: here),
            "ghoul" or "strong ghoul" => Hall().WithEnemies(here, []),
            _ => Hall().WithEnemies([], [], wardenCells: here),
        };
        var world = new GameWorld(level, 1, balance);
        world.Tick(PlayerInput.None);
        return enemy switch
        {
            "bat" => (world, world.Bats[0], Vector3.UnitZ),
            "skeleton" => (world, world.CrossbowSkeletons[0], world.CrossbowSkeletons[0].Facing),
            "ghoul" or "strong ghoul" => (world, world.Ghouls[0], world.Ghouls[0].Facing),
            _ => (world, world.CryptWardens[0], world.CryptWardens[0].Facing),
        };
    }

    private static (GameWorld World, ITarget Target, Vector3 Facing) GormWorld(Balance balance)
    {
        var world = GormHallWorld(balance: balance);
        EnterGormHall(world);
        return (world, world.Gorm!, world.Gorm!.Facing);
    }

    // ---- Cover -----------------------------------------------------------------------------------------------------------

    // The line passes the column by 2 cm; behind it, out of sight, the dummy would be within the radius.
    [Theory]
    [MemberData(nameof(Guns))]
    public void An_enemy_hidden_behind_a_column_is_not_hit(WeaponKind gun)
    {
        var open = Hall((DummyCell.X, DummyCell.Z, 'D'));
        var column = Column.AtCell(5, 4);
        var covered = open.WithColumns([column]);
        var x = column.X + Column.Radius + 0.02f;

        Assert.Single(ShootAlong(open, Width(gun, 0.3f), gun, x).OfType<DummyHit>());
        var events = ShootAlong(covered, Width(gun, 0.3f), gun, x);

        Assert.Empty(events.OfType<DummyHit>());
        Assert.InRange(Assert.Single(events.OfType<BulletImpact>()).Point.Z, 21.9f, 22.1f);   // on to the far wall
    }

    // Wider than the file allows, so that it would reach round a whole block of stone.
    [Theory]
    [MemberData(nameof(Guns))]
    public void An_enemy_hidden_behind_a_wall_is_not_hit(WeaponKind gun)
    {
        var open = Hall((DummyCell.X, DummyCell.Z, 'D'));
        var covered = Hall((DummyCell.X, DummyCell.Z, 'D'), (5, 5, '#'));
        const float x = 12f + 0.02f;

        Assert.Single(ShootAlong(open, Width(gun, 1f), gun, x).OfType<DummyHit>());
        Assert.Empty(ShootAlong(covered, Width(gun, 1f), gun, x).OfType<DummyHit>());
    }

    // The wall stops the line 20 cm before the dummy behind it.
    [Theory]
    [MemberData(nameof(Guns))]
    public void A_shot_into_the_wall_does_not_reach_through_it(WeaponKind gun)
    {
        var level = Hall((DummyCell.X, DummyCell.Z, 'D'), (5, 5, '#'));

        Assert.Empty(ShootAlong(level, Width(gun, 3f), gun, DummyX).OfType<DummyHit>());
    }

    // ---- Past a corner ---------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Guns))]
    public void A_narrow_shot_gets_past_a_corner_that_stops_a_wide_one(WeaponKind gun)
    {
        // The stone reaches to x = 12 m and from z = 8 to 10 m.
        var level = Hall((5, 4, '#'));
        const float x = 12f + 0.03f;

        var narrow = Assert.Single(ShootAlong(level, Width(gun, 0.1f, world: 0.02f), gun, x).OfType<BulletImpact>());
        var wide = Assert.Single(ShootAlong(level, Width(gun, 0.1f, world: 0.1f), gun, x).OfType<BulletImpact>());

        Assert.InRange(narrow.Point.Z, 21.9f, 22.1f);
        Assert.InRange(wide.Point.Z, 7.9f, 8.1f);
        Assert.True(wide.Point.X < 12f, $"The mark hangs in the air at {wide.Point}.");
        Assert.Equal(-Vector3.UnitZ, wide.Normal);
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(0.02f, true)]
    [InlineData(0.1f, false)]
    public void The_spit_of_a_bat_gets_past_a_corner_if_it_is_narrow_enough_for_the_stone(float worldRadius, bool arrives)
    {
        var balance = Tough with { BloodBolt = Balance.Default.BloodBolt with { WorldRadius = worldRadius } };
        var world = new GameWorld(Hall((5, 4, '#')), 1, balance);
        world.Player.PlaceAt(new Vector3(12.03f, 0f, 3f));
        var bolt = world.Fire(new Vector3(12.03f, 1.2f, 15f), -Vector3.UnitZ);
        Assert.Equal(worldRadius, bolt.WorldRadius);

        var events = Run(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond);

        Assert.Equal(arrives ? 1 : 0, events.OfType<ProjectileHitPlayer>().Count());
        Assert.Equal(arrives ? [] : [10f], events.OfType<ProjectileImpact>().Select(impact => MathF.Round(impact.Point.Z, 1)));
    }

    [Fact]
    public void The_bolt_of_a_crossbow_skeleton_takes_its_radius_for_the_stone_from_the_file()
    {
        var balance = Tough with { CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { BoltWorldRadius = 0.07f } };
        var world = new GameWorld(Hall().WithEnemies([], [], skeletonCells: [(5, 8)]), 1, balance);
        world.Player.PlaceAt(new Vector3(11f, 0f, 5f));

        Assert.True(RunUntil(world, PlayerInput.None, 20 * SimulationClock.TicksPerSecond, w => w.Projectiles.Count > 0), "It never shot.");

        Assert.Equal(0.07f, world.Projectiles[0].WorldRadius);
        Assert.Equal(balance.CrossbowSkeleton.BoltRadius, world.Projectiles[0].Radius);
    }

    // ---- The ball of an enemy's shot and what stands between -----------------------------------------------------------

    // The balls of today: the player stands behind the stone (x = 10 to 12 m, z = 8 to 10 m), close to its corner, and the ball
    // flies into the stone just round that corner.
    [Theory]
    [InlineData(ProjectileKind.BloodBolt, true, 0)]
    [InlineData(ProjectileKind.BloodBolt, false, 1)]
    [InlineData(ProjectileKind.CrossbowBolt, true, 0)]
    [InlineData(ProjectileKind.CrossbowBolt, false, 1)]
    public void A_ball_does_not_reach_a_player_round_a_corner(ProjectileKind kind, bool stone, int hits)
    {
        var world = new GameWorld(stone ? Hall((5, 4, '#')) : Hall(), 1, Tough);
        var (spit, bolt) = (Balance.Default.BloodBolt, Balance.Default.CrossbowSkeleton);
        var (radius, speed) = kind == ProjectileKind.BloodBolt ? (spit.Radius, spit.Speed) : (bolt.BoltRadius, bolt.BoltSpeed);

        // Together the two reach 2 cm less far than both radii, so only a ball already at the corner touches him.
        var feet = new Vector3(11.86f, 0f, 8f - BodySizes.Player.Radius - 0.01f);
        world.Player.PlaceAt(feet);
        world.Fire(new Vector3(15.02f, 1.2f, feet.Z + BodySizes.Player.Radius + radius - 0.02f), -Vector3.UnitX, speed, 5, radius, lifeSeconds: 5f);

        var events = Run(world, PlayerInput.None, SimulationClock.TicksPerSecond);

        Assert.Equal(hits, events.OfType<ProjectileHitPlayer>().Count());
        Assert.Equal(1 - hits, events.OfType<ProjectileImpact>().Count());
    }

    // A ball much wider than today's, so that it would reach through the 0.3 m of a grille door.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void A_ball_does_not_reach_a_player_through_a_grille(bool shut, int hits)
    {
        var rows = Enumerable.Range(0, 12).Select(z => z == 0 ? "P..........." : z == 5 && shut ? "#####g######" : "............");
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 1, Tough);
        world.Player.PlaceAt(new Vector3(11f, 0f, 11.15f + BodySizes.Player.Radius + 0.01f));
        world.Fire(new Vector3(11f, 1.2f, 6f), Vector3.UnitZ, 12f, 5, radius: 0.6f, lifeSeconds: 5f);

        var events = Run(world, PlayerInput.None, SimulationClock.TicksPerSecond);

        Assert.Equal(hits, events.OfType<ProjectileHitPlayer>().Count());
    }

    [Fact]
    public void A_ball_that_goes_into_the_floor_at_the_feet_of_a_player_still_hits()
    {
        // One step a tick, so the only point that touches the player lies 1 cm under the floor; the one before is free of both.
        const float Speed = 2.9f;
        var world = new GameWorld(Hall(), 1, Tough);
        world.Player.PlaceAt(new Vector3(11f, 0f, 11f));
        var way = Vector3.Normalize(new Vector3(0f, -1f, 1f));
        var step = way * Speed * SimulationClock.SecondsPerTick;
        var touch = new Vector3(11f, -0.01f, 11f - BodySizes.Player.Radius - 0.14f);
        world.Fire(touch - (step * 10f), way, Speed, 5, radius: 0.15f, lifeSeconds: 5f);

        var events = Run(world, PlayerInput.None, SimulationClock.TicksPerSecond);

        Assert.InRange(Assert.Single(events.OfType<ProjectileHitPlayer>()).Point.Y, -0.02f, 0f);
    }

    // ---- Knives in flight ------------------------------------------------------------------------------------------------

    [Fact]
    public void A_knife_that_passes_an_enemy_sticks_in_its_side_where_it_was_nearest()
    {
        var level = Hall((DummyCell.X, DummyCell.Z, 'D'));
        var world = new GameWorld(level, 1, Width(WeaponKind.ThrowingKnives, 0.1f));
        world.Player.PlaceAt(new Vector3(DummyX + BodySizes.Dummy.Radius + 0.05f, 0f, 3f));

        var events = Shoot(world, WeaponKind.ThrowingKnives);

        var stuck = Assert.Single(events.OfType<KnifeStuck>());
        Assert.Equal(world.Dummies[0].Id, stuck.TargetId);
        Assert.Equal(DummyX + BodySizes.Dummy.Radius, stuck.Point.X, 0.005f);
        Assert.Equal(DummyZ, stuck.Point.Z, 0.05f);
        Assert.Equal(stuck.Point, Assert.Single(world.StuckKnives).Point);
        Assert.Empty(events.OfType<BulletImpact>());
    }

    /// <summary>A target of one body that says whether it lets knives bounce off.</summary>
    private sealed class Post(int id, CylinderBody body, bool deflects = false, CylinderBody? second = null) : ITarget
    {
        public int Id { get; } = id;

        public bool IsHittable => true;

        public bool Deflects => deflects;

        /// <summary>How far it has walked from where it was put.</summary>
        public Vector3 Walked { get; set; }

        public CylinderBody Body => body with { Position = body.Position + Walked };

        public IReadOnlyList<CylinderBody> ShotBodies =>
            second is { } other ? [Body, other with { Position = other.Position + Walked }] : [Body];

        public HitZone ZoneAt(Vector3 point) => HitZone.Head;

        public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike) => damage;
    }

    private static readonly float Step = Balance.Default.KnifeFlight.Speed * SimulationClock.SecondsPerTick;

    // A knife thrown straight along +Z past `posts`, moved one tick; what it struck, and the knives.
    private static (List<(ITarget Target, HitZone Zone)> Struck, ThrownKnives Knives) OneTick(float range, bool counts, params Post[] posts) =>
        OneTickFrom(Hand, range, counts, posts);

    private static (List<(ITarget Target, HitZone Zone)> Struck, ThrownKnives Knives) OneTickFrom(Vector3 hand, float range, bool counts, params Post[] posts)
    {
        var level = Hall();
        var thrower = new Player(level, new Random(0));
        var knives = new ThrownKnives();
        var struck = new List<(ITarget, HitZone)>();
        knives.Throw(
            thrower, WeaponKind.ThrowingKnives, hand, Vector3.UnitZ, Balance.Default.KnifeFlight, range, width: new ShotWidthBalance { Enemies = 0.1f });
        knives.Move(
            level, posts, (_, target, zone) =>
            {
                struck.Add((target, zone));
                return counts;
            },
            []);
        return (struck, knives);
    }

    private static readonly Vector3 Hand = new(11f, 1.2f, 3f);

    private static CylinderBody Beside(float ahead) => new(new Vector3(Hand.X + 0.35f, 0f, Hand.Z + ahead), 0.3f, 1.8f);

    [Fact]
    public void A_knife_strikes_what_it_passes_in_the_tick_it_is_nearest_to_it_and_not_before()
    {
        var early = new Post(0, Beside(Step - 0.02f));
        Assert.Equal([(early, HitZone.Body)], OneTick(40f, true, early).Struck);

        // Within the radius in this tick already, but nearer in the next one.
        var late = new Post(0, Beside(Step + 0.03f));
        Assert.Empty(OneTick(40f, true, late).Struck);

        // ... unless its flight ends before.
        Assert.Equal([(late, HitZone.Body)], OneTick(Step, true, late).Struck);
    }

    [Fact]
    public void A_knife_that_meets_the_wall_before_it_is_nearest_to_someone_strikes_them_there()
    {
        // The wall at z = 22 m is 0.3 m ahead of the hand, the middle of the post 3 cm further.
        var post = new Post(0, new CylinderBody(new Vector3(Hand.X + 0.35f, 0f, 22.03f), 0.3f, 1.8f));

        Assert.Equal([(post, HitZone.Body)], OneTickFrom(Hand with { Z = 21.7f }, 40f, true, post).Struck);
    }

    [Fact]
    public void A_knife_whose_hit_does_not_count_flies_on_along_its_line()
    {
        var (struck, knives) = OneTick(40f, counts: false, new Post(0, Beside(0.3f)));

        Assert.Single(struck);
        Assert.Empty(knives.Stuck);
        Assert.Equal(Hand + new Vector3(0f, 0f, Step), Assert.Single(knives.Flying).Position);
    }

    [Fact]
    public void A_knife_passes_one_that_deflects_and_strikes_the_nearer_of_two_others()
    {
        var far = new Post(0, Beside(0.4f));
        var near = new Post(1, Beside(0.2f));

        Assert.Equal([(near, HitZone.Body)], OneTick(40f, true, new Post(2, Beside(0.1f), deflects: true), far, near).Struck);
    }

    [Fact]
    public void A_knife_sticks_in_the_first_of_several_bodies_it_passes()
    {
        var (struck, knives) = OneTick(40f, true, new Post(0, Beside(0.2f), second: Beside(0.4f)));

        Assert.Single(struck);
        Assert.Equal(Hand.Z + 0.2f, Assert.Single(knives.Stuck).Point.Z, 0.02f);
    }

    [Fact]
    public void A_knife_does_not_strike_someone_beside_the_hand_who_is_already_behind_it()
    {
        Assert.Empty(OneTick(40f, true, new Post(0, Beside(-0.1f))).Struck);
        Assert.Single(OneTick(40f, true, new Post(0, Beside(0.1f))).Struck);
    }

    [Fact]
    public void A_knife_that_bounces_off_someone_does_not_strike_whom_it_would_have_passed_behind()
    {
        var shield = new Post(0, new CylinderBody(new Vector3(Hand.X, 0f, Hand.Z + 0.35f), 0.2f, 1.8f), deflects: true);

        var (struck, knives) = OneTick(40f, true, shield, new Post(1, Beside(0.4f)));

        Assert.Empty(struck);
        Assert.Empty(knives.Stuck);
    }

    [Fact]
    public void Someone_on_the_line_behind_the_wall_does_not_keep_a_knife_from_whom_it_passes()
    {
        // The wall at z = 22 m: one stands beside the line before it, one on the line behind it.
        var beside = new Post(0, new CylinderBody(new Vector3(Hand.X + 0.35f, 0f, 21.5f), 0.3f, 1.8f));
        var behind = new Post(1, new CylinderBody(new Vector3(Hand.X, 0f, 23f), 0.3f, 1.8f));

        Assert.Equal([(beside, HitZone.Body)], OneTickFrom(Hand with { Z = 21.2f }, 40f, true, beside, behind).Struck);

        // On the line before the wall he keeps it.
        var before = new Post(2, new CylinderBody(new Vector3(Hand.X, 0f, 21.95f), 0.1f, 1.8f));
        Assert.Empty(OneTickFrom(Hand with { Z = 21.2f }, 40f, true, beside, before).Struck);
    }

    [Fact]
    public void A_knife_that_meets_stone_beside_someone_strikes_him_and_not_the_stone()
    {
        // The stone (x = 10 to 12 m, z = 8 to 10 m) stops it 10 cm before the place where it would be nearest to him.
        var level = Hall((5, 4, '#'));
        var hand = new Vector3(11.95f, 1.2f, 7.8f);
        var post = new Post(0, new CylinderBody(new Vector3(12.33f, 0f, 8.1f), 0.3f, 1.8f));
        var knives = new ThrownKnives();
        knives.Throw(
            new Player(level, new Random(0)), WeaponKind.ThrowingKnives, hand, Vector3.UnitZ, Balance.Default.KnifeFlight with { Ricochets = 0 }, 40f,
            width: new ShotWidthBalance { Enemies = 0.1f });

        knives.Move(level, [post], (_, _, _) => true, []);

        Assert.Equal(post.Id, Assert.Single(knives.Stuck).TargetId);
    }

    // ---- Whom a knife in flight will strike, foreseen for its drawing --------------------------------------------------

    [Theory]
    [InlineData(0f, 1.25f)]        // stays away from the line: the knife will stick in the one it passes
    [InlineData(-0.3f, 2.8f)]      // on the line in the tick in which the knife passes him: it will fly on, as far as is looked
    public void The_flight_foresees_who_will_stand_on_the_line_by_then(float pace, float metres)
    {
        var level = Hall();
        var passed = new Post(0, Beside(1.25f));
        var crosses = new Post(1, new CylinderBody(Hand with { X = Hand.X + 0.9f, Y = 0f, Z = Hand.Z + 6f }, 0.25f, 1.8f));
        var knife = new ThrownKnives().Throw(
            new Player(level, new Random(0)), WeaponKind.ThrowingKnives, Hand, Vector3.UnitZ, Balance.Default.KnifeFlight, 40f,
            width: new ShotWidthBalance { Enemies = 0.1f });

        var foreseen = ThrownKnives.FreeAhead(
            level, [passed, crosses], Hand, Vector3.UnitZ, 2.8f, Step, target => target == crosses ? new Vector3(pace, 0f, 0f) : Vector3.Zero, knife);

        Assert.Equal(metres, foreseen, 0.02f);
    }

    // What is foreseen when the knife leaves the hand, and where it then really sticks in the first of `posts`, both in metres
    // from the hand. That one goes `pace` metres every tick, before the knife does.
    private static (float Foreseen, float Real) Fly(Level level, float most, Vector3 pace, params Post[] posts)
    {
        var knives = new ThrownKnives();
        var knife = knives.Throw(
            new Player(level, new Random(0)), WeaponKind.ThrowingKnives, Hand, Vector3.UnitZ, Balance.Default.KnifeFlight, 40f,
            width: new ShotWidthBalance { Enemies = 0.1f });
        var foreseen = ThrownKnives.FreeAhead(level, posts, Hand, Vector3.UnitZ, most, Step, target => target == posts[0] ? pace : Vector3.Zero, knife);
        for (var tick = 0; tick < Flight && knives.Stuck.Count == 0; tick++)
        {
            posts[0].Walked += pace;
            knives.Move(level, posts, (_, _, _) => true, []);
        }

        var stuck = Assert.Single(knives.Stuck);
        Assert.Equal(posts[0].Id, stuck.TargetId);
        return (foreseen, stuck.Point.Z - Hand.Z);
    }

    [Theory]
    [InlineData(0.45f)]   // in the first tick, nearest just before its end
    [InlineData(1.25f)]   // in the last tick it looks ahead
    public void The_flight_foresees_where_a_knife_sticks_in_someone_it_passes(float ahead)
    {
        var (foreseen, real) = Fly(Hall(), 2.8f * Step, Vector3.Zero, new Post(0, Beside(ahead)));

        Assert.Equal(ahead, real, 0.02f);
        Assert.Equal(real, foreseen, 0.02f);
    }

    [Fact]
    public void The_flight_foresees_it_with_someone_on_the_line_behind_the_wall_too()
    {
        // The stone from z = 6 to 8 m is 3 m ahead of the hand, who stands on the line behind it 6 m.
        var level = Hall((5, 3, '#'));
        var behind = new Post(1, new CylinderBody(Hand with { Y = 0f, Z = Hand.Z + 6f }, 0.3f, 1.8f));

        var (foreseen, real) = Fly(level, 8f, Vector3.Zero, new Post(0, Beside(2.2f)), behind);

        Assert.Equal(2.2f, real, 0.02f);
        Assert.Equal(real, foreseen, 0.02f);
    }

    [Fact]
    public void The_flight_foresees_someone_who_comes_out_from_behind_a_corner()
    {
        // At the pace of a ghoul along the far side of the stone (x = 12 to 14 m, z = 6 to 8 m); the knife is there in its eleventh tick.
        const float Ahead = 5.4f;
        var level = Hall((6, 3, '#'));
        var pace = new Vector3(-Balance.Default.Ghoul.Speed * SimulationClock.SecondsPerTick, 0f, 0f);
        var comes = new Post(0, Beside(Ahead)) { Walked = pace * -11f };
        Assert.False(WideShot.IsOpen(level, Hand, WideShot.NearestPoint(comes.Body, Hand)));

        var (foreseen, real) = Fly(level, 8f, pace, comes);

        Assert.Equal(Ahead, real, 0.02f);
        Assert.Equal(real, foreseen, 0.02f);
    }

    // After a ricochet it comes from the stone: whom it passes then is seen from there, not from the hand.
    [Fact]
    public void A_knife_that_has_glanced_off_strikes_whom_it_passes_on_its_new_way()
    {
        var balance = Width(WeaponKind.ThrowingKnives, 0.1f) with { KnifeFlight = Balance.Default.KnifeFlight with { Ricochets = 1 } };

        // A wall across the hall with a way round at its end: the hand does not see the dummy behind the block.
        var level = Hall((2, 5, 'D'), (3, 4, '#'), (4, 4, '#'), (5, 4, '#'));
        var world = new GameWorld(level, 1, balance);
        var dummy = world.Dummies[0];

        // Mirrored at the wall x = 0: the line to the mirror image of a point close beside the dummy.
        world.Player.PlaceAt(new Vector3(9f, 0f, 2f));
        var way = Vector3.Normalize(dummy.Position - (world.Player.Position with { X = -world.Player.Position.X }));
        var aside = new Vector3(way.Z, 0f, -way.X);
        var beside = dummy.Position + new Vector3(0f, 1.2f, 0f) + (aside * (BodySizes.Dummy.Radius + 0.05f));
        Assert.Null(Raycast.AgainstCylinder(beside - (way * 3f), way, dummy.Body));
        Assert.False(WideShot.IsOpen(level, world.Player.EyePosition, beside));
        PhotoStudio.Face(world.Player, beside with { X = -beside.X });

        var events = Shoot(world, WeaponKind.ThrowingKnives);

        Assert.Single(events.OfType<KnifeRicocheted>());
        Assert.Equal(dummy.Id, Assert.Single(events.OfType<KnifeStuck>()).TargetId);
        Assert.Single(events.OfType<DummyHit>());
    }
}
