using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Combat in this world: the enemies and targets, melee blows and what they set off (weapon effects, knockback, pulling
/// in, shattered bolts), cracked walls that crumble and fall, damage and the status effects on enemies. Moved out of
/// GameWorld.cs and GameWorld.Loot.cs unchanged (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    public IReadOnlyList<TrainingDummy> Dummies => _dummies;

    /// <summary>The ghouls, dead ones included (until the end of the level).</summary>
    public IReadOnlyList<Ghoul> Ghouls => _ghouls;

    /// <summary>The bats, dead ones included (until the end of the level).</summary>
    public IReadOnlyList<Bat> Bats => _bats;

    /// <summary>The crypt wardens of the level (issue #335): only in the rooms just before Gorm.</summary>
    public IReadOnlyList<CryptWarden> CryptWardens => _wardens;

    /// <summary>Everything the weapons can hit: dummies and ghouls.</summary>
    public IEnumerable<ITarget> Targets => _dummies.Cast<ITarget>().Concat(Enemies);

    // Every enemy of every kind, once (issue #572): a new kind of enemy goes here, and with it into the rooms and out of
    // doorways that shut.
    internal IEnumerable<IEnemy> Enemies => _ghouls.Cast<IEnemy>().Concat(_bats).Concat(_wardens).Concat(_gorm is null ? [] : [_gorm]).Concat(_skeletons);

    /// <summary>
    /// A swing of <paramref name="attacker"/> hits every target in the weapon's cone (see <see cref="MeleeStrike"/>).
    /// A heavy weapon (the club) also knocks living enemies back - further when charged; the whip pulls them in
    /// (<see cref="PullIn"/>); a counter hurls them back with any weapon (<see cref="Counter"/>), and no other push moves the
    /// crypt warden and the crossbow skeleton (<see cref="IEnemy.OnlyCountersMoveIt"/>); Gorm stands firm.
    /// </summary>
    private void StrikeWithMelee(MeleeSwung swing, Player attacker)
    {
        var values = Balance.Melee(swing.Weapon);
        BreakWalls(swing, attacker, values);
        ShatterBolts(swing, attacker, values);

        var struck = new StruckTargets();
        var kills = new AttackKills();
        var staggering = new List<(IEnemy Enemy, bool Countered)>();
        var struckTogether = new HashSet<int>(); // complete once the loop is through, long before anything has flown
        foreach (var target in Targets.Where(target => target.IsHittable).ToList())
        {
            if (MeleeStrike.Hits(Level, swing.Origin, swing.Direction, target.Body, values))
            {
                if (target.Deflects)
                {
                    DeflectBlow(target, attacker, swing.Weapon, swing.Origin);
                    continue;
                }

                struckTogether.Add(target.Id);

                // A melee weapon hits the whole body at once - it has no headshot, only a weak spot of its own (BlowOn).
                // Whether it comes in time is asked before the damage: a blow that kills counters as well.
                var inTime = Counters(target, swing.Charge);
                var staggers = false;
                var counters = false;
                if (Damage(target, BlowOn(target, swing, values), attacker, kills, out var dealt, inTime))
                {
                    var (point, direction) = ContactOf(target.Body, swing.Origin);
                    SayGuarded(target, attacker, swing.Weapon, point, direction);
                    struck.Add(target, dealt);
                    staggers = Staggers(target, attacker.StaggerChance(swing.Charge));
                    counters = inTime;
                }

                if (counters)
                {
                    Counter((IEnemy)target, attacker, swing, struckTogether);
                }
                else if (!AwaitsItsCounter(target))
                {
                    PushOrPull(target, attacker, swing, struckTogether);
                }

                if (staggers || counters)
                {
                    staggering.Add(((IEnemy)target, counters));
                }
            }
        }

        StartStaggers(staggering, swing, attacker);
        SetOffWeaponEffect(struck, swing.Weapon, attacker);
        ReportKillBonus(kills, attacker);

        // After the targets: a prop still guards what stands behind it from the very blow that breaks it.
        StrikePropsWithMelee(swing, attacker);
    }

    // What a melee blow is worth on this target: the whip's damage also hangs on how far away it stands (issue #1044),
    // measured from where this swing came from, so for every player and every target on its own.
    private static Hit BlowOn(ITarget target, MeleeSwung swing, MeleeBalance values) =>
        new(Weapons.ForDamage(swing.Weapon), target.ZoneOfBlow(swing.Origin, swing.Direction), values.Damage, swing.Charge)
        {
            DistanceFactor = MeleeStrike.DistanceFactor(swing.Origin, target.Body, values),
        };

    /// <summary>
    /// Issue #1086: the more a melee blow is charged, the likelier it staggers each enemy it hit - the chance is the charge
    /// itself (none uncharged, always at full charge), plus the attacker's boons (<see cref="Player.StaggerChance"/>). Every
    /// living enemy struck takes exactly one roll, whether or not it can stagger right now, so what the next one gets hangs
    /// only on the hits. Shots and throws never come here. No charge staggers a kind whose row says so (issue #1036).
    /// </summary>
    private bool Staggers(ITarget target, float chance) =>
        target is IEnemy { IsDead: false } enemy && _staggerRandom.NextDouble() < chance && !enemy.Stagger.IsImmune
        && Resistances.Of(enemy, Balance.Resistances).Stagger > 0f;

    /// <summary>
    /// What makes a melee blow a counter (issue #1087), all of it: it lands while the enemy's <see cref="CounterWindow"/> is
    /// open and is charged far enough. No chance and no time of grace - whoever strikes in the right moment always counters.
    /// </summary>
    private bool Counters(ITarget target, float charge) =>
        target is IEnemy { IsDead: false, CounterWindow.IsOpen: true } && charge >= Balance.Counter.MinCharge;

    // After every hit of the swing: the staggers begin, each after the push or pull that moves its enemy (Stagger.TryStart).
    // Whoever the counter killed does not stagger, it is only told.
    private void StartStaggers(IEnumerable<(IEnemy Enemy, bool Countered)> staggering, MeleeSwung swing, Player attacker)
    {
        foreach (var (enemy, countered) in staggering)
        {
            if (!enemy.IsDead)
            {
                StartStagger(enemy, countered, swing, attacker);
            }

            if (countered)
            {
                _events.Add(new EnemyCountered(enemy.Id, attacker.Id, swing.Weapon) { Place = enemy.Body.Position });
            }
        }
    }

    private void StartStagger(IEnemy enemy, bool countered, MeleeSwung swing, Player attacker)
    {
        var (values, slide) = (Balance.Stagger.Of(WeightClasses.Of(enemy)), SlideTicks(enemy, swing.Weapon));
        if (countered)
        {
            enemy.Stagger.Start(values, slide, enemy.Body.Position - attacker.Position);
        }
        else
        {
            // Its share of the time (issue #1036); a counter above is not in the table of resistances.
            var share = Resistances.Of(enemy, Balance.Resistances).Stagger;
            enemy.Stagger.TryStart(values with { Seconds = values.Seconds * share }, slide, enemy.Body.Position - attacker.Position);
        }

        _events.Add(new EnemyStaggered(enemy.Id, attacker.Id, swing.Weapon) { Place = enemy.Body.Position });
    }

    /// <summary>
    /// A hit of <paramref name="weapon"/> on an enemy counted (issue #1593): the first one of an attack - a swing, a
    /// throw, a shot with all its pellets - counts for the combo of <paramref name="attacker"/>, and the whole attack
    /// then gives the bonus of the tier it reached. Passive damage counts for nothing; it gives the bonus of the tier
    /// that runs right now. The dead have no combo.
    /// </summary>
    private void CountForCombo(WeaponHand? hand, Player attacker, AttackKills kills)
    {
        if (attacker.IsDead || kills.HasComboBonus)
        {
            return;
        }

        if (hand is { } struckWith)
        {
            attacker.Combo.Count(struckWith, _events);
        }

        kills.SetComboBonus(attacker.Combo.Bonus, attacker.Combo.DamageBonus);
    }

    // What the combo puts on the damage of this hit (issue #1797). The damage is dealt before the attack counts
    // (CountForCombo), so it is asked what the combo will stand at then: the hit that reaches a tier has its bonus. All
    // later hits of the attack do the same. Nothing for passive damage, and nothing on what is no enemy (a dummy).
    private static float ComboDamageFor(WeaponHand? hand, ITarget target, Player attacker, AttackKills kills)
    {
        if (hand is not { } strikes || target is not IEnemy || attacker.IsDead)
        {
            return 0f;
        }

        return kills.HasComboBonus ? kills.ComboDamage : attacker.Combo.DamageOfHit(strikes);
    }

    // Told once after the attack has struck, so a swing through three enemies says "three", not "two, three" (issue
    // #1015) - and only the bonus that counted: the combo's if it is the higher one, else the multi-kill's (issue #1593).
    private void ReportKillBonus(AttackKills kills, Player attacker)
    {
        if (!kills.TakeNews(out var count) || attacker.IsDead)
        {
            return;
        }

        var multiKill = MultiKillRules.Bonus(count, Balance.Experience);
        if (kills.ComboBonus > multiKill)
        {
            _events.Add(new ComboKill(attacker.Id, count, kills.ComboBonus));
        }
        else if (count >= 2)
        {
            _events.Add(new MultiKill(attacker.Id, count, multiKill));
        }
    }

    /// <summary>
    /// Parry Shield (issue #196): a swing of <paramref name="attacker"/>, who carries the item, shatters every blood bolt
    /// in its weapon's cone - as it would hit a body there (<see cref="MeleeStrike"/>; the ball counts as a body as tall
    /// and wide as itself). A shattered bolt does no more damage; it is gone at the end of this tick's
    /// <see cref="MoveProjectiles"/>. Without the item a swing passes through bolts as before.
    /// </summary>
    private void ShatterBolts(MeleeSwung swing, Player attacker, MeleeBalance values)
    {
        if (!ItemEffects.ShattersBolts(attacker.Items))
        {
            return;
        }

        foreach (var bolt in _projectiles.Where(bolt => !bolt.IsGone))
        {
            var ball = new CylinderBody(bolt.Position - new Vector3(0f, bolt.Radius, 0f), bolt.Radius, 2f * bolt.Radius);
            if (MeleeStrike.Hits(Level, swing.Origin, swing.Direction, ball, values))
            {
                bolt.IsGone = true;
                _events.Add(new ProjectileParried(bolt.Id, attacker.Id, bolt.Position));
            }
        }
    }

    /// <summary>
    /// After a whole swing or shot of <paramref name="weapon"/>: every enemy in <paramref name="struck"/> that still
    /// lives may catch the weapon's status effect (issue #505), with <paramref name="attacker"/> as its source. Every
    /// hit rolls for itself (issue #887): when n pellets of one blunderbuss shot hit an enemy, n rolls are made, and the
    /// effect takes hold if one of them succeeds. Coming after the hits, the effect never raises the damage of the hit
    /// that set it off; it counts from the next hit on, in this tick or a later one. An effect that acts on the attacker
    /// (Leech, issue #510) rolls for a killed enemy too - the killing hit dealt damage like any other - and heals once
    /// for every roll that succeeds, by the damage of that hit alone.
    /// </summary>
    private void SetOffWeaponEffect(StruckTargets struck, WeaponKind weapon, Player attacker)
    {
        var onTheAttacker = WeaponEffects.Of(weapon) is { } carried && WeaponEffects.ActsOnTheAttacker(carried);
        foreach (var enemy in struck.Targets.OfType<IEnemy>().Where(enemy => onTheAttacker || !enemy.IsDead))
        {
            SetOffForEachHit(struck.HitsOn(enemy), weapon, enemy, attacker);
        }
    }

    /// <summary>
    /// One roll for every hit on <paramref name="enemy"/> (<paramref name="damages"/>, the damage of each): all of them
    /// are rolled, so the number of draws depends on the hits only. An effect on the enemy is put on once, however many
    /// rolls succeed; Leech heals for each success.
    /// </summary>
    private void SetOffForEachHit(IReadOnlyList<int> damages, WeaponKind weapon, IEnemy enemy, Player attacker)
    {
        var put = false;
        foreach (var damage in damages)
        {
            if (WeaponEffects.RollHit(weapon) is not { } effect)
            {
                continue;
            }

            if (!WeaponEffects.ActsOnTheAttacker(effect))
            {
                if (put)
                {
                    continue;
                }

                put = true;
            }

            SetOff(effect, enemy, attacker, damage);
        }
    }

    /// <summary>
    /// A weapon's effect of <paramref name="kind"/> takes hold on a hit of <paramref name="attacker"/> on
    /// <paramref name="enemy"/> that dealt <paramref name="damage"/>: Leech heals the attacker (issue #510), every other
    /// effect goes on the enemy. Both only if the enemy's row lets them (issue #1036).
    /// </summary>
    private void SetOff(StatusKind kind, IEnemy enemy, Player attacker, int damage)
    {
        if (WeaponEffects.ActsOnTheAttacker(kind))
        {
            if (Resistances.To(enemy, kind, Balance.Resistances).Acts)
            {
                attacker.HealByLeech(damage, Balance.StatusEffects.Leech, _events);
            }

            return;
        }

        ApplyStatus(enemy, kind, attacker);
    }

    // A blow that is no counter: what the weapon does by itself.
    private void PushOrPull(ITarget target, Player attacker, MeleeSwung swing, IReadOnlySet<int> struckTogether)
    {
        var values = Balance.Melee(swing.Weapon);
        if (target is IEnemy { OnlyCountersMoveIt: false })
        {
            KnockBack(target, attacker, values.KnockbackAt(swing.Charge), values.KnockbackTime, struckTogether);
        }

        if (target is IEnemy { CanBePulled: true })
        {
            PullIn(target, attacker, values, swing.Weapon);
        }
    }

    // How far: the push in metres times the enemy's own factor (issue #1023), at most the share of its weight class (#1087).
    // A push that began hurls it: from now on it takes damage where it hits (issue #1035). Open to the tests: only one player
    // swings in this world today, and a hurl by another one must count for them (online co-op).
    internal void KnockBack(ITarget target, Player attacker, float push, float seconds, IReadOnlySet<int>? struckTogether = null)
    {
        if (target is IEnemy { IsDead: false, Knockback: { } knockback } enemy
            && knockback.Blow(target.Body.Position - attacker.Position, push, seconds, Balance.Weight.KnockbackMax(WeightClasses.Of(enemy))))
        {
            knockback.Hurl = new Hurl(attacker, struckTogether ?? new HashSet<int>());
        }
    }

    /// <summary>
    /// A weapon that pulls (the whip, issue #202: <see cref="MeleeBalance.PullTo"/> above 0) drags a living ghoul, bat or crossbow skeleton
    /// in towards <paramref name="attacker"/>, over <see cref="MeleeBalance.KnockbackTime"/> - charged or not. Gorm
    /// and the crypt warden (<see cref="IEnemy.CanBePulled"/>) stand firm. How far: see <see cref="PullPath"/> (a ghoul stops at the edge of a pit, a bat keeps its height).
    /// </summary>
    private void PullIn(ITarget target, Player attacker, MeleeBalance values, WeaponKind weapon)
    {
        if (values.PullTo <= 0f)
        {
            return;
        }

        if (target is not IEnemy { IsDead: false, Knockback: { } knockback } enemy)
        {
            return;
        }

        var body = target.Body;
        var distance = PullPath.Distance(Level, body, enemy.StepHeight, enemy.WalksOnTheFloor, attacker.Position, values.PullTo);
        if (distance <= 0f)
        {
            return;
        }

        knockback.Start(attacker.Position - body.Position, distance, values.KnockbackTime);
        _events.Add(new MeleePulled(target.Id, attacker.Id, weapon, distance) { Place = body.Position });
    }

    /// <summary>
    /// A fully charged swing of any melee weapon breaks the cracked wall it is aimed at, within the weapon's range.
    /// Uncharged swings and shots leave it as it is.
    /// </summary>
    private void BreakWalls(MeleeSwung swing, Player attacker, MeleeBalance values)
    {
        if (swing.Charge < 1f)
        {
            return;
        }

        foreach (var wall in _doors.Where(IsUnbrokenWall).Where(wall => !wall.IsCrumbling))
        {
            if (Raycast.AgainstBox(swing.Origin, swing.Direction, wall.BoxMin, wall.BoxMax) is { } distance
                && distance <= values.Range && SeesWallFace(swing, distance))
            {
                StrikeWall(wall, attacker);
            }
        }
    }

    // Issue #1072: the blow reaches the wall only on a free line - not through a closed door, not through the stone
    // beside the wall. The line ends just in front of the face that was hit (the wall's own cells are solid in Level).
    private bool SeesWallFace(MeleeSwung swing, float distanceToWall)
    {
        const float margin = 0.03f; // m in front of the face; less than LineOfSight.StepLength
        var reach = Math.Max(0f, distanceToWall - margin);
        return LineOfSight.IsClearForBlows(Level, swing.Origin, swing.Origin + swing.Direction * reach);
    }

    // Issue #985: a wall of a room that is still fighting crumbles but stays (it falls when the room is cleared, see
    // CollapseWallsOf); any other wall falls at once, as before.
    private void StrikeWall(Door wall, Player attacker)
    {
        if (IsHeldByFight(wall))
        {
            wall.Crumble(attacker.Id);
            _events.Add(new WallCrumbled(wall.Id, attacker.Id));
            return;
        }

        BreakWall(wall, attacker.Id);
    }

    private void BreakWall(Door wall, int playerId)
    {
        wall.Break();
        UpdateLevel();
        LevelAsBuilt = WithUnbrokenWalls();
        _events.Add(new WallBroken(wall.Id, playerId));
    }

    // True while a room of the wall still has living enemies and is not cleared: its fight is not over.
    private bool IsHeldByFight(Door wall) => _rooms.Any(room =>
        !room.IsCleared && room.IsArena && room.DoorIds.Contains(wall.Id) && room.Enemies.Any(enemy => !enemy.IsDead));

    // Issue #985: the room is cleared - every wall of it that crumbled falls now, in the name of the player who struck it.
    private void CollapseWallsOf(RoomState room)
    {
        foreach (var wall in room.DoorIds.Select(id => _doors[id]).Where(wall => wall.IsCrumbling && !IsHeldByFight(wall)))
        {
            BreakWall(wall, wall.CrumbledBy!.Value);
        }
    }

    // The share of a hit's damage a guarded target lets through from where the attacker stands (a flame's pulse comes from everywhere).
    private static float GuardAgainst(ITarget target, Weapon weapon, Player attacker) =>
        target is IGuarded guarded && weapon != Weapon.CleansingFlame ? guarded.DamageFactorFrom(attacker.Position) : 1f;

    /// <summary>
    /// Turns a hit of <paramref name="attacker"/> into damage with the world's rules and applies it. If it kills an
    /// enemy, the attacker gets that enemy's experience - only the killing hit counts (online co-op: the one who
    /// finishes it off, not everyone who hit it) - and the death counts for the attack's <paramref name="kills"/>
    /// (the multi-kill bonus, issue #1015, or that of the combo, issue #1593). Returns whether the hit counted (false in
    /// the showroom, or for a target that ignores it), and in <paramref name="dealt"/> the damage it dealt (issue #510: what Leech takes its share of).
    /// <paramref name="counters"/>: it is a blow that counters if it counts.
    /// </summary>
    private bool Damage(ITarget target, Hit hit, Player attacker, AttackKills kills, out int dealt, bool counters = false)
    {
        dealt = 0;

        // The showroom's enemies are exhibits: hits do nothing to them.
        // What bounces off a target that deflects (issue #1584) never comes here; the target itself takes nothing then.
        if (IsShowroom)
        {
            return false;
        }

        var guard = GuardAgainst(target, hit.Weapon, attacker);
        var hand = HandCombo.HandOf(hit.Weapon);
        var result = DamageRules.Calculate(hit with
        {
            // Whom the guard faces does not get at the weak spot behind it (issue #1802).
            Zone = guard < 1f && hit.Zone == HitZone.Wound ? HitZone.Body : hit.Zone,
            DamageBoons = attacker.BoonCount(Boon.Damage),
            TargetStatus = (target as IEnemy)?.Status,
            CritDamage = attacker.CritDamage,
            TargetGuard = guard,
            ComboDamage = ComboDamageFor(hand, target, attacker, kills),
        });
        var wasAlive = target.IsHittable;
        var eventsBefore = _events.Count;
        var taken = target.TakeDamage(result.Amount, _events, result.IsCritical, DamageKinds.Of(hit.Weapon));

        // The target's own hit event does not say what hit it; this one does (issue #267: the blade sound only for the
        // blade). Only if the hit counted - a target that ignores it (already down) reports nothing.
        var counted = _events.Count > eventsBefore;
        if (counted)
        {
            dealt = taken;
            _events.Insert(eventsBefore + 1, new TargetHitBy(target.Id, attacker.Id, hit.Weapon) { Hard = target is TrainingDummy, Charge = hit.Charge });
            (target as CryptWarden)?.Wound.Struck(hit.Weapon, hit.Charge, attacker, counters);
        }

        Settle(target, hand, attacker, kills, wasAlive, counted, dealt);
        return counted;
    }

    // What follows from damage, whether a weapon dealt it or an impact (issue #1035, no hand): the target wakes, a death pays
    // experience and heals, and what was dealt heals by the Leech item.
    private void Settle(ITarget target, WeaponHand? hand, Player attacker, AttackKills kills, bool wasAlive, bool counted, int dealt)
    {
        // A sleeping enemy that is hit wakes up - together with its whole room (the room is not sealed by that). Since
        // issue #424 this is only the boss room: a combat room's enemies are hidden (not hittable) until it seals.
        if (_asleep.Contains(target.Id))
        {
            foreach (var room in _rooms.Where(room => room.Enemies.Contains(target)))
            {
                WakeUp(room);
            }
        }

        // Before the experience (issue #1593): the killing hit counts up or breaks the combo first, then its tier applies.
        if (counted && target is IEnemy)
        {
            CountForCombo(hand, attacker, kills);
        }

        // A called ghoul (issue #1567) is not even counted: it raises no multi-kill bonus either.
        if (wasAlive && target is IEnemy { IsDead: true, IsSummoned: false } beaten)
        {
            attacker.AddExperience(kills.Add(beaten.Experience, Balance.Experience), _events);
        }

        // Every kill of an enemy - Gorm, too - heals the one who made it if he carries the Silver Rosary (issue #195).
        if (wasAlive && target is IEnemy { IsDead: true })
        {
            attacker.HealByKill(_events);
        }

        // The item Leech (issue #196) heals by every hit on an enemy with the damage it really dealt - a dummy, like for
        // the weapon effect Leech, gives nothing.
        if (counted && target is IEnemy)
        {
            attacker.HealByLeechItem(dealt, _events);
        }
    }

    /// <summary>
    /// Puts a status effect of <paramref name="kind"/> from <paramref name="source"/> on <paramref name="enemy"/> for its
    /// duration from the balance values (issue #504), refreshing one that already lasts - of both the share the enemy's row
    /// of resistances leaves (issue #1036). A dead enemy takes none; then this returns false - as for a kind that acts on
    /// the attacker (issue #510: Leech), for a stun on an enemy that one still holds or that has its time of grace after one
    /// (issue #1088, <see cref="Stun.BeginGrace"/>), and for a kind that does not act on this enemy; none of these reports
    /// anything. Weapons with an effect set it off through here (issue #505); tests may call it directly.
    /// </summary>
    internal bool ApplyStatus(IEnemy enemy, StatusKind kind, Player source)
    {
        // Leech (issue #510) is no state on the enemy. Only a stun is ever immune (issue #1088).
        if (enemy.IsDead || enemy.Deflects || WeaponEffects.ActsOnTheAttacker(kind) || enemy.Status.IsImmuneTo(kind))
        {
            return false;
        }

        var resisted = Resistances.To(enemy, kind, Balance.Resistances);
        if (!resisted.Acts)
        {
            return false;
        }

        var stun = Stun.Shortened(Balance.StatusEffects.Stun, resisted.Time);
        enemy.Status.Apply(kind, StatusTicks(kind, stun), source.Id, strength: resisted.Strength);
        if (kind == StatusKind.Stun)
        {
            Stun.BeginGrace(enemy.Status, WeightClasses.Of(enemy), stun);
        }

        _events.Add(new StatusApplied(enemy.Id, kind, source.Id));
        return true;
    }

    /// <summary>How many ticks a fresh effect of <paramref name="kind"/> lasts (at least one); <paramref name="stun"/>: as the enemy takes it.</summary>
    private int StatusTicks(StatusKind kind, StunBalance stun) => kind switch
    {
        StatusKind.Marked => Math.Max(1, SimulationClock.SecondsToTicks(Balance.StatusEffects.Marked.Seconds)),
        StatusKind.CleansingFlame => CleansingFlame.DurationTicks(Balance.StatusEffects.CleansingFlame),
        StatusKind.GraveChill => GraveChill.DurationTicks(Balance.StatusEffects.GraveChill),
        StatusKind.Stun => Stun.DurationTicks(stun),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown status effect."),
    };

    /// <summary>
    /// Counts down the status effects of every enemy by one tick, at the end of a tick (after every hit of it): an
    /// effect of N ticks counts for the hits of N ticks - put on during tick T, of ticks T .. T+N-1; put on between
    /// ticks, of the next N - and ends at the end of the last of them.
    /// </summary>
    private void TickStatusEffects()
    {
        foreach (var enemy in Enemies)
        {
            BurnWithCleansingFlame(enemy);
            enemy.Status.Tick(enemy.Id, _events);
            enemy.Stagger.Tick(enemy.StaggerWaits);
        }
    }

    /// <summary>
    /// Issue #507: an enemy that carries a Cleansing Flame takes its pulse of damage on this tick of the flame (none
    /// between the pulses), through <see cref="Damage"/> like a hit - so a kill counts for the player who set the flame
    /// off (online co-op: a player, by number). A dead enemy burns no more; a flame whose player is no longer in the game
    /// does no damage.
    /// </summary>
    private void BurnWithCleansingFlame(IEnemy enemy)
    {
        if (enemy.IsDead || enemy.Status.Get(StatusKind.CleansingFlame) is not { } flame)
        {
            return;
        }

        var amount = CleansingFlame.DamageOnTick(enemy.Status.AgeOf(StatusKind.CleansingFlame) + 1, Balance.StatusEffects.CleansingFlame);
        var source = Players.FirstOrDefault(player => player.Id == flame.SourcePlayerId);
        if (amount > 0 && source is not null)
        {
            // A death of the flame is no part of any attack (issue #1015): a tally of its own, so it is never a
            // multi-kill. It gets the bonus of the combo tier that runs right now (issue #1593).
            var kills = new AttackKills();
            Damage(enemy, new Hit(Weapon.CleansingFlame, HitZone.Body, amount), source, kills, out _);
            ReportKillBonus(kills, source);
        }
    }

    /// <summary>
    /// Every Ashen Heart that broke in this tick (issue #196) goes back into the loot pool: it is the one item that can be
    /// found again (decision record 0008).
    /// </summary>
    private void PutBackBrokenHearts()
    {
        foreach (var _ in _events.OfType<AshenHeartBroke>().ToList())
        {
            LootPool.PutBack(Equipment.Of(ItemKind.AshenHeart));
        }
    }
}
