using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A target that belongs to a room and fights the players: a ghoul, a bat, Gorm (not a training dummy). The world
/// lists every kind once (<c>GameWorld.Enemies</c>); what applies to all of them - belonging to a room, being pushed out
/// of a doorway that shuts (issue #572), being dead, hidden or out (issue #580) - goes through that list and this
/// interface, so a new kind of enemy cannot be forgotten there.
/// </summary>
internal interface IEnemy : ITarget
{
    /// <summary>True once it is beaten: it no longer counts for clearing its room or taking a cell there.</summary>
    bool IsDead { get; }

    /// <summary>
    /// True while it still waits inside the floor or the ceiling of a combat room (issue #424) - it wakes only when its
    /// wave comes out. An enemy that never hides (Gorm) is never hidden.
    /// </summary>
    bool IsHidden { get; }

    /// <summary>
    /// True once it is fully out (issue #424: while it comes out it does not attack). Only then does it act. An enemy
    /// that never hides (Gorm) is always out.
    /// </summary>
    bool IsOut { get; }

    /// <summary>
    /// True in the tick it comes out: its own tick, after the world's checks, makes it <see cref="IsOut"/>. No rule asks
    /// for it since issue #1573 (an enemy stays where it comes out). Never for an enemy that never hides (Gorm).
    /// </summary>
    bool ComesOutThisTick { get; }

    /// <summary>
    /// True if it is after <paramref name="player"/>: it has seen them, or it was hit and has not chosen a target yet
    /// (a blow that knocks it back or stuns it does not let it look around). It stays so until that player dies. Whether
    /// it still sleeps the world knows (<see cref="GameWorld.IsAsleep"/>). No travel from the map while somebody is
    /// after you (issue #980).
    /// </summary>
    bool HasNoticed(Player player);

    /// <summary>The status effects it carries (issue #504); the world counts them down every tick.</summary>
    StatusEffects Status { get; }

    /// <summary>
    /// Its stagger from a charged melee blow (issue #1086); the world starts it and counts it down every tick, the enemy only
    /// asks whether it staggers. How long: its row in <see cref="WeightClasses"/>.
    /// </summary>
    Stagger Stagger { get; }

    /// <summary>True while nothing can stop it (a ghoul in its leap, issue #1581): a stagger waits until it can, and then lasts in full.</summary>
    bool StaggerWaits => false;

    /// <summary>
    /// When it can be countered (issue #1087): the world asks it for the blow, the picture for the star. Closed for good
    /// unless a kind says otherwise together with its <see cref="BreakOffAttack"/> (Gorm is never countered).
    /// </summary>
    CounterWindow CounterWindow => default;

    /// <summary>
    /// A counter (issue #1087): breaks off the attack it announces right now - the attack does not come, and afterwards it
    /// goes on as after a stun. Returns false, and changes nothing, if it announces none, or if nothing breaks off its
    /// attacks (Gorm). Only what is still announced counts, not an attack already under way (the dive of a bat).
    /// </summary>
    bool BreakOffAttack(ICollection<GameEvent> events);

    /// <summary>
    /// From now on it asks <paramref name="turns"/> before every attack whether it may begin (issue #1403); the world says so
    /// when it is made. An enemy that was never told attacks whenever it likes, and so does a kind that leaves this out (Gorm).
    /// </summary>
    void TakeTurns(AttackTurns turns)
    {
    }

    /// <summary>
    /// In how many of its own ticks the attack it has begun lands on a player who stands still (1: in the next one), or null
    /// if it has begun none. Goes together with <see cref="TakeTurns"/> (issue #1403).
    /// </summary>
    int? TicksToImpact => null;

    /// <summary>
    /// Where it is drawn (issue #506: the status display follows it): sunk into the floor or the ceiling while it is
    /// hidden or coming out; an enemy that never hides (Gorm) is drawn where it is.
    /// </summary>
    Vector3 ShownPosition { get; }

