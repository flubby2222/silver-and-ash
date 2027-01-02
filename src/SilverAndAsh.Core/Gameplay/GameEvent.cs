using System.Numerics;
using System.Text;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Something that happened in the simulation and that the presentation may want to show or play
/// (a swing, a muzzle flash, later a sound). Core only reports it; it never draws or plays anything itself.
/// This keeps logic and presentation apart, and a second computer can show the same events later
/// (rule 5 of decision record 0003, online co-op).
/// </summary>
public abstract record GameEvent
{
    /// <summary>
    /// Where it happened in the world, for directional sound (issue #491): an enemy's body, a door, a chest, a player's
    /// eyes. Null for what has no place (a level up, a hurt player) - that is heard in the middle. Core only says where;
    /// who hears it from where is up to the presentation (<see cref="Audio.Hearing"/>).
    /// <para>
    /// Not part of equality: two events are equal when the same thing happened, wherever it is heard. So a test can
    /// still ask for <c>new GhoulDied(id)</c> without knowing where the ghoul fell.
    /// </para>
    /// </summary>
    public Vector3? Place { get; init; }

    /// <summary>Equal when of the same kind - the derived records add their own values; <see cref="Place"/> does not count.</summary>
    public virtual bool Equals(GameEvent? other) => other is not null && EqualityContract == other.EqualityContract;

    /// <inheritdoc/>
    public override int GetHashCode() => EqualityContract.GetHashCode();

    /// <summary>
    /// Leaves <see cref="Place"/> out of the text of an event, like out of its equality: the text stays what happened
    /// (the tick trace of PlayerTickTraceTests writes it), and a place would come out in the computer's own number format.
    /// </summary>
    protected virtual bool PrintMembers(StringBuilder builder) => false;
}

/// <summary>
/// A sound a player makes with their own body or hands (steps, jumps, reloading, their shots and blade swings): the
/// player who makes it hears it in the middle of the head, every other player from where it happened (issues #491,
/// #501, online co-op).
/// </summary>
public interface IPlayerSound
{
    /// <summary>The player who makes the sound.</summary>
    int PlayerId { get; }
}

/// <summary>
/// Player <paramref name="PlayerId"/> swung the melee weapon <paramref name="Weapon"/> (the silver blade unless said
/// otherwise) from <paramref name="Origin"/> (the eyes) in <paramref name="Direction"/>, charged by
/// <paramref name="Charge"/> (0 = not at all, 1 = fully). The swinging player hears it in the middle, every other player
/// from where it was swung (issue #501).
/// </summary>
public sealed record MeleeSwung(
    int PlayerId, Vector3 Origin, Vector3 Direction, float Charge = 0f, WeaponKind Weapon = WeaponKind.SilverBlade)
    : GameEvent, IPlayerSound;

/// <summary>
/// Player <paramref name="PlayerId"/> began charging the melee weapon <paramref name="Weapon"/> (pressed the button while
/// it was ready); held on, it is fully charged <paramref name="TicksToFull"/> ticks later (issue #776). The swing that
/// ends the charge is <see cref="MeleeSwung"/>; dying ends it without one (<see cref="PlayerDied"/>), and so does another
/// melee weapon coming into the hand (<see cref="MeleeChargeDropped"/>).
/// </summary>
public sealed record MeleeChargeStarted(int PlayerId, WeaponKind Weapon, int TicksToFull) : GameEvent, IPlayerSound;

/// <summary>
/// The charge of player <paramref name="PlayerId"/> stopped short of full: the stamina could not pay for the next bit
/// (<see cref="MeleeCharge.IsStalled"/>). It holds where it is until the button is let go, so it never becomes full in
/// this hold - the charge sound must not say "full" (issue #776).
/// </summary>
public sealed record MeleeChargeStalled(int PlayerId) : GameEvent, IPlayerSound;

/// <summary>
/// The charge of player <paramref name="PlayerId"/> ended without a blow because another melee weapon came into the hand,
/// by a swap with F (issue #1576). The new one charges nothing yet, so the charge sound ends here.
/// </summary>
public sealed record MeleeChargeDropped(int PlayerId) : GameEvent, IPlayerSound;

/// <summary>
/// A hit of player <paramref name="PlayerId"/> with the melee weapon <paramref name="Weapon"/> (the whip, issue #202)
/// pulls target <paramref name="TargetId"/> (a ghoul or a bat) <paramref name="Distance"/> metres in towards them. Comes
/// in the same tick after the target's hit events; <see cref="GameEvent.Place"/> is where the target was when it was
/// caught, so the pull is heard there. A hit that pulls no one (Gorm, an enemy already close, the edge of a pit right
/// in front of it) sends none. After a counter (issue #1087) it comes later, in the tick in which the flight ends and the pull begins.
/// </summary>
public sealed record MeleePulled(int TargetId, int PlayerId, WeaponKind Weapon, float Distance) : GameEvent;

/// <summary>
/// A charged blow of player <paramref name="PlayerId"/> with the melee weapon <paramref name="Weapon"/> made enemy
/// <paramref name="TargetId"/> stagger (issue #1086, <see cref="Stagger"/>). Once per stagger, in the same tick after the
/// enemy's hit events; <see cref="GameEvent.Place"/> is where the enemy was then. Nothing is heard or drawn from it yet.
/// </summary>
public sealed record EnemyStaggered(int TargetId, int PlayerId, WeaponKind Weapon) : GameEvent;

/// <summary>
/// A counter (issue #1087): a charged blow of player <paramref name="PlayerId"/> with the melee weapon
/// <paramref name="Weapon"/> hit enemy <paramref name="TargetId"/> in its <see cref="CounterWindow"/>, right before an attack -
/// the attack is broken off at once. Once per counter, in the tick of the swing, right after its <see cref="EnemyStaggered"/>;
/// <see cref="GameEvent.Place"/> is where the enemy was then. The enemy stands until the weapon arrives: <see cref="CounterLanded"/>.
/// A blow that kills in the window counters as well: then this comes after the hit and the death, without an <see cref="EnemyStaggered"/>.
/// </summary>
public sealed record EnemyCountered(int TargetId, int PlayerId, WeaponKind Weapon) : GameEvent;

