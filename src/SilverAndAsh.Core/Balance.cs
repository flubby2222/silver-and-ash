using System.Collections.Frozen;

namespace SilverAndAsh.Core;

/// <summary>
/// All balancing values - health, damage, cooldowns, speeds, times, ranges - in one immutable object.
/// The game world gets one and hands its parts to everything it creates. There is no static, changeable copy:
/// every world can have its own values (online co-op rule 4), and tests can try other values easily:
/// <c>Balance.Default with { Ghoul = Balance.Default.Ghoul with { Speed = 2f } }</c>.
/// <para>Body sizes and controls are not balancing - see <see cref="BodySizes"/> and <see cref="ControlSettings"/>.</para>
/// </summary>
public sealed record Balance
{
    /// <summary>The standard values of the game.</summary>
    public static Balance Default { get; } = new();

    /// <summary>The player character.</summary>
    public PlayerBalance Player { get; init; } = new();

    /// <summary>The silver blade: a quarter more reach than the club (playtest of 19.11.2026, #425).</summary>
    public MeleeBalance Blade { get; init; } = new() { Range = 2.5f, Angle = 60f };

    /// <summary>The club (decision record 0008): slower than the blade, harder, and it knocks enemies back.</summary>
    public MeleeBalance Club { get; init; } = new()
    {
        Cooldown = 0.55f,
        Damage = 50,
        Knockback = 1.5f,   // issue #1023: a plain swing leaves a ghoul in reach of the next one (before: 3 m)
        ChargedKnockback = 6f,
    };

    /// <summary>
    /// The hunter's axe (Epic, decision record 0008, issue #201): about half as quick as the blade, about twice its
    /// damage, a much wider cone that hits several enemies at once. Provisional values for the next balancing round.
    /// </summary>
    public MeleeBalance HuntersAxe { get; init; } = new()
    {
        Cooldown = 0.8f,
        Damage = 80,
        ChargeTime = 1.2f,
        Range = 2.5f,
        Angle = 150f,
    };

    /// <summary>
    /// The whip (Legendary since issue #1799, decision record 0008, issue #202): reaches more than twice as far as the blade in a narrow cone,
    /// medium damage - less up close, more at the end of its reach (issue #1044) - and every hit pulls a ghoul or bat in until it stands <see cref="MeleeBalance.PullTo"/> in front
    /// of the one who swung it. Provisional values for the next balancing round.
    /// </summary>
    public MeleeBalance Whip { get; init; } = new()
    {
        Cooldown = 0.7f,
        Damage = 45,
        ChargeTime = 1f,
        Range = 6f,
        Angle = 30f,
        NearDamage = 0.7f,
        FarDamage = 1.25f,
        ConeStartBehind = 2f,
        KnockbackTime = 0.3f,
        PullTo = 1.5f,
    };

    /// <summary>The values of melee weapon <paramref name="kind"/>.</summary>
    public MeleeBalance Melee(Gameplay.WeaponKind kind) => kind switch
    {
        Gameplay.WeaponKind.Club => Club,
        Gameplay.WeaponKind.HuntersAxe => HuntersAxe,
        Gameplay.WeaponKind.Whip => Whip,
        _ => Blade,
    };

    /// <summary>The pistol with silver bullets.</summary>
    public RangedBalance Pistol { get; init; } = new();

    /// <summary>The rifle (Rare, decision record 0008): heavy, aimed shots that go through one enemy into the next.</summary>
    public RangedBalance Rifle { get; init; } = new()
    {
        Damage = 80,
        Range = 80f,
        Cooldown = 1.4f,
        MagazineSize = 4,
        ReloadTime = 2.5f,
        Pierce = 1,
    };

    /// <summary>The blunderbuss (Rare, decision record 0008): a cone of pellets, devastating up close, useless far away.</summary>
    public RangedBalance Blunderbuss { get; init; } = new()
    {
        Damage = 12,
        Range = 12f,
        Cooldown = 0.5f,
        MagazineSize = 1,
        ReloadTime = 1.8f,
        Pellets = 9,
        Spread = 20f,
    };

    /// <summary>
    /// The stake crossbow (Vampiric, decision record 0008, issue #203): one stake per load that runs through a whole row
    /// of enemies with the same damage in each - only a wall or a column stops it - and a slow reload. Provisional
    /// values until the playtest.
    /// </summary>
    public RangedBalance StakeCrossbow { get; init; } = new()
    {
        Damage = 180,
        Range = 60f,
        Cooldown = 0.5f,
        MagazineSize = 1,
        ReloadTime = 3f,
        Pierce = 4,
    };

    /// <summary>
    /// The throwing knives (Vampiric, decision record 0008, issue #204): heavy damage, a low rate of fire, a few knives
    /// to a hand. A knife flies (<see cref="Gameplay.ThrownKnife"/>) instead of hitting at once and sticks in the first thing it
    /// meets, so <see cref="RangedBalance.Pierce"/> must stay 0; <see cref="RangedBalance.Range"/> is how far it flies.
    /// Provisional values until the playtest.
    /// </summary>
    public RangedBalance ThrowingKnives { get; init; } = new()
    {
        Damage = 90,
        Range = 40f,
        Cooldown = 1f,
        MagazineSize = 3,
        ReloadTime = 2f,
    };

    /// <summary>How a thrown knife flies and how many stay stuck (issue #204).</summary>
    public ThrownBalance KnifeFlight { get; init; } = new();

    /// <summary>How wide the shots of the players' weapons are, for enemies and for the level (issue #1028).</summary>
    public ShotWidthsBalance ShotWidths { get; init; } = new();

    /// <summary>The values of ranged weapon <paramref name="kind"/>.</summary>
    public RangedBalance Ranged(Gameplay.WeaponKind kind) => kind switch
    {
        Gameplay.WeaponKind.Rifle => Rifle,
        Gameplay.WeaponKind.Blunderbuss => Blunderbuss,
        Gameplay.WeaponKind.StakeCrossbow => StakeCrossbow,
        Gameplay.WeaponKind.ThrowingKnives => ThrowingKnives,
        _ => Pistol,
    };

    /// <summary>
    /// How a shot of ranged weapon <paramref name="kind"/> flies, or null if it hits at once like a bullet. The table
    /// that decides between the two: a weapon in here throws real projectiles.
    /// </summary>
    public ThrownBalance? Thrown(Gameplay.WeaponKind kind) => kind switch
    {
        Gameplay.WeaponKind.ThrowingKnives => KnifeFlight,
        _ => null,
    };

    /// <summary>The training dummy.</summary>
    public DummyBalance Dummy { get; init; } = new();

    /// <summary>The ghoul: a crawling enemy.</summary>
    public GhoulBalance Ghoul { get; init; } = new();

    /// <summary>The leap of the stronger ghoul (issue #1581).</summary>
    public GhoulLeapBalance GhoulLeap { get; init; } = new();

    /// <summary>The crypt warden: a slow, heavy enemy with a wide blow (issue #335).</summary>
    public CryptWardenBalance CryptWarden { get; init; } = new();

    /// <summary>The crossbow skeleton: keeps its distance and shoots a slow bolt (issue #334).</summary>
    public CrossbowSkeletonBalance CrossbowSkeleton { get; init; } = new();

    /// <summary>Gorm, the Chained: the troll, boss of level 0 (decision record 0007).</summary>
    public GormBalance Gorm { get; init; } = new();

    /// <summary>The vampire bat: a small flying enemy.</summary>
    public BatBalance Bat { get; init; } = new();

    /// <summary>The bat's blood bolt: a flying projectile you can dodge.</summary>
    public BloodBoltBalance BloodBolt { get; init; } = new();

    /// <summary>Experience for kills and how much each level needs.</summary>
    public ExperienceBalance Experience { get; init; } = new();

    /// <summary>What the bonuses chosen after a level up give.</summary>
    public BoonBalance Boons { get; init; } = new();

    /// <summary>What killed enemies leave behind.</summary>
    public DropsBalance Drops { get; init; } = new();

    /// <summary>How much silver killed enemies leave behind.</summary>
    public SilverBalance Silver { get; init; } = new();

    /// <summary>How often keys drop.</summary>
    public KeysBalance Keys { get; init; } = new();

    /// <summary>Stronger variants of the enemy kinds (issue #336): how often, how tough, how hard, what they drop.</summary>
    public VariantsBalance Variants { get; init; } = new();

    /// <summary>Chests: where they stand, which tier, how often locked, what is inside.</summary>
    public ChestsBalance Chests { get; init; } = new();

    /// <summary>Equipment as loot: how a draw from the loot pool chooses (see <see cref="Gameplay.LootPool"/>).</summary>
    public LootBalance Loot { get; init; } = new();

    /// <summary>Doors: how long they take to swing open.</summary>
    public DoorsBalance Doors { get; init; } = new();

    /// <summary>Portcullises (issue #540): how long one takes to fall and to rise.</summary>
    public GratesBalance Grates { get; init; } = new();

    /// <summary>Sirius' Relief (issue #438): how often a level has one and how wide it stands.</summary>
    public WellBalance Well { get; init; } = new();

    /// <summary>Free-standing columns (issue #539): how much room they must leave to walls, doors and each other.</summary>
    public ColumnsBalance Columns { get; init; } = new();

    /// <summary>Breaking props (issue #1443): how much they take, what they hold and how a crate falls.</summary>
    public PropsBalance Props { get; init; } = new();

    /// <summary>Teleporters at special places (issue #436): how near a player must come.</summary>
    public TeleportersBalance Teleporters { get; init; } = new();

    /// <summary>Directional sound (issue #491): how far a sound carries, how it fades and how far it goes to one side.</summary>
    public HearingBalance Hearing { get; init; } = new();

    /// <summary>The music clock (issue #1204): how far ahead Core plans a change and when a fight is over.</summary>
    public MusicBalance Music { get; init; } = new();

    /// <summary>The blood vial: a consumable that heals.</summary>
    public BloodVialBalance BloodVial { get; init; } = new();

    /// <summary>Consecrated ammunition: a consumable that makes ranged weapons fire faster for a while.</summary>
    public ConsecratedAmmoBalance ConsecratedAmmo { get; init; } = new();

    /// <summary>How a level is put together from room templates.</summary>
    public LayoutBalance Layout { get; init; } = new();

    /// <summary>How many enemies the rooms get, depending on how far they are from the start.</summary>
    public DifficultyBalance Difficulty { get; init; } = new();

    /// <summary>Status effects that enemies carry for a while (issue #504).</summary>
    public StatusEffectsBalance StatusEffects { get; init; } = new();

    /// <summary>How long a charged melee blow staggers an enemy, by its weight class (issue #1086).</summary>
    public StaggerBalance Stagger { get; init; } = new();

    /// <summary>The counter: a stagger into an announced attack breaks it off and hurls the enemy back (issue #1087).</summary>
    public CounterBalance Counter { get; init; } = new();

    /// <summary>The attacks of several enemies on one player: how far apart they land (issue #1403).</summary>
    public AttackTurnsBalance AttackTurns { get; init; } = new();

    /// <summary>How the ghouls after one player spread round them (issue #1816).</summary>
    public SurroundBalance Surround { get; init; } = new();

    /// <summary>Players standing on props or ledges: how high up an enemy on the floor still hits them (issue #1780).</summary>
    public RaisedStandBalance RaisedStand { get; init; } = new();

    /// <summary>What the weight class of an enemy does to a push (issue #1087).</summary>
    public WeightBalance Weight { get; init; } = new();

    /// <summary>What an enemy hurled into stone or into another one takes (issue #1035).</summary>
    public ImpactBalance Impact { get; init; } = new();

    /// <summary>The combo of both hands: how long it waits and what its kills give (issue #1593).</summary>
    public ComboBalance Combo { get; init; } = new();

    /// <summary>Skills: how a player earns the points to learn them (issue #502).</summary>
    public SkillsBalance Skills { get; init; } = new();

    /// <summary>What the passive items do (decision record 0008, issue #195).</summary>
    public ItemsBalance Items { get; init; } = new();

    /// <summary>How the camera shakes with the class of a hit (issue #1021). Only the picture uses it.</summary>
    public HitShakeBalance HitShake { get; init; } = new();

    /// <summary>How the big enemies shake when a weapon hit lands (issue #1529). Only the picture uses it.</summary>
    public TrembleBalance Tremble { get; init; } = new();

    /// <summary>How the hunter's coat swings when its wearer walks and turns (issue #1135). Only the picture uses it.</summary>
    public CoatBalance Coat { get; init; } = new();

    /// <summary>Seconds between the death of all players and the restart of the level.</summary>
    public float RestartDelay { get; init; } = 2f;

    /// <summary>Seconds between the victory over the boss and the end screen (issue #869) - so the rising grates can be seen.</summary>
    public float VictoryDelay { get; init; } = 2f;
}

/// <summary>
/// What the passive items do (decision record 0008, issue #195). An item works for the player who carries it, from the
/// moment it is taken; the rules are in <see cref="Gameplay.ItemEffects"/>.
/// </summary>
public sealed record ItemsBalance
{
    /// <summary>Hunter's Boots: how much faster a player walks (0.1 = 10 % more top speed, on the ground and in the air).</summary>
    public float HuntersBootsSpeed { get; init; } = 0.1f;

    /// <summary>Iron Flask: how much more a blood vial heals (0.5 = 50 % more, rounded to whole health).</summary>
    public float IronFlaskHeal { get; init; } = 0.5f;

    /// <summary>Silver Rosary: health every kill gives back to the player who made it.</summary>
    public int SilverRosaryHeal { get; init; } = 3;

    /// <summary>Quickdraw Holster: how much shorter a reload of a ranged weapon takes (0.3 = 30 % less time). Below 1.</summary>
    public float QuickdrawHolsterReload { get; init; } = 0.3f;

    // Parry Shield (issue #196) has no value of its own: a swing shatters the blood bolts in its weapon's cone.

    /// <summary>Hunter's Eye: the critical damage it adds (0.5 = 50 percentage points, issue #1551).</summary>
    public float HuntersEyeCritDamage { get; init; } = 0.5f;

    /// <summary>
    /// Leech, the item (issue #196): the share of the damage dealt that heals (0.05 = 5 %). The weapon effect of the same
    /// name has its own share (<see cref="StatusEffectsBalance.Leech"/>); both save their fractions in the same place.
    /// </summary>
    public LeechBalance Leech { get; init; } = new() { Share = 0.05f };

    /// <summary>Ashen Heart: the health a player goes on with instead of dying (never above the player's maximum).</summary>
    public int AshenHeartHealth { get; init; } = 30;
}

