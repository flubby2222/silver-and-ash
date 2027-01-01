using System.Collections.Immutable;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The combo of one player (issue #1593): every hit on an enemy with the other hand - melee after ranged or ranged after
/// melee - counts one up, across all enemies. The more hits, the higher the bonus: more damage with each hit
/// (<see cref="DamageBonus"/>, issue #1797), from the hit that reaches a tier on - or, switched over in the balancing
/// file, more experience for each kill instead (<see cref="Bonus"/>). The same hand twice ends it at once, and that hit is
/// the first of the next combo; so does the time running out. Misses and hits the player takes change nothing.
/// With the Red Thread (issue #1830) the same hand twice costs one tier instead, from the second tier on
/// (<see cref="ItemEffects.ComboHitsKept"/>).
/// <para>
/// The time to the next hit is set by every hit that counts: the cooldowns of both weapons in the hands plus
/// <see cref="ComboBalance.ExtraTime"/>, plus what a reload under way still needs. A reload that starts later adds its
/// length - once per counted hit, and not for good if it is broken off. Charging a blow holds the time until the blow is
/// full (or stalls for want of stamina) - once per counted hit as well. While Gorm roars and everything bounces off him the
/// time stands for every player (issue #1618).
/// </para>
/// Counted in ticks. It belongs to its <see cref="Player"/>, so every player has one of their own (decision record 0003).
/// </summary>
public sealed class HandCombo
{
    // Which hand each weapon of the damage rules belongs to. Passive damage (the Cleansing Flame) comes from neither.
    private static readonly ImmutableDictionary<Weapon, WeaponHand> Hands =
        Enum.GetValues<WeaponKind>().ToImmutableDictionary(Weapons.ForDamage, kind => Weapons.Info(kind).Hand);

    private readonly Player _player;
    private readonly ComboBalance _values;
    private readonly int _extraTicks;

    private WeaponHand _lastHand;

    // Since the latest counted hit: whether a reload has already given its time, how much of the time is that of a
    // reload still running, whether a charge has already held the time, and whether one holds it right now.
    private bool _reloadGiven;
    private int _runningReloadTicks;
    private bool _chargeUsed;
    private bool _heldByCharge;

    // Gorm roars, and nothing gets through to him (issue #1618).
    private bool _heldByRoar;

    internal HandCombo(Player player, ComboBalance values)
    {
        _player = player;
        _values = values;
        _extraTicks = SimulationClock.SecondsToTicks(values.ExtraTime);
    }

    /// <summary>How many hits it has so far; 0 = no combo runs.</summary>
    public int Hits { get; private set; }

    /// <summary>The tier the hits have reached (<see cref="ComboRules.Tier"/>): 0 = none yet, 3 = the highest.</summary>
    public int Tier => ComboRules.Tier(Hits, _values);

    /// <summary>The share of experience every kill gives on top at this tier (0.25 = +25 %); 0 while the combo gives damage.</summary>
    public float Bonus => ComboRules.Bonus(Tier, _values);

    /// <summary>The share of damage a hit does on top at this tier (0.1 = +10 %); 0 while the combo gives experience.</summary>
    public float DamageBonus => ComboRules.Damage(Tier, _values);

    /// <summary>The hand whose hit would count next, or null while no combo runs.</summary>
    public WeaponHand? NextHand => Hits == 0 ? null : Other(_lastHand);

    /// <summary>Ticks left for the next hit: at 0 the combo is over.</summary>
    public int TicksLeft { get; private set; }

    /// <summary>
    /// The whole time <see cref="TicksLeft"/> runs down from. It depends on the weapons in the hands, and grows and
    /// shrinks with the time of a reload.
    /// </summary>
    public int FullTicks { get; private set; }

    /// <summary>True while something holds the time: a blow being charged, or Gorm roaring (<see cref="HoldTime"/>).</summary>
    public bool IsTimeStanding => Hits > 0 && (_heldByCharge || _heldByRoar);

    /// <summary>The hand <paramref name="weapon"/> strikes with, or null for passive damage, which is no hit at all.</summary>
    internal static WeaponHand? HandOf(Weapon weapon) => Hands.TryGetValue(weapon, out var hand) ? hand : null;

    /// <summary>
    /// The share of damage a hit with <paramref name="hand"/> does on top (issue #1797): that of the tier the combo stands
    /// at once this hit has counted, so the hit that reaches a tier has its bonus already.
    /// </summary>
    internal float DamageOfHit(WeaponHand hand) =>
        ComboRules.Damage(ComboRules.Tier(Repeats(hand) ? HitsKept() ?? 1 : Hits + 1, _values), _values);

    /// <summary>
    /// One attack with <paramref name="hand"/> hit an enemy: it counts up, or ends the combo and starts the next one - or,
    /// with the Red Thread, falls a tier and goes on. Either way the time is set anew, with what a reload under way still
    /// needs.
    /// </summary>
    internal void Count(WeaponHand hand, ICollection<GameEvent> events)
    {
        var kept = Repeats(hand) ? HitsKept() : null;
        if (Repeats(hand) && kept is null)
        {
            End(ComboEnd.SameHand, events);
        }

        var tierBefore = Tier;
        Hits = kept ?? Hits + 1;
        _lastHand = hand;
        _runningReloadTicks = _player.Ranged.Magazine.ReloadTicksLeft;
        _reloadGiven = _runningReloadTicks > 0;
        FullTicks = _player.MeleeCooldown.DurationTicks + _player.Ranged.Cooldown.DurationTicks + _extraTicks + _runningReloadTicks;
        TicksLeft = FullTicks;
        _chargeUsed = false;
        _heldByCharge = IsCharging && !_heldByRoar;

        events.Add(new ComboCounted(_player.Id, Hits, Other(hand)));
        if (Tier > tierBefore)
        {
            events.Add(new ComboTierReached(_player.Id, Tier, Bonus, DamageBonus));
        }
        else if (kept is not null)
        {
            events.Add(new ComboTierLost(_player.Id, Tier, Bonus, DamageBonus));
        }
    }

    /// <summary>
    /// One tick of the player is over, with <paramref name="happened"/> in it: the time runs on, unless a charge holds it,
    /// and then follows the reload. What comes of it goes into <paramref name="events"/>.
    /// </summary>
    internal void Tick(IReadOnlyList<GameEvent> happened, ICollection<GameEvent> events)
    {
        if (_player.IsDead)
        {
            End(ComboEnd.Died, events);
        }

        if (Hits == 0)
        {
            return;
        }

        RunOn(events);
        Follow(happened, events);
    }

    // What happened to the reload, without a tick of its own: also for what the world does to the player's weapons after
    // their tick - a swap off the floor breaks a reload off then (issue #1576).
    internal void Follow(IEnumerable<GameEvent> happened, ICollection<GameEvent> events)
    {
        foreach (var gameEvent in happened)
        {
            FollowReload(gameEvent, events);
        }
    }

    /// <summary>
    /// The world tells every player before their tick whether Gorm roars and nothing gets through to him (issue #1618):
    /// then the time stands and the combo stays as it is, whatever happens to the reload. A reload that began in the roar
    /// and still runs after it gives what is left of it.
    /// </summary>
    internal void HoldTime(bool roaring)
    {
        var roarIsOver = _heldByRoar && !roaring;
        _heldByRoar = roaring;
        if (roarIsOver && _player.Ranged.Magazine.IsReloading)
        {
            GiveReload();
        }
    }

    // One tick less - but for the roar, and for a charge, which holds the time once per counted hit until it is full or
    // stalls. A charge that begins and ends within the roar holds nothing, so it is not used up.
    private void RunOn(ICollection<GameEvent> events)
    {
        if (IsCharging && !_chargeUsed && !_heldByRoar)
        {
            _heldByCharge = true;
            return;
        }

        if (_heldByCharge && !IsCharging)
        {
            _chargeUsed = true;
            _heldByCharge = false;
        }

        if (!_heldByRoar)
        {
            RunDown(1, events);
        }
    }

    // The time of a reload under way comes on top, once per counted hit.
    private void GiveReload()
    {
        if (Hits == 0 || _reloadGiven)
        {
            return;
        }

        _reloadGiven = true;
        _runningReloadTicks = _player.Ranged.Magazine.ReloadTicksLeft;
        FullTicks += _runningReloadTicks;
        TicksLeft += _runningReloadTicks;
    }

    private void FollowReload(GameEvent gameEvent, ICollection<GameEvent> events)
    {
        switch (gameEvent)
        {
            case ReloadStarted when !_heldByRoar:
                GiveReload();
                break;
            case ReloadCancelled when _heldByRoar:
                _runningReloadTicks = 0;   // what it gave stays, too (issue #1618)
                break;
            case ReloadFinished:
                _runningReloadTicks = 0;   // its time stays
                break;
            case ReloadCancelled:
                // The time it gave is gone, all of it: starting and breaking off a reload gains nothing.
                var lost = _runningReloadTicks;
                _runningReloadTicks = 0;
                FullTicks -= lost;
                RunDown(lost, events);
                break;
        }
    }

    // Ends the combo that runs, if one does.
    private void End(ComboEnd reason, ICollection<GameEvent> events)
    {
        if (Hits == 0)
        {
            return;
        }

        events.Add(new ComboEnded(_player.Id, Hits, reason));
        Hits = 0;
        TicksLeft = 0;
        FullTicks = 0;
        _runningReloadTicks = 0;
        _heldByCharge = false;
    }

    // A hit with this hand would be the second in a row with it.
    private bool Repeats(WeaponHand hand) => Hits > 0 && hand == _lastHand;

    // What a second hit with the same hand leaves of the combo, or null: then it ends.
    private int? HitsKept() => ItemEffects.ComboHitsKept(_player.Items, Tier, _values);

    // A blow is being charged further right now: not full yet, and the stamina still pays.
    private bool IsCharging => _player.MeleeCharge.IsPaying;

    private void RunDown(int ticks, ICollection<GameEvent> events)
    {
        TicksLeft -= ticks;
        if (Hits > 0 && TicksLeft <= 0)
        {
            End(ComboEnd.TimeUp, events);
        }
    }

    private static WeaponHand Other(WeaponHand hand) => hand == WeaponHand.Melee ? WeaponHand.Ranged : WeaponHand.Melee;
}

/// <summary>Why a combo ended (issue #1593).</summary>
public enum ComboEnd
{
    /// <summary>A second hit with the same hand. That hit is the first of the next combo.</summary>
    SameHand,

    /// <summary>No hit with the other hand came in time.</summary>
    TimeUp,

    /// <summary>The player died.</summary>
    Died,
}

/// <summary>The tiers of a combo (issue #1593): from how many hits on it gives how much - experience or damage.</summary>
public static class ComboRules
{
    /// <summary>The tier <paramref name="hits"/> hits reach: 0 below the first one, 3 at most.</summary>
    public static int Tier(int hits, ComboBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return hits >= values.ThirdTierHits ? 3
            : hits >= values.SecondTierHits ? 2
            : hits >= values.FirstTierHits ? 1
            : 0;
    }

    /// <summary>
    /// The share of experience on top at <paramref name="tier"/> (0.25 = +25 %; 0 below the first tier, and always 0 where
    /// the combo gives damage instead).
    /// </summary>
    public static float Bonus(int tier, ComboBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.BonusIsDamage
            ? 0f
            : OfTier(tier, values.FirstTierBonus, values.SecondTierBonus, values.ThirdTierBonus);
    }

    /// <summary>
    /// The share of damage on top at <paramref name="tier"/> (0.1 = +10 %; 0 below the first tier, and always 0 where the
    /// combo gives experience).
    /// </summary>
    public static float Damage(int tier, ComboBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.BonusIsDamage
            ? OfTier(tier, values.FirstTierDamage, values.SecondTierDamage, values.ThirdTierDamage)
            : 0f;
    }

    private static float OfTier(int tier, float first, float second, float third) => tier switch
    {
        <= 0 => 0f,
        1 => first,
        2 => second,
        _ => third,
    };
}