/// <summary>
/// The weapon <paramref name="Weapon"/> of player <paramref name="PlayerId"/> arrives in the picture at enemy
/// <paramref name="TargetId"/>, which it has countered (issue #1087): in this tick the enemy's flight begins. It met the
/// body at <paramref name="Point"/> (also the <see cref="GameEvent.Place"/>); <paramref name="Direction"/> (level, length 1)
/// is the way it flies, straight away from the player. Once per countered enemy, <see cref="SwingTiming.SecondsToImpact"/>
/// after its <see cref="EnemyCountered"/> - in the very tick in which <see cref="Presentation.HeldBlows"/> shows a blow of axe or
/// blade. If the counter itself killed the enemy it comes all the same, but nothing flies, staggers or is pulled in:
/// <paramref name="Point"/> then lies on the body as it was struck, <paramref name="Direction"/> is only the way of the blow. None for an enemy that died of something else in between.
/// </summary>
public sealed record CounterLanded(int TargetId, int PlayerId, WeaponKind Weapon, Vector3 Point, Vector3 Direction) : GameEvent;

/// <summary>What a hurled enemy hit (issue #1035).</summary>
public enum ImpactKind
{
    /// <summary>A wall, a column, the jamb of a boss portal.</summary>
    Stone,

    /// <summary>Another enemy - told for both of them.</summary>
    Enemy,
}