/// <summary>
/// The combo of both hands (issue #1593, provisional until the playtest): every hit with the other hand counts one up,
/// and from a tier on every hit does more damage (<see cref="Gameplay.HandCombo"/>, issue #1797). The balancing file can
/// switch the tiers to more experience for every kill instead (<see cref="BonusIsDamage"/>).
/// </summary>
public sealed record ComboBalance
{
    /// <summary>
    /// Seconds a combo waits for the next hit on top of the cooldowns of both weapons in the hands (and of a reload).
    /// </summary>
    public float ExtraTime { get; init; } = 1f;

    /// <summary>
    /// What the tiers give: true (the rule) = more damage with every hit of both hands (the <c>...TierDamage</c> values)
    /// and no experience for it, false = more experience for every kill (the <c>...TierBonus</c> values) and no damage.
    /// </summary>
    public bool BonusIsDamage { get; init; } = true;

    /// <summary>From how many hits on the first tier counts.</summary>
    public int FirstTierHits { get; init; } = 3;

    /// <summary>What a kill gives on top at the first tier (0.25 = 25 % more experience).</summary>
    public float FirstTierBonus { get; init; } = 0.25f;

    /// <summary>What a hit does on top at the first tier (0.1 = 10 % more damage).</summary>
    public float FirstTierDamage { get; init; } = 0.1f;

    /// <summary>From how many hits on the second tier counts.</summary>
    public int SecondTierHits { get; init; } = 6;

    /// <summary>What a kill gives on top at the second tier.</summary>
    public float SecondTierBonus { get; init; } = 0.5f;

    /// <summary>What a hit does on top at the second tier.</summary>
    public float SecondTierDamage { get; init; } = 0.2f;

    /// <summary>From how many hits on the third and highest tier counts.</summary>
    public int ThirdTierHits { get; init; } = 10;

    /// <summary>What a kill gives on top at the third tier.</summary>
    public float ThirdTierBonus { get; init; } = 0.75f;

    /// <summary>What a hit does on top at the third tier.</summary>
    public float ThirdTierDamage { get; init; } = 0.3f;
}

/// <summary>
/// The stagger from a charged melee blow (issue #1086), per weight class of the enemy (<see cref="Gameplay.WeightClass"/>),
/// provisional until the playtest. The chance is no value of its own: it is the charge of the blow.
/// </summary>
public sealed record StaggerBalance
{
    /// <summary>Light enemies: the ghoul, the bat.</summary>
    public StaggerStep Light { get; init; } = new() { Seconds = 0.3f, GraceSeconds = 1.5f };

    /// <summary>Heavy enemies: the variant ghoul, the crypt warden.</summary>
    public StaggerStep Heavy { get; init; } = new() { Seconds = 0.3f, GraceSeconds = 1.5f };

    /// <summary>The boss: Gorm.</summary>
    public StaggerStep Boss { get; init; } = new() { Seconds = 0.2f, GraceSeconds = 5f };

    /// <summary>The values of <paramref name="weight"/>.</summary>
    public StaggerStep Of(Gameplay.WeightClass weight) => weight switch
    {
        Gameplay.WeightClass.Light => Light,
        Gameplay.WeightClass.Heavy => Heavy,
        Gameplay.WeightClass.Boss => Boss,
        _ => throw new ArgumentOutOfRangeException(nameof(weight), weight, "No such weight class."),
    };
}

/// <summary>How long one weight class staggers and how long it is safe afterwards (issue #1086).</summary>
public sealed record StaggerStep
{
    /// <summary>Seconds the enemy stands (at least one tick).</summary>
    public float Seconds { get; init; }

    /// <summary>Seconds after the stagger in which nothing staggers it again.</summary>
    public float GraceSeconds { get; init; }
}

/// <summary>
/// The counter (issue #1087), the same for every melee weapon, provisional until the playtest: a charged
/// blow in the last moment before the attack an enemy announces breaks the attack off and hurls the enemy back.
/// </summary>
public sealed record CounterBalance
{
    /// <summary>So many seconds before the announced attack the window opens (<see cref="Gameplay.CounterWindow"/>); it closes with the attack.</summary>
    public float Window { get; init; } = 0.4f;

    /// <summary>How far a melee blow must be charged to counter: 0.5 is half. At this charge and above it always does, below it never.</summary>
    public float MinCharge { get; init; } = 0.5f;

    /// <summary>
    /// How far a ghoul is hurled back, in metres; other enemies times their own knockback factor, heavy ones at most
    /// <see cref="WeightBalance.HeavyKnockbackMax"/> of it. A blow that pushes further by itself (the charged club) keeps
    /// its own push.
    /// </summary>
    public float Knockback { get; init; } = 3f;

    /// <summary>Seconds the flight takes.</summary>
    public float KnockbackTime { get; init; } = 0.25f;
}

/// <summary>
/// Whoever stands is hit, whoever jumps gets away (issue #1780, provisional until the playtest): standing on a prop or a
/// ledge protects nobody from an attack that passes under a jump (<see cref="Gameplay.RaisedStand"/>).
/// </summary>
public sealed record RaisedStandBalance
{
    /// <summary>
    /// A surface at most this high above the enemy's floor, in metres, does not put a player out of its reach. Above the
    /// highest prop one can jump on (the chair, 1.18), below a cage. 0 = only the enemy's own floor counts.
    /// </summary>
    public float Reach { get; init; } = 1.5f;
}

/// <summary>
/// The attacks of several enemies on one player (issue #1403), provisional until the playtest: they never land together,
/// and an enemy the player cannot see attacks less often (<see cref="Gameplay.AttackTurns"/>). Gorm fights alone and takes
/// no part.
/// </summary>
public sealed record AttackTurnsBalance
{
    /// <summary>
    /// The least time between two attacks landing on one player, in seconds: 0.25 to react, about 0.1 for screen and mouse,
    /// the rest for the step out of the way. 0 = they may land together.
    /// </summary>
    public float Gap { get; init; } = 0.45f;

    /// <summary>
    /// So many degrees to either side of where a player looks an enemy is seen. The picture shows 51 of them on a wide
    /// screen; a ghoul up close still reaches into it from 60.
    /// </summary>
    public float ViewHalfAngle { get; init; } = 60f;

    /// <summary>So many seconds longer an enemy the player does not see holds back before each attack; 0 = no longer than the others.</summary>
    public float BehindDelay { get; init; } = 0.6f;

    /// <summary>The share of its speed at which an enemy on the floor goes round the player while it waits; 0 = it stands.</summary>
    public float WaitPace { get; init; } = 0.3f;

    /// <summary>So many seconds at least it keeps to one side meanwhile before it turns round, so it does not swing to and fro in a crowd.</summary>
    public float WaitSideTime { get; init; } = 2f;

    /// <summary>
    /// Metres a ghoul that waits for its turn may be pushed out of its reach by the others without walking in again (issue
    /// #1816): at the edge of a crowd it would else step to and fro. Less than what its blow reaches farther than it starts.
    /// 0: it walks in again at once.
    /// </summary>
    public float WaitSlack { get; init; } = 0.15f;

    /// <summary>
    /// For so many seconds an enemy that waits keeps its place before the others, and the time it waited, after it lost its
    /// reach. Without that a walking player is in reach of those on the floor for too short a time each time: the bats, which
    /// reach the player from anywhere, take nearly every free time. 0 = it loses both at once.
    /// </summary>
    public float KeepPlaceTime { get; init; } = 1f;
}

/// <summary>
/// The ways of several ghouls to one player (issue #1816), provisional until the playtest: they come from different sides
/// instead of one behind the other (<see cref="Gameplay.Surrounding"/>).
/// </summary>
public sealed record SurroundBalance
{
    /// <summary>
    /// So many degrees apart, seen from the player, any two of them want to be; with many it is the share each has of the whole
    /// circle. 0 = all come straight on.
    /// </summary>
    public float Angle { get; init; } = 90f;

    /// <summary>At most so many degrees off the straight way one goes, under 90, so that it always comes nearer.</summary>
    public float Aside { get; init; } = 60f;

    /// <summary>
    /// The last so many metres to the player it comes straight, more than its reach: beside somebody who walks it would else
    /// keep pace with them and never strike.
    /// </summary>
    public float Straight { get; init; } = 2f;

    /// <summary>After so many seconds within 4 m of the player without getting into reach it comes straight as well. 0 = at once.</summary>
    public float Patience { get; init; } = 2f;

    /// <summary>In metres round the player: farther away they come straight on, and they count for nobody.</summary>
    public float Within { get; init; } = 14f;

    /// <summary>So many seconds ahead of a walking player one that goes aside aims, so that it comes from the side and not behind them. 0 = at the place they are.</summary>
    public float Lead { get; init; } = 0.5f;
}

/// <summary>The impacts of an enemy that a blow hurls back (issue #1035), provisional until the playtest.</summary>
public sealed record ImpactBalance
{
    /// <summary>Damage where it hits a wall or a column. 0 = none.</summary>
    public int WallDamage { get; init; } = 10;

    /// <summary>Damage to both where it flies into another enemy. 0 = none (the other one is still shoved).</summary>
    public int EnemyDamage { get; init; } = 10;

    /// <summary>
    /// Metres of its push that must still be to come, towards what it hits, for an impact to hurt: a graze and the last
    /// stretch of a flight do not.
    /// </summary>
    public float MinPathLeft { get; init; } = 0.5f;

    /// <summary>
    /// Metres the enemy it flies into is shoved, times its knockback factor, a heavy one at most the share of its class
    /// (<see cref="WeightBalance"/>). 0 = it is not moved.
    /// </summary>
    public float Shove { get; init; } = 1f;

    /// <summary>Seconds the shove takes.</summary>
    public float ShoveTime { get; init; } = 0.15f;
}

/// <summary>What the weight class of an enemy (<see cref="Gameplay.WeightClass"/>) does to a push (issue #1087), provisional until the playtest.</summary>
public sealed record WeightBalance
{
    /// <summary>
    /// A heavy enemy takes at most this share of a push, whatever its own knockback factor says: a quarter. So a new heavy
    /// enemy flies short without a value of its own. A smaller factor of its own still counts. 0 = nothing pushes it.
    /// </summary>
    public float HeavyKnockbackMax { get; init; } = 0.25f;

    /// <summary>The largest share of a push that an enemy of <paramref name="weight"/> takes.</summary>
    public float KnockbackMax(Gameplay.WeightClass weight) =>
        weight == Gameplay.WeightClass.Heavy ? HeavyKnockbackMax : float.PositiveInfinity;
}

/// <summary>
/// The shake of the camera by a hit (issue #1021), per class of hit, provisional until the playtest: a hit the player lands
/// shakes more than a hit the player takes (a shake at the moment of damage disturbs most). Strength is a turn of the
/// camera in radians (0.01 is about half a degree), 0 = no shake. Only the picture uses it; aim and hit tests never see it.
/// </summary>
public sealed record HitShakeBalance
{
    /// <summary>A hit the player lands (light: most weapons; heavy: club, axe, a fully charged swing).</summary>
    public HitShakeClasses Dealt { get; init; } = new()
    {
        Light = new HitShakeStep { Radians = 0.012f, Seconds = 0.12f },
        Heavy = new HitShakeStep { Radians = 0.024f, Seconds = 0.2f },
    };

    /// <summary>A hit the player takes - much weaker than a landed hit.</summary>
    public HitShakeClasses Taken { get; init; } = new()
    {
        Light = new HitShakeStep { Radians = 0.005f, Seconds = 0.12f },
        Heavy = new HitShakeStep { Radians = 0.01f, Seconds = 0.2f },
    };

    /// <summary>A hit that takes at least this much health counts as heavy.</summary>
    public int HeavyDamage { get; init; } = 40;
}

/// <summary>The light and the heavy class of a hit (issue #1021).</summary>
public sealed record HitShakeClasses
{
    /// <summary>The light class.</summary>
    public HitShakeStep Light { get; init; } = new();

    /// <summary>The heavy class.</summary>
    public HitShakeStep Heavy { get; init; } = new();
}

/// <summary>How strong and how long the camera shakes for one class of hit (issue #1021).</summary>
public sealed record HitShakeStep
{
    /// <summary>Peak turn of the camera in radians; 0 = no shake.</summary>
    public float Radians { get; init; }

    /// <summary>Seconds until the shake has died down.</summary>
    public float Seconds { get; init; }
}

/// <summary>
/// The shake of Gorm and of the elites - the stronger ghoul, the crossbow skeleton (issue #334) - by a weapon hit (issue #1529, provisional until the playtest), for a
/// light and a heavy hit (heavy: club, axe, a fully charged swing, the rifle). Only the picture uses it; position and hit
/// bodies never move.
/// </summary>
public sealed record TrembleBalance
{
    /// <summary>A light hit.</summary>
    public TrembleStep Light { get; init; } = new() { Ticks = 14, Ghoul = 0.07f, CrossbowSkeleton = 0.07f, Gorm = 0.09f };

    /// <summary>A heavy hit.</summary>
    public TrembleStep Heavy { get; init; } = new() { Ticks = 22, Ghoul = 0.13f, CrossbowSkeleton = 0.13f, Gorm = 0.17f };
}

/// <summary>How long and how far the big enemies shake for one class of hit (issue #1529).</summary>
public sealed record TrembleStep
{
    /// <summary>Ticks of 1/60 s until the figure stands still again; 0 = no tremble.</summary>
    public int Ticks { get; init; }

    /// <summary>How far the stronger ghoul jumps to a side, in metres; 0 = it does not.</summary>
    public float Ghoul { get; init; }

    /// <summary>The same for the crossbow skeleton.</summary>
    public float CrossbowSkeleton { get; init; }

    /// <summary>The same for Gorm.</summary>
    public float Gorm { get; init; }
}

/// <summary>Skills (skills draft, section 1): a skill point every so many levels.</summary>
public sealed record SkillsBalance
{
    /// <summary>A player gains a skill point on every level that is a multiple of this (3: levels 3, 6, 9 ...).</summary>
    public int LevelsPerPoint { get; init; } = 3;
}

/// <summary>Status effects that enemies carry for a while (issue #504): one section per kind.</summary>
public sealed record StatusEffectsBalance
{
    /// <summary>Marked: the enemy takes more damage from every hit.</summary>
    public MarkedBalance Marked { get; init; } = new();

    /// <summary>Cleansing Flame (issue #507): damage over time in pulses.</summary>
    public CleansingFlameBalance CleansingFlame { get; init; } = new();

    /// <summary>Grave Chill (issue #508): the enemy walks and flies slower.</summary>
    public GraveChillBalance GraveChill { get; init; } = new();

    /// <summary>Stun (issue #509): the enemy stands still and attacks no more; Gorm is only slowed (issue #1594).</summary>
    public StunBalance Stun { get; init; } = new();

    /// <summary>Leech (issue #510): a share of the damage heals the player who dealt it.</summary>
    public LeechBalance Leech { get; init; } = new();

