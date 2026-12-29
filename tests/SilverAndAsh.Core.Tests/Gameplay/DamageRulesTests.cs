using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

public class DamageRulesTests
{
    private const int Base = 35;

    [Fact]
    public void Without_rules_a_hit_does_its_base_damage()
    {
        var result = new DamageRules().Calculate(new Hit(Weapon.Pistol, HitZone.Head, Base));

        Assert.Equal(new DamageResult(Base, false), result);
    }

    [Theory]
    [InlineData(3, 0.1f)]
    [InlineData(1, 0.1f)]
    [InlineData(4, 0.05f)]
    public void A_guard_turns_the_damage_down_but_a_hit_that_does_damage_still_does_one_point(int baseDamage, float guard)
    {
        // The unrounded share is below half a point (0.3, 0.1, 0.2): rounding alone would give 0.
        Assert.True(baseDamage * guard < 0.5f);

        var result = DamageRules.Standard().Calculate(new Hit(Weapon.Blade, HitZone.Body, baseDamage, TargetGuard: guard));

        Assert.Equal(new DamageResult(1, false), result);
    }

    [Fact]
    public void A_guard_never_makes_nothing_into_a_point_and_a_closed_guard_lets_nothing_through()
    {
        Assert.Equal(0, DamageRules.Standard().Calculate(new Hit(Weapon.Blade, HitZone.Body, 0, TargetGuard: 0.1f)).Amount);
        Assert.Equal(0, DamageRules.Standard().Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, TargetGuard: 0f)).Amount);
    }

    [Fact]
    public void A_pistol_headshot_does_the_base_crit_damage_and_is_critical()
    {
        var result = DamageRules.Standard().Calculate(new Hit(Weapon.Pistol, HitZone.Head, Base));

        // Issue #1551: 35 x 150 % = 52.5, rounded half up.
        Assert.Equal(new DamageResult(53, true), result);
    }

    [Fact]
    public void A_body_hit_gets_no_zone_bonus_and_a_head_hit_is_critical_whatever_the_weapon()
    {
        var rules = DamageRules.Standard();

        Assert.Equal(new DamageResult(Base, false), rules.Calculate(new Hit(Weapon.Pistol, HitZone.Body, Base)));
        Assert.Equal(new DamageResult(40, false), rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40)));

        // Issue #1551: critical damage belongs to the player, not the weapon. A swing never reports a head in the world
        // (GameWorld.Combat), but a hit on a head is critical whatever made it.
        Assert.Equal(new DamageResult(60, true), rules.Calculate(new Hit(Weapon.Blade, HitZone.Head, 40)));
    }

    [Fact]
    public void A_charged_blade_hits_harder_linearly_up_to_double()
    {
        var rules = DamageRules.Standard();

        Assert.Equal(40, rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, Charge: 0f)).Amount);
        Assert.Equal(60, rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, Charge: 0.5f)).Amount);
        Assert.Equal(80, rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, Charge: 1f)).Amount);
        Assert.False(rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40, Charge: 1f)).IsCritical);
    }

    [Fact]
    public void A_new_rule_plugs_in_without_touching_anything_else()
    {
        // Like a future item "blessed ammunition": +20 % for every pistol hit.
        var rules = DamageRules.Standard();
        var blessedAmmo = new EveryHitWith(Weapon.Pistol, 1.2f);

        rules.Add(blessedAmmo);

        Assert.Equal(new DamageResult(42, false), rules.Calculate(new Hit(Weapon.Pistol, HitZone.Body, Base)));
        Assert.Equal(new DamageResult(63, true), rules.Calculate(new Hit(Weapon.Pistol, HitZone.Head, Base)));   // 35 x 1.5 x 1.2
        Assert.Equal(40, rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 40)).Amount);
    }

    [Fact]
    public void A_removed_rule_no_longer_counts()
    {
        var rules = DamageRules.Standard();
        var blessedAmmo = new EveryHitWith(Weapon.Pistol, 1.2f);
        rules.Add(blessedAmmo);

        Assert.True(rules.Remove(blessedAmmo));

        Assert.Equal(Base, rules.Calculate(new Hit(Weapon.Pistol, HitZone.Body, Base)).Amount);
    }

    [Fact]
    public void Half_points_are_rounded_up()
    {
        var rules = new DamageRules();
        rules.Add(new EveryHitWith(Weapon.Blade, 1.5f));

        // 7 x 1.5 = 10.5 -> 11. (The default "banker's rounding" in .NET would give 10: it rounds .5 to the even number.)
        Assert.Equal(11, rules.Calculate(new Hit(Weapon.Blade, HitZone.Body, 7)).Amount);
    }

    private sealed record EveryHitWith(Weapon Weapon, float Factor) : IDamageRule
    {
        public bool IsCritical => false;

        public float Multiplier(Hit hit) => hit.Weapon == Weapon ? Factor : 1f;
    }
}