    /// <summary>Puts it somewhere else at once, without walking there.</summary>
    void PlaceAt(Vector3 position);

    /// <summary>
    /// The cell below a player it cannot get to where it waits for him, or that it goes to for that (issue #535); null: none.
    /// The others keep out of it.
    /// </summary>
    (int X, int Z)? WaitingCell => null;

    /// <summary>
    /// Puts it over the point <paramref name="floor"/> (the middle of a cell, at its floor) and hides it there, the
    /// way of its kind (issues #424 and #445): a ghoul inside the floor, a bat - at its hovering height - inside the
    /// ceiling of that cell in <paramref name="level"/>. An enemy that never hides (Gorm) stays where and as it is.
    /// </summary>
    void HideAt(World.Level level, Vector3 floor);

    /// <summary>Lets it come out of its hiding place over <paramref name="ticks"/> ticks (a wave comes out, issue #424). Nothing for an enemy that never hides.</summary>
    void Emerge(int ticks);

    /// <summary>
    /// Its push from a heavy blow or a pull (club, whip) - null if nothing moves it (Gorm stands firm). The world
    /// starts it; the enemy slides while it lasts.
    /// </summary>
    Knockback? Knockback { get; }

    /// <summary>
    /// True for an enemy that stands firm against every push of a weapon and that only a counter hurls back (issue #1087):
    /// the crypt warden, the crossbow skeleton. An enemy that flies into it shoves it all the same (issue #1035).
    /// Whether the whip still pulls it in: <see cref="CanBePulled"/>.
    /// </summary>
    bool OnlyCountersMoveIt => false;

    /// <summary>
    /// True if a weapon that pulls (the whip) drags it in, countered or not. As a rule whoever a push moves; the crossbow
    /// skeleton is pulled although no push moves it (issue #334) - that is the answer to an enemy that runs away and shoots.
    /// </summary>
    bool CanBePulled => !OnlyCountersMoveIt;

    /// <summary>The step it gets over when it is pulled (<see cref="PullPath"/>): a walker a player's step, a flier any.</summary>
    float StepHeight { get; }

    /// <summary>True if it moves on the floor: pulled, it stops at the edge of a pit. A flier keeps its height.</summary>
    bool WalksOnTheFloor { get; }

    /// <summary>
    /// What kind of foe it is for the health bar over its head (issues #1279, #1315): ordinary, elite, elite plus or the boss.
    /// Decided by its kind and variant, never by anything that changes while it fights.
    /// </summary>
    EnemyClass Class { get; }

    /// <summary>Its health now; 0 when dead.</summary>
    int Health { get; }

    /// <summary>Its health at full strength.</summary>
    int MaxHealth { get; }

    /// <summary>
    /// Gives it back up to <paramref name="amount"/> health, never above <see cref="MaxHealth"/> (issue #1332: the crypt
    /// warden's ring). Returns what it really got; 0 if it is dead or already at full strength (and for a kind that cannot be healed: the default).
    /// </summary>
    int Heal(int amount) => 0;

    /// <summary>
    /// Whether the crypt warden's ring may heal it (issue #1332). False unless a kind says so together with its <see cref="Heal"/>
    /// (a kind that gives nothing back must not shorten the ring's pause); Gorm keeps what the player took off him.
    /// </summary>
    bool CanBeHealed => false;

    /// <summary>How high above <see cref="ShownPosition"/> the middle of its body is (metres): where a line of sight to it aims.</summary>
    float BodyMiddleHeight => 0.8f;

    /// <summary>
    /// True for an enemy another one called during the fight (issue #1567: the ghouls of the crypt warden). It fights and
    /// holds its room like any other, but its death gives no experience, counts for no multi-kill and leaves nothing behind.
    /// </summary>
    bool IsSummoned => false;

    /// <summary>The experience its death gives the one who beat it (from balance.json); 0 if it gives none (Gorm).</summary>
    int Experience { get; }
}