    /// <summary>Share of found weapons that carry a status effect (skills draft, section 5: 0.3 = 30 %, the same for every tier).</summary>
    public float WeaponShare { get; init; } = 0.3f;

    /// <summary>Chance per hit that a weapon's status effect takes hold, by the weapon's tier.</summary>
    public WeaponHitChanceBalance WeaponHitChance { get; init; } = new();
}

/// <summary>
/// Chance per hit that a weapon's status effect takes hold (skills draft, section 5).
/// Rarer weapons trigger more often; the share of weapons with an effect is the same for every tier.
/// </summary>
public sealed record WeaponHitChanceBalance
{
    /// <summary>Chance for a Common weapon (0.1 = 10 %).</summary>
    public float Common { get; init; } = 0.1f;

    /// <summary>Chance for a Rare weapon.</summary>
    public float Rare { get; init; } = 0.15f;

    /// <summary>Chance for an Epic weapon.</summary>
    public float Epic { get; init; } = 0.2f;

    /// <summary>Chance for a Legendary weapon (issues #1305, #1799): halfway between Epic and Vampiric.</summary>
    public float Legendary { get; init; } = 0.225f;

    /// <summary>Chance for a Vampiric weapon.</summary>
    public float Vampiric { get; init; } = 0.25f;

    /// <summary>The chance for a weapon of <paramref name="tier"/>.</summary>
    public float Of(Gameplay.ItemTier tier) => tier switch
    {
        Gameplay.ItemTier.Rare => Rare,
        Gameplay.ItemTier.Epic => Epic,
        Gameplay.ItemTier.Legendary => Legendary,
        Gameplay.ItemTier.Vampiric => Vampiric,
        _ => Common,
    };
}

/// <summary>Marked (skills draft, section 4): more damage from every hit, for a few seconds.</summary>
public sealed record MarkedBalance
{
    /// <summary>How much more damage a marked enemy takes from every hit (0.25 = 25 %).</summary>
    public float Bonus { get; init; } = 0.25f;

    /// <summary>Seconds a fresh mark lasts.</summary>
    public float Seconds { get; init; } = 6f;
}

/// <summary>
/// Cleansing Flame (skills draft, section 4; issue #507): damage over time, dealt in pulses. Refreshing it makes it last
/// longer, never burn harder.
/// </summary>
public sealed record CleansingFlameBalance
{
    /// <summary>Seconds a fresh flame lasts.</summary>
    public float Seconds { get; init; } = 4f;

    /// <summary>Damage per second while it burns, spread over the pulses.</summary>
    public float DamagePerSecond { get; init; } = 10f;

    /// <summary>Seconds between two pulses of damage (0.5: two pulses per second).</summary>
    public float TickSeconds { get; init; } = 0.5f;
}

/// <summary>
/// Grave Chill (skills draft, section 4; issue #508): the enemy walks and flies slower for a few seconds. Its wind-ups and
/// attacks keep their length - only the way it covers ground is slowed.
/// </summary>
public sealed record GraveChillBalance
{
    /// <summary>Share of its speed a chilled enemy loses (0.4 = 40 % slower). Below 1, or it would stand still.</summary>
    public float Slow { get; init; } = 0.4f;

    /// <summary>The same for Gorm, who is slowed less (issue #1594; with a stun at the same time the stronger slow counts).</summary>
    public float GormSlow { get; init; } = 0.2f;

    /// <summary>Seconds a fresh chill lasts.</summary>
    public float Seconds { get; init; } = 4f;
}

/// <summary>
/// Stun (skills draft, section 4; issue #509): a stunned ghoul or bat stands still and attacks no more - a blow it is
/// drawing back for breaks off. Gorm is not stopped by it: he only walks slower for as long (issue #1594).
/// </summary>
public sealed record StunBalance
{
    /// <summary>Seconds a fresh stun lasts, on every enemy, Gorm too.</summary>
    public float Seconds { get; init; } = 1.5f;

    /// <summary>
    /// Share of his walking speed a stunned Gorm loses (issue #1594). His wind-ups, attacks and charge keep their length;
    /// with a grave chill at the same time only the stronger slow counts.
    /// </summary>
    public float GormSlow { get; init; } = 0.2f;

    /// <summary>
    /// Seconds after a stun has run out in which no new one takes hold, on every enemy a stun holds - not Gorm, whom it
    /// only slows (issue #1088). A hit while their stun runs never renews it, whatever this value is; 0: the next one
    /// takes hold as soon as it has run out.
    /// </summary>
    public float GraceSeconds { get; init; } = 1.5f;
}

/// <summary>
/// Leech (skills draft, section 4; issue #510): when it takes hold, a share of the damage the hit dealt heals the player
/// who dealt it - at once, with no duration. Health is a whole number, so the fractions are saved up per player.
/// </summary>
public sealed record LeechBalance
{
    /// <summary>Share of the damage that comes back as health (0.05 = 5 %).</summary>
    public float Share { get; init; } = 0.05f;
}

/// <summary>Experience: what a kill is worth and how much each level needs.</summary>
public sealed record ExperienceBalance
{
    /// <summary>Experience for killing a ghoul (the player who lands the killing hit gets it).</summary>
    public int Ghoul { get; init; } = 30;

    /// <summary>Experience for killing a bat.</summary>
    public int Bat { get; init; } = 20;

    /// <summary>Experience for killing a crypt warden.</summary>
    public int CryptWarden { get; init; } = 60;

    /// <summary>Experience for killing a crossbow skeleton, an elite: between ghoul and crypt warden (issue #334; provisional).</summary>
    public int CrossbowSkeleton { get; init; } = 45;

    /// <summary>
    /// Experience on top when one attack kills two enemies (issue #1015; 0.25 = +25 % on both). See
    /// <see cref="Gameplay.MultiKillRules"/>.
    /// </summary>
    public float DoubleKillBonus { get; init; } = 0.25f;

    /// <summary>The same when one attack kills three or four enemies.</summary>
    public float TripleKillBonus { get; init; } = 0.5f;

    /// <summary>The same when one attack kills five enemies or more.</summary>
    public float MultiKillBonus { get; init; } = 0.75f;

    /// <summary>
    /// What each level costs (issue #503, curve B of the skills draft): every level the same, from a threshold on more.
    /// Each entry holds from its <see cref="LevelCost.FromLevel"/> until the next one - 270 from level 0 to 10, 540 from
    /// 10 to 20, 1080 from 20 on. The balancing file only takes a table that starts at 0, rises and costs something.
    /// </summary>
    public IReadOnlyList<LevelCost> LevelCosts { get; init; } = [new(0, 270), new(10, 540), new(20, 1080)];

    /// <summary>
    /// Experience needed from <paramref name="level"/> to the next one: the cost of the last threshold at or below it.
    /// The one rule for the game (<see cref="Gameplay.Player.ExperienceToNextLevel"/>) and the balance report. 0 below
    /// the first threshold or without any (only code can set that) - a level that needs nothing is never climbed.
    /// </summary>
    public int CostFrom(int level)
    {
        var cost = 0;
        foreach (var threshold in LevelCosts)
        {
            if (level >= threshold.FromLevel)
            {
                cost = threshold.Cost;
            }
        }

        return cost;
    }

    /// <summary>Equal when all values and every threshold are equal (a list on its own would compare as the same list).</summary>
    public bool Equals(ExperienceBalance? other) =>
        other is not null && Ghoul == other.Ghoul && Bat == other.Bat && CryptWarden == other.CryptWarden && CrossbowSkeleton == other.CrossbowSkeleton
        && DoubleKillBonus == other.DoubleKillBonus && TripleKillBonus == other.TripleKillBonus && MultiKillBonus == other.MultiKillBonus
        && LevelCosts.SequenceEqual(other.LevelCosts);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Ghoul, Bat, CryptWarden, CrossbowSkeleton, DoubleKillBonus, TripleKillBonus, MultiKillBonus, LevelCosts.Count);
}

/// <summary>One threshold of the level costs: from <paramref name="FromLevel"/> on, every level costs <paramref name="Cost"/> experience.</summary>
public sealed record LevelCost(int FromLevel, int Cost);

/// <summary>
/// The bonuses after a level up: small steps, each counted from the base value - so choosing one three times gives
/// three times its value (not compound interest). A level up offers some of them at random.
/// </summary>
public sealed record BoonBalance
{
    /// <summary>How many different boons a level up offers, drawn at random from the pool.</summary>
    public int Offered { get; init; } = 3;

    /// <summary>Stamina regeneration: the bar refills this much faster per choice (0.05 = +5 % of the base speed).</summary>
    public float StaminaRegen { get; init; } = 0.05f;

    /// <summary>Health: this much more maximum health per choice - and healed at once.</summary>
    public int Health { get; init; } = 5;

    /// <summary>
    /// The most maximum health the Health boon can bring (issue #435): no level up offers it once one more would go
    /// beyond this. The life bar is one pixel per point, so this also bounds its length in the HUD.
    /// </summary>
    public int HealthCap { get; init; } = 235;

    /// <summary>Damage: this much more damage with every weapon per choice (0.05 = +5 % of the base damage).</summary>
    public float Damage { get; init; } = 0.05f;

    /// <summary>Experience: this much more experience per kill per choice (0.025 = +2.5 % of the base experience).</summary>
    public float Experience { get; init; } = 0.025f;

    /// <summary>Critical damage: this much more per choice (0.25 = +25 percentage points, issue #1551; provisional).</summary>
    public float CritDamage { get; init; } = 0.25f;

    /// <summary>
    /// Stagger: this much more chance per choice that a melee blow staggers, on top of its charge (0.03 = +3 percentage
    /// points, issue #1595; provisional).
    /// </summary>
    public float Stagger { get; init; } = 0.03f;
}

/// <summary>How often killed enemies drop a consumable.</summary>
public sealed record DropsBalance
{
    /// <summary>Chance that a killed ghoul drops something: 0 = never, 1 = always.</summary>
    public float GhoulChance { get; init; } = 0.12f;

    /// <summary>Chance that a killed bat drops something: 0 = never, 1 = always.</summary>
    public float BatChance { get; init; } = 0.08f;

    /// <summary>Chance that a killed crossbow skeleton drops something: 0 = never, 1 = always (issue #334; provisional). Consumables only: its key has a chance of its own (<see cref="KeysBalance.CrossbowSkeletonChance"/>), silver it never has.</summary>
    public float CrossbowSkeletonChance { get; init; } = 0.25f;

    /// <summary>Least blood vials a killed crypt warden always drops (issues #1304 and #1518).</summary>
    public int CryptWardenVialsMin { get; init; } = 1;

    /// <summary>Most blood vials a killed crypt warden always drops (issues #1304 and #1518: exactly one).</summary>
    public int CryptWardenVialsMax { get; init; } = 1;

    /// <summary>Of all drops, this share is consecrated ammunition (0.3 = 30 %); the rest are blood vials.</summary>
    public float ConsecratedAmmoShare { get; init; } = 0.3f;
}

/// <summary>
/// Silver, the currency of a run: a killed enemy drops silver with its chance, an amount between its minimum and
/// maximum (both included). 0 to 0 = no silver from that kind of enemy.
/// </summary>
public sealed record SilverBalance
{
    /// <summary>Chance that a killed ghoul drops silver: 0 = never, 1 = always.</summary>
    public float GhoulChance { get; init; } = 0.5f;

    /// <summary>Chance that a killed bat drops silver: 0 = never, 1 = always.</summary>
    public float BatChance { get; init; } = 0.5f;

    /// <summary>Least silver a killed ghoul drops.</summary>
    public int GhoulMin { get; init; } = 1;

    /// <summary>Most silver a killed ghoul drops.</summary>
    public int GhoulMax { get; init; } = 3;

    /// <summary>Least silver a killed crypt warden always drops - about three times a ghoul (issue #1304; provisional).</summary>
    public int CryptWardenMin { get; init; } = 3;

    /// <summary>Most silver a killed crypt warden always drops (issue #1304; provisional).</summary>
    public int CryptWardenMax { get; init; } = 9;

    /// <summary>Least silver a killed bat drops.</summary>
    public int BatMin { get; init; } = 1;

    /// <summary>Most silver a killed bat drops.</summary>
    public int BatMax { get; init; } = 3;

    /// <summary>How fast silver flies to a player once its room is cleared, in metres per second (issue #1041).</summary>
    public float FlySpeed { get; init; } = 12f;

    /// <summary>Seconds between the room being cleared and the silver starting to fly (0 = at once; issue #1041).</summary>
    public float CollectDelay { get; init; } = 0.5f;
}

/// <summary>Keys open locked doors; each fits every lock and is used up. Chances: 0 = never, 1 = always.</summary>
public sealed record KeysBalance
{
    /// <summary>
    /// A level gives at most as many keys as it has locks plus this many (issue #1811; provisional): beyond that a key
    /// rolled by chance does not drop. The sure keys of the loot plan always come. 0 = no more keys than locks.
    /// </summary>
    public int MaxAboveLocks { get; init; } = 1;

    /// <summary>Chance that a cleared combat (or boss) room leaves a key in its middle (issue #1304: 5 %; provisional).</summary>
    public float RoomChance { get; init; } = 0.05f;

    /// <summary>Chance that an ordinary killed enemy (plain ghoul, bat) drops a key: 0 since issue #1304 - only elites and the crypt warden drop keys.</summary>
    public float EnemyChance { get; init; } = 0f;

    /// <summary>Chance that a killed crypt warden drops a key (issue #1304; provisional).</summary>
    public float CryptWardenChance { get; init; } = 0.6f;

    /// <summary>Chance that a killed crossbow skeleton drops a key: an elite, so as the variant ghoul (issue #334; provisional).</summary>
    public float CrossbowSkeletonChance { get; init; } = 0.2f;
}

/// <summary>
/// The stronger variants of the enemy kinds (issue #336): at most one per kind, the same behaviour, but tougher and
/// harder-hitting. A new kind gets one more property here (and one in <c>EnemyVariants</c>) - nothing else.
/// </summary>
public sealed record VariantsBalance
{
    /// <summary>The ghoul's variant.</summary>
    public VariantBalance Ghoul { get; init; } = new();
}

/// <summary>
/// One stronger variant (issue #336). Whether an enemy is one depends on how far its room is from the start room. Provisional starting values,
/// to be balanced.
/// </summary>
public sealed record VariantBalance
{
    /// <summary>
    /// The first room distance from the start room (in rooms, as <c>PlacedRoom.DistanceFromStart</c>, which the difficulty by
    /// distance also uses) at which the variant appears; in rooms nearer to the start there is none.
    /// </summary>
    public int MinDistance { get; init; } = 5;

    /// <summary>Chance that an enemy of this kind in a room at <see cref="MinDistance"/> is the variant (0 = never, 1 = always).</summary>
    public float Chance { get; init; } = 0.1f;

