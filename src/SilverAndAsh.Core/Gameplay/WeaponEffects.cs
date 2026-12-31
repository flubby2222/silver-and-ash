using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Weapons with a status effect (issue #505, skills draft section 5): which found weapon carries which effect, and
/// whether a hit sets it off. It belongs to the world, like the loot pool: every weapon lies in a run only once, so its
/// effect is rolled once, when it is first found, and stays with it - also when a player swaps it away and takes it again.
/// <para>
/// A share of found weapons (<see cref="StatusEffectsBalance.WeaponShare"/>, the same for every tier) carries one effect
/// from <see cref="Choosable"/>, all equally likely. The weapons a run starts with never carry one. A hit sets the
/// effect off with the chance of the weapon's tier (<see cref="StatusEffectsBalance.WeaponHitChance"/>).
/// </para>
/// <para>
/// Both rolls have generators of their own, started from the world's seed (online co-op rule 3): finding and hitting
/// shift neither each other nor the loot, the silver or the pellets.
/// </para>
/// </summary>
public sealed class WeaponEffects
{
    /// <summary>The effects a found weapon can carry. A new effect is one more entry here (and in <see cref="Names"/>).</summary>
    public static ReadOnlyCollection<StatusKind> Choosable { get; } = Array.AsReadOnly([StatusKind.Marked, StatusKind.CleansingFlame, StatusKind.GraveChill, StatusKind.Stun, StatusKind.Leech]);

    /// <summary>The name of every effect as the game shows it.</summary>
    private static readonly FrozenDictionary<StatusKind, string> Names = new Dictionary<StatusKind, string>
    {
        [StatusKind.Marked] = "Marked",
        // Short for Cleansing Flame (issue #507, provisional): the full name does not fit the pickup toast's frame and the
        // inventory box behind a weapon's name ("Silver Blade - Cleansing Flame").
        [StatusKind.CleansingFlame] = "Flame",
        // Short for Grave Chill (issue #508, provisional), for the same reason: "Grave Chill" breaks the pickup toast's frame.
        [StatusKind.GraveChill] = "Chill",
        [StatusKind.Stun] = "Stun",
        [StatusKind.Leech] = "Leech",
    }.ToFrozenDictionary();

    /// <summary>
    /// The effects that act on the player who hit, not on the enemy (issue #510): they never sit on an enemy, and the hit
    /// that kills an enemy sets them off too.
    /// </summary>
    private static readonly FrozenSet<StatusKind> OnTheAttacker = new[] { StatusKind.Leech }.ToFrozenSet();

    private readonly StatusEffectsBalance _values;
    private readonly FrozenSet<WeaponKind> _startingWeapons;
    private readonly Random _findRandom;
    private readonly Random _hitRandom;
    private readonly Dictionary<WeaponKind, StatusKind?> _rolled = [];

    /// <summary>
    /// The effects of a run with the values <paramref name="values"/> and generators started from <paramref name="seed"/>.
    /// <paramref name="startingWeapons"/> (the weapons every player starts with) never carry an effect.
    /// </summary>
    public WeaponEffects(int seed, StatusEffectsBalance values, IEnumerable<WeaponKind> startingWeapons)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(startingWeapons);
        _values = values;
        _startingWeapons = startingWeapons.ToFrozenSet();
        _findRandom = SeedStreams.Start(SeedStream.WeaponFinds, seed);
        _hitRandom = SeedStreams.Start(SeedStream.WeaponHits, seed);
    }

    /// <summary>The effect weapon <paramref name="kind"/> carries in this run, or null.</summary>
    public StatusKind? Of(WeaponKind kind) => _rolled.GetValueOrDefault(kind);

    /// <summary>True if weapon <paramref name="kind"/> can carry an effect in this run: every weapon but the starting ones.</summary>
    public bool CanCarry(WeaponKind kind) => !_startingWeapons.Contains(kind);

    /// <summary>
    /// Sets weapon <paramref name="kind"/>'s effect to <paramref name="effect"/> without rolling (the test option
    /// <c>--give rifle:stun</c>, issue #884, see <see cref="GiveOptions"/>). It draws nothing from the generators, so no
    /// other roll moves (a later find of this weapon still uses its two numbers, see <see cref="RollFind"/>), and the weapon keeps it like a rolled one.
    /// </summary>
    /// <exception cref="ArgumentException">If the weapon cannot carry one (<see cref="CanCarry"/>) or the effect is not in <see cref="Choosable"/>.</exception>
    public void Give(WeaponKind kind, StatusKind effect)
    {
        if (!CanCarry(kind))
        {
            throw new ArgumentException($"{Weapons.Info(kind).Name} is a starting weapon and carries no effect.", nameof(kind));
        }

        if (!Choosable.Contains(effect))
        {
            throw new ArgumentException($"{effect} is no effect a weapon can carry.", nameof(effect));
        }

        _rolled[kind] = effect;
    }

    /// <summary>
    /// Rolls whether the just found weapon <paramref name="kind"/> carries an effect, and which - and keeps it. A weapon
    /// already rolled keeps what it had (it is the same weapon again). A starting weapon never gets one.
    /// </summary>
    public StatusKind? RollFind(WeaponKind kind) => RollFind(kind, _findRandom);

    /// <summary>
    /// The same with <paramref name="random"/> instead of the finds' own generator - for a find on top of the level's loot
    /// (Sirius' Relief, issue #438), which must not shift what later finds carry.
    /// </summary>
    internal StatusKind? RollFind(WeaponKind kind, Random random)
    {
        // Both rolls come first and always, so whether a weapon is a starting one - or was found or given before (issue
        // #884: --give club:stun) - never changes how many numbers a find uses.
        var carries = random.NextDouble() < _values.WeaponShare;
        var which = Choosable[random.Next(Choosable.Count)];
        if (_rolled.TryGetValue(kind, out var known))
        {
            return known;
        }

        var effect = carries && !_startingWeapons.Contains(kind) ? which : (StatusKind?)null;
        _rolled[kind] = effect;
        return effect;
    }

    /// <summary>
    /// The chance that one hit (one pellet) of weapon <paramref name="kind"/> sets off its effect, 0 for a weapon
    /// without one. <see cref="RollHit"/> rolls against this very number and the card shows it (issue #1580): whatever
    /// changes the chance one day changes it here.
    /// </summary>
    public float HitChance(WeaponKind kind) =>
        Of(kind) is null ? 0f : _values.WeaponHitChance.Of(Weapons.Info(kind).Tier);

    /// <summary>
    /// The effect that one hit of weapon <paramref name="kind"/> sets off, or null: a weapon without an effect never
    /// rolls; one with an effect rolls once with the chance of its tier. Called once for every hit (issue #887: for
    /// every pellet of a blunderbuss shot that hits).
    /// </summary>
    public StatusKind? RollHit(WeaponKind kind)
    {
        if (Of(kind) is not { } effect)
        {
            return null;
        }

        return _hitRandom.NextDouble() < HitChance(kind) ? effect : null;
    }

    /// <summary>True if <paramref name="kind"/> acts on the player who hit instead of on the enemy (Leech, issue #510).</summary>
    public static bool ActsOnTheAttacker(StatusKind kind) => OnTheAttacker.Contains(kind);

    /// <summary>The name of <paramref name="kind"/> as the game shows it ("Marked").</summary>
    public static string NameOf(StatusKind kind) => Names[kind];

    /// <summary>
    /// <paramref name="name"/> with <paramref name="effect"/> after it ("Club - Marked"), or the name alone. A plain
    /// hyphen, because the pixel font has no dash.
    /// </summary>
    public static string Label(string name, StatusKind? effect) =>
        effect is { } kind ? $"{name} - {NameOf(kind)}" : name;
}
