using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The rarer cases of the crypt warden's wound (issue #1802): boons, knives, flames, stone close by and enemies thrown into him.</summary>
public class CryptWardenWoundCaseTests
{
    private static readonly Balance Sturdy = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 100_000 },
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000, Speed = 0.001f, AttackReach = 0.01f },
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 100_000, Speed = 0.001f, AttackReach = 0.01f, RingTriggerRange = 0.01f },
    };

    private static readonly int Second = SimulationClock.TicksPerSecond;

    [Fact]
    public void A_boon_for_critical_hits_counts_in_the_wound_as_in_the_head()
    {
        var rules = DamageRules.Standard(Sturdy);
        var better = rules.Calculate(new Hit(Weapon.Pistol, HitZone.Wound, 100, CritDamage: 4f));

        Assert.Equal(rules.Calculate(new Hit(Weapon.Pistol, HitZone.Head, 100, CritDamage: 4f)), better);
        Assert.True(better.Amount > rules.Calculate(new Hit(Weapon.Pistol, HitZone.Wound, 100)).Amount);
    }

    [Fact]
    public void A_knife_warded_off_throws_its_sparks_at_his_front_and_not_where_it_flew()
    {
        var world = Hall();
        var warden = world.CryptWardens[0];
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        var way = Vector3.Normalize((world.Player.Position - warden.Position) with { Y = 0f });

        var events = Run(world, PlayerInput.None with { Shoot = true }, 1).Concat(Run(world, PlayerInput.None, Second)).ToList();

        var guarded = events.OfType<HitGuarded>().First();
        Assert.Equal(WeaponKind.ThrowingKnives, guarded.Weapon);
        Assert.Equal(warden.Body.Radius, Vector3.Dot(guarded.Point - warden.Position, way), 0.03f);
        Assert.Equal(guarded.Point, guarded.Place);
    }

    [Fact]
    public void Stone_right_behind_him_does_not_keep_a_shot_out_of_the_wound()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Sturdy);
        warden.Wound.Tick(warden);

        Assert.Equal(HitZone.Wound, warden.ZoneAlong(new Vector3(0f, warden.WoundMiddle.Y, -warden.Body.Radius), Vector3.UnitZ, 1f));
    }

    [Fact]
    public void Flames_do_not_make_the_wound_jerk()
    {
        var (world, twin) = (Hall(), Hall());
        world.ApplyStatus(world.CryptWardens[0], StatusKind.CleansingFlame, world.Player);
        var burned = 0;
        for (var tick = 0; tick < 2 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            twin.Tick(PlayerInput.None);
            burned += world.Events.OfType<CryptWardenHit>().Count();

            Assert.True(Vector3.Distance(Own(world.CryptWardens[0]), Own(twin.CryptWardens[0])) < 0.0001f, $"tick {tick}");
        }

        Assert.True(burned > 0, "He did not burn: the test proves nothing.");
    }

    [Fact]
    public void An_enemy_thrown_into_him_jerks_the_wound_also_after_an_earlier_hit()
    {
        var world = Hall(ghoul: true);
        var (flyer, warden) = (world.Ghouls[0], world.CryptWardens[0]);

        // The pose of the shot is over long before the ghoul comes.
        Assert.Contains(Run(world, PlayerInput.None with { Shoot = true }, 1), e => e is CryptWardenHit);
        Run(world, PlayerInput.None, 3 * Second);
        flyer.PlaceAt(warden.Position + new Vector3(3f, 0f, 0f));
        world.Player.PlaceAt(warden.Position + new Vector3(5f, 0f, 0f));
        world.KnockBack(flyer, world.Player, Balance.Default.Club.ChargedKnockback, Balance.Default.Club.KnockbackTime);

        var (before, jerk, impact) = (Own(warden), 0f, false);
        for (var tick = 0; tick < Second && !impact; tick++)
        {
            before = Own(warden);
            world.Tick(PlayerInput.None);
            impact = world.Events.OfType<EnemyImpact>().Any(e => e.TargetId == warden.Id);
            jerk = Vector3.Distance(before, Own(warden));
        }

        Assert.True(impact, "The ghoul never met him.");
        Assert.True(jerk > 0.05f, $"{jerk} m");
    }

    [Fact]
    public void Flames_in_the_tick_of_a_blow_do_not_change_what_the_blow_does()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Sturdy);
        var (alone, burning) = (new WardenBearing(), new WardenBearing());
        foreach (var bearing in new[] { alone, burning })
        {
            bearing.OnHit(warden.Id, Weapon.HuntersAxe, 0f, new Vector3(0f, 0f, -2f), 0f);
        }

        burning.OnHit(warden.Id, Weapon.CleansingFlame, 0f, new Vector3(0f, 0f, 2f), 0f);

        var blow = alone.RecoilOf(warden, SimulationClock.SecondsPerTick);
        Assert.True(blow.Frame.Active);
        Assert.Equal(blow, burning.RecoilOf(warden, SimulationClock.SecondsPerTick));
    }

    [Fact]
    public void The_ember_does_not_flare_up_when_he_dies()
    {
        foreach (var seconds in new[] { 0f, 0.8f, 1.6f })
        {
            Assert.Equal(CryptWardenWoundLook.Light(seconds, 1, null), CryptWardenWoundLook.Light(seconds, 1, 0f), 0.0001f);
        }
    }

    // The middle of the wound as seen from where he stands: without his way over the floor.
    private static Vector3 Own(CryptWarden warden) => warden.WoundMiddle - warden.ShownPosition;

    // A warden who only stands and faces the player, three metres before them; the player looks at his chest.
    private static GameWorld Hall(bool ghoul = false)
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 13).Select(row => row == 6 ? "......P......" : ".............")));
        var world = new GameWorld(level.WithEnemies(ghoul ? [(1, 1)] : [], [], null, [(6, 8)]), 3, Sturdy);
        world.CryptWardens[0].PlaceAt(world.Player.Position + new Vector3(0f, 0f, 3f));
        RunTicks(world, PlayerInput.None, 2 * Second);
        SilverAndAsh.Core.Photos.PhotoStudio.Face(world.Player, world.CryptWardens[0].Position + new Vector3(0f, 1.1f, 0f));
        return world;
    }
}