    /// <summary>How much the chance grows with every room further from the start (0 = stays).</summary>
    public float ChancePerStep { get; init; } = 0.03f;

    /// <summary>The chance never grows beyond this.</summary>
    public float MaxChance { get; init; } = 0.4f;

    /// <summary>Its health is the kind's health times this.</summary>
    public float HealthFactor { get; init; } = 2.5f;

    /// <summary>Its blow does the kind's damage times this (rounded to whole points).</summary>
    public float DamageFactor { get; init; } = 1.25f;

    /// <summary>Chance that it drops a key when it dies - instead of <see cref="KeysBalance.EnemyChance"/>.</summary>
    public float KeyChance { get; init; } = 0.2f;

    /// <summary>How much bigger it is drawn (1 = as big as the kind).</summary>
    public float SizeFactor { get; init; } = 1.3f;

    /// <summary>
    /// How much bigger its bodies are than the kind's (issue #851): the round one it walks and bumps with, the shot
    /// bodies (torso and head), the height of its eyes. 1 = as big as the kind; to fit its picture it is the same as
    /// <see cref="SizeFactor"/>. At most as wide as the widest figure (Gorm), so that every gap still lets it through.
    /// </summary>
    public float BodyFactor { get; init; } = 1.3f;

    /// <summary>How much farther its reach is than the kind's (issue #851): <see cref="GhoulBalance.AttackReach"/> and <see cref="GhoulBalance.HitReach"/> times this.</summary>
    public float ReachFactor { get; init; } = 1.3f;

    /// <summary>
    /// How much of the kind's push it takes (issue #1023): the kind's knockback factor times this. Below 1 for the
    /// bigger variant - the same blow puts it off its stride rather than throwing it. 0 = it stands firm.
    /// </summary>
    public float KnockbackFactor { get; init; } = 0.25f;
}

/// <summary>Teleporters at special places of a level (issue #436).</summary>
public sealed record TeleportersBalance
{
    /// <summary>
    /// Metres from a teleporter's middle (on the ground plane) within which a player's feet stand on it: stepping in
    /// unlocks it, and only from there can they travel.
    /// </summary>
    public float Radius { get; init; } = 0.8f;

    /// <summary>
    /// Metres above a teleporter's floor up to which a player's feet still stand on it (issue #480): high enough that
    /// a jump (1.3 m) does not leave it, low enough that a ledge or platform above it does not count.
    /// </summary>
    public float Height { get; init; } = 1.5f;
}

/// <summary>Equipment as loot (decision records 0006 and 0008): how a draw from the loot pool chooses.</summary>
public sealed record LootBalance
{
    /// <summary>Chance that a draw rises one tier above the least tier asked for (a chest's own tier): 0 = never, 1 = always.</summary>
    public float HigherTierChance { get; init; } = 0.1f;

    /// <summary>Chance that a draw is an item rather than a weapon: 0 = always a weapon, 1 = always an item.</summary>
    public float ItemShare { get; init; } = 0.7f;

    /// <summary>
    /// Fewest pieces of equipment a level holds, chests and Gorm together (issue #974). Which chests hold equipment is
    /// planned when the run starts; chests that roll none are filled up to this - as far as there are chests.
    /// </summary>
    public int PiecesPerLevelMin { get; init; } = 2;

    /// <summary>Most pieces of equipment a level holds, chests and Gorm together (issue #974); more rolled are left out.</summary>
    public int PiecesPerLevelMax { get; init; } = 4;

    /// <summary>
    /// How many weapons a level gives for sure, from chests outside secret rooms (or Gorm) - issue #1042, provisional.
    /// It moves what lies in the chests, it adds no piece: the corridor stays. 0 = no guarantee.
    /// </summary>
    public int GuaranteedWeapons { get; init; } = 1;

    /// <summary>How many items a level gives for sure, from chests outside secret rooms (or Gorm) - issue #1042, provisional. 0 = no guarantee.</summary>
    public int GuaranteedItems { get; init; } = 1;
}

/// <summary>
/// Chests (decision record 0006, issue #1306): there is one kind of chest, and every chest looks the same whatever is
/// inside. Chests stand only in treasure and secret rooms (issue #1568). Where one stands decides the chances for the tier
/// of its contents - a treasure room gives less, a secret room the most (<see cref="ChestPlaceBalance"/>) - and a locked
/// chest has far better ones. Vampiric
/// comes only from a locked chest (<see cref="World.ChestPlan.HighestTier"/>).
/// </summary>
public sealed record ChestsBalance
{
    /// <summary>Fewest chests in a treasure room (never more than it has chest places).</summary>
    public int TreasureChestsMin { get; init; } = 1;

    /// <summary>Most chests in a treasure room.</summary>
    public int TreasureChestsMax { get; init; } = 1;

    /// <summary>
    /// Most chests above Common in a level (issue #975). Each of them holds a piece of equipment, so this keeps the level
    /// inside <see cref="LootBalance.PiecesPerLevelMax"/> (one less with Gorm in it): the surplus chests of the lowest
    /// tiers hold Common when the chests are placed. Provisional.
    /// </summary>
    public int GoodChestsMax { get; init; } = 3;

    /// <summary>The chest of a treasure room: the weaker chances of the two.</summary>
    public ChestPlaceBalance Treasure { get; init; } = new()
    {
        LockedChance = 0.44f,
        Open = new() { Common = 0.45f, Rare = 0.38f, Epic = 0.17f },
        Locked = new() { Common = 0.06f, Rare = 0.26f, Epic = 0.51f, Vampiric = 0.17f },
    };

    /// <summary>The chest of a secret room: the best chances.</summary>
    public ChestPlaceBalance Secret { get; init; } = new()
    {
        LockedChance = 0.62f,
        Open = new() { Rare = 0.6f, Epic = 0.4f },
        Locked = new() { Rare = 0.2f, Epic = 0.56f, Vampiric = 0.24f },
    };

    /// <summary>
    /// Chance that a chest whose contents are of a tier holds a piece of equipment at all (decision record 0008): 0 = never,
    /// 1 = always. Every chest above Common holds one whatever it says (issue #975, <see cref="Gameplay.LootPlan"/>); no
    /// chest of the standard stays empty (issue #1568), so all are 1.
    /// </summary>
    public ItemTierValues EquipmentChance { get; init; } = new() { Common = 1f, Rare = 0.5f, Epic = 0.8f, Legendary = 1f, Vampiric = 1f };

    /// <summary>The values of a chest in a room of <paramref name="kind"/>: treasure or secret room.</summary>
    public ChestPlaceBalance Of(World.RoomKind kind) => kind switch
    {
        World.RoomKind.Treasure => Treasure,
        World.RoomKind.Secret => Secret,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only treasure and secret rooms hold chests."),
    };
}

/// <summary>
/// The chests of one kind of room (issue #1306): how often one is locked, and the shares of the tiers of its contents -
/// for an unlocked and for a locked chest. The shares need not add up to 1 - each counts in proportion to the others; a
/// tier above <see cref="World.ChestPlan.HighestTier"/> never counts (an unlocked chest never holds Vampiric).
/// </summary>
public sealed record ChestPlaceBalance
{
    /// <summary>Chance that a chest here is locked: 0 = never, 1 = always.</summary>
    public float LockedChance { get; init; }

    /// <summary>Shares of the tiers of the contents of an unlocked chest here. Vampiric must stay 0.</summary>
    public ItemTierValues Open { get; init; } = new();

    /// <summary>Shares of the tiers of the contents of a locked chest here - far better ones.</summary>
    public ItemTierValues Locked { get; init; } = new();

    /// <summary>The shares for a chest that is <paramref name="locked"/> or not.</summary>
    public ItemTierValues Shares(bool locked) => locked ? Locked : Open;
}

/// <summary>One value for each of the five item tiers (issue #1306), 0 if not given.</summary>
public sealed record ItemTierValues
{
    /// <summary>The value for Common.</summary>
    public float Common { get; init; }

    /// <summary>The value for Rare.</summary>
    public float Rare { get; init; }

    /// <summary>The value for Epic.</summary>
    public float Epic { get; init; }

    /// <summary>The value for Legendary.</summary>
    public float Legendary { get; init; }

    /// <summary>The value for Vampiric.</summary>
    public float Vampiric { get; init; }

    /// <summary>The value for <paramref name="tier"/>.</summary>
    public float Of(Gameplay.ItemTier tier) => tier switch
    {
        Gameplay.ItemTier.Common => Common,
        Gameplay.ItemTier.Rare => Rare,
        Gameplay.ItemTier.Epic => Epic,
        Gameplay.ItemTier.Legendary => Legendary,
        Gameplay.ItemTier.Vampiric => Vampiric,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown item tier."),
    };
}

/// <summary>Balancing values of consecrated ammunition.</summary>
public sealed record ConsecratedAmmoBalance
{
    /// <summary>Ranged weapons (every one in the hand, not just the pistol) fire this many times as fast while it lasts (2 = half the cooldown). The damage stays.</summary>
    public float FireRateMultiplier { get; init; } = 2f;

    /// <summary>Seconds it lasts - starting at once when picked up. Picking up another starts the time again.</summary>
    public float Duration { get; init; } = 10f;
}

/// <summary>The pattern of a level: how many rooms, how often corridors and loops.</summary>
public sealed record LayoutBalance
{
    /// <summary>Fewest combat rooms in a level. The generator picks a number between this and the maximum.</summary>
    public int CombatRoomsMin { get; init; } = 12;

    /// <summary>Most combat rooms in a level.</summary>
    public int CombatRoomsMax { get; init; } = 14;

    /// <summary>Chance that a room is reached through a corridor instead of a door in a shared wall: 0 = never, 1 = always.</summary>
    public float CorridorChance { get; init; } = 0.6f;

    /// <summary>Most loops (extra connections that make a second way round). 0 = the rooms form a tree.</summary>
    public int MaxLoops { get; init; } = 2;

    /// <summary>Treasure rooms per level, each behind an iron door.</summary>
    public int TreasureRooms { get; init; } = 2;

    /// <summary>
    /// Chance that the iron door of a treasure room is locked (it needs a key), rolled per door with the seed: 0 = never,
    /// 1 = always (issue #1009). Provisional: 0.5.
    /// </summary>
    public float TreasureDoorLockedChance { get; init; } = 0.5f;

    /// <summary>Secret rooms per level, each behind a cracked wall of a combat room.</summary>
    public int SecretRooms { get; init; } = 1;
}

/// <summary>
/// The spawn budget (issue #157): every combat room buys enemies with a budget - "near" in the combat room nearest to
/// the start, "far" in the farthest, evenly in between; the boss room has its own. Each kind of enemy costs points, and
/// weights (also "near" to "far") decide which kind comes next. Enemies stand on random free floor, keeping away from the
/// doors and from each other. Every combat room gets at least one enemy.
/// </summary>
public sealed record DifficultyBalance
{
    /// <summary>Budget of the combat room nearest to the start.</summary>
    public int BudgetNear { get; init; } = 10;

    /// <summary>Budget of the farthest combat room.</summary>
    public int BudgetFar { get; init; } = 24;

    /// <summary>Budget of the boss room for enemies besides the boss (0 = the boss fights alone).</summary>
    public int BudgetBoss { get; init; }

    /// <summary>What a ghoul costs.</summary>
    public int GhoulCost { get; init; } = 2;

    /// <summary>What a bat costs.</summary>
    public int BatCost { get; init; } = 3;

    /// <summary>What a crypt warden costs.</summary>
    public int CryptWardenCost { get; init; } = 8;

    /// <summary>
    /// Crypt wardens appear only in the combat rooms at most this many steps of distance short of the boss room (0 = in
    /// none): the rooms just before Gorm (issue #335). Each such room buys at most one. 3 puts one into every level
    /// (issue #1518; 2 left five levels in six without).
    /// </summary>
    public int CryptWardenRoomsBeforeBoss { get; init; } = 3;

    /// <summary>
    /// The most crypt wardens a level holds (0 = none). Where more rooms could have one, the seed draws which; the others
    /// spend their budget on other enemies (issue #1518).
    /// </summary>
    public int CryptWardensPerLevelMax { get; init; } = 2;

    /// <summary>What a crossbow skeleton costs (issue #334; provisional).</summary>
    public int CrossbowSkeletonCost { get; init; } = 4;

    /// <summary>
    /// From where on crossbow skeletons appear: 0 = from the combat room nearest to the start, 1 = only in the farthest,
    /// 0.4 = from the middle rooms on (issue #334; provisional).
    /// </summary>
    public float CrossbowSkeletonFromShare { get; init; } = 0.4f;

    /// <summary>Weight of crossbow skeletons in the rooms where they appear (0 = none; provisional).</summary>
    public float CrossbowSkeletonWeight { get; init; } = 0.18f;

    /// <summary>Most crossbow skeletons in one room: bolts from more sides than this are hard to read (provisional).</summary>
    public int MaxCrossbowSkeletonsPerRoom { get; init; } = 1;

    /// <summary>
    /// Most elite enemies in one room (issue #1812; provisional): stronger ghouls, crossbow skeletons and the crypt
    /// warden together. Skeletons and warden are set with the level; what is above the limit is an ordinary ghoul
    /// (<see cref="Gameplay.EnemyVariants"/>).
    /// </summary>
    public int MaxElitesPerRoom { get; init; } = 2;

    /// <summary>Weight of ghouls near the start (the weights of all kinds count in proportion).</summary>
    public float GhoulWeightNear { get; init; } = 0.85f;

    /// <summary>Weight of ghouls far from the start (and in the boss room).</summary>
    public float GhoulWeightFar { get; init; } = 0.6f;

    /// <summary>Weight of bats near the start.</summary>
    public float BatWeightNear { get; init; } = 0.15f;

    /// <summary>Weight of bats far from the start (and in the boss room).</summary>
    public float BatWeightFar { get; init; } = 0.4f;

    /// <summary>Most bats in one room (issue #391): once a room holds this many, its budget buys only ghouls.</summary>
    public int MaxBatsPerRoom { get; init; } = 3;

    /// <summary>
    /// Least distance (metres, cell middle to cell middle) of an enemy from the room's doors - in a combat room also
    /// where it comes out of the floor or the ceiling when the room seals (issue #424).
    /// </summary>
    public float DoorDistance { get; init; } = 4f;

    /// <summary>
    /// Half the angle (degrees) of the cone straight into the room through a door, seen from the door cell (issue
    /// #490). Inside it an enemy only needs <see cref="DoorDistance"/>; beside it - next to the door frame, where
    /// whoever comes in does not see it - it needs <see cref="SideDoorDistance"/>.
    /// </summary>
    public float DoorConeAngle { get; init; } = 30f;

