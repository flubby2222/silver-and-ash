using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The weight of a blow (issue #1023): the same swing throws a small enemy far and only puts a big one off its stride.
/// How far = the attack's push (<see cref="MeleeBalance.KnockbackAt"/>) times the enemy's own knockback factor. Every
/// test drives the world tick by tick with the values of <see cref="Balance.Default"/>.
/// </summary>
public class KnockbackWeightTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly MeleeBalance Club = Balance.Default.Club;
    private static readonly int FullCharge = SimulationClock.SecondsToTicks(Club.ChargeTime);
    private static readonly int KnockTicks = SimulationClock.SecondsToTicks(Club.KnockbackTime);
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    /// <summary>Enemies that survive many club blows, so the push can be measured; every ghoul a variant if asked.</summary>
    private static Balance Tough(bool variants = false)
    {
        var tough = Balance.Default with
        {
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000 },
            Bat = Balance.Default.Bat with { MaxHealth = 10_000, SightRange = 0.5f },   // a bat that has not seen the player hangs still while the club charges
        };
        return variants
            ? tough with { Variants = new VariantsBalance { Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } } }
            : tough;
    }

    private static GameWorld WithWeapon(string map, Balance balance, WeaponKind weapon = WeaponKind.Club)
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, balance);
        world.Player.EquipMelee(weapon);
        return world;
    }

    /// <summary>The factor of the enemy the test strikes, from <see cref="Balance.Default"/>.</summary>
    private static float FactorOf(char enemy) => enemy switch
    {
        'B' => Balance.Default.Bat.KnockbackFactor,
        'V' => Balance.Default.Ghoul.KnockbackFactor * Balance.Default.Variants.Ghoul.KnockbackFactor,
        _ => Balance.Default.Ghoul.KnockbackFactor,
    };

    /// <summary>
    /// A world with the player at the top of a long hall looking along +Z and <paramref name="enemy"/> (G ghoul, V variant
    /// ghoul, B bat) one cell in front; holds the club <paramref name="holdTicks"/> ticks, lets go and runs the whole push.
    /// Returns how far the enemy moved, flat, and where it ended.
    /// </summary>
    private static (float Pushed, Vector3 End) PushedBy(char enemy, int holdTicks, string behind = "\n.\n.\n.\n.\n.\n.\n.\n.")
    {
        var world = WithWeapon("P\n" + (enemy == 'V' ? 'G' : enemy) + behind, Tough(enemy == 'V'));
        IEnemy target = enemy == 'B' ? world.Bats[0] : world.Ghouls[0];
        var knockback = target.Knockback!;
        Assert.Equal(enemy == 'V', target is Ghoul { IsVariant: true });
        var position = () => enemy == 'B' ? world.Bats[0].Position : world.Ghouls[0].Position;

        Run(world, Melee, holdTicks);
        var before = position();
        Run(world, PlayerInput.None, 1);
        Assert.True(knockback.IsActive, $"The club missed the {enemy} - the test would prove nothing.");
        Run(world, PlayerInput.None, KnockTicks - 1);
        Assert.False(knockback.IsActive);
        return (FlatDistance(position(), before), position());
    }

    // ---- The same attack, enemies of different size ----------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_same_club_swing_throws_a_bat_furthest_a_ghoul_as_far_as_the_swing_and_a_variant_least(bool charged)
    {
        var hold = charged ? FullCharge + 2 : 1;
        var push = Club.KnockbackAt(charged ? 1f : 0f);

        var bat = PushedBy('B', hold).Pushed;
        var ghoul = PushedBy('G', hold).Pushed;
        var variant = PushedBy('V', hold).Pushed;

        Assert.Equal(push * FactorOf('B'), bat, 0.1f);
        Assert.Equal(push * FactorOf('G'), ghoul, 0.05f);
        Assert.Equal(push * FactorOf('V'), variant, 0.05f);
        Assert.True(bat > ghoul + 0.5f, $"The bat ({bat} m) flew hardly further than the ghoul ({ghoul} m).");
        Assert.True(variant < ghoul - 0.5f, $"The variant ({variant} m) went hardly shorter than the ghoul ({ghoul} m).");
    }

    [Fact]
    public void The_ghoul_is_the_middle_measure_and_goes_as_far_as_the_weapon_says()
    {
        Assert.Equal(1f, Balance.Default.Ghoul.KnockbackFactor);
        Assert.True(Balance.Default.Bat.KnockbackFactor > 1f);
        Assert.True(Balance.Default.Variants.Ghoul.KnockbackFactor is > 0f and < 1f);
    }

    [Fact]
    public void An_enemy_with_a_factor_of_zero_stands_firm()
    {
        var firm = Tough() with { Ghoul = Tough().Ghoul with { KnockbackFactor = 0f } };
        var world = WithWeapon("P\nG\n.\n.\n.\n.\n.", firm);
        var ghoul = world.Ghouls[0];

        Run(world, Melee, FullCharge + 2);
        var before = ghoul.Position;
        Run(world, PlayerInput.None, 1);
        Assert.True(ghoul.Health < ghoul.MaxHealth, "The club missed the ghoul - the test would prove nothing.");
        Assert.False(ghoul.Knockback.IsActive);
        Run(world, PlayerInput.None, KnockTicks - 1);

        Assert.True(FlatDistance(ghoul.Position, before) < 0.2f, $"The ghoul moved {FlatDistance(ghoul.Position, before)} m.");
    }

    [Fact]
    public void The_whip_still_pulls_a_bat_to_the_same_place_whatever_its_factor()
    {
        // A pull goes to a set place in front of the swinger (issue #202) - the factor belongs to blows, not to pulls.
        var world = WithWeapon("P\n.\nB\n.\n.", Tough(), WeaponKind.Whip);
        var bat = world.Bats[0];

        Run(world, Melee, 1);
        Run(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Whip.KnockbackTime) + 1);

        Assert.True(bat.Health < Tough().Bat.MaxHealth, "The whip missed the bat - the test would prove nothing.");
        Assert.Equal(Balance.Default.Whip.PullTo, FlatDistance(bat.Position, world.Player.Position), 0.15f);
    }

    [Fact]
    public void A_negative_factor_is_refused()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new Knockback(-0.5f));
        Assert.Equal("factor", thrown.ParamName);
    }

    // ---- The next swing of a row -----------------------------------------------------------------------------------

    /// <summary>
    /// Plays a row as the testers did: a plain swing (one tick held) at an enemy one cell away that is still approaching
    /// (not yet winding up), then the next swing in the first tick the weapon is ready again. The rule of the row holds only
    /// for such an approaching enemy (decision of 2026-12-13, issue #1023): an enemy that already winds up stays standing
    /// after the push and a swing held for longer lets it start the wind-up, both beyond the club's reach. Returns the flat distance (centre to centre) at that second swing, whether it hit, and the
    /// reach of the weapon.
    /// </summary>
    private static (float Distance, bool Hit) SecondSwing(char enemy, WeaponKind weapon)
    {
        var world = WithWeapon("P\n" + (enemy == 'V' ? 'G' : enemy) + "\n.\n.\n.\n.\n.\n.", Tough(enemy == 'V'), weapon);
        var health = () => enemy == 'B' ? world.Bats[0].Health : world.Ghouls[0].Health;
        var maxHealth = health();
        var position = () => enemy == 'B' ? world.Bats[0].Position : world.Ghouls[0].Position;
        var player = world.Player;

        Run(world, Melee, 1);
        Run(world, PlayerInput.None, 1);
        var afterFirst = health();
        Assert.True(afterFirst < maxHealth, $"The first swing of the {weapon} missed the {enemy} - the test would prove nothing.");

        RunTicks(world, PlayerInput.None, 2 * Second, () => player.MeleeCooldown.IsReady);
        Assert.True(player.MeleeCooldown.IsReady);
        var distance = FlatDistance(position(), player.Position);
        Run(world, Melee, 1);
        Run(world, PlayerInput.None, 1);
        return (distance, health() < afterFirst);
    }

    public static TheoryData<WeaponKind, char> HeavyEnemiesAndWeapons()
    {
        var data = new TheoryData<WeaponKind, char>();
        foreach (var weapon in new[] { WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip })
        {
            // Every enemy with a factor that is not above 1: the ghoul and its variant.
            data.Add(weapon, 'G');
            data.Add(weapon, 'V');
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(HeavyEnemiesAndWeapons))]
    public void After_a_plain_swing_an_approaching_heavy_enemy_stands_in_reach_of_the_next_one(WeaponKind weapon, char enemy)
    {
        // Only for an approaching enemy and a swing followed at once (first ready tick): see SecondSwing.
        var (distance, hit) = SecondSwing(enemy, weapon);

        Assert.True(hit, $"The second swing of the {weapon} missed the approaching {enemy}, {distance} m away (centre to centre).");
    }

    [Fact]
    public void A_light_enemy_flies_far_on_purpose_and_is_out_of_reach_of_the_next_swing()
    {
        // The rule, not an oversight: the bat is small and light (factor above 1), so a plain club swing throws it past the
        // reach of the next one. The criterion "in reach of the next swing" holds for approaching ghouls and variants only.
        var ghoul = SecondSwing('G', WeaponKind.Club);
        var bat = SecondSwing('B', WeaponKind.Club);

        // The cause, measured on the real flight and not on the constant: the same plain swing throws the bat further.
        Assert.True(PushedBy('B', 1).Pushed > PushedBy('G', 1).Pushed + 0.5f, "A plain swing does not throw the bat further than the ghoul.");
        Assert.True(bat.Distance > ghoul.Distance + 1f, $"The bat ({bat.Distance} m) did not fly further than the ghoul ({ghoul.Distance} m).");
        Assert.True(bat.Distance > Club.Range + BodySizes.Bat.Radius, $"The bat stands {bat.Distance} m away, within the club's {Club.Range} m.");
        Assert.False(bat.Hit);
    }

    // ---- Walls and the edge of the level ---------------------------------------------------------------------------

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    public void A_wall_stops_the_charged_push_of_every_kind(char enemy)
    {
        // A wall right behind the enemy's cell, at z = 4 m: the enemy stands at z = 3 m, so its body has well under a metre.
        var (pushed, end) = PushedBy(enemy, FullCharge + 2, "\n#");

        Assert.True(pushed > 0.2f, $"The {enemy} was hardly pushed ({pushed} m) - the test would prove nothing.");
        Assert.True(pushed < Club.ChargedKnockback * FactorOf(enemy) - 1f, $"The wall did not stop the push of the {enemy} ({pushed} m).");
        var radius = enemy switch
        {
            'B' => BodySizes.Bat.Radius,
            'V' => BodySizes.Ghoul.Radius * Balance.Default.Variants.Ghoul.BodyFactor,
            _ => BodySizes.Ghoul.Radius,
        };
        Assert.True(end.Z + radius <= (2f * Level.CellSize) + 0.01f, $"The {enemy} went into the wall, to z {end.Z}.");
    }

    [Theory]
    [InlineData('G')]
    [InlineData('V')]
    [InlineData('B')]
    public void A_charged_push_towards_the_edge_of_the_level_keeps_every_kind_inside(char enemy)
    {
        // No wall drawn: the level ends right behind the enemy's cell (z = 4 m), far short of the push.
        var world = WithWeapon("P\n" + (enemy == 'V' ? 'G' : enemy), Tough(enemy == 'V'));
        var level = world.Level;
        Func<Vector3> position = enemy == 'B' ? () => world.Bats[0].Position : () => world.Ghouls[0].Position;
        Run(world, Melee, FullCharge);
        var start = position();
        var furthest = start.Z;

        // Every tick of the push and a second after it: the body never leaves the grid of the level.
        for (var tick = 0; tick < KnockTicks + Second; tick++)
        {
            Run(world, PlayerInput.None, 1);
            var now = position();
            furthest = MathF.Max(furthest, now.Z);
            Assert.InRange(now.X, 0f, level.Width * Level.CellSize);
            Assert.InRange(now.Z, 0f, level.Depth * Level.CellSize);
        }

        Assert.True(furthest - start.Z > 0.2f, $"The {enemy} was hardly pushed - the test would prove nothing.");
        Assert.True(furthest - start.Z < Club.ChargedKnockback * FactorOf(enemy) - 1f, $"The edge did not stop the {enemy}.");
    }
}
