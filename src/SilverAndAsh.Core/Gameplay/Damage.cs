namespace SilverAndAsh.Core.Gameplay;

/// <summary>The player's weapons, as the damage rules tell them apart.</summary>
public enum Weapon
{
    Blade,
    Pistol,
    Club,
    Rifle,
    Blunderbuss,

    /// <summary>
    /// Not a weapon in hand: the pulses of a Cleansing Flame (issue #507). Its damage counts for the player who set the
    /// flame off; no zone bonus and no charge apply to it.
    /// </summary>
    CleansingFlame,

    /// <summary>The hunter's axe (issue #201).</summary>
    HuntersAxe,

    /// <summary>The whip (issue #202).</summary>
    Whip,

    /// <summary>The stake crossbow (issue #203).</summary>
    StakeCrossbow,

    /// <summary>The throwing knives (issue #204).</summary>
    ThrowingKnives,

    /// <summary>
    /// Not a weapon in hand: the ring of the skill Ash Nova (issue #513). Its damage counts for the player who set it
    /// off; no zone bonus and no charge apply to it.
    /// </summary>
    AshNova,
}

/// <summary>How damage reaches a target (issue #771): a blow or shot, or the pulse of a flame.</summary>
public enum DamageKind
{
    /// <summary>A hit of a weapon: the target reacts to it (hurt sound, flash, flinch).</summary>
    Strike,

    /// <summary>Burning (Cleansing Flame): damage and kill credit as for a strike, but no reaction to each pulse.</summary>
    Burn,
}

/// <summary>Which <see cref="DamageKind"/> the damage of a weapon is - one table entry per weapon that is not a strike.</summary>
public static class DamageKinds
{
    private static readonly HashSet<Weapon> Burning = [Weapon.CleansingFlame];

    /// <summary>The kind of damage <paramref name="weapon"/> does.</summary>
    public static DamageKind Of(Weapon weapon) => Burning.Contains(weapon) ? DamageKind.Burn : DamageKind.Strike;
}

/// <summary>Where a body was hit.</summary>
public enum HitZone
{
    Body,
    Head,

    /// <summary>A boss's head - its own weak spot (Gorm). Critical like any head.</summary>
    BossHead,

    /// <summary>The open wound on the back of the crypt warden (issue #1802). Critical like any head.</summary>
    Wound,
}

/// <summary>
/// Everything about one hit that decides its damage: which weapon, which zone, its base damage, - for a charged
/// blade - how far it was charged (0 = not at all, 1 = fully), and how often the attacker chose
/// <see cref="Boon.Damage"/>. <paramref name="TargetStatus"/>: the status effects the target carries (issue #504; none
/// for a target that cannot carry any, like a training dummy). <paramref name="CritDamage"/>: the critical damage of the
/// attacking player as a factor (<see cref="Player.CritDamage"/>, issue #1551; 1.5 = 150 %) - without it the base value
/// of the balancing file. <paramref name="DistanceFactor"/>: what the distance to the target makes of a melee blow
/// (<see cref="MeleeStrike.DistanceFactor"/>, issue #1044; 1 = nothing). <paramref name="ComboDamage"/>: what the combo
/// of the attacking player puts on top (issue #1797; 0.1 = 10 % more, 0 = nothing).
/// </summary>
public sealed record Hit(
    Weapon Weapon, HitZone Zone, int BaseDamage, float Charge = 0f, int DamageBoons = 0, StatusEffects? TargetStatus = null,
    float? CritDamage = null, float TargetGuard = 1f, float DistanceFactor = 1f, float ComboDamage = 0f);

/// <summary>The damage a hit really does, and whether it counts as a critical hit (shown differently).</summary>
public readonly record struct DamageResult(int Amount, bool IsCritical);

/// <summary>
/// One rule that changes the damage of a hit, as a multiplier (1 = no change, 3 = triple damage).
/// Weapons know nothing about these rules - new effects (items, rage, ...) only add a rule.
/// </summary>
public interface IDamageRule
{
    /// <summary>True if this rule makes a hit critical when it raises the damage (<see cref="CritBonus"/>).</summary>
    bool IsCritical { get; }

    /// <summary>The multiplier for <paramref name="hit"/>; 1 if the rule does not apply.</summary>
    float Multiplier(Hit hit);
}

/// <summary>
/// A critical bonus for hitting a certain zone with a certain weapon. No rule of a normal game (a head hit is
/// <see cref="CritBonus"/>); a photo scene and tests add it to force a critical hit.
/// </summary>
public sealed record ZoneBonus(Weapon Weapon, HitZone Zone, float Factor) : IDamageRule
{
    public bool IsCritical => true;

    public float Multiplier(Hit hit) => hit.Weapon == Weapon && hit.Zone == Zone ? Factor : 1f;
}

/// <summary>
/// Marked (issue #504): a marked target takes <paramref name="Bonus"/> more damage from every hit (0.25 = 25 %),
/// whatever the weapon and the zone. Not critical by itself.
/// </summary>
public sealed record MarkedBonus(float Bonus) : IDamageRule
{
    public bool IsCritical => false;

    public float Multiplier(Hit hit) => hit.TargetStatus?.Has(StatusKind.Marked) == true ? 1f + Bonus : 1f;
}

/// <summary>
/// A target that is guarded from the direction of the hit (the crypt warden from the front, issue #335): the world puts
/// the share of the damage that gets through in <see cref="Hit.TargetGuard"/>; this rule applies it. Not critical.
/// </summary>
public sealed record GuardBonus : IDamageRule
{
    public bool IsCritical => false;