    /// <summary>
    /// Least distance (metres, cell middle to cell middle) of an enemy from a door of its room when it stands outside
    /// the door's cone (<see cref="DoorConeAngle"/>) - to the side of the door (issue #490). Never below
    /// <see cref="DoorDistance"/>.
    /// </summary>
    public float SideDoorDistance { get; init; } = 10f;

    /// <summary>
    /// Least distance (metres, flat, cell middle to the player's feet) of a combat room's enemy from every player when
    /// it comes out (issue #445) - however fast the player runs at it meanwhile (issue #987). So when the room seals, an
    /// enemy whose start cell is nearer to a player than this plus the farthest he can get in <see cref="EmergeTime"/>
    /// moves, still hidden, to the nearest free cell that is far enough and keeps <see cref="DoorDistance"/>; with none,
    /// to the free cell farthest from all players. Once it comes out it stays there (issue #1573). Provisional.
    /// </summary>
    public float PlayerDistance { get; init; } = 3f;

    /// <summary>Least distance (metres) between two enemies of a room.</summary>
    public float Spacing { get; init; } = 2.5f;

    /// <summary>
    /// Seconds an enemy of a combat room takes to come out of the floor (ghoul) or the ceiling (bat) once the room
    /// seals (issue #424). Meanwhile it neither attacks nor can be hit.
    /// </summary>
    public float EmergeTime { get; init; } = 0.8f;
}

/// <summary>
/// Sirius' Relief (issue #438): a player throws silver in and may get a piece of equipment. How far and how loud its
/// water is heard (issue #815) stands here too.
/// </summary>
public sealed record WellBalance
{
    /// <summary>
    /// Chance that a level with room for a well (never its start room, see <see cref="World.WellPlacement"/>) has one, at
    /// most one. Provisional: 1 = every such level, so it can be seen.
    /// </summary>
    public float LevelChance { get; init; } = 1f;

    /// <summary>Radius in metres of the circle nobody walks through.</summary>
    public float CollisionRadius { get; init; } = 0.95f;

    /// <summary>
    /// The least way in metres between that circle and a solid fitting of the room, such as a coffin (issue #1815,
    /// <see cref="World.WellPlacement"/>). Provisional.
    /// </summary>
    public float FittingGap { get; init; } = 1f;

    /// <summary>Silver one throw costs the player who throws.</summary>
    public int Price { get; init; } = 25;

    /// <summary>Chance that a throw gives a piece of equipment, the same at every throw: 0 = never, 1 = always.</summary>
    public float HitChance { get; init; } = 0.35f;

    /// <summary>Throws of all players together until the well is dry; a hit ends it at once.</summary>
    public int MaxThrows { get; init; } = 3;

    /// <summary>
    /// Shares of the tiers of the piece a hit gives, each in proportion to the others. A tier with nothing left in the
    /// loot pool gives the next lower one (<see cref="Gameplay.LootPool.DrawGift"/>).
    /// </summary>
    public ItemTierValues Shares { get; init; } = new() { Common = 14, Rare = 12, Epic = 6, Legendary = 2, Vampiric = 1 };

    /// <summary>
    /// Metres from the ears at which the water of a ready well falls silent (issue #815); it fades from
    /// <see cref="HearingBalance.NearDistance"/> on like every placed sound. Short on purpose: the gurgling lies in the
    /// middle band that ambience keeps free (audio bible, rule 6), so it is heard only near the well.
    /// </summary>
    public float WaterRange { get; init; } = 8f;

    /// <summary>Volume of that water right at the well, 0 to 1 (the file itself is quiet: peak -18 dBFS).</summary>
    public float WaterVolume { get; init; } = 0.631f;
}

/// <summary>
/// Breaking props (issue #1443): wood, clay and pumpkins break under the players' weapons and dashes, never under an enemy's;
/// stone and iron not at all.
/// </summary>
public sealed record PropsBalance
{
    /// <summary>Hits until a prop breaks, kind by kind.</summary>
    public PropHitsBalance HitsToBreak { get; init; } = new();

    /// <summary>How many hits a player's dash into a prop counts as (issue #1737); 0 = a dash harms nothing.</summary>
    public int DashDamage { get; init; } = 1;

    /// <summary>How often a broken prop had silver inside, kind by kind (issue #1814).</summary>
    public PropSilverBalance SilverChances { get; init; } = new();

    /// <summary>The least silver a prop with silver holds. Provisional.</summary>
    public int SilverMin { get; init; } = 1;

    /// <summary>The most silver a prop holds. Provisional.</summary>
    public int SilverMax { get; init; } = 3;

    /// <summary>Seconds from breaking a supporting prop until what stood on it starts to fall (the accepted motion).</summary>
    public float FallDelay { get; init; } = 0.07f;

    /// <summary>Seconds a falling prop is in the air (the accepted motion): then it stands again.</summary>
    public float FallTime { get; init; } = 0.52f;

    /// <summary>Metres a falling prop flies to the side of the blow, as far as there is room. Provisional.</summary>
    public float FallDistance { get; init; } = 0.8f;

    /// <summary>
    /// How often a place for a small prop (bucket, urn, pumpkin) is taken in a run (0 to 1); the large ones stand in every
    /// run. Provisional.
    /// </summary>
    public float SmallChance { get; init; } = 0.6f;
}

/// <summary>Hits until a prop breaks (issue #1443), one value for every kind that breaks.</summary>
public sealed record PropHitsBalance
{
    // One line for every kind of World.PropLibrary that breaks.
    private static readonly FrozenDictionary<string, Func<PropHitsBalance, int>> ByKind = new Dictionary<string, Func<PropHitsBalance, int>>
    {
        [World.PropLibrary.Barrel.Name] = hits => hits.Barrel,
        [World.PropLibrary.Pumpkin.Name] = hits => hits.Pumpkin,
        [World.PropLibrary.LargeCrate.Name] = hits => hits.LargeCrate,
        [World.PropLibrary.MediumCrate.Name] = hits => hits.MediumCrate,
        [World.PropLibrary.SmallCrate.Name] = hits => hits.SmallCrate,
        [World.PropLibrary.Table.Name] = hits => hits.Table,
        [World.PropLibrary.Chair.Name] = hits => hits.Chair,
        [World.PropLibrary.Bucket.Name] = hits => hits.Bucket,
        [World.PropLibrary.Urn.Name] = hits => hits.Urn,
        [World.PropLibrary.Pew.Name] = hits => hits.Pew,
        [World.PropLibrary.Jug.Name] = hits => hits.Jug,
    }.ToFrozenDictionary();

    public int Barrel { get; init; } = 1;

    public int Pumpkin { get; init; } = 1;

    public int LargeCrate { get; init; } = 1;

    public int MediumCrate { get; init; } = 1;

    public int SmallCrate { get; init; } = 1;

    /// <summary>The table shows its damage after the first and the second hit.</summary>
    public int Table { get; init; } = 3;

    public int Chair { get; init; } = 1;

    public int Bucket { get; init; } = 1;

    public int Urn { get; init; } = 1;

    /// <summary>The pew shows its damaged model after the first hit (issue #1531).</summary>
    public int Pew { get; init; } = 2;

    public int Jug { get; init; } = 1;

    /// <summary>True if <paramref name="kind"/> has a value of its own.</summary>
    public bool Has(World.PropKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return ByKind.ContainsKey(kind.Name);
    }

    /// <summary>The hits a prop of <paramref name="kind"/> takes; one of a kind without a value of its own takes one.</summary>
    public int Of(World.PropKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return ByKind.TryGetValue(kind.Name, out var hits) ? hits(this) : 1;
    }
}

/// <summary>
/// How often a broken prop had silver inside (0 to 1, issue #1814), one value for every kind that breaks: a container
/// (barrel, crate, bucket, urn, jug, pumpkin) more often than furniture (table, chair, pew). Provisional.
/// </summary>
public sealed record PropSilverBalance
{
    // One line for every kind of World.PropLibrary that breaks.
    private static readonly FrozenDictionary<string, Func<PropSilverBalance, float>> ByKind = new Dictionary<string, Func<PropSilverBalance, float>>
    {
        [World.PropLibrary.Barrel.Name] = chances => chances.Barrel,
        [World.PropLibrary.Pumpkin.Name] = chances => chances.Pumpkin,
        [World.PropLibrary.LargeCrate.Name] = chances => chances.LargeCrate,
        [World.PropLibrary.MediumCrate.Name] = chances => chances.MediumCrate,
        [World.PropLibrary.SmallCrate.Name] = chances => chances.SmallCrate,
        [World.PropLibrary.Table.Name] = chances => chances.Table,
        [World.PropLibrary.Chair.Name] = chances => chances.Chair,
        [World.PropLibrary.Bucket.Name] = chances => chances.Bucket,
        [World.PropLibrary.Urn.Name] = chances => chances.Urn,
        [World.PropLibrary.Pew.Name] = chances => chances.Pew,
        [World.PropLibrary.Jug.Name] = chances => chances.Jug,
    }.ToFrozenDictionary();

    public float Barrel { get; init; } = 0.25f;

    public float Pumpkin { get; init; } = 0.25f;

    public float LargeCrate { get; init; } = 0.25f;

    public float MediumCrate { get; init; } = 0.25f;

    public float SmallCrate { get; init; } = 0.25f;

    public float Table { get; init; } = 0.1f;

    public float Chair { get; init; } = 0.1f;

    public float Bucket { get; init; } = 0.25f;

    public float Urn { get; init; } = 0.25f;

    public float Pew { get; init; } = 0.1f;

    public float Jug { get; init; } = 0.25f;

    /// <summary>True if <paramref name="kind"/> has a value of its own.</summary>
    public bool Has(World.PropKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return ByKind.ContainsKey(kind.Name);
    }

    /// <summary>
    /// How often a prop of <paramref name="kind"/> holds silver; one of a kind without a value of its own never does (what
    /// never breaks). A kind of <see cref="World.PropLibrary"/> that breaks has one, as a test makes sure.
    /// </summary>
    public float Of(World.PropKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return ByKind.TryGetValue(kind.Name, out var chance) ? chance(this) : 0f;
    }
}

/// <summary>
/// Free-standing columns (issue #539, <see cref="World.ColumnPlacement"/>): a column touches nothing, and the gap it
/// leaves to a wall, a door or another column must let the widest figure through.
/// </summary>
public sealed record ColumnsBalance
{
    /// <summary>
    /// Play in metres on top of the widest figure's diameter (<see cref="BodySizes.WidestFigureDiameter"/>): the gap
    /// between a column and a wall, door or other column must be at least both together. Provisional.
    /// </summary>
    public float Play { get; init; } = 0.2f;

    /// <summary>
    /// Blows of Gorm (chain swing or shock wave, issue #590) a column takes before it breaks: it gives cover up to and
    /// including the blow that breaks it, the next ones go through and the way is free. The client's ruling: three.
    /// </summary>
    public int HitsToBreak { get; init; } = 3;

    /// <summary>
    /// Issue #597: the boss room's columns stand on a grid round its middle (<see cref="World.BossRoomColumns"/>), this
    /// many across the room, in as many rows as <see cref="BossRoomRows"/> says (0 = none). Provisional: 2.
    /// </summary>
    public int BossRoomPerSide { get; init; } = 2;

    /// <summary>Issue #597: metres between two neighbouring columns of a row. Provisional: 16.</summary>
    public float BossRoomSpacing { get; init; } = 16f;

    /// <summary>
    /// Issue #1285: rows of columns along the way from the boss room's door to Gorm (0 = none). Provisional: 3, so six
    /// columns (two files of three) where there were four.
    /// </summary>
    public int BossRoomRows { get; init; } = 3;

    /// <summary>Issue #1285: metres between two neighbouring rows. Provisional: 8.</summary>
    public float BossRoomRowSpacing { get; init; } = 8f;
}

/// <summary>
/// Directional sound (issue #491): what a player hears of a sound with a place in the world (see
/// <see cref="Audio.Hearing"/>). Provisional until the listening test.
/// </summary>
public sealed record HearingBalance
{
    /// <summary>Up to this distance (metres, ears to source) a sound is at full volume ...</summary>
    public float NearDistance { get; init; } = 2f;

    /// <summary>... from there it fades and at this distance it is silent.</summary>
    public float Range { get; init; } = 30f;

    /// <summary>How the fade bends: 1 = straight, above 1 = it falls fast at first and lingers quietly further out.</summary>
    public float Rolloff { get; init; } = 1.5f;

    /// <summary>
    /// How far a sound right beside the ears goes to that side (1 = only in that ear, 0 = always in the middle). Below 1
    /// so the far ear still hears a little.
    /// </summary>
    public float MaxPan { get; init; } = 0.8f;
}

/// <summary>
/// The music clock (issue #1204, music architecture, sections 2 and 6): Core plans every change of the music at least
/// <see cref="LeadTicks"/> ahead, so the presentation knows it before it writes the frames it falls in.
/// </summary>
public sealed record MusicBalance
{
    /// <summary>
    /// The lead V in ticks (60 a second): a change triggered at tick T begins at the first bar boundary (or beat) at or
    /// after T + V, and a planned change may only be struck out while it lies at least V ahead. 14 covers the buffer of
    /// the mixer (about 186 ms, music architecture, section 6).
    /// </summary>
    public int LeadTicks { get; init; } = 14;

    /// <summary>
    /// Ticks without any sign of a fight (an enemy noticing, winding up or hitting, a player hit, a room sealing) after
    /// which the fight is over and the combat layer fades out. Provisional: 6 s.
    /// </summary>
    public int CombatAfterTicks { get; init; } = 360;

    /// <summary>
    /// The tension threshold (issues #1207 and #1226, music architecture, section 4): once Gorm's health falls to this
    /// share of his maximum, the riser of the boss music begins at the first bar boundary at least V later and runs once
    /// (16 s); on the tick its drop begins, Gorm begins his phase 2. Provisional: 0.67 (0.6 until #1229, 0.75 until #1251; verdicts of the human after the
    /// boss tests of 2026-12-17 and 2026-12-19: first earlier, then not so early; issues #1229, #1251).
    /// </summary>
    public float TensionHealth { get; init; } = 0.67f;

    /// <summary>
    /// The volume of the boss fight music (before the master volume), 1 = the level of its file. Provisional: 1.99, about
    /// 6 dB above the file (1.41 until #1251; issues #1229, #1251). The file peaks at -7.4 dBFS and the music stream carries 32-bit floats, so the
    /// factor may go above 1; <c>music.bossVolume</c> may be 2 at most (6 dB, peak still -1.4 dBFS before the master volume).
    /// </summary>
    public float BossVolume { get; init; } = 1.99f;

