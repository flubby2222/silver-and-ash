using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Critical damage as a value of the player (issue #1551): a head hit does the attacking player's crit damage - the base
/// value plus every chosen boon, added up and applied once. The boons are chosen through the tick as in the game.
/// </summary>
public class CritDamageTests
{
    /// <summary>Sturdy targets, and every level up offers the whole pool, so a test can choose any boon.</summary>
    private static readonly Balance Sturdy = Balance.Default with
    {
        Boons = Balance.Default.Boons with { Offered = Enum.GetValues<Boon>().Length },
        Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 },
        Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000, Speed = 0f },
        Gorm = Balance.Default.Gorm with { MaxHealth = 100_000, Speed = 0f, NearRange = 0f, FarRange = 0f },
    };

    private static readonly float BaseCrit = Balance.Default.Player.CritDamage;
    private static readonly float PerBoon = Balance.Default.Boons.CritDamage;
    private static readonly int Pistol = Balance.Default.Pistol.Damage;
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void A_head_shot_does_the_base_crit_damage_plus_every_chosen_boon(int boons)
    {
        var world = DummyWorld();
        Choose(world, Boon.CritDamage, boons);
        AimAtHead(world, world.Dummies[0]);

        world.Tick(Shoot);

        var expected = Rounded(Pistol * (BaseCrit + (boons * PerBoon)));
        Assert.Equal(new DummyHit(0, expected, Critical: true), Assert.Single(world.Events.OfType<DummyHit>()));
        Assert.True(boons == 0 || expected > Rounded(Pistol * BaseCrit), "The boons add nothing - the test would prove nothing.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void A_shot_at_Gorm_s_head_does_the_players_crit_damage(int boons)
    {
        var world = GormHallWorld(balance: Sturdy);
        Choose(world, Boon.CritDamage, boons);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        var head = gorm.Position + (gorm.Facing * BodySizes.Gorm.Radius)
            + new Vector3(0f, BodySizes.Gorm.Height - (BodySizes.Gorm.HeadHeight / 2f), 0f);
        Face(world.Player, head);

        world.Tick(Shoot);

        var expected = Rounded(Pistol * (BaseCrit + (boons * PerBoon)));
        Assert.Contains(new GormHit(gorm.Id, expected, Critical: true), world.Events);
        Assert.Equal(Sturdy.Gorm.MaxHealth - expected, gorm.Health);
    }

    [Fact]
    public void A_body_shot_is_not_critical_however_many_boons_there_are()
    {
        var world = DummyWorld();
        Choose(world, Boon.CritDamage, 3);
        var dummy = world.Dummies[0];
        Face(world.Player, dummy.Position + new Vector3(0f, (BodySizes.Dummy.Height - BodySizes.Dummy.HeadHeight) / 2f, 0f));

        world.Tick(Shoot);

        Assert.Equal(new DummyHit(0, Pistol), Assert.Single(world.Events.OfType<DummyHit>()));
    }

    [Fact]
    public void Strength_mark_and_crit_multiply_once_each_in_one_shot()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.\n.\n.\n.\nG"), balance: Sturdy);
        Choose(world, Boon.Damage, 2);
        Choose(world, Boon.CritDamage, 1);
        var ghoul = world.Ghouls[0];
        ghoul.Status.Apply(StatusKind.Marked, 10 * SimulationClock.TicksPerSecond, sourcePlayerId: 0);
        Face(world.Player, ghoul.Position + (ghoul.Facing * BodySizes.Ghoul.HeadForward)
            + new Vector3(0f, BodySizes.Ghoul.HeadTop - (BodySizes.Ghoul.HeadHeight / 2f), 0f));

        world.Tick(Shoot);

        var strength = 1f + (2 * Balance.Default.Boons.Damage);
        var mark = 1f + Balance.Default.StatusEffects.Marked.Bonus;
        var expected = Rounded(Pistol * strength * mark * (BaseCrit + PerBoon));
        Assert.Equal(new GhoulHit(ghoul.Id, expected, true), Assert.Single(world.Events.OfType<GhoulHit>()));
    }

    [Fact]
    public void Every_pellet_of_one_tick_gets_the_crit_damage_once()
    {
        var world = DummyWorld("P\nD\n.");
        world.Player.Equip(0, WeaponKind.Blunderbuss);
        Choose(world, Boon.CritDamage, 3);
        AimAtHead(world, world.Dummies[0]);

        world.Tick(Shoot);

        var pellet = Balance.Default.Blunderbuss.Damage;
        var head = Rounded(pellet * (BaseCrit + (3 * PerBoon)));
        var hits = world.Events.OfType<DummyHit>().ToList();
        Assert.Contains(hits, hit => hit.Critical);
        Assert.All(hits, hit => Assert.Equal(hit.Critical ? head : pellet, hit.Damage));
        Assert.Equal(hits.Sum(hit => hit.Damage), Sturdy.Dummy.MaxHealth - world.Dummies[0].Health);
    }

    [Fact]
    public void A_flame_pulse_and_a_melee_blow_are_never_critical()
    {
        // Neither has a head: the boons must not raise what they do.
        var rules = DamageRules.Standard();

        Assert.Equal(new DamageResult(10, false), rules.Calculate(new Hit(Weapon.CleansingFlame, HitZone.Body, 10, CritDamage: 3f)));
        Assert.Equal(new DamageResult(40, false), rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, CritDamage: 3f)));
    }

    [Fact]
    public void A_swing_at_a_head_does_the_same_with_three_crit_boons()
    {
        var plain = SwingAtAGhoulHead(boons: 0);
        var boosted = SwingAtAGhoulHead(boons: 3);

        Assert.Equal(plain, boosted);
        Assert.False(boosted.Critical);
    }

    [Fact]
    public void The_crit_damage_belongs_to_the_player_who_chose_the_boon()
    {
        // Online co-op (decision record 0003): the value of one player does not touch another's.
        var chooser = new Player(LevelParser.Parse("P"), new Random(1), balance: Sturdy);
        var other = new Player(LevelParser.Parse("P"), new Random(1), balance: Sturdy);
        chooser.AddExperience(chooser.ExperienceToNextLevel, []);

        Assert.True(chooser.Choose(Boon.CritDamage, []));

        Assert.Equal(BaseCrit + PerBoon, chooser.CritDamage);
        Assert.Equal(BaseCrit, other.CritDamage);
    }

    [Fact]
    public void The_boon_ends_with_the_run()
    {
        var first = DummyWorld();
        Choose(first, Boon.CritDamage, 2);

        var next = DummyWorld();

        Assert.Equal(BaseCrit + (2 * PerBoon), first.Player.CritDamage);
        Assert.Equal(BaseCrit, next.Player.CritDamage);
    }

    [Fact]
    public void The_standard_values_are_150_percent_and_25_points_a_choice()
    {
        // The rule of the issue (provisional): 150 % to begin with, the boon adds 25 points.
        Assert.Equal(1.5f, BaseCrit);
        Assert.Equal(0.25f, PerBoon);
    }

    [Theory]
    [InlineData("""{ "player": { "critDamage": 0.9 } }""", "player.critDamage")]
    [InlineData("""{ "boons": { "critDamage": -0.1 } }""", "boons.critDamage")]
    public void Crit_values_that_would_weaken_a_head_shot_are_refused(string json, string key)
    {
        var result = BalanceFile.Parse(json);

        Assert.Equal(Balance.Default, result.Balance);
        Assert.Contains(result.Warnings, warning => warning.Contains(key, StringComparison.Ordinal));
    }

    [Fact]
    public void The_crit_boon_may_be_set_to_do_nothing()
    {
        Assert.Empty(BalanceFile.Parse("""{ "boons": { "critDamage": 0 } }""").Warnings);
    }

    private static int Rounded(float damage) => (int)MathF.Round(damage, MidpointRounding.AwayFromZero);

    private static GameWorld DummyWorld(string map = "P\n.\n.\nD\n.") => new(LevelParser.Parse(map), balance: Sturdy);

    // One level up per choice, paid with exactly the missing experience; the choice goes through the tick.
    private static void Choose(GameWorld world, Boon boon, int times)
    {
        var player = world.Player;
        for (var i = 0; i < times; i++)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, []);
            var chosen = player.BoonCount(boon);
            world.Tick(PlayerInput.None with { ChooseBoon = boon });
            Assert.Equal(chosen + 1, player.BoonCount(boon));
        }
    }

    private static GhoulHit SwingAtAGhoulHead(int boons)
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), balance: Sturdy);
        Choose(world, Boon.CritDamage, boons);
        var ghoul = world.Ghouls[0];
        Face(world.Player, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.HeadTop - (BodySizes.Ghoul.HeadHeight / 2f), 0f));

        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick == 0 });
            if (world.Events.OfType<GhoulHit>().Any())
            {
                return world.Events.OfType<GhoulHit>().Single();
            }
        }

        Assert.Fail("The swing never hit the ghoul.");
        return default!;
    }

    private static void AimAtHead(GameWorld world, TrainingDummy dummy) =>
        Face(world.Player, dummy.Position + new Vector3(0f, BodySizes.Dummy.Height - (BodySizes.Dummy.HeadHeight / 2f), 0f));

    // Turns the player's view (through the mouse, as in the game) straight at the point.
    private static void Face(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }
}