/// <summary>
/// Enemy <paramref name="TargetId"/> takes the damage of an impact (issue #1035): player <paramref name="PlayerId"/> has
/// hurled it, or what flew into it. Comes right before its hit (<see cref="GhoulHit"/> and the like), which names the amount;
/// <see cref="GameEvent.Place"/> is where the enemy is then.
/// </summary>
public sealed record EnemyImpact(int TargetId, int PlayerId, ImpactKind Against) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> fired the ranged weapon <paramref name="Weapon"/> (the pistol unless said
/// otherwise) from <paramref name="Origin"/> (the eyes) in <paramref name="Direction"/> - with consecrated ammunition if
/// <paramref name="Consecrated"/>. The shooter hears it in the middle, every other player from where it was fired
/// (issue #501).
/// </summary>
public sealed record ShotFired(
    int PlayerId, Vector3 Origin, Vector3 Direction, bool Consecrated = false, WeaponKind Weapon = WeaponKind.Pistol)
    : GameEvent, IPlayerSound;

/// <summary>
/// Player <paramref name="PlayerId"/> started reloading the ranged weapon <paramref name="Weapon"/> (R, or a shot with an
/// empty magazine). The weapon is there for its own sound (issue #203: the stake crossbow's winch).
/// </summary>
public sealed record ReloadStarted(int PlayerId, WeaponKind Weapon = WeaponKind.Pistol) : GameEvent, IPlayerSound;

/// <summary>
/// The reload of player <paramref name="PlayerId"/>'s ranged weapon <paramref name="Weapon"/> broke off before it was done
/// (weapon switch, swap with F; issue #800) - so a reload sound that plays can stop. Not sent
/// for a weapon that was not reloading, and not for death (<see cref="PlayerDied"/> says that).
/// </summary>
public sealed record ReloadCancelled(int PlayerId, WeaponKind Weapon = WeaponKind.Pistol) : GameEvent, IPlayerSound;

/// <summary>The magazine of player <paramref name="PlayerId"/>'s ranged weapon <paramref name="Weapon"/> is full again.</summary>
public sealed record ReloadFinished(int PlayerId, WeaponKind Weapon = WeaponKind.Pistol) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/> took the ranged weapon <paramref name="Kind"/> from place <paramref name="Slot"/> into the hand.</summary>
public sealed record WeaponSwitched(int PlayerId, int Slot, WeaponKind Kind) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> left <paramref name="Kind"/> at <paramref name="Position"/> in a swap for a weapon from
/// there (issue #1576); a ranged one comes as <paramref name="Ranged"/>, with its magazine and wait, a melee one with what
/// is left of its wait as <paramref name="Wait"/>.
/// </summary>
public sealed record WeaponDropped(
    int PlayerId, WeaponKind Kind, Vector3 Position, RangedWeapon? Ranged = null, Cooldown? Wait = null) : GameEvent;

/// <summary>
/// An attack bounced off a target that takes nothing right now (<see cref="ITarget.Deflects"/>, issue #1584): where it
/// struck and which way that place faces. A thrown knife reports <see cref="KnifeRicocheted"/> as well.
/// </summary>
public sealed record AttackDeflected(int TargetId, int PlayerId, WeaponKind Weapon, Vector3 Point, Vector3 Normal) : GameEvent;

/// <summary>
/// A hit that landed on a guarded front (the crypt warden's armour, issue #1802): most of its damage was warded off. Comes after
/// the hit itself; where it struck and which way that place faces. The picture throws sparks there, it makes no sound of its own.
/// </summary>
public sealed record HitGuarded(int TargetId, int PlayerId, WeaponKind Weapon, Vector3 Point, Vector3 Normal) : GameEvent;

/// <summary>
/// A shot of the ranged weapon <paramref name="Weapon"/> hit a wall, a column, the floor, the ceiling or a prop at
/// <paramref name="Point"/>; <paramref name="Normal"/> points out of the surface. The weapon is there for its own sound
/// and mark (issue #203: a stake sticks in the stone where a bullet leaves a hole).
/// </summary>
public sealed record BulletImpact(Vector3 Point, Vector3 Normal, WeaponKind Weapon = WeaponKind.Pistol) : GameEvent
{
    /// <summary>
    /// The prop that breaks which the shot hit (issue #1443), null for stone: it may be gone in the same tick, so no
    /// mark stays there.
    /// </summary>
    public int? PropId { get; init; }

    /// <summary>
    /// Which way the shot flew when it hit (length 1), so the picture can put the mark on what it draws there
    /// (issue #1569); zero if unknown.
    /// </summary>
    public Vector3 Direction { get; init; }

    /// <summary>
    /// How many metres the shot had flown when it hit: the picture looks no farther back for what it hit (issue #1629);
    /// zero if unknown.
    /// </summary>
    public float Flown { get; init; }
}

/// <summary>
/// A hit of player <paramref name="PlayerId"/> with <paramref name="Weapon"/> (null: a dash, issue #1737) damaged prop <paramref name="PropId"/>
/// without breaking it (issue #1443, the table): its <paramref name="Hits"/> hit, at <paramref name="Spot"/>, along
/// <paramref name="Direction"/> (flat). <paramref name="Prop"/> is the prop as it stands.
/// </summary>
public sealed record PropDamaged(
    int PropId, int PlayerId, World.Prop Prop, Vector3 Spot, Vector3 Direction, WeaponKind? Weapon, int Hits) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> broke prop <paramref name="PropId"/> with <paramref name="Weapon"/> (issue #1443) or,
/// if that is null, by dashing into it (issue #1737):
/// it no longer stands in the level. Without a player it fell and broke on the body it came down on; that is nobody's hit.
/// <paramref name="Prop"/> is where it stood or came down, <paramref name="Spot"/> where the blow landed or the body was
/// met, <paramref name="Direction"/> the way it went (flat).
/// </summary>
public sealed record PropBroken(
    int PropId, int? PlayerId, World.Prop Prop, Vector3 Spot, Vector3 Direction, WeaponKind? Weapon) : GameEvent;

/// <summary>
/// A weapon of player <paramref name="PlayerId"/> met prop <paramref name="PropId"/>, which never breaks (stone and iron,
/// issue #1535), at <paramref name="Spot"/>, along <paramref name="Direction"/>. Nothing about the prop changes: the
/// event is there to be heard. A shot or a knife reports its usual impact as well.
/// </summary>
public sealed record PropStruck(
    int PropId, int PlayerId, World.Prop Prop, Vector3 Spot, Vector3 Direction, WeaponKind Weapon) : GameEvent;

/// <summary>What carried prop <paramref name="PropId"/> broke: it starts to fall as <paramref name="Fall"/> says (issue #1443).</summary>
public sealed record PropFalling(int PropId, PropFall Fall) : GameEvent;

/// <summary>Prop <paramref name="PropId"/> came down from its fall and stands as <paramref name="Prop"/> (issue #1443).</summary>
public sealed record PropLanded(int PropId, World.Prop Prop) : GameEvent;

/// <summary>
/// Training dummy <paramref name="DummyId"/> took <paramref name="Damage"/>; <paramref name="Critical"/> for a critical
/// hit such as a headshot.
/// </summary>
public sealed record DummyHit(int DummyId, int Damage, bool Critical = false) : GameEvent;

/// <summary>
/// Target <paramref name="TargetId"/> (a dummy, ghoul, bat or Gorm) was hit by player <paramref name="PlayerId"/> with
/// <paramref name="Weapon"/> (issue #267). Comes in the same tick right after the target's own hit event
/// (<see cref="DummyHit"/>, <see cref="GhoulHit"/>, <see cref="BatHit"/>, <see cref="GormHit"/>), which says how much
/// damage it took but not what with - the blade sound must not play for a pistol hit.
/// </summary>
public sealed record TargetHitBy(int TargetId, int PlayerId, Weapon Weapon) : GameEvent
{
    /// <summary>True if the target is no creature but something hard - the wooden training dummy (issue #776: the axe sounds different on it).</summary>
    public bool Hard { get; init; }

    /// <summary>How far the melee swing was charged, 0 to 1 (issue #1019: a fully charged hit holds the picture longer); 0 for a shot.</summary>
    public float Charge { get; init; }
}

/// <summary>Ghoul <paramref name="GhoulId"/> took <paramref name="Damage"/>; <paramref name="Critical"/> for a headshot.</summary>
public sealed record GhoulHit(int GhoulId, int Damage, bool Critical = false) : GameEvent
{
    /// <summary>How it was dealt (issue #771): a burn pulse is no reason to flash, flinch or cry out.</summary>
    public DamageKind Kind { get; init; }
}

/// <summary>
/// The knife <paramref name="KnifeId"/> that player <paramref name="PlayerId"/> threw from <paramref name="Weapon"/>
/// sticks at <paramref name="Point"/>, flown in along <paramref name="Direction"/> (issue #204): in target
/// <paramref name="TargetId"/>, or - without one - in a wall, a column, the floor or the ceiling. In stone a
/// <see cref="BulletImpact"/> of the same weapon follows it; in a target the hit events came just before it.
/// </summary>
public sealed record KnifeStuck(int KnifeId, int PlayerId, WeaponKind Weapon, Vector3 Point, Vector3 Direction, int? TargetId = null) : GameEvent;

/// <summary>
/// The knife <paramref name="KnifeId"/> that player <paramref name="PlayerId"/> threw from <paramref name="Weapon"/>
/// glanced off stone at <paramref name="Point"/> (issue #822) - a wall, a column, the floor or the ceiling, whose
/// surface points along <paramref name="Normal"/> - and flies on along <paramref name="Direction"/>. It is the
/// knife's <paramref name="Count"/>th ricochet (1 for the first). For the sound, and later a spark.
/// </summary>
public sealed record KnifeRicocheted(int KnifeId, int PlayerId, WeaponKind Weapon, Vector3 Point, Vector3 Normal, Vector3 Direction, int Count) : GameEvent;

/// <summary>Projectile <paramref name="ProjectileId"/> was fired from <paramref name="Origin"/>.</summary>
public sealed record ProjectileFired(int ProjectileId, Vector3 Origin) : GameEvent;

/// <summary>Projectile <paramref name="ProjectileId"/> hit player <paramref name="PlayerId"/> at <paramref name="Point"/>.</summary>
public sealed record ProjectileHitPlayer(int ProjectileId, int PlayerId, Vector3 Point) : GameEvent
{
    /// <summary>What it was: the spit of a bat or the bolt of a crossbow skeleton (issue #334).</summary>
    public ProjectileKind Kind { get; init; }
}

/// <summary>Projectile <paramref name="ProjectileId"/> hit a wall, the floor or the ceiling at <paramref name="Point"/>.</summary>
public sealed record ProjectileImpact(int ProjectileId, Vector3 Point) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> shattered projectile <paramref name="ProjectileId"/> at <paramref name="Point"/> with a
/// melee swing (Parry Shield, issue #196).
/// </summary>
public sealed record ProjectileParried(int ProjectileId, int PlayerId, Vector3 Point) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> took <paramref name="Damage"/>.</summary>
public sealed record BatHit(int BatId, int Damage) : GameEvent
{
    /// <summary>How it was dealt (issue #771): a burn pulse is no reason to flash, flinch or cry out.</summary>
    public DamageKind Kind { get; init; }
}

/// <summary>Bat <paramref name="BatId"/> reached 0 health and tumbles to the floor.</summary>
public sealed record BatDied(int BatId) : GameEvent;

/// <summary>A killed enemy dropped pickup <paramref name="PickupId"/> of <paramref name="Kind"/> at <paramref name="Position"/>.</summary>
public sealed record PickupDropped(int PickupId, ConsumableKind Kind, Vector3 Position) : GameEvent;

/// <summary>A killed enemy dropped silver pile <paramref name="PileId"/> worth <paramref name="Amount"/> at <paramref name="Position"/>.</summary>
public sealed record SilverDropped(int PileId, int Amount, Vector3 Position) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> picked up silver pile <paramref name="PileId"/> worth <paramref name="Amount"/>.</summary>
public sealed record SilverTaken(int PileId, int PlayerId, int Amount) : GameEvent;

/// <summary>A key was dropped as loot <paramref name="LootId"/> at <paramref name="Position"/> (by a killed enemy or a cleared room).</summary>
public sealed record KeyDropped(int LootId, Vector3 Position) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> picked up the key <paramref name="LootId"/>.</summary>
public sealed record KeyTaken(int LootId, int PlayerId) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> used a key on the locked door <paramref name="DoorId"/> (it opens in the same tick).</summary>
public sealed record DoorUnlocked(int DoorId, int PlayerId) : GameEvent;

/// <summary>The chest <paramref name="ChestId"/> of a cleared combat room starts rising from the floor (no generated level has one since issue #1568).</summary>
public sealed record ChestRose(int ChestId) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> used a key on the locked chest <paramref name="ChestId"/> (it opens in the same tick).</summary>
public sealed record ChestUnlocked(int ChestId, int PlayerId) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> opened the chest <paramref name="ChestId"/>; its contents hover above it while they are revealed (<see cref="EquipmentDropped"/>).</summary>
public sealed record ChestOpened(int ChestId, int PlayerId) : GameEvent;

/// <summary>
/// The lid of chest <paramref name="ChestId"/> is wide open and the reveal of its contents begins (issue #1340): a piece of
/// <paramref name="Tier"/> comes out, revealed by that many strikes (<see cref="ChestRevealTiming"/>). Comes in the tick of
/// <see cref="EquipmentDropped"/>; a chest that gives no piece raises none. The sound of the reveal starts with it.
/// </summary>
public sealed record ChestRevealStarted(int ChestId, ItemTier Tier) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> paid and threw into Sirius' Relief (issue #438). <paramref name="Hit"/>: the well
/// gives a piece (<see cref="WellOfSiriusGave"/> follows), else nothing comes. <paramref name="ThrowsLeft"/> is how many
/// throws the well takes after this one; 0 = it is spent. The well is at <see cref="GameEvent.Place"/>. Every throw is
/// heard (<see cref="Audio.SoundKind.WellThrow"/>, issue #815), hit or not.
/// </summary>
public sealed record WellOfSiriusUsed(int PlayerId, bool Hit = false, int ThrowsLeft = 0) : GameEvent;

/// <summary>
/// The throw of player <paramref name="PlayerId"/> into Sirius' Relief gave <paramref name="Piece"/> (issues #438, #815):
/// it lies there as equipment drop <paramref name="DropId"/>, after its <see cref="EquipmentDropped"/>. Comes in the same
/// tick as <see cref="WellOfSiriusUsed"/>, after it; a throw without luck raises only that one.
/// </summary>
public sealed record WellOfSiriusGave(int PlayerId, int DropId, Equipment Piece) : GameEvent
{
    /// <summary>The tier of the piece.</summary>
    public ItemTier Tier => Piece.Tier;
}

/// <summary>Player <paramref name="PlayerId"/> picked up pickup <paramref name="PickupId"/> of <paramref name="Kind"/>.</summary>
public sealed record PickupTaken(int PickupId, int PlayerId, ConsumableKind Kind) : GameEvent;

/// <summary>
/// A chest or Gorm let the equipment <paramref name="DropId"/> - <paramref name="Piece"/> - fall at
/// <paramref name="Position"/> (issue #318). It lies there glowing in its tier's colour until a player takes it with F.
/// </summary>
public sealed record EquipmentDropped(int DropId, Equipment Piece, Vector3 Position) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> took the equipment <paramref name="DropId"/> - <paramref name="Piece"/> - with F
/// at <paramref name="Position"/> (issue #317). The game celebrates it by <see cref="Tier"/>: a card, and more the higher it is.
/// </summary>
public sealed record EquipmentTaken(int DropId, int PlayerId, Equipment Piece, Vector3 Position) : GameEvent
{
    /// <summary>The tier of the piece taken.</summary>
    public ItemTier Tier => Piece.Tier;

    /// <summary>The status effect the weapon carries (issue #505), or null - always null for an item.</summary>
    public StatusKind? Effect { get; init; }

    /// <summary>The piece's name with its status effect, if it has one ("Club - Marked").</summary>
    public string Label => WeaponEffects.Label(Piece.Name, Effect);
}

/// <summary>Player <paramref name="PlayerId"/> gained <paramref name="Amount"/> experience (for a kill).</summary>
public sealed record ExperienceGained(int PlayerId, int Amount) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> reached level <paramref name="Level"/>.</summary>
public sealed record LevelUp(int PlayerId, int Level) : GameEvent;

/// <summary>
/// One attack of player <paramref name="PlayerId"/> has now killed <paramref name="Kills"/> enemies, two or more; the
/// experience of all of them counts <paramref name="Bonus"/> more (issue #1015; 0.25 = +25 %). Comes once when the
/// attack has struck; a thrown volley whose knives land one after the other reports again as the group grows.
/// </summary>
public sealed record MultiKill(int PlayerId, int Kills, float Bonus) : GameEvent;

/// <summary>
/// The <paramref name="Kills"/> enemies one attack of player <paramref name="PlayerId"/> (or their Cleansing Flame) has
/// killed give <paramref name="Bonus"/> more experience because of the combo (issue #1593; 0.25 = +25 %). Comes like
/// <see cref="MultiKill"/> and instead of it: only the higher of the two bonuses counts, and only that one is told - the
/// multi-kill if both are the same.
/// </summary>
public sealed record ComboKill(int PlayerId, int Kills, float Bonus) : GameEvent;

/// <summary>
/// An attack of player <paramref name="PlayerId"/> counted for the combo (issue #1593, <see cref="HandCombo"/>): it now has
/// <paramref name="Hits"/> hits (1 = it just started), and a hit with <paramref name="NextHand"/> counts next. The time for
/// it is in <see cref="Player.Combo"/>.
/// </summary>
public sealed record ComboCounted(int PlayerId, int Hits, WeaponHand NextHand) : GameEvent;

/// <summary>
/// The combo of player <paramref name="PlayerId"/> has reached <paramref name="Tier"/> (1 to 3, issue #1593): from now on
/// every kill gives <paramref name="Bonus"/> more experience (0.25 = +25 %), or, in the other variant (issue #1797), every
/// hit does <paramref name="Damage"/> more damage (0.1 = +10 %; the hit that reached the tier too). One of the two is 0.
/// Comes right after its <see cref="ComboCounted"/>.
/// </summary>
public sealed record ComboTierReached(int PlayerId, int Tier, float Bonus, float Damage = 0f) : GameEvent;

/// <summary>
/// The combo of player <paramref name="PlayerId"/> ended with <paramref name="Hits"/> hits (issue #1593), for
/// <paramref name="Reason"/>. A single hit no other followed ends like this, too.
/// </summary>
public sealed record ComboEnded(int PlayerId, int Hits, ComboEnd Reason) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> gained a skill point with a level up (issue #502) and now has
/// <paramref name="Points"/> of them. A kill worth several levels reports each point on its own.
/// </summary>
public sealed record SkillPointGained(int PlayerId, int Points) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> made a choice at an Ash Altar and paid a skill point for it: <paramref name="Skill"/>
/// itself (issue #513), or <paramref name="Effect"/> for the <paramref name="Skill"/> they already had (issue #514).
/// </summary>
public sealed record AltarChoice(int PlayerId, SkillKind Skill, StatusKind? Effect = null) : GameEvent, IPlayerSound;

/// <summary>
/// Player <paramref name="PlayerId"/> set off their skill <paramref name="Skill"/> where <see cref="GameEvent.Place"/> says
/// they stand (issue #513). What it hits is told after it.
/// </summary>
public sealed record SkillUsed(int PlayerId, SkillKind Skill) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/> chose <paramref name="Boon"/> after a level up.</summary>
public sealed record BoonChosen(int PlayerId, Boon Boon) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> got <paramref name="Amount"/> health back.</summary>
public sealed record PlayerHealed(int PlayerId, int Amount) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> starts glowing: it will spit a blood bolt shortly.</summary>
public sealed record BatSpitWindUp(int BatId) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> spits a blood bolt from <paramref name="Origin"/> along <paramref name="Direction"/>.</summary>
public sealed record BatSpat(int BatId, Vector3 Origin, Vector3 Direction) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> screeches: it will dive at the spot where its target is now.</summary>
public sealed record BatScreeched(int BatId) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> bit player <paramref name="PlayerId"/> in its dive.</summary>
public sealed record BatBit(int BatId, int PlayerId) : GameEvent;

/// <summary>Bat <paramref name="BatId"/> dived into empty air.</summary>
public sealed record BatDiveMissed(int BatId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> starts drawing back for a blow.</summary>
public sealed record GhoulWindUp(int GhoulId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> strikes; <paramref name="Hit"/> tells whether the blow landed,
/// <paramref name="InLeap"/> whether it struck in the air (issue #1581).</summary>
public sealed record GhoulStruck(int GhoulId, bool Hit, bool InLeap = false) : GameEvent;

/// <summary>
/// Ghoul <paramref name="GhoulId"/> gathers itself for a leap (issue #1581). It ends with <see cref="GhoulLeapt"/> or
/// <see cref="GhoulLeapBrokenOff"/>; the strike in passing is a <see cref="GhoulStruck"/>.
/// </summary>
public sealed record GhoulLeapAnnounced(int GhoulId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> takes off; <paramref name="Aim"/> is the point it leaps at, which no longer moves.</summary>
public sealed record GhoulLeapt(int GhoulId, Vector3 Aim) : GameEvent;

/// <summary>
/// The leap of ghoul <paramref name="GhoulId"/> is off before its strike, on the floor or in the air: a stagger, a stun, a counter, its death,
/// or there is no room for it any more.
/// </summary>
public sealed record GhoulLeapBrokenOff(int GhoulId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> is on the floor again after a leap and runs on.</summary>
public sealed record GhoulLeapLanded(int GhoulId) : GameEvent;

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> took <paramref name="Damage"/> (issue #334); <paramref name="Critical"/> for a hit on the skull or by a boon.</summary>
public sealed record CrossbowSkeletonHit(int SkeletonId, int Damage, bool Critical = false) : GameEvent
{
    /// <summary>How it was dealt (issue #771): a burn pulse is no reason to flash, flinch or cry out.</summary>
    public DamageKind Kind { get; init; }
}

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> reached 0 health and falls apart.</summary>
public sealed record CrossbowSkeletonDied(int SkeletonId) : GameEvent;

/// <summary>
/// Crossbow skeleton <paramref name="SkeletonId"/> starts to span its crossbow (issue #334). The shot follows exactly
/// <see cref="CrossbowSkeletonBalance.WindUpTime"/> later (<see cref="CrossbowSkeletonShot"/>) unless it breaks off
/// (<see cref="CrossbowSkeletonBrokeOff"/>). For the announcement's sound.
/// </summary>
public sealed record CrossbowSkeletonWindUp(int SkeletonId) : GameEvent;

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> gives up a shot it has announced: a player came too near, or it is stunned.</summary>
public sealed record CrossbowSkeletonBrokeOff(int SkeletonId) : GameEvent;

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> shoots a bolt from <paramref name="Origin"/> along <paramref name="Direction"/> (length 1); the world lets it fly.</summary>
public sealed record CrossbowSkeletonShot(int SkeletonId, Vector3 Origin, Vector3 Direction) : GameEvent;

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> puts a foot down; <paramref name="Running"/> while it backs away.</summary>
public sealed record CrossbowSkeletonStepped(int SkeletonId, bool Running) : GameEvent;

/// <summary>Crossbow skeleton <paramref name="SkeletonId"/> turns round to run from players who are too near (issue #1559). For its sound.</summary>
public sealed record CrossbowSkeletonTurnedToFlee(int SkeletonId) : GameEvent;

/// <summary>Crypt warden <paramref name="WardenId"/> took <paramref name="Damage"/> (issue #335); <paramref name="Critical"/>: into the open wound on its back (issue #1802), or through a damage rule that makes body hits critical (boons, issue #1551).</summary>
public sealed record CryptWardenHit(int WardenId, int Damage, bool Critical = false) : GameEvent
{
    /// <summary>How it was dealt (issue #771): a burn pulse is no reason to flash, flinch or cry out.</summary>
    public DamageKind Kind { get; init; }
}

/// <summary>Crypt warden <paramref name="WardenId"/> reached 0 health.</summary>
public sealed record CryptWardenDied(int WardenId) : GameEvent;

/// <summary>
/// The loot of crypt warden <paramref name="WardenId"/> fell from his belt (issue #1546), a while after his death, where
/// he stood at <paramref name="Position"/> looking along <paramref name="Facing"/>. <paramref name="LootIds"/> and
/// <paramref name="PickupIds"/> name what came down; each has its own drop event too. For the picture.
/// </summary>
public sealed record CryptWardenLootFell(
    int WardenId, Vector3 Position, Vector3 Facing, IReadOnlyList<int> LootIds, IReadOnlyList<int> PickupIds) : GameEvent;

/// <summary>
/// Crypt warden <paramref name="WardenId"/> starts to draw back for its wide blow (issue #335). The blow follows exactly
/// <see cref="CryptWardenBalance.WindUpTime"/> later (<see cref="CryptWardenStruck"/>) unless a stun breaks it off. For
/// the animation and the sound of its own, which come as issues of their own.
/// </summary>
public sealed record CryptWardenWindUp(int WardenId) : GameEvent;

/// <summary>Crypt warden <paramref name="WardenId"/> sweeps its pole (issue #335); <paramref name="Hit"/> tells whether the blow landed.</summary>
public sealed record CryptWardenStruck(int WardenId, bool Hit) : GameEvent;

/// <summary>
/// Crypt warden <paramref name="WardenId"/> plants its staff and starts the announcement of its light ring (issue #1332). The
/// ring goes out exactly <see cref="CryptWardenBalance.RingWindUpTime"/> later (<see cref="CryptWardenRingReleased"/>) unless it
/// dies (<see cref="CryptWardenDied"/>) or the announcement is broken off first (<see cref="CryptWardenRingBroken"/>). For sound and effect.
/// </summary>
public sealed record CryptWardenRingWindUp(int WardenId) : GameEvent
{
    /// <summary>Ticks from the tick of this event to the tick the ring goes out, unless it never does (issue #1608).</summary>
    public int TicksToRelease { get; init; }
}

/// <summary>
/// Crypt warden <paramref name="WardenId"/> breaks off the announcement of its light ring while it lives (issue #1608): it was
/// stunned, or the player it went after died. No ring comes from that announcement. Its death is <see cref="CryptWardenDied"/>.
/// </summary>
public sealed record CryptWardenRingBroken(int WardenId) : GameEvent;

/// <summary>
/// The light ring of crypt warden <paramref name="WardenId"/> goes out (issue #1332): it hurt <paramref name="PlayersHit"/>
/// players and healed <paramref name="AlliesHealed"/> other enemies (one <see cref="CryptWardenRingHealed"/> each).
/// </summary>
public sealed record CryptWardenRingReleased(int WardenId, int PlayersHit, int AlliesHealed) : GameEvent;

/// <summary>The ring of crypt warden <paramref name="WardenId"/> gave enemy <paramref name="AllyId"/> <paramref name="Amount"/> health back (issue #1332); <see cref="GameEvent.Place"/> is where the ally stands.</summary>
public sealed record CryptWardenRingHealed(int WardenId, int AllyId, int Amount) : GameEvent;

/// <summary>
/// Crypt warden <paramref name="WardenId"/> starts to call ghouls (issue #1567). They rise exactly
/// <see cref="CryptWardenBalance.SummonWindUpTime"/> later (<see cref="CryptWardenSummoned"/>) unless it dies
/// (<see cref="CryptWardenDied"/>) or the call is broken off first (<see cref="CryptWardenSummonBroken"/>). For sound and picture.
/// </summary>
public sealed record CryptWardenSummonWindUp(int WardenId) : GameEvent
{
    /// <summary>Ticks from the tick of this event to the tick the ghouls rise, unless they never do.</summary>
    public int TicksToCall { get; init; }
}

/// <summary>
/// Crypt warden <paramref name="WardenId"/> breaks off its call while it lives (issue #1567): it was stunned or countered, or
/// the player it went after died. No ghoul comes from that announcement.
/// </summary>
public sealed record CryptWardenSummonBroken(int WardenId) : GameEvent;

/// <summary>The ghouls <paramref name="GhoulIds"/> that crypt warden <paramref name="WardenId"/> called start to rise (issue #1567) - none if there was no place left.</summary>
public sealed record CryptWardenSummoned(int WardenId, IReadOnlyList<int> GhoulIds) : GameEvent;

/// <summary>The cracked wall <paramref name="DoorId"/> was broken open by player <paramref name="PlayerId"/>'s charged blade strike.</summary>
public sealed record WallBroken(int DoorId, int PlayerId) : GameEvent;

/// <summary>
/// The cracked wall <paramref name="DoorId"/> took a charged strike of player <paramref name="PlayerId"/> while its room
/// was still fighting (issue #985): it crumbles but stays standing, and falls (<see cref="WallBroken"/>) when the room is
/// cleared. One event per wall; further blows say nothing. It has no sound yet - the crumbling comes with the audio track (#1052).
/// </summary>
public sealed record WallCrumbled(int DoorId, int PlayerId) : GameEvent;

/// <summary>Door <paramref name="DoorId"/> was opened.</summary>
public sealed record DoorOpened(int DoorId) : GameEvent;

/// <summary>Room <paramref name="RoomIndex"/> became an arena: grates fell at all its doors, its enemies woke up.</summary>
public sealed record RoomSealed(int RoomIndex) : GameEvent;

/// <summary>
/// Wave <paramref name="Wave"/> (0 = the first) of combat room <paramref name="RoomIndex"/> starts coming out of the floor
/// and the ceiling (issue #424): the enemies <paramref name="EnemyIds"/>. No sound yet - a new kind of sound needs a
/// listening test first.
/// </summary>
public sealed record WaveEmerged(int RoomIndex, int Wave, IReadOnlyList<int> EnemyIds) : GameEvent;

/// <summary>
/// The portcullis of door <paramref name="DoorId"/> starts to move (issue #558): down when <paramref name="Falling"/>,
/// else up. One event per door; <see cref="GameEvent.Place"/> is the middle of the door's cell. Heard from there (issue
/// #558): iron sliding on stone, falling or rising.
/// </summary>
public sealed record GrateStarted(int DoorId, bool Falling) : GameEvent;

/// <summary>
/// The boss door <paramref name="DoorId"/> starts to swing (issue #566): shut when <paramref name="Closing"/> (its boss
/// room sealed), else open (a player opened it, or the boss room was cleared). One event per door, however many cells
/// it fills; <see cref="GameEvent.Place"/> is the middle of the doorway. Heard from there (issue #569): rumbling with the
/// slam at the hard stop when closing, grinding over rubble when opening.
/// </summary>
public sealed record DoorSwingStarted(int DoorId, bool Closing) : GameEvent;

/// <summary>All enemies of room <paramref name="RoomIndex"/> are dead: its grates rise.</summary>
public sealed record RoomCleared(int RoomIndex) : GameEvent;

/// <summary>The boss room is cleared: the run is won.</summary>
public sealed record RunWon : GameEvent;

/// <summary>Gorm <paramref name="GormId"/> took <paramref name="Damage"/> (critical: a shot at his head).</summary>
public sealed record GormHit(int GormId, int Damage, bool Critical = false) : GameEvent
{
    /// <summary>How it was dealt (issue #771): a burn pulse is no reason to flash, flinch or cry out.</summary>
    public DamageKind Kind { get; init; }
}

/// <summary>Gorm <paramref name="GormId"/> starts winding up <paramref name="Attack"/> - the warning.</summary>
public sealed record GormWindUp(int GormId, GormAttack Attack) : GameEvent;

/// <summary>Gorm's hammer struck the floor: its shock wave starts.</summary>
public sealed record GormSlammed(int GormId) : GameEvent;

/// <summary>The shock wave hit player <paramref name="PlayerId"/> (who was on the ground).</summary>
public sealed record ShockwaveHit(int PlayerId) : GameEvent;

/// <summary>Gorm's chain starts its sweep - the end of his wind-up (issue #298, for the sound of the chain).</summary>
public sealed record GormSwingStarted(int GormId) : GameEvent;

/// <summary>Gorm's chain swung round; <paramref name="Hit"/> tells whether it hit anyone. Comes at the end of the sweep.</summary>
public sealed record GormSwung(int GormId, bool Hit) : GameEvent;

/// <summary>
/// A blow of Gorm (chain swing or shock wave) struck <paramref name="Column"/> (issue #590): it has now taken
/// <paramref name="Hits"/> of the <paramref name="HitsToBreak"/> it can bear. Comes once per attack and column, also
/// for the blow that breaks it (then <see cref="ColumnBroke"/> follows).
/// </summary>
public sealed record ColumnHit(Column Column, int Hits, int HitsToBreak) : GameEvent;

/// <summary>
/// <paramref name="Column"/> broke under its last blow (issue #590) or at once under Gorm's charge (issue #1232): from
/// the next attack on it gives no cover and the way through its place is free.
/// </summary>
public sealed record ColumnBroke(Column Column) : GameEvent;

/// <summary>
/// Gorm's aim locked onto <paramref name="Aim"/> (issue #437): he stands rigid until the throw - stopping or dodging now
/// escapes. Silent for now (the clack comes later with a listening test); drawn as dust at his foot.
/// </summary>
public sealed record GormHookLocked(int GormId, Vector3 Aim) : GameEvent;

/// <summary>Gorm threw his hook from <paramref name="From"/> along <paramref name="Direction"/>.</summary>
public sealed record GormThrew(int GormId, Vector3 From, Vector3 Direction) : GameEvent;

/// <summary>The hook hit player <paramref name="PlayerId"/>: they are pulled to Gorm.</summary>
public sealed record HookHit(int PlayerId) : GameEvent;

/// <summary>
/// The hook hit a wall or pillar at <paramref name="At"/> (or flew its range): it falls and lies on the floor
/// (<see cref="Gorm.LyingHook"/>) until his pause ends and the chain draws it back.
/// </summary>
public sealed record HookStopped(Vector3 At) : GameEvent;

/// <summary>Gorm's hammer blow hit nobody: the club is stuck - he takes double damage for a while.</summary>
public sealed record ClubStuck(int GormId) : GameEvent;

/// <summary>Gorm pulled his club free again.</summary>
public sealed record ClubFreed(int GormId) : GameEvent;

/// <summary>Gorm fell to half his health: he roars (head back, the ground trembles) - phase 2 begins.</summary>
public sealed record GormRoared(int GormId) : GameEvent;

/// <summary>
/// His jaw is wide open in the roar of phase 2 (<see cref="GormRoared"/> was the first tick, he was still ducking):
/// the roar is heard and the ground trembles from here (issue #1241). Once per roar, never if he dies or the roar ends before.
/// </summary>
public sealed record GormRoarBroke(int GormId) : GameEvent;

/// <summary>A stone comes loose from the ceiling: its shadow appears at <paramref name="At"/> on the floor.</summary>
public sealed record StoneFalling(Vector3 At) : GameEvent;

/// <summary>The stone struck the floor at <paramref name="At"/>.</summary>
public sealed record StoneLanded(Vector3 At) : GameEvent;

/// <summary>A falling stone hit player <paramref name="PlayerId"/>.</summary>
public sealed record StoneHit(int PlayerId) : GameEvent;

/// <summary>Gorm <paramref name="GormId"/> is dead.</summary>
public sealed record GormDied(int GormId) : GameEvent;

/// <summary>
/// Gorm <paramref name="GormId"/> put a heavy foot down while walking (issue #298): one every
/// <see cref="Gorm.StepLength"/> he covers. Only for the sound - it changes nothing.
/// </summary>
public sealed record GormStepped(int GormId) : GameEvent;

/// <summary>Gorm <paramref name="GormId"/> ended his charge's warning and starts to run (issue #1231).</summary>
public sealed record GormChargeStarted(int GormId) : GameEvent;

/// <summary>Gorm's charge ran into player <paramref name="PlayerId"/> (issue #1231): damage and a knock away from him.</summary>
public sealed record GormChargeHit(int GormId, int PlayerId) : GameEvent;

/// <summary>
/// Gorm's charge ran into a wall or another obstacle (issue #1231) - into <paramref name="Column"/> if it was a column,
/// otherwise null. In a world a column never stops him: it breaks at once (<see cref="ColumnBroke"/>, issue #1232); only
/// a Gorm acting without column wear crashes into one.
/// </summary>
public sealed record GormChargeCrashed(int GormId, Column? Column) : GameEvent;

/// <summary>A player entered the boss room while Gorm lives: the boss fight begins (his health bar shows).</summary>
public sealed record BossFightStarted : GameEvent;

/// <summary>
/// The sealed boss room was cleared - its boss is dead: the boss fight is over (issue #552, the music goes back to the
/// level's own). A boss room entered with its boss already dead started no fight and ends none.
/// </summary>
public sealed record BossFightEnded : GameEvent;

/// <summary>The spiral staircase starts rising in the middle of the boss room.</summary>
public sealed record StairsRose : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> climbed the stairs: the run is won.</summary>
public sealed record StairsClimbed(int PlayerId) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> stepped onto teleporter <paramref name="TeleporterId"/> for the first time: it is unlocked for all.
/// <see cref="GameEvent.Place"/> is the teleporter, heard from there (issue #854).
/// </summary>
public sealed record TeleporterUnlocked(int TeleporterId, int PlayerId, System.Numerics.Vector3 Position) : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> travelled from teleporter <paramref name="FromId"/> (at <paramref name="From"/>) to
/// teleporter <paramref name="ToId"/> (at <paramref name="To"/>). <see cref="GameEvent.Place"/> is the place left
/// (<paramref name="From"/>); the traveller hears the departure in the middle, everyone else from there (issue #854).
/// Travelling from the map (issue #980) a player need not stand on a teleporter: then <paramref name="FromId"/> is null
/// and <paramref name="From"/> is where they stood. The arrival follows in the same tick as <see cref="PlayerArrived"/>.
/// </summary>
public sealed record PlayerTeleported(
    int PlayerId, int? FromId, int ToId, System.Numerics.Vector3 From, System.Numerics.Vector3 To) : GameEvent, IPlayerSound;

/// <summary>
/// Player <paramref name="PlayerId"/> arrived at teleporter <paramref name="TeleporterId"/> (issue #854): the second half
/// of a journey, in the same tick as its <see cref="PlayerTeleported"/>. <see cref="GameEvent.Place"/> is the teleporter
/// arrived at; the traveller hears it in the middle, everyone else from there.
/// </summary>
public sealed record PlayerArrived(int PlayerId, int TeleporterId) : GameEvent, IPlayerSound;

/// <summary>Every player is dead before the run was won.</summary>
public sealed record RunLost : GameEvent;

/// <summary>
/// Player <paramref name="PlayerId"/> set down <paramref name="Foot"/>: they walked one step length on the ground
/// (issue #267). Never in the air or while standing.
/// </summary>
public sealed record PlayerStepped(int PlayerId, Foot Foot) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/> took <paramref name="Damage"/>.</summary>
public sealed record PlayerHit(int PlayerId, int Damage) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> reached 0 health.</summary>
public sealed record PlayerDied(int PlayerId) : GameEvent;

/// <summary>
/// The Ashen Heart of player <paramref name="PlayerId"/> broke instead of letting the player die (issue #196): the player
/// goes on, the heart is back in the loot pool. No sound yet.
/// </summary>
public sealed record AshenHeartBroke(int PlayerId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> reached 0 health and dies.</summary>
public sealed record GhoulDied(int GhoulId) : GameEvent;

/// <summary>Training dummy <paramref name="DummyId"/> reached 0 health and falls over.</summary>
public sealed record DummyKnockedDown(int DummyId) : GameEvent;

/// <summary>Training dummy <paramref name="DummyId"/> stands up again with full health.</summary>
public sealed record DummyStoodUp(int DummyId) : GameEvent;

/// <summary>Player <paramref name="PlayerId"/> jumped off the ground (every jump, also a queued or perfect one; issue #291).</summary>
public sealed record PlayerJumped(int PlayerId) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/> started an air dash (issue #291).</summary>
public sealed record PlayerDashed(int PlayerId) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/> started a dodge on the ground (issue #291).</summary>
public sealed record PlayerDodged(int PlayerId) : GameEvent, IPlayerSound;

/// <summary>
/// Player <paramref name="PlayerId"/> came down on the ground after a stay in the air (issue #291).
/// <paramref name="FallHeight"/>: metres from the highest point of that stay down to where the feet are now -
/// small for a step down, about the jump height for a normal jump. Every landing comes; whether it is loud
/// enough to be heard is up to the presentation.
/// </summary>
public sealed record PlayerLanded(int PlayerId, float FallHeight) : GameEvent, IPlayerSound;

/// <summary>Player <paramref name="PlayerId"/>'s consecrated ammunition ran out by itself (issue #291).</summary>
public sealed record ConsecrationEnded(int PlayerId) : GameEvent;

/// <summary>Ghoul <paramref name="GhoulId"/> noticed player <paramref name="PlayerId"/> and starts chasing (once per noticing; issue #291).</summary>
public sealed record GhoulNoticed(int GhoulId, int PlayerId) : GameEvent;

/// <summary>
/// Bat <paramref name="BatId"/> beat its wings once, its body's middle at <paramref name="At"/> (issue #297): every
/// <see cref="Bat.FlapInterval"/> while it is awake and alive, never while it hangs still unnoticed. Only for the
/// sound - which flaps are near enough to be heard is up to the presentation.
/// </summary>
public sealed record BatFlapped(int BatId, Vector3 At) : GameEvent;

/// <summary>
/// Player <paramref name="SourcePlayerId"/> put a status effect of <paramref name="Kind"/> on target
/// <paramref name="TargetId"/> (issue #504) - also when it only refreshed one that already lasted.
/// <para>
/// The event names who applied it this time, not who the effect counts for: a shorter refresh keeps the longer
/// effect and its source. Whoever needs the source (e.g. to credit a kill in co-op) reads <c>Status.Get</c> of the
/// target, not this event.
/// </para>
/// </summary>
public sealed record StatusApplied(int TargetId, StatusKind Kind, int SourcePlayerId) : GameEvent;

/// <summary>The status effect of <paramref name="Kind"/> on target <paramref name="TargetId"/> ran out (issue #504).</summary>
public sealed record StatusEnded(int TargetId, StatusKind Kind) : GameEvent;