    /// <summary>
    /// The volume of the music while the level-up window is open, 1 = as loud as without it (issue #1269); at most 1.
    /// The low-pass takes a little more away. Provisional: 0.5.
    /// </summary>
    public float BoonWindowVolume { get; init; } = 0.5f;

    /// <summary>
    /// The cutoff of the low-pass that dulls the music while the level-up window is open, in hertz (issue #1269).
    /// Provisional: 500 - the pieces are dark, a higher cutoff is hardly heard on them.
    /// </summary>
    public float BoonWindowCutoffHz { get; init; } = 500f;

    /// <summary>
    /// Seconds the music takes into the muffled state when the level-up window opens, and back when it closes
    /// (issue #1269). Provisional: 0.4.
    /// </summary>
    public float BoonWindowFadeSeconds { get; init; } = 0.4f;
}

/// <summary>
/// Doors (issue #245): seconds a door takes to swing fully open. Only the picture moves - the passage is free the moment
/// the door is opened. A cracked wall has no time: it breaks at once.
/// </summary>
public sealed record DoorsBalance
{
    /// <summary>Wooden double door.</summary>
    public float NormalOpenTime { get; init; } = 0.9f;

    /// <summary>Iron door, with or without padlock (one heavy leaf).</summary>
    public float LockedOpenTime { get; init; } = 1.3f;

    /// <summary>Boss door (two heavy iron leaves): 132 ticks, evenly (issue #566).</summary>
    public float BossOpenTime { get; init; } = 2.2f;

    /// <summary>
    /// Ticks (60 a second) the boss door takes to swing shut when its boss room seals (issue #566): a run-up, the hard
    /// stop at <see cref="BossShutTick"/>, then the rest of the slam.
    /// </summary>
    public int BossCloseTicks { get; init; } = 100;

    /// <summary>
    /// The tick of the closing boss door's hard stop (issue #566): the leaves meet, and from this tick on the door blocks.
    /// Before it, the way is still free.
    /// </summary>
    public int BossShutTick { get; init; } = 78;