    public float Multiplier(Hit hit) => hit.TargetGuard;
}

/// <summary>
/// Damage by distance (issue #1044): the whip does less up close and more at the end of its reach. The world puts the
/// share for the distance in <see cref="Hit.DistanceFactor"/>; this rule applies it. Not critical.
/// </summary>
public sealed record DistanceBonus : IDamageRule
{
    public bool IsCritical => false;

    public float Multiplier(Hit hit) => hit.DistanceFactor;
}

/// <summary>
/// Critical damage (issue #1551): a hit on a head - a boss's head too - does the critical damage of the attacking player
/// (<see cref="Hit.CritDamage"/>; <paramref name="BaseValue"/> if the hit names none), whatever the weapon. Only a head
/// hit is critical; boons and items do not make a hit critical by themselves, they raise the value it multiplies with.
/// </summary>
public sealed record CritBonus(float BaseValue) : IDamageRule
{
    public bool IsCritical => true;

    public float Multiplier(Hit hit) => hit.Zone is HitZone.Head or HitZone.BossHead or HitZone.Wound ? hit.CritDamage ?? BaseValue : 1f;
}

/// <summary>
/// The combo of both hands, in the variant that raises damage (issue #1797): the world puts the share of the running tier
/// in <see cref="Hit.ComboDamage"/>; this rule applies it. Not critical, so it multiplies with a critical hit.
/// </summary>
public sealed record ComboDamageBonus : IDamageRule
{
    public bool IsCritical => false;

    public float Multiplier(Hit hit) => 1f + hit.ComboDamage;
}

/// <summary>
/// The list of damage rules that apply in a game. Part of the game state (not static), so every game - and later every
/// player - can have its own rules.
///
/// <para>The order of a calculation - written here and nowhere else (issue #1551). One call is one hit on one target:
/// every swing, bullet, pellet, stake, knife and flame pulse is calculated on its own, also several in the same tick.</para>
/// <list type="number">
/// <item>Base damage of the weapon (of a flame pulse).</item>
/// <item>Times the charge of a melee blow.</item>
/// <item>Times what its distance makes of a melee blow.</item>
/// <item>Times 1 + all chosen Damage boons (added up first, not compounded).</item>
/// <item>Times 1 + the damage share of the combo (0 where the combo is switched to experience).</item>
/// <item>Times 1 + the Marked bonus on a marked target.</item>
/// <item>Times the critical damage of the attacker on a head hit: base value + all Crit boons + Hunter's Eye, added up
/// into one factor (<see cref="Player.CritDamage"/>) - applied once.</item>
/// <item>Times what a guarded target lets through.</item>
/// <item>Rounded once, at the end; a hit that does damage at all does at least 1.</item>
/// </list>
/// <para>All steps are multiplications, so their order does not change the result; rounding only once does.</para>
/// </summary>
public sealed class DamageRules
{
    private readonly List<IDamageRule> _rules = [];

    /// <summary>
    /// The rules of a normal game: a charged blade does up to double damage, every chosen Damage boon a bit more, a marked
    /// target a bit more, a head hit the attacker's critical damage - with the values from <paramref name="balance"/> (the
    /// standard values if none is given).
    /// </summary>
    public static DamageRules Standard(Balance? balance = null)
    {
        balance ??= Balance.Default;
        var rules = new DamageRules();
        rules.Add(new ChargeBonus(balance.Blade.ChargeMaxMultiplier));
        rules.Add(new ChargeBonus(balance.Club.ChargeMaxMultiplier, Weapon.Club));
        rules.Add(new ChargeBonus(balance.HuntersAxe.ChargeMaxMultiplier, Weapon.HuntersAxe));
        rules.Add(new ChargeBonus(balance.Whip.ChargeMaxMultiplier, Weapon.Whip));
        rules.Add(new DistanceBonus());
        rules.Add(new DamageBoonBonus(balance.Boons.Damage));
        rules.Add(new ComboDamageBonus());
        rules.Add(new MarkedBonus(balance.StatusEffects.Marked.Bonus));
        rules.Add(new CritBonus(balance.Player.CritDamage));
        rules.Add(new GuardBonus());
        return rules;
    }

    /// <summary>Adds a rule (e.g. when an item is picked up).</summary>
    public void Add(IDamageRule rule) => _rules.Add(rule);

    /// <summary>Removes a rule again (e.g. when an item's effect ends). Returns false if it was not there.</summary>
    public bool Remove(IDamageRule rule) => _rules.Remove(rule);

    /// <summary>The damage <paramref name="hit"/> really does.</summary>
    public DamageResult Calculate(Hit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        var multiplier = 1f;
        var critical = false;
        foreach (var rule in _rules)
        {
            var factor = rule.Multiplier(hit);
            multiplier *= factor;
            critical |= rule.IsCritical && factor > 1f;
        }

        // Half points round up (10.5 -> 11). .NET's default would round them to the even number (10).
        var amount = (int)MathF.Round(hit.BaseDamage * multiplier, MidpointRounding.AwayFromZero);

        // A guard turns the damage down, never to nothing: a hit that does damage at all still does one point.
        if (amount < 1 && hit.BaseDamage > 0 && multiplier > 0f)
        {
            amount = 1;
        }

        return new DamageResult(amount, critical);
    }
}