    /// <summary>The time for <paramref name="kind"/>; 0 for a cracked wall.</summary>
    public float OpenTime(World.DoorKind kind) => kind switch
    {
        World.DoorKind.Normal => NormalOpenTime,
        World.DoorKind.Locked or World.DoorKind.Iron => LockedOpenTime,
        World.DoorKind.Boss => BossOpenTime,
        World.DoorKind.Cracked => 0f,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

/// <summary>
/// Portcullises (issue #540): ticks (60 a second) a grate takes to fall shut and to rise fully open. The fall keeps its
/// shape for any length: two jerks, then the drop and a short bounce (see <see cref="GrateTravel"/>).
/// </summary>
public sealed record GratesBalance
{
    /// <summary>Fall "b - two jerks" as the human chose it: shut from tick 47 of 63.</summary>
    public int FallTicks { get; init; } = 63;

    /// <summary>An even rise, a little slower at start and end.</summary>
    public int LiftTicks { get; init; } = 126;

    /// <summary>
    /// Metres above the floor (issue #558): a rising grate keeps its door blocked until its spike tips hang higher than
    /// this. (A falling one blocks from the tick its arena seals - nobody escapes.) The height comes from
    /// <see cref="GrateTravel.Height"/>, the same number the picture uses.
    /// </summary>
    public float BlockHeight { get; init; } = 1.85f;
}

/// <summary>Balancing values of the blood vial.</summary>
public sealed record BloodVialBalance
{
    /// <summary>Health it gives back - never above the maximum.</summary>
    public int Heal { get; init; } = 30;
}

/// <summary>Balancing values of the player character.</summary>
public sealed record PlayerBalance
{
    /// <summary>The player's health at the start (and the most it can be).</summary>
    public int MaxHealth { get; init; } = 100;

    /// <summary>
    /// What a critical hit (a head hit) does, as a factor on the damage: 1.5 = 150 % (issue #1551; provisional). Boons and
    /// Hunter's Eye add to it (<see cref="Gameplay.Player.CritDamage"/>).
    /// </summary>
    public float CritDamage { get; init; } = 1.5f;

    /// <summary>Top walking speed in metres per second.</summary>
    public float MaxSpeed { get; init; } = 6f;

    /// <summary>
    /// Walking speed as a multiple of <see cref="MaxSpeed"/> while no enemy is alive in the level (issue #978) -
    /// faster through cleared rooms. 1 = no change.
    /// </summary>
    public float EmptyLevelSpeedFactor { get; init; } = 1.5f;

    /// <summary>Time in seconds to go from standing to top speed (and from top speed to standing).</summary>
    public float AccelerationTime { get; init; } = 0.1f;

    /// <summary>Speed change per second, derived from the two values above.</summary>
    public float Acceleration => MaxSpeed / AccelerationTime;

    /// <summary>How much of the ground acceleration is available in the air (1 = full control, 0 = none).</summary>
    public float AirControl { get; init; } = 0.7f;

    /// <summary>Top speed in the air as a multiple of <see cref="MaxSpeed"/> - a small boost while jumping.</summary>
    public float AirSpeedMultiplier { get; init; } = 1.15f;

    /// <summary>How high a jump lifts the feet, in metres. Must stay below ceiling minus the player's height.</summary>
    public float JumpHeight { get; init; } = 1.3f;

    /// <summary>Time from take-off to landing on flat ground, in seconds. Longer = floatier.</summary>
    public float JumpDuration { get; init; } = 0.8f;

    // Derived from height and duration (physics of a throw straight up):
    // time to the top t = duration / 2, gravity g = 2h / t², take-off speed v = 2h / t.
    private float TimeToApex => JumpDuration / 2f;

    /// <summary>Downward acceleration in m/s² (derived - about 16, still stronger than on Earth's 9.81).</summary>
    public float Gravity => 2f * JumpHeight / (TimeToApex * TimeToApex);

    /// <summary>Upward speed at take-off in m/s (derived).</summary>
    public float JumpSpeed => 2f * JumpHeight / TimeToApex;

    /// <summary>
    /// Landing dip: how deep the eyes sink per m/s of falling speed, in metres.
    /// A normal jump landing (about 6.5 m/s) gives about 12 cm.
    /// </summary>
    public float LandingDipPerSpeed { get; init; } = 0.01875f;

    /// <summary>Landing dip: the eyes never sink further than this, in metres.</summary>
    public float LandingDipMax { get; init; } = 0.22f;

    /// <summary>Landing dip: how long the whole nod (down and back up) takes, in seconds. Longer = softer.</summary>
    public float LandingDipDuration { get; init; } = 0.3f;

    /// <summary>Landing dip: how much the view tilts down per metre of dip, in radians (the "nod").</summary>
    public float LandingTiltPerMetre { get; init; } = 0.35f;

    /// <summary>Perfect jump: how close to the landing (before OR after) the jump must be pressed, in seconds. Bigger = easier.</summary>
    public float PerfectJumpWindow { get; init; } = 0.12f;

    /// <summary>Perfect jump: extra top speed, e.g. 0.2 = +20 %. Does not stack.</summary>
    public float PerfectJumpSpeedBonus { get; init; } = 0.2f;

    /// <summary>Perfect jump: the landing nod is scaled by this (0.4 = only 40 % as deep - "cleanly absorbed").</summary>
    public float PerfectJumpDipFactor { get; init; } = 0.4f;

    /// <summary>Stamina: how many jumps a full bar pays for. Every jump costs one, normal or perfect.</summary>
    public int StaminaJumps { get; init; } = 5;

    /// <summary>
    /// Stamina: seconds from empty to full. Refills only while standing on the ground
    /// (longer than the perfect window, so a chain of jumps never refills it).
    /// </summary>
    public float StaminaRechargeTime { get; init; } = 3f;

    /// <summary>
    /// Jump with an empty bar ("exhausted"): walking speed is lowered by this, e.g. 0.2 = -20 %,
    /// until the chain of jumps ends.
    /// </summary>
    public float ExhaustedJumpSpeedPenalty { get; init; } = 0.2f;

    /// <summary>Dash: how far it goes, in metres (flat, in the walking direction).</summary>
    public float DashDistance { get; init; } = 4f;

    /// <summary>Dash: how long it takes, in seconds. No gravity during this time.</summary>
    public float DashDuration { get; init; } = 0.15f;

    /// <summary>Dodge (on the ground): how long it lasts, in seconds.</summary>
    public float DodgeDuration { get; init; } = 0.4f;

    /// <summary>Dodge: speed in m/s (0.4 s x 10 m/s = about 4 m).</summary>
    public float DodgeSpeed { get; init; } = 10f;

    /// <summary>Dodge: stamina cost in segments.</summary>
    public int DodgeStaminaSegments { get; init; } = 2;

    /// <summary>
    /// Input buffering (issue #1024): a melee press this many seconds before the weapon is ready again is remembered
    /// and starts the next swing in the first tick it may - pressed earlier, it is lost. 0 = no buffering.
    /// </summary>
    public float AttackBufferWindow { get; init; } = 0.2f;

    /// <summary>
    /// Ranged weapons (issue #1146): the wait after a shot only runs while the weapon is in the hand. Put away with
    /// no more than this share of the wait left (0.2 = the last fifth), the weapon is ready when drawn again; put away
    /// earlier, the wait starts again from the full length. 0 = no buffer.
    /// </summary>
    public float RangedPutAwayBuffer { get; init; } = 0.2f;

    /// <summary>
    /// Reload and evade (issue #1281): a dodge or dash that starts when a reload needs no more than this many seconds
    /// to finish does not break it off - it runs to the end during the move. Starting earlier, the evade breaks the
    /// reload off as before. Same for every ranged weapon (provisional: half of the pistol's reload). 0 = no buffer.
    /// </summary>
    public float ReloadDashBuffer { get; init; } = 0.75f;

    /// <summary>Ducking and standing up take this long, in seconds (smooth, no jerk).</summary>
    public float CrouchTransitionTime { get; init; } = 0.1f;
}

/// <summary>
/// Balancing values of a melee weapon - the silver blade (<see cref="Balance.Blade"/>), the club
/// (<see cref="Balance.Club"/>), the hunter's axe (<see cref="Balance.HuntersAxe"/>) and the whip
/// (<see cref="Balance.Whip"/>) have the same kind of values
/// (decision record 0008).
/// </summary>
public sealed record MeleeBalance
{
    /// <summary>Seconds before the next swing.</summary>
    public float Cooldown { get; init; } = 0.4f;

    /// <summary>Damage per hit.</summary>
    public int Damage { get; init; } = 40;

    /// <summary>
    /// What a hit on a target right in front does of <see cref="Damage"/> (issue #1044) ...
    /// </summary>
    public float NearDamage { get; init; } = 1f;

    /// <summary>
    /// ... and one on a target at the end of <see cref="Range"/> (in between: linear, see
    /// <see cref="Gameplay.MeleeStrike.DistanceFactor"/>). Both 1 = the distance makes no difference.
    /// </summary>
    public float FarDamage { get; init; } = 1f;

    /// <summary>Seconds of holding the button until the blade is fully charged.</summary>
    public float ChargeTime { get; init; } = 1f;

    /// <summary>Damage multiplier when fully charged (2 = 200 %), linear from 1 when not charged.</summary>
    public float ChargeMaxMultiplier { get; init; } = 2f;

    /// <summary>Stamina segments a full charge costs (spent linearly while charging).</summary>
    public int ChargeStaminaSegments { get; init; } = 1;

    /// <summary>How far it reaches from the eyes, in metres (to the surface of the target).</summary>
    public float Range { get; init; } = 2f;

    /// <summary>Full width of the cone in degrees (90 = 45 to each side, also up and down).</summary>
    public float Angle { get; init; } = 90f;

    /// <summary>
    /// The tip of the cone lies this far behind the eyes, in metres - so right in front of you the cone is already
    /// about a metre wide and close enemies at the side are hit. The reach still counts from the eyes.
    /// </summary>
    public float ConeStartBehind { get; init; } = 0.6f;

    /// <summary>A hit pushes ghouls and bats this far away (metres; not Gorm) ...</summary>
    public float Knockback { get; init; }

    /// <summary>... and this far when fully charged (in between: linear).</summary>
    public float ChargedKnockback { get; init; }

    /// <summary>The push (or the pull, <see cref="PullTo"/>) takes this long (seconds); meanwhile the enemy does nothing else.</summary>
    public float KnockbackTime { get; init; } = 0.25f;

    /// <summary>
    /// The push of one attack of this weapon (issue #1023), before the enemy's own factor: the plain swing
    /// (<paramref name="charge"/> 0) pushes <see cref="Knockback"/>, the fully charged one (1) <see cref="ChargedKnockback"/>,
    /// linear in between.
    /// </summary>
    public float KnockbackAt(float charge) => Knockback + (charge * (ChargedKnockback - Knockback));

    /// <summary>
    /// A hit pulls ghouls and bats in towards the one who swung (not Gorm) until they stand this far from them,
    /// measured flat in metres (issue #202, the whip). 0 = the weapon pulls no one. An enemy already nearer stays put.
    /// </summary>
    public float PullTo { get; init; }
}

/// <summary>
/// Balancing values of a ranged weapon - the pistol (<see cref="Balance.Pistol"/>), the rifle
/// (<see cref="Balance.Rifle"/>), the blunderbuss (<see cref="Balance.Blunderbuss"/>), the stake crossbow
/// (<see cref="Balance.StakeCrossbow"/>) and the throwing knives (<see cref="Balance.ThrowingKnives"/>) have the same
/// kind of values (decision record 0008).
/// </summary>
public sealed record RangedBalance
{
    /// <summary>Damage per hit. A bit less than the blade, but with its slow rate every shot must count.</summary>
    public int Damage { get; init; } = 35;

    /// <summary>How far a shot reaches, in metres.</summary>
    public float Range { get; init; } = 50f;

    /// <summary>Seconds before the next shot.</summary>
    public float Cooldown { get; init; } = 0.7f;

    /// <summary>Rounds in a full magazine (decision record 0008) ...</summary>
    public int MagazineSize { get; init; } = 7;

    /// <summary>... and the seconds a reload takes. The supply is unlimited.</summary>
    public float ReloadTime { get; init; } = 1.5f;

    /// <summary>How many enemies a shot goes on through after the first (0 = it stops in the first). Walls stop it.</summary>
    public int Pierce { get; init; }

    /// <summary>Bullets (pellets) one shot fires; each hits on its own with <see cref="Damage"/>.</summary>
    public int Pellets { get; init; } = 1;

    /// <summary>Full width of the cone the pellets fly in, in degrees (0 = all straight ahead). The spread comes from the seed.</summary>
    public float Spread { get; init; }
}

/// <summary>Balancing values of the training dummy.</summary>
public sealed record DummyBalance
{
    /// <summary>Health (and the most it can be).</summary>
    public int MaxHealth { get; init; } = 100;

    /// <summary>Seconds it lies on the ground before it stands up again.</summary>
    public float DownTime { get; init; } = 3f;
}

/// <summary>Balancing values of Gorm, the Chained (decision record 0007). His attacks come with issue #165.</summary>
public sealed record GormBalance
{
    /// <summary>His health.</summary>
    public int MaxHealth { get; init; } = 10800;

    /// <summary>Walking speed in m/s - slower than the player.</summary>
    public float Speed { get; init; } = 2.5f;

    /// <summary>He stops walking this close to the player (metres, middle to middle).</summary>
    public float StopDistance { get; init; } = 3f;

    /// <summary>Seconds between path searches.</summary>
    public float RepathTime { get; init; } = 0.5f;

    /// <summary>Least silver he leaves behind.</summary>
    public int SilverMin { get; init; } = 100;

    /// <summary>Most silver he leaves behind.</summary>
    public int SilverMax { get; init; } = 150;

    /// <summary>
    /// He always leaves a piece of equipment (decision record 0008): Vampiric with this chance, else Epic (0 = always
    /// Epic, 1 = always Vampiric). Rolled with the loot pool's own generator.
    /// </summary>
    public float EquipmentVampiricChance { get; init; } = 0.2f;

    /// <summary>Silver he leaves instead of the equipment when the loot pool has nothing of that tier or above (about the worth the Vampire's Chest gave in silver before issue #1304).</summary>
    public int ExtraSilver { get; init; } = 100;

    /// <summary>
    /// How far behind the silver (metres) his blood vial lies when he dies. Where stone, a column, a wall or the staircase
    /// is in the way there, it turns round him (issues #608, #635, #1530).
    /// </summary>
    public float VialDistance { get; init; } = 1.2f;

    /// <summary>Seconds the spiral staircase takes to rise after his death.</summary>
    public float StairsRiseTime { get; init; } = 3f;

    /// <summary>Up to this distance (metres) he attacks with hammer or chain swing ...</summary>
    public float NearRange { get; init; } = 8f;

    /// <summary>... beyond it, up to this distance, he throws his chain.</summary>
    public float FarRange { get; init; } = 30f;

    /// <summary>Seconds of rest after every attack - the moment to strike back.</summary>
    public float PauseTime { get; init; } = 1.2f;

    /// <summary>Warning before the hammer blow (club raised, red circle on the floor), in seconds.</summary>
    public float HammerWindUp { get; init; } = 0.8f;

    /// <summary>Damage of the hammer's shock wave.</summary>
    public int HammerDamage { get; init; } = 40;

    /// <summary>The shock wave runs along the floor this fast (m/s) ...</summary>
    public float ShockwaveSpeed { get; init; } = 8f;

    /// <summary>... this far (metres) ...</summary>
    public float ShockwaveRadius { get; init; } = 12f;

    /// <summary>
    /// ... and this high (metres): whoever has jumped higher stays unhurt - from the floor or from a prop they stood on
    /// (<see cref="RaisedStandBalance.Reach"/>, issue #1780).
    /// </summary>
    public float ShockwaveHeight { get; init; } = 0.4f;

    /// <summary>A hammer blow that hits nobody gets the club stuck for this long (seconds) ...</summary>
    public float StuckTime { get; init; } = 2f;

    /// <summary>... and meanwhile he takes this many times the damage.</summary>
    public float StuckDamageMultiplier { get; init; } = 2f;

    /// <summary>Warning before the chain swing (chain spun up), in seconds.</summary>
    public float SwingWindUp { get; init; } = 0.6f;

    /// <summary>Damage of the chain swing.</summary>
    public int SwingDamage { get; init; } = 30;

    /// <summary>
    /// Reach of the chain swing (metres, middle to middle). Farther than <see cref="NearRange"/>: one step back
    /// without a dodge is not enough (issue #430, provisional until the next playtest).
    /// </summary>
    public float SwingReach { get; init; } = 12f;

    /// <summary>The swinging chain passes this high above his feet (metres) - from here ...</summary>
    public float SwingLow { get; init; } = 1.05f;

    /// <summary>
    /// ... to here: standing hits, ducked in a dodge (1 m) passes below, and a jump goes over it when the feet are above
    /// this high as the chain passes - so a jump has to be near its top (feet 1.3 m, <see cref="PlayerBalance.JumpHeight"/>),
    /// about a quarter of its time (0.22 s; issue #1252, provisional).
    /// </summary>
    public float SwingHigh { get; init; } = 1.2f;

    /// <summary>The swing sweeps from his left over the front to his right in this time (seconds) ...</summary>
    public float SwingTime { get; init; } = 0.6f;

    /// <summary>... along this arc (degrees; 180 = the half in front of him - behind him you are safe).</summary>
    public float SwingArc { get; init; } = 180f;

    /// <summary>Warning before the chain throw (the hook glows red), in seconds.</summary>
    public float ThrowWindUp { get; init; } = 0.5f;

    /// <summary>The hook flies this fast (m/s), straight to the point he aimed at (<see cref="HookLead"/>).</summary>
    public float HookSpeed { get; init; } = 18f;

    /// <summary>
    /// How much he aims ahead of a moving player (issue #437, provisional): 1 = to where they will be when the hook
    /// arrives if they keep their pace, 0 = where they stand.
    /// </summary>
    public float HookLead { get; init; } = 1f;

    /// <summary>... but at most this far (metres) ahead of where they stand - a far runner is missed.</summary>
    public float HookLeadMax { get; init; } = 6f;

    /// <summary>
    /// This long before the throw (seconds) his aim locks: he stands rigid and no longer turns - whoever stops or dodges
    /// now escapes (issue #437, provisional). Not shortened in phase 2.
    /// </summary>
    public float HookLockTime { get; init; } = 0.2f;

    /// <summary>
    /// After this long chasing a player without an attack (seconds) he stops and throws, even right after a throw and
    /// if he could not otherwise (issue #437, provisional; 0 = never). Needs a clear line and the target within
    /// <see cref="FarRange"/>.
    /// </summary>
    public float ChaseThrowTime { get; init; } = 8f;

    /// <summary>... the last this many seconds of it his hook swings at his side: the warning.</summary>
    public float ChaseWarnTime { get; init; } = 2f;

    /// <summary>Damage of the hook.</summary>
    public int ThrowDamage { get; init; } = 20;

    /// <summary>A hit pulls the player to this distance from him (metres) ...</summary>
    public float PullDistance { get; init; } = 3f;

    /// <summary>... within this time (seconds), without control.</summary>
    public float PullTime { get; init; } = 0.4f;

    /// <summary>Seconds he roars at the start of phase 2 - he does not attack meanwhile.</summary>
    public float RoarTime { get; init; } = 2.0f;

    /// <summary>In phase 2 he is this many times as fast: walking, warnings and pauses (1.3 = 30 % faster).</summary>
    public float Phase2SpeedUp { get; init; } = 1.4f;

    /// <summary>In phase 2 every hammer blow shakes this many stones from the ceiling ...</summary>
    public int StoneCount { get; init; } = 6;

    /// <summary>... each landing at most this far (metres) from the player ...</summary>
    public float StoneSpread { get; init; } = 4f;

    /// <summary>... announced by its landing zone on the floor (a ring that fills up) this long (seconds) ...</summary>
    public float StoneWarning { get; init; } = 1.5f;

    /// <summary>... hitting whoever stands this close (metres) to where it lands ...</summary>
    public float StoneRadius { get; init; } = 1f;

    /// <summary>... with this damage.</summary>
    public int StoneDamage { get; init; } = 25;

    /// <summary>Phase 2 (issue #1231): seconds of warning before his charge - not shortened in phase 2 ...</summary>
    public float ChargeWindUp { get; init; } = 0.8f;

    /// <summary>
    /// ... but every later charge (issue #1239) warns only this long (seconds); 0 = no warning at all: he runs the tick
    /// the conditions hold - it only comes at a player who keeps far away.
    /// </summary>
    public float ChargeRepeatWindUp { get; init; } = 0f;

    /// <summary>... then he runs this fast (metres per second) ...</summary>
    public float ChargeSpeed { get; init; } = 16f;

    /// <summary>... turning towards the player by at most this many degrees per second ...</summary>
    public float ChargeTurnRate { get; init; } = 30f;

    /// <summary>... at most this far (metres): long enough to catch one who runs straight back from <see cref="ChargeRange"/>.</summary>
    public float ChargeRunLength { get; init; } = 40f;

    /// <summary>He only charges at a player this close (metres) ...</summary>
    public float ChargeRange { get; init; } = 20f;

    /// <summary>... but farther than this (metres); the first charge right after his roar does not wait for that.</summary>
    public float ChargeMinDistance { get; init; } = 12f;

    /// <summary>Damage of the charge on a player it runs into ...</summary>
    public int ChargeDamage { get; init; } = 30;

    /// <summary>
    /// ... also if they stand this far (metres) to the club side of his run line (his left) (issue #1250). The club arm
    /// swings out to 1.95 m (forearm) and 2.48 m (club tip) in the run, measured on the poses of the first charge; 1.6 m is
    /// what the existing tests allow (a player running across is about 2 m off his line by then): at 1.7 m one fails
    /// (GormChargeMotionTests, hit and crash), from 1.8 m eight and from 1.9 m nine, with the club's 2.48 m the same nine. The chain arm has no
    /// value: it is held forward and reaches 0.77 m out, inside his body. 0 takes the club out. Provisional.
    /// </summary>
    public float ChargeClubReach { get; init; } = 1.6f;

    /// <summary>... knocking them this far (metres) away from him ...</summary>
    public float ChargeKnockback { get; init; } = 4f;

    /// <summary>... within this time (seconds), without control.</summary>
    public float ChargeKnockbackTime { get; init; } = 0.3f;

    /// <summary>
    /// A charge that ends on a wall sends out a small shock wave (issue #1253): the hammer's speed, damage and height,
    /// but only this far (metres) from his feet; first 2.5 m (the human asked for 2-3 m), then "mach 5m draus" (2026-12-20). Provisional.
    /// </summary>
    public float ChargeCrashRadius { get; init; } = 5f;

    /// <summary>After the run he stands winded this long (seconds) - not shortened in phase 2 ...</summary>
    public float ChargeRecoverTime { get; init; } = 2f;

    /// <summary>... and charges again at the earliest this many seconds after the run ended.</summary>
    public float ChargeCooldown { get; init; } = 5f;
}

/// <summary>Balancing values of the ghoul.</summary>
public sealed record GhoulBalance
{
    /// <summary>Health (2 blade hits, 2 pistol headshots, 3 pistol body shots).</summary>
    public int MaxHealth { get; init; } = 100;

    /// <summary>Seconds the dead body lies on the ground before it disappears.</summary>
    public float CorpseTime { get; init; } = 2f;

    /// <summary>
    /// It notices a player it can see who is closer than this, in metres. Farther than a player sees through the fog
    /// (<see cref="Presentation.CameraFrame.FogEnd"/> plus its own body): whom a player can see sees him, too - no
    /// enemy stands idle as an easy target in the distance (issue #1573).
    /// </summary>
    public float SightRange { get; init; } = 19f;

    /// <summary>Crawling speed in m/s - a little slower than the player's 6 m/s: you can get away, but not by strolling.</summary>
    public float Speed { get; init; } = 5f;

    /// <summary>It starts its blow when a player is this close (centre to centre, flat), in metres.</summary>
    public float AttackReach { get; init; } = 1.6f;

    /// <summary>
    /// The blow hits a player up to this far away (centre to centre, flat) - farther than <see cref="AttackReach"/>,
    /// so one short step back is not enough; you have to really get away or dodge.
    /// </summary>
    public float HitReach { get; init; } = 2.4f;

    /// <summary>Seconds of drawing back before the blow - the time to step away or dodge.</summary>
    public float WindUpTime { get; init; } = 0.5f;

    /// <summary>The blow only hits a player at most this many degrees to the side of where it faced at the start.</summary>
    public float AttackHalfAngle { get; init; } = 60f;

    /// <summary>Damage of a blow.</summary>
    public int AttackDamage { get; init; } = 30;

    /// <summary>Seconds of rest after a blow.</summary>
    public float RecoverTime { get; init; } = 0.6f;

    /// <summary>The way to the target is searched again at most this often, in seconds.</summary>
    public float RepathTime { get; init; } = 0.5f;

    /// <summary>
    /// How much of a blow's push it takes (issue #1023): the attack's knockback times this. 1 = as far as the attack
    /// says (the ghoul is the middle measure), 0 = it stands firm.
    /// </summary>
    public float KnockbackFactor { get; init; } = 1f;
}

/// <summary>Balancing values of the crypt warden (issue #335): slow, nearly proof against blows from the front, one wide blow.</summary>
public sealed record CryptWardenBalance
{
    /// <summary>Health.</summary>
    public int MaxHealth { get; init; } = 400;

    /// <summary>Seconds the dead body lies on the ground before it disappears.</summary>
    public float CorpseTime { get; init; } = 2.5f;

    /// <summary>
    /// It notices a player it can see who is closer than this, in metres. Farther than a player sees through the fog
    /// (<see cref="Presentation.CameraFrame.FogEnd"/> plus its own body): whom a player can see sees him, too - no
    /// enemy stands idle as an easy target in the distance (issue #1573).
    /// </summary>
    public float SightRange { get; init; } = 19f;

    /// <summary>Walking speed in m/s - slower than the ghoul's crawl: it advances, nothing more.</summary>
    public float Speed { get; init; } = 1.6f;

    /// <summary>It starts its blow when a player is this close (centre to centre, flat), in metres.</summary>
    public float AttackReach { get; init; } = 2.1f;

    /// <summary>The blow hits a player up to this far away (centre to centre, flat), in metres - a wide sweep with the pole.</summary>
    public float HitReach { get; init; } = 2.5f;

    /// <summary>The blow hits a player at most this many degrees to the side of where it faced when it started drawing back: a wide arc.</summary>
    public float SwingHalfAngle { get; init; } = 100f;

    /// <summary>Seconds of drawing back before the blow - always this long, the time to get out of reach or to go round it.</summary>
    public float WindUpTime { get; init; } = 1f;

    /// <summary>Damage of the blow.</summary>
    public int SwingDamage { get; init; } = 40;

    /// <summary>Seconds of rest after the blow - the moment to strike back.</summary>
    public float RecoverTime { get; init; } = 1.4f;

    /// <summary>"In front" is at most this many degrees to the side of the direction it looks in.</summary>
    public float FrontHalfAngle { get; init; } = 60f;

    /// <summary>What a hit from the front still does (0.1 = a tenth of the damage, at least 1 point); from the side and from behind it does all.</summary>
    public float FrontDamageFactor { get; init; } = 0.1f;

    /// <summary>
    /// How much of the push of a counter it takes (issue #1087): the push times this, but as a heavy enemy never more than
    /// <see cref="WeightBalance.HeavyKnockbackMax"/>. 0 = it stands firm. Without a counter no blow moves it.
    /// </summary>
    public float KnockbackFactor { get; init; } = 1f;

    /// <summary>The way to the target is searched again at most this often, in seconds.</summary>
    public float RepathTime { get; init; } = 0.5f;

    /// <summary>The light ring (issue #1332) reaches this far from its feet (flat), in metres.</summary>
    public float RingRadius { get; init; } = 4f;

    /// <summary>It plants its staff for the ring when the player it goes after is this close (flat), in metres, and the ring is ready.</summary>
    public float RingTriggerRange { get; init; } = 5f;

    /// <summary>Seconds of warning before the ring goes out - longer than <see cref="WindUpTime"/>.</summary>
    public float RingWindUpTime { get; init; } = 1.8f;

    /// <summary>What the ring does to every player in it who is not in the air.</summary>
    public int RingDamage { get; init; } = 25;

    /// <summary>The health every other living enemy in the ring gets back, never above its maximum.</summary>
    public int RingHeal { get; init; } = 60;

    /// <summary>
    /// A player who has jumped higher than this passes over the ring, in metres - from its floor or from a prop they stood on
    /// (<see cref="RaisedStandBalance.Reach"/>, issue #1780).
    /// </summary>
    public float RingHeight { get; init; } = 0.6f;

    /// <summary>Seconds from one ring to the next.</summary>
    public float RingInterval { get; init; } = 9f;

    /// <summary>Seconds from one ring to the next while another enemy in the ring is hurt - it comes more often then.</summary>
    public float RingIntervalHurtAllies { get; init; } = 5f;

    /// <summary>Seconds of warning before the ghouls it calls (issue #1567) rise.</summary>
    public float SummonWindUpTime { get; init; } = 2f;

    /// <summary>So many ghouls it called live at most at the same time; a call fills up to that. 0 = it never calls.</summary>
    public int SummonMax { get; init; } = 3;

    /// <summary>Seconds from one call to the next; the first one comes that long after it went for a player.</summary>
    public float SummonInterval { get; init; } = 20f;

    /// <summary>Metres from the warden to the nearest place where a ghoul it calls rises (issue #1567: they rise in a ring round it).</summary>
    public float SummonRingMin { get; init; } = 2f;

    /// <summary>Metres from the warden to the farthest place where a ghoul it calls rises.</summary>
    public float SummonRingMax { get; init; } = 4f;

    /// <summary>Metres: no called ghoul rises closer than this to any player.</summary>
    public float SummonPlayerDistance { get; init; } = 1.5f;

    /// <summary>Seconds: the first blow of a called ghoul lands this long after it is out of the floor at the earliest.</summary>
    public float SummonFirstHitDelay { get; init; } = 1f;

    /// <summary>
    /// A melee blow from behind counts as one into the wound on its back (issue #1802) if the player looks past it by no more than
    /// this, in metres. A shot has to meet the wound itself.
    /// </summary>
    public float WoundBlowMargin { get; init; } = 0.05f;
}

/// <summary>
/// Balancing values of the crossbow skeleton (issue #334): it backs away from a player who comes near, spans its crossbow
/// for a fixed time and shoots a slow bolt. All values provisional.
/// </summary>
public sealed record CrossbowSkeletonBalance
{
    /// <summary>Health: an elite's, twice a ghoul's (issue #334, verdict of 2026-12-25; before: 70).</summary>
    public int MaxHealth { get; init; } = 200;

    /// <summary>Seconds the bones lie on the ground before they disappear.</summary>
    public float CorpseTime { get; init; } = 2.5f;

    /// <summary>It notices a player it can see who is closer than this, in metres.</summary>
    public float SightRange { get; init; } = 16f;

    /// <summary>Walking speed in m/s, when the player it goes after is too far away or out of sight.</summary>
    public float WalkSpeed { get; init; } = 2f;

    /// <summary>Running speed in m/s while it backs away - well below a player's, so it is always caught.</summary>
    public float EvadeSpeed { get; init; } = 3.6f;

    /// <summary>A player it sees who is closer than this (centre to centre, flat, metres) makes it back away.</summary>
    public float EvadeRange { get; init; } = 5f;

    /// <summary>It backs away until every player it sees is at least this far off, in metres. Until then it neither spans nor shoots.</summary>
    public float EvadeEndRange { get; init; } = 7f;

    /// <summary>Farther away than this (metres) it walks up to the player it goes after ...</summary>
    public float ApproachRange { get; init; } = 12f;

    /// <summary>... until it is this close, in metres.</summary>
    public float StandRange { get; init; } = 9f;

    /// <summary>Seconds of spanning and taking aim before the shot - always this long, the warning.</summary>
    public float WindUpTime { get; init; } = 1f;

    /// <summary>Seconds of recoil and settling after the shot.</summary>
    public float RecoverTime { get; init; } = 0.83f;

    /// <summary>Seconds it waits after settling before it spans again.</summary>
    public float PauseTime { get; init; } = 1.15f;

    /// <summary>Speed of the bolt in m/s - slow enough to step aside.</summary>
    public float BoltSpeed { get; init; } = 12f;

    /// <summary>Damage of the bolt.</summary>
    public int BoltDamage { get; init; } = 20;

    /// <summary>Radius of the bolt in metres.</summary>
    public float BoltRadius { get; init; } = 0.1f;

    /// <summary>... and its radius for the stone of the level (issue #1028): 0 = only its middle, so it does not catch on corners.</summary>
    public float BoltWorldRadius { get; init; }

    /// <summary>Seconds until a bolt that hit nothing disappears.</summary>
    public float BoltLifeTime { get; init; } = 4f;

    /// <summary>The way to the target is searched again at most this often, in seconds.</summary>
    public float RepathTime { get; init; } = 0.5f;

    /// <summary>How much of a blow's push it takes (issue #1023): the attack's knockback times this.</summary>
    public float KnockbackFactor { get; init; } = 1f;
}

/// <summary>Balancing values of the vampire bat.</summary>
public sealed record BatBalance
{
    /// <summary>Health: one blade hit or one pistol shot.</summary>
    public int MaxHealth { get; init; } = 40;

    /// <summary>Seconds the dead body lies on the floor before it disappears (counted from its death).</summary>
    public float CorpseTime { get; init; } = 2.5f;

    /// <summary>
    /// It notices a player it can see who is closer than this, in metres. Farther than a player sees through the fog
    /// (<see cref="Presentation.CameraFrame.FogEnd"/> plus its own body): whom a player can see sees him, too - no
    /// enemy stands idle as an easy target in the distance (issue #1573).
    /// </summary>
    public float SightRange { get; init; } = 19f;

    /// <summary>Smallest distance (flat) at which a bat circles the player, in metres. Each bat gets its own.</summary>
    public float CircleRadiusMin { get; init; } = 4f;

    /// <summary>Largest distance (flat) at which a bat circles the player, in metres.</summary>
    public float CircleRadiusMax { get; init; } = 6f;

    /// <summary>While circling it turns round after a random time between this ...</summary>
    public float TurnRoundMin { get; init; } = 2f;

    /// <summary>... and this, in seconds.</summary>
    public float TurnRoundMax { get; init; } = 4f;

    /// <summary>Speed along the circle in m/s - slow enough to follow it with your eyes.</summary>
    public float CircleSpeed { get; init; } = 3f;

    /// <summary>Highest flying speed in m/s (getting to the circle, following a path).</summary>
    public float FlySpeed { get; init; } = 6f;

    /// <summary>Speed up and down in m/s (rising, sinking, bobbing).</summary>
    public float ClimbSpeed { get; init; } = 3f;

    /// <summary>Lowest height above the floor while circling (bottom of its body), in metres.</summary>
    public float CircleHeightMin { get; init; } = 2f;

    /// <summary>Highest height above the floor while circling (bottom of its body), in metres.</summary>
    public float CircleHeightMax { get; init; } = 2.8f;

    /// <summary>Seconds for one rise and sink while circling.</summary>
    public float BobTime { get; init; } = 2f;

    /// <summary>Seconds between two spits.</summary>
    public float SpitInterval { get; init; } = 1.6f;

    /// <summary>Seconds it glows before it spits - the warning.</summary>
    public float SpitWindUpTime { get; init; } = 0.4f;

    /// <summary>It aims this far below the player's eyes, in metres: a ducked (dodging) player is under the bolt.</summary>
    public float SpitAimBelowEyes { get; init; } = 0.2f;

    /// <summary>Seconds between two dives (counted while circling).</summary>
    public float DiveInterval { get; init; } = 6f;

    /// <summary>Seconds of screeching before a dive - the warning; stepping aside now makes it miss.</summary>
    public float ScreechTime { get; init; } = 0.5f;

    /// <summary>Diving speed in m/s.</summary>
    public float DiveSpeed { get; init; } = 10f;

    /// <summary>Damage of its bite at the end of a dive.</summary>
    public int BiteDamage { get; init; } = 20;

    /// <summary>The way to its target is searched again at most this often, in seconds.</summary>
    public float RepathTime { get; init; } = 0.5f;

    /// <summary>
    /// How much of a blow's push it takes (issue #1023): the attack's knockback times this. Above 1: the small, light
    /// bat flies further than a ghoul from the same blow. 0 = it stands firm.
    /// </summary>
    public float KnockbackFactor { get; init; } = 1.5f;
}

/// <summary>
/// Balancing values of a thrown weapon's flight (the throwing knives, <see cref="Balance.KnifeFlight"/>): what a weapon
/// that really flies has on top of its <see cref="RangedBalance"/>.
/// </summary>
public sealed record ThrownBalance
{
    /// <summary>Speed in m/s - far faster than a blood bolt, but a moving target must still be led.</summary>
    public float Speed { get; init; } = 30f;

    /// <summary>How many knives stay stuck in walls and bodies at once; with one more the oldest is gone.</summary>
    public int StuckMax { get; init; } = 24;

    /// <summary>
    /// How often a knife glances off stone before the next stone keeps it (issue #822); 0 = it sticks in the first.
    /// A target ends the flight at once, however often the knife has glanced off.
    /// </summary>
    public int Ricochets { get; init; } = 2;
}

/// <summary>Balancing values of the bat's blood bolt.</summary>
public sealed record BloodBoltBalance
{
    /// <summary>Speed in m/s - fast, but you see it coming.</summary>
    public float Speed { get; init; } = 12f;

    /// <summary>Damage to the player.</summary>
    public int Damage { get; init; } = 20;

    /// <summary>Radius of the ball in metres.</summary>
    public float Radius { get; init; } = 0.15f;

    /// <summary>... and its radius for the stone of the level (issue #1028): 0 = only its middle, so it does not catch on corners.</summary>
    public float WorldRadius { get; init; }

    /// <summary>Seconds until it disappears if it hits nothing.</summary>
    public float LifeTime { get; init; } = 5f;
}

/// <summary>
/// The coat of the hunter (issue #1135, <see cref="Presentation.CoatSway"/>): twelve lanes around the hips, each a chain of
/// four links hanging from the belt. Every link is pulled back to where it hangs at rest by a damped spring and slowed by
/// the air; a link may lean away from its rest direction only up to its cone. Values of the probe from issue #1074
/// (<c>tools/models/mantel_lib.py</c>), accepted there for rest, wind and turning. Only the picture uses them.
/// </summary>
public sealed record CoatBalance
{
    /// <summary>The upper link, just under the belt (rest height 0.86 m).</summary>
    public CoatLinkBalance Upper { get; init; } = new() { Frequency = 9f, ConeDegrees = 55f };

    /// <summary>The link over the thigh (0.68 m).</summary>
    public CoatLinkBalance Thigh { get; init; } = new() { Frequency = 7.5f, ConeDegrees = 65f };

    /// <summary>The link over the knee (0.52 m).</summary>
    public CoatLinkBalance Knee { get; init; } = new() { Frequency = 6f, ConeDegrees = 75f };

    /// <summary>The hem (0.36 m).</summary>
    public CoatLinkBalance Hem { get; init; } = new() { Frequency = 5f, ConeDegrees = 85f };

    /// <summary>Damping of the spring as a share of the critical one: 0.45 gives one or two swings back, no fluttering silk.</summary>
    public float Damping { get; init; } = 0.45f;

    /// <summary>Air resistance in 1/s against the speed of a link through the still air (more where the cloth faces the motion).</summary>
    public float AirDrag { get; init; } = 2.4f;

    /// <summary>Two neighbouring lanes stretch apart at most this much (factor of their rest distance).</summary>
    public float CrossStretch { get; init; } = 1.35f;

    /// <summary>... and come together at most this close (factor of their rest distance).</summary>
    public float CrossSquash { get; init; } = 0.6f;

    /// <summary>Share by which two neighbouring lanes are pulled back toward their rest distance in every pass.</summary>
    public float CrossStiffness { get; init; } = 0.1f;

    /// <summary>Metres a link point keeps from the legs, hips, back, sheath and arm (never closer than at rest).</summary>
    public float PointMargin { get; init; } = 0.03f;

    /// <summary>Metres a corner of the coat keeps from the legs, hips, back, arm, sheath and hand (never closer than at rest).</summary>
    public float CornerMargin { get; init; } = 0.04f;

    /// <summary>Metres from the sheath at which the coat is fully free: it lies under the sheath and stays there.</summary>
    public float SheathBlend { get; init; } = 0.05f;

    /// <summary>The same for the left hand with its cuff and ruffles, which rests in the coat.</summary>
    public float HandBlend { get; init; } = 0.14f;

    /// <summary>Metres below the belt over which the coat gets free: the belt holds it tight.</summary>
    public float BeltBlend { get; init; } = 0.12f;

    /// <summary>Passes of the links' limits (length, cone, neighbours, body) in every tick.</summary>
    public int Passes { get; init; } = 8;

    /// <summary>Passes that push the corners and triangles of the coat out of the body.</summary>
    public int CornerPasses { get; init; } = 12;

    /// <summary>
    /// Share of the way back to its rest place a link glides in every tick once the hunter stands and the coat has stopped
    /// swinging (the corners still pushed out of legs and body): links caught round a thigh would otherwise stay there.
    /// </summary>
    public float Settle { get; init; } = 0.1f;
}

/// <summary>One link of every lane of the coat (issue #1135).</summary>
public sealed record CoatLinkBalance
{
    /// <summary>How fast the link swings back to its rest place, in radians per second (9 is a swing of 0.7 s).</summary>
    public float Frequency { get; init; }

    /// <summary>Degrees the link may lean away from its rest direction.</summary>
    public float ConeDegrees { get; init; }
}
