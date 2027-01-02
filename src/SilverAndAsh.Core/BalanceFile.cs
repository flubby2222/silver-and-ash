using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core;

/// <summary>The balancing values read from a file, and everything that was wrong with the file.</summary>
public sealed record BalanceLoadResult(Balance Balance, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads the balancing file (JSON, e.g. <c>assets/balance.json</c>) into a <see cref="Balance"/>.
/// <para>
/// It never stops the game: a missing or broken file gives the standard values, a missing value its standard value,
/// a misspelled name or a value that would break the game (negative health, a jump higher than the room ...) its
/// standard value - and every such case becomes a warning for the log.
/// </para>
/// </summary>
public static class BalanceFile
{
    /// <summary>Names as in JavaScript ("maxHealth"), comments and a comma after the last entry allowed.</summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,

        // Fill the objects the standard values already made instead of making new ones: so a chest tier written with
        // only some of its values keeps the other standards of its own tier (each tier has different ones).
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Values that may be 0 (a bonus of nothing, no damage, a free move ...). All others must be above 0.</summary>
    private static readonly HashSet<string> ZeroAllowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "player.airControl", "player.perfectJumpSpeedBonus", "player.exhaustedJumpSpeedPenalty",
        "player.landingDipPerSpeed", "player.landingDipMax", "player.landingTiltPerMetre", "player.dodgeStaminaSegments", "player.attackBufferWindow", "player.rangedPutAwayBuffer", "player.reloadDashBuffer",
        "blade.damage", "blade.chargeStaminaSegments", "blade.coneStartBehind", "blade.knockback", "blade.chargedKnockback",
        "club.damage", "club.chargeStaminaSegments", "club.coneStartBehind", "club.knockback", "club.chargedKnockback",
        "huntersAxe.damage", "huntersAxe.chargeStaminaSegments", "huntersAxe.coneStartBehind", "huntersAxe.knockback", "huntersAxe.chargedKnockback",
        "whip.damage", "whip.chargeStaminaSegments", "whip.coneStartBehind", "whip.knockback", "whip.chargedKnockback",
        "blade.pullTo", "club.pullTo", "huntersAxe.pullTo", "whip.pullTo",
        "pistol.damage", "pistol.pierce", "rifle.damage", "rifle.pierce", "pistol.spread", "rifle.spread", "blunderbuss.damage", "blunderbuss.pierce", "blunderbuss.spread", "stakeCrossbow.damage", "stakeCrossbow.pierce", "stakeCrossbow.spread", "throwingKnives.damage", "throwingKnives.pierce", "throwingKnives.spread", "knifeFlight.ricochets", "ghoul.attackDamage", "bat.biteDamage", "bat.spitAimBelowEyes", "bloodBolt.damage",
        "drops.ghoulChance", "drops.batChance", "drops.crossbowSkeletonChance", "experience.crossbowSkeleton", "crossbowSkeleton.boltDamage", "crossbowSkeleton.knockbackFactor", "difficulty.crossbowSkeletonFromShare", "difficulty.crossbowSkeletonWeight", "difficulty.maxCrossbowSkeletonsPerRoom", "difficulty.maxElitesPerRoom", "drops.cryptWardenVialsMin", "drops.cryptWardenVialsMax", "silver.cryptWardenMin", "silver.cryptWardenMax", "experience.cryptWarden", "difficulty.cryptWardenRoomsBeforeBoss", "difficulty.cryptWardensPerLevelMax", "drops.consecratedAmmoShare", "bloodVial.heal",
        "keys.roomChance", "keys.enemyChance", "keys.cryptWardenChance", "keys.crossbowSkeletonChance", "keys.maxAboveLocks", "variants.ghoul.minDistance", "variants.ghoul.chance", "variants.ghoul.chancePerStep", "variants.ghoul.maxChance", "variants.ghoul.keyChance", "loot.higherTierChance", "loot.itemShare", "loot.piecesPerLevelMin", "loot.guaranteedWeapons", "loot.guaranteedItems", "chests.treasureChestsMin", "chests.treasureChestsMax", "chests.goodChestsMax",
        "chests.treasure.lockedChance", "chests.treasure.open.common", "chests.treasure.open.rare", "chests.treasure.open.epic", "chests.treasure.open.legendary", "chests.treasure.open.vampiric", "chests.treasure.locked.common", "chests.treasure.locked.rare", "chests.treasure.locked.epic", "chests.treasure.locked.legendary", "chests.treasure.locked.vampiric", "chests.secret.lockedChance", "chests.secret.open.common", "chests.secret.open.rare", "chests.secret.open.epic", "chests.secret.open.legendary", "chests.secret.open.vampiric", "chests.secret.locked.common", "chests.secret.locked.rare", "chests.secret.locked.epic", "chests.secret.locked.legendary", "chests.secret.locked.vampiric", "chests.equipmentChance.common", "chests.equipmentChance.rare", "chests.equipmentChance.epic", "chests.equipmentChance.legendary", "chests.equipmentChance.vampiric", "props.silverChances.barrel", "props.silverChances.pumpkin", "props.silverChances.largeCrate", "props.silverChances.mediumCrate", "props.silverChances.smallCrate", "props.silverChances.table", "props.silverChances.chair", "props.silverChances.bucket", "props.silverChances.urn", "props.silverChances.pew", "props.silverChances.jug", "props.silverMin", "props.dashDamage", "props.silverMax", "props.smallChance", "silver.ghoulChance", "silver.batChance", "silver.ghoulMin", "silver.ghoulMax", "silver.batMin", "silver.batMax", "silver.collectDelay",
        "experience.ghoul", "experience.bat", "experience.doubleKillBonus", "experience.tripleKillBonus", "experience.multiKillBonus", "combo.extraTime", "combo.bonusIsDamage", "combo.firstTierBonus", "combo.secondTierBonus", "combo.thirdTierBonus", "combo.firstTierDamage", "combo.secondTierDamage", "combo.thirdTierDamage", "well.levelChance", "well.hitChance", "well.shares.common", "well.shares.rare", "well.shares.epic", "well.shares.legendary", "well.shares.vampiric", "well.waterVolume",
        "boons.staminaRegen", "boons.health", "boons.damage", "boons.experience", "boons.critDamage", "boons.stagger", "statusEffects.stun.graceSeconds",
        "layout.corridorChance", "layout.maxLoops", "gorm.pauseTime", "gorm.stoneCount", "gorm.stoneDamage", "gorm.equipmentVampiricChance", "gorm.extraSilver", "layout.treasureRooms", "layout.treasureDoorLockedChance", "layout.secretRooms",
        "difficulty.budgetNear", "difficulty.budgetFar", "difficulty.budgetBoss",
        "difficulty.ghoulWeightNear", "difficulty.ghoulWeightFar", "difficulty.batWeightNear", "difficulty.batWeightFar",
        "difficulty.spacing", "columns.bossRoomPerSide", "columns.bossRoomRows",
        "statusEffects.weaponShare", "statusEffects.weaponHitChance.common", "statusEffects.weaponHitChance.rare",
        "statusEffects.weaponHitChance.epic", "statusEffects.weaponHitChance.legendary", "statusEffects.weaponHitChance.vampiric",
        "items.huntersBootsSpeed", "items.ironFlaskHeal", "items.silverRosaryHeal", "items.quickdrawHolsterReload",
        "items.huntersEyeCritDamage", "items.leech.share",
        "ghoul.knockbackFactor", "bat.knockbackFactor", "variants.ghoul.knockbackFactor",   // 0 = stands firm (issue #1023)
        "cryptWarden.summonMax", "cryptWarden.summonFirstHitDelay",   // 0 = it calls nobody, its ghouls strike at once (issue #1567)
        "cryptWarden.woundBlowMargin",   // 0 = a blow must be aimed at the wound itself (issue #1802)
        "cryptWarden.knockbackFactor", "weight.heavyKnockbackMax", "counter.knockback",   // 0 = no push; a counter still breaks the attack off (issue #1087)
        "impact.wallDamage", "impact.enemyDamage", "impact.minPathLeft", "impact.shove",   // 0 = no damage, any path counts, not moved (issue #1035)
        "gorm.chargeTurnRate", "gorm.chargeMinDistance", "gorm.chargeDamage", "gorm.chargeKnockback", "gorm.chargeClubReach", "gorm.chargeCooldown", "gorm.chargeRepeatWindUp",   // 0 = runs straight, at any distance, ... (issue #1231)
        "ghoulLeap.chance", "ghoulLeap.damage",   // 0 = never leaps, a leap without damage (issue #1581)
        "raisedStand.reach",   // 0 = only whoever stands on the enemy's own floor is in its reach (issue #1780)
        "attackTurns.gap", "attackTurns.behindDelay", "attackTurns.waitPace", "attackTurns.waitSlack", "attackTurns.keepPlaceTime",   // 0 = attacks land together, from behind as often, waiting enemies stand and lose their place with their reach (issue #1403)
        "surround.angle", "surround.lead", "surround.patience",   // 0 = every ghoul comes straight on, aims at where the player is, comes straight from 4 m on (issue #1816)
        "hitShake.dealt.light.radians", "hitShake.dealt.light.seconds", "hitShake.dealt.heavy.radians", "hitShake.dealt.heavy.seconds",   // 0 = no shake (issue #1021)
        "hitShake.taken.light.radians", "hitShake.taken.light.seconds", "hitShake.taken.heavy.radians", "hitShake.taken.heavy.seconds",
        "tremble.light.ticks", "tremble.light.ghoul", "tremble.light.gorm", "tremble.heavy.ticks", "tremble.heavy.ghoul", "tremble.heavy.gorm",   // 0 = no tremble (issue #1529)
        "shotWidths.pistol.enemies", "shotWidths.pistol.world", "shotWidths.rifle.enemies", "shotWidths.rifle.world",   // 0 = a line without width (issue #1028)
        "shotWidths.blunderbuss.enemies", "shotWidths.blunderbuss.world", "shotWidths.stakeCrossbow.enemies", "shotWidths.stakeCrossbow.world",
        "shotWidths.throwingKnives.enemies", "shotWidths.throwingKnives.world", "bloodBolt.worldRadius", "crossbowSkeleton.boltWorldRadius",
        "coat.airDrag", "coat.crossStiffness", "coat.pointMargin", "coat.cornerMargin",   // no air, loose neighbours, no gap (issue #1135)
    };

    /// <summary>
    /// Lowest sensible values. An enemy never stands in a doorway nor comes out on a player's cell (issue #445): door
    /// and player distance are at least one cell. A player walks at least half a metre a second (issue #706): with a
    /// top speed of almost 0 the steps would come in floods - the game neither moves nor sounds right below that.
    /// </summary>
    private static readonly Dictionary<string, double> Minimum = new(StringComparer.OrdinalIgnoreCase)
    {
        ["player.maxSpeed"] = 0.5,
        ["coat.crossStretch"] = 1,               // neighbouring lanes of the coat may part at least as far as at rest (issue #1135)
        ["player.emptyLevelSpeedFactor"] = 0.5,
        ["player.critDamage"] = 1,          // below 100 % a head hit would do less than a body hit (issue #1551)
        ["ghoulLeap.minDistance"] = 3,      // from nearer the way up to the take-off would leave no room for a flight (issue #1581)
        ["ghoulLeap.minFlight"] = 1,
        ["difficulty.doorDistance"] = Level.CellSize,
        ["difficulty.playerDistance"] = Level.CellSize,
        ["difficulty.sideDoorDistance"] = Level.CellSize,
        ["cryptWarden.summonRingMin"] = 1,        // nearer the ghouls would rise inside the warden (issue #1567) ...
        ["cryptWarden.summonPlayerDistance"] = 1, // ... or inside a player
        ["music.boonWindowCutoffHz"] = 100,       // below that the music is all but gone (issue #1269)
        ["music.boonWindowFadeSeconds"] = 0.05,   // a shorter fade is heard as a click (issue #1269)
    };

    /// <summary>
    /// Highest sensible values. A jump may at most bring the head up to the ceiling. A mark at most doubles the damage
    /// and lasts at most half a minute (issue #504). A skill point comes at the latest every 20 levels (issue #502).
    /// </summary>
    private static readonly Dictionary<string, double> Maximum = new(StringComparer.OrdinalIgnoreCase)
    {
        ["player.airControl"] = 1,
        ["player.jumpHeight"] = Cell.DefaultCeilingHeight - BodySizes.Player.Height,
        ["shotWidths.pistol.enemies"] = 0.25,   // less than a player's radius: nothing beside their eyes is in the way of a shot (issue #1028)
        ["shotWidths.rifle.enemies"] = 0.25,
        ["shotWidths.blunderbuss.enemies"] = 0.25,
        ["shotWidths.stakeCrossbow.enemies"] = 0.25,
        ["shotWidths.throwingKnives.enemies"] = 0.25,
        ["blade.angle"] = 180,
        ["club.angle"] = 180,
        ["huntersAxe.angle"] = 180,
        ["whip.angle"] = 180,
        ["pistol.spread"] = 90,
        ["rifle.spread"] = 90,
        ["blunderbuss.spread"] = 90,
        ["stakeCrossbow.spread"] = 90,
        ["throwingKnives.spread"] = 90,
        ["throwingKnives.pierce"] = 0,   // a knife sticks in the first thing it hits (issue #204)
        ["combo.extraTime"] = 10,        // longer than from one fight to the next: a combo would never end (issue #1593)
        ["ghoul.attackHalfAngle"] = 180,
        ["drops.ghoulChance"] = 1,
        ["drops.batChance"] = 1,
        ["drops.crossbowSkeletonChance"] = 1,
        ["difficulty.crossbowSkeletonFromShare"] = 1,
        ["crossbowSkeleton.boltSpeed"] = 60,   // a metre a tick: faster and nobody sees the bolt coming (issue #334)
        ["cryptWarden.swingHalfAngle"] = 180,
        ["cryptWarden.frontHalfAngle"] = 180,
        ["cryptWarden.frontDamageFactor"] = 1,
        ["drops.consecratedAmmoShare"] = 1,
        ["silver.ghoulChance"] = 1,
        ["props.silverChances.barrel"] = 1,
        ["props.silverChances.pumpkin"] = 1,
        ["props.silverChances.largeCrate"] = 1,
        ["props.silverChances.mediumCrate"] = 1,
        ["props.silverChances.smallCrate"] = 1,
        ["props.silverChances.table"] = 1,
        ["props.silverChances.chair"] = 1,
        ["props.silverChances.bucket"] = 1,
        ["props.silverChances.urn"] = 1,
        ["props.silverChances.pew"] = 1,
        ["props.silverChances.jug"] = 1,
        ["props.smallChance"] = 1,
        ["keys.roomChance"] = 1,
        ["keys.enemyChance"] = 1,
        ["keys.cryptWardenChance"] = 1,
        ["keys.crossbowSkeletonChance"] = 1,
        ["keys.maxAboveLocks"] = 100,   // no level comes near that many keys: the cap is off (issue #1811)
        ["variants.ghoul.chance"] = 1,
        ["variants.ghoul.chancePerStep"] = 1,
        ["variants.ghoul.maxChance"] = 1,
        ["variants.ghoul.keyChance"] = 1,
        ["variants.ghoul.bodyFactor"] = BodySizes.Gorm.Radius / BodySizes.Ghoul.Radius,   // never wider than Gorm, the widest figure the gaps are made for (issue #851)
        ["loot.higherTierChance"] = 1,
        ["loot.itemShare"] = 1,
        ["chests.treasure.lockedChance"] = 1,
        ["chests.treasure.open.vampiric"] = 0,   // Vampiric only from a locked chest (issue #1306)
        ["chests.secret.lockedChance"] = 1,
        ["chests.secret.open.vampiric"] = 0,   // Vampiric only from a locked chest (issue #1306)
        ["chests.equipmentChance.common"] = 1,
        ["chests.equipmentChance.rare"] = 1,
        ["chests.equipmentChance.epic"] = 1,
        ["chests.equipmentChance.legendary"] = 1,
        ["chests.equipmentChance.vampiric"] = 1,
        ["silver.batChance"] = 1,
        ["layout.corridorChance"] = 1,
        ["layout.treasureDoorLockedChance"] = 1,
        ["gorm.swingArc"] = 360,
        ["gorm.chargeTurnRate"] = 360,   // at most a full turn a second - a player must be able to step out of his way (issue #1231)
        ["gorm.chargeSpeed"] = 30,       // half a metre a tick: he never runs through a player's body between two ticks (issue #1231)
        ["music.tensionHealth"] = 1,   // a share of Gorm's health (issue #1207)
        ["music.bossVolume"] = 2,      // 6 dB above the file; its peak of -7.4 dBFS then stays below 0 (issue #1229)
        ["music.boonWindowVolume"] = 1,            // the window never turns the music up (issue #1269)
        ["music.boonWindowCutoffHz"] = 20000,      // about the top of hearing (issue #1269)
        ["music.boonWindowFadeSeconds"] = 5,       // longer and the window is closed before the music got there (issue #1269)
        ["gorm.equipmentVampiricChance"] = 1,
        ["hearing.maxPan"] = 1,
        ["well.hitChance"] = 1,
        ["well.waterVolume"] = 1,   // the file's own level is the loudest the water gets (issue #815)
        ["difficulty.doorConeAngle"] = 90,
        ["grates.blockHeight"] = GrateTravel.OpenHeight,
        ["statusEffects.marked.bonus"] = 1,
        ["statusEffects.marked.seconds"] = 30,
        ["statusEffects.cleansingFlame.seconds"] = 30,
        ["statusEffects.cleansingFlame.damagePerSecond"] = 100,
        ["statusEffects.cleansingFlame.tickSeconds"] = 5,
        ["statusEffects.graveChill.seconds"] = 30,
        ["statusEffects.stun.seconds"] = 5,
        ["statusEffects.stun.graceSeconds"] = 60,   // as the graces of the stagger (issue #1088)
        ["stagger.light.seconds"] = 5,
        ["stagger.heavy.seconds"] = 5,
        ["stagger.boss.seconds"] = 5,
        ["stagger.light.graceSeconds"] = 60,
        ["stagger.heavy.graceSeconds"] = 60,
        ["stagger.boss.graceSeconds"] = 60,
        ["ghoulLeap.chance"] = 1,
        ["ghoulLeap.maxDistance"] = 10,      // the movement is made for 4 to 7 m (issue #1581)
        ["ghoulLeap.maxFlight"] = 7,         // 15 m/s: half its own width a tick
        ["counter.window"] = 5,              // no announcement lasts longer (issue #1087)
        ["counter.minCharge"] = 1,           // the full charge
        ["counter.knockbackTime"] = 5,       // an enemy is held no longer than by the longest stagger (issue #1087)
        ["impact.shoveTime"] = 5,            // the same for a shove (issue #1035)
        ["attackTurns.gap"] = 5,             // longer and a single enemy could no longer strike in its own rhythm (issue #1403)
        ["attackTurns.viewHalfAngle"] = 180,   // everything is seen
        ["attackTurns.behindDelay"] = 5,
        ["attackTurns.waitPace"] = 1,
        ["attackTurns.waitSideTime"] = 30,
        ["attackTurns.waitSlack"] = 0.5f,   // so its blow still hits from there (issue #1816)
        ["attackTurns.keepPlaceTime"] = 5,
        ["surround.angle"] = 180,            // two can be no farther apart (issue #1816)
        ["surround.aside"] = 80,             // at 90 they would go round for good and never get nearer
        ["surround.lead"] = 2,
        ["statusEffects.leech.share"] = 1,   // all the damage back as health, no more (issue #510)
        ["items.leech.share"] = 1,           // the same for the item (issue #196)
        ["statusEffects.weaponShare"] = 1,
        ["statusEffects.weaponHitChance.common"] = 1,
        ["statusEffects.weaponHitChance.rare"] = 1,
        ["statusEffects.weaponHitChance.epic"] = 1,
        ["statusEffects.weaponHitChance.legendary"] = 1,
        ["statusEffects.weaponHitChance.vampiric"] = 1,
        ["skills.levelsPerPoint"] = 20,
        ["hitShake.dealt.light.radians"] = 0.2,   // about 11 degrees: more would be no shake but a jerk (issue #1021)
        ["hitShake.dealt.heavy.radians"] = 0.2,
        ["hitShake.taken.light.radians"] = 0.2,
        ["hitShake.taken.heavy.radians"] = 0.2,
        ["hitShake.dealt.light.seconds"] = 2,
        ["hitShake.dealt.heavy.seconds"] = 2,
        ["hitShake.taken.light.seconds"] = 2,
        ["hitShake.taken.heavy.seconds"] = 2,
        ["tremble.light.ticks"] = 60,   // a second: longer is a fever, not a hit (issue #1529)
        ["tremble.heavy.ticks"] = 60,
        ["tremble.light.ghoul"] = 0.3,   // metres to a side: more would leave the hit body behind visibly (issue #1529)
        ["tremble.light.gorm"] = 0.3,
        ["tremble.heavy.ghoul"] = 0.3,
        ["tremble.heavy.gorm"] = 0.3,
        // The coat (issue #1135) is stepped 60 times a second: faster springs or more air would overshoot in one tick.
        ["coat.upper.frequency"] = 30,
        ["coat.thigh.frequency"] = 30,
        ["coat.knee.frequency"] = 30,
        ["coat.hem.frequency"] = 30,
        ["coat.upper.coneDegrees"] = 180,
        ["coat.thigh.coneDegrees"] = 180,
        ["coat.knee.coneDegrees"] = 180,
        ["coat.hem.coneDegrees"] = 180,
        ["coat.damping"] = 2,
        ["coat.airDrag"] = 30,
        ["coat.crossStiffness"] = 1,
        ["coat.passes"] = 50,
        ["coat.cornerPasses"] = 50,
        ["coat.settle"] = 1,                    // a link glides at most the whole way back in one tick
    };

    /// <summary>Values that must stay below a limit (a penalty of 100 % would mean standing still).</summary>
    private static readonly Dictionary<string, double> Below = new(StringComparer.OrdinalIgnoreCase)
    {
        ["player.exhaustedJumpSpeedPenalty"] = 1,
        ["statusEffects.graveChill.slow"] = 1,   // a chill of 100 % would freeze the enemy (issue #508)
        ["statusEffects.graveChill.gormSlow"] = 1,   // the same for Gorm (issue #1594)
        ["statusEffects.stun.gormSlow"] = 1,     // a stun must not stop him any more (issue #1594)
        ["items.quickdrawHolsterReload"] = 1,    // a reload 100 % shorter would take no time at all (issue #195)
        ["coat.crossSquash"] = 1,                // neighbouring lanes of the coat may come closer than at rest, not further (issue #1135)
    };

    /// <summary>Pairs where the first may not be above the second.</summary>
    private static readonly (string Section, string Min, string Max)[] Ranges =
    [
        ("blade", "knockback", "chargedKnockback"),
        ("club", "knockback", "chargedKnockback"),
        ("huntersAxe", "knockback", "chargedKnockback"),
        ("whip", "knockback", "chargedKnockback"),
        ("combo", "firstTierHits", "secondTierHits"),   // a higher tier needs more hits and gives no less (issue #1593)
        ("combo", "secondTierHits", "thirdTierHits"),
        ("combo", "firstTierBonus", "secondTierBonus"),
        ("combo", "secondTierBonus", "thirdTierBonus"),
        ("combo", "firstTierDamage", "secondTierDamage"),
        ("combo", "secondTierDamage", "thirdTierDamage"),
        ("shotWidths.pistol", "world", "enemies"),   // a shot is never wider for the stone than for an enemy (issue #1028)
        ("shotWidths.rifle", "world", "enemies"),
        ("shotWidths.blunderbuss", "world", "enemies"),
        ("shotWidths.stakeCrossbow", "world", "enemies"),
        ("shotWidths.throwingKnives", "world", "enemies"),
        ("bloodBolt", "worldRadius", "radius"),
        ("crossbowSkeleton", "boltWorldRadius", "boltRadius"),
        ("ghoulLeap", "minDistance", "maxDistance"),
        ("ghoulLeap", "minFlight", "maxFlight"),
        ("bat", "circleRadiusMin", "circleRadiusMax"),
        ("crossbowSkeleton", "evadeRange", "evadeEndRange"),   // it would back away and stop in the same tick (issue #334) ...
        ("crossbowSkeleton", "evadeEndRange", "standRange"),   // ... or walk up to a player it has to back away from
        ("crossbowSkeleton", "standRange", "approachRange"),
        ("crossbowSkeleton", "approachRange", "sightRange"),
        ("bat", "turnRoundMin", "turnRoundMax"),
        ("bat", "circleHeightMin", "circleHeightMax"),
        ("layout", "combatRoomsMin", "combatRoomsMax"),
        ("silver", "ghoulMin", "ghoulMax"),
        ("variants.ghoul", "chance", "maxChance"),   // the chance never starts above its cap (issue #336)
        ("silver", "batMin", "batMax"),
        ("silver", "cryptWardenMin", "cryptWardenMax"),
        ("props", "silverMin", "silverMax"),
        ("drops", "cryptWardenVialsMin", "cryptWardenVialsMax"),
        ("chests", "treasureChestsMin", "treasureChestsMax"),
        ("loot", "piecesPerLevelMin", "piecesPerLevelMax"),
        ("gorm", "silverMin", "silverMax"),
        ("gorm", "nearRange", "farRange"),
        ("gorm", "swingLow", "swingHigh"),
        ("cryptWarden", "summonRingMin", "summonRingMax"),
        ("difficulty", "doorDistance", "sideDoorDistance"),
        ("hearing", "nearDistance", "range"),
        ("statusEffects.cleansingFlame", "tickSeconds", "seconds"),   // at least one pulse while it burns
    ];

    /// <summary>Reads the file at <paramref name="path"/>. A missing or unreadable file gives the standard values.</summary>
    public static BalanceLoadResult Load(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(Balance.Default, [$"Balancing file '{path}' could not be read ({exception.Message}) - using the standard values."]);
        }

        return Parse(text);
    }

    /// <summary>Reads balancing values from the JSON text <paramref name="json"/>.</summary>
    public static BalanceLoadResult Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var warnings = new List<string>();
        Balance? balance;
        try
        {
            using var document = JsonDocument.Parse(json, DocumentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new(Balance.Default, ["The balancing file must contain one { ... } block - using the standard values."]);
            }

            ReportUnknownNames(document.RootElement, typeof(Balance), string.Empty, warnings);
            balance = document.RootElement.Deserialize<Balance>(Options);
        }
        catch (JsonException exception)
        {
            return new(Balance.Default, [$"The balancing file is broken ({exception.Message}) - using the standard values."]);
        }

        // The deserializer created fresh objects, so fixing values on them never touches Balance.Default.
        balance ??= new Balance();
        CheckValues(balance, new Balance(), string.Empty, warnings);
        CheckRanges(balance, warnings);
        CheckLevelCosts(balance.Experience, warnings);
        CheckFlameEndsOnAPulse(balance.StatusEffects.CleansingFlame, warnings);
        return new(balance, warnings);
    }

    /// <summary>Warns about every name in the file that is not a value of <paramref name="type"/> (typos, derived values).</summary>
    private static void ReportUnknownNames(JsonElement element, Type type, string prefix, List<string> warnings)
    {
        foreach (var entry in element.EnumerateObject())
        {
            var property = SettableProperties(type)
                .FirstOrDefault(p => string.Equals(JsonName(p), entry.Name, StringComparison.OrdinalIgnoreCase));
            var path = prefix + entry.Name;
            if (property is null)
            {
                warnings.Add($"Unknown name '{path}' in the balancing file - ignored (a typo, or a value that cannot be set).");
            }
            else if (IsSection(property.PropertyType) && entry.Value.ValueKind == JsonValueKind.Object)
            {
                ReportUnknownNames(entry.Value, property.PropertyType, path + ".", warnings);
            }
            else if (IsTable(property.PropertyType) && entry.Value.ValueKind == JsonValueKind.Array)
            {
                ReportUnknownNamesInRows(entry.Value, property.PropertyType.GetGenericArguments()[0], path, warnings);
            }
        }
    }

    /// <summary>Warns about every unknown name in the rows of a table (e.g. <c>experience.levelCosts[1].cots</c>).</summary>
    private static void ReportUnknownNamesInRows(JsonElement table, Type rowType, string path, List<string> warnings)
    {
        var index = 0;
        foreach (var row in table.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object)
            {
                ReportUnknownNames(row, rowType, $"{path}[{index}].", warnings);
            }

            index++;
        }
    }

    /// <summary>Puts every value that would break the game back to its standard (taken from <paramref name="defaults"/>).</summary>
    private static void CheckValues(object values, object defaults, string prefix, List<string> warnings)
    {
        foreach (var property in SettableProperties(values.GetType()))
        {
            var path = prefix + JsonName(property);
            var standard = property.GetValue(defaults);
            if (IsSection(property.PropertyType))
            {
                var section = property.GetValue(values);
                if (section is null)
                {
                    warnings.Add($"'{path}' is empty in the balancing file - using its standard values.");
                    property.SetValue(values, standard);
                }
                else
                {
                    CheckValues(section, standard!, path + ".", warnings);
                }

                continue;
            }

            // Tables have rules of their own (CheckLevelCosts).
            if (IsTable(property.PropertyType))
            {
                continue;
            }

            var value = Convert.ToDouble(property.GetValue(values), CultureInfo.InvariantCulture);
            var problem = Problem(path, value);
            if (problem is not null)
            {
                warnings.Add($"'{path}' = {value.ToString(CultureInfo.InvariantCulture)} {problem} - using the standard {Convert.ToString(standard, CultureInfo.InvariantCulture)}.");
                property.SetValue(values, standard);
            }
        }
    }

    /// <summary>What is wrong with <paramref name="value"/>, or null if nothing.</summary>
    private static string? Problem(string path, double value)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            return "is negative or not a number";
        }

        if (value == 0 && !ZeroAllowed.Contains(path))
        {
            return "must be above 0";
        }

        if (Minimum.TryGetValue(path, out var minimum) && value < minimum)
        {
            return $"is below its limit of {minimum.ToString(CultureInfo.InvariantCulture)}";
        }

        if (Maximum.TryGetValue(path, out var maximum) && value > maximum)
        {
            return $"is above its limit of {maximum.ToString(CultureInfo.InvariantCulture)}";
        }

        if (Below.TryGetValue(path, out var limit) && value >= limit)
        {
            return $"must stay below {limit.ToString(CultureInfo.InvariantCulture)}";
        }

        return null;
    }

    /// <summary>A minimum above its maximum: both go back to their standards.</summary>
    private static void CheckRanges(Balance balance, List<string> warnings)
    {
        foreach (var (sectionName, minName, maxName) in Ranges)
        {
            // The section may lie deeper, e.g. "chests.guard".
            object section = balance;
            object standard = Balance.Default;
            foreach (var part in sectionName.Split('.'))
            {
                var property = SettableProperties(section.GetType()).First(p => JsonName(p) == part);
                section = property.GetValue(section)!;
                standard = property.GetValue(standard)!;
            }

            var min = SettableProperties(section.GetType()).First(p => JsonName(p) == minName);
            var max = SettableProperties(section.GetType()).First(p => JsonName(p) == maxName);
            if (Convert.ToDouble(min.GetValue(section), CultureInfo.InvariantCulture) > Convert.ToDouble(max.GetValue(section), CultureInfo.InvariantCulture))
            {
                warnings.Add($"'{sectionName}.{minName}' is above '{sectionName}.{maxName}' - using the standards for both.");
                min.SetValue(section, min.GetValue(standard));
                max.SetValue(section, max.GetValue(standard));
            }
        }
    }

    /// <summary>
    /// A Cleansing Flame must last a whole number of pulses, counted in ticks as the game runs (issue #507). Otherwise
    /// the ticks after the last pulse burn for nothing and damage is lost: both go back to their standards.
    /// </summary>
    private static void CheckFlameEndsOnAPulse(CleansingFlameBalance flame, List<string> warnings)
    {
        if (CleansingFlame.EndsOnAPulse(flame))
        {
            return;
        }

        warnings.Add($"'statusEffects.cleansingFlame.seconds' ({CleansingFlame.DurationTicks(flame)} ticks) is not a whole number of 'statusEffects.cleansingFlame.tickSeconds' ({CleansingFlame.PulseTicks(flame)} ticks) - using the standards for both.");
        typeof(CleansingFlameBalance).GetProperty(nameof(CleansingFlameBalance.Seconds))!.SetValue(flame, Balance.Default.StatusEffects.CleansingFlame.Seconds);
        typeof(CleansingFlameBalance).GetProperty(nameof(CleansingFlameBalance.TickSeconds))!.SetValue(flame, Balance.Default.StatusEffects.CleansingFlame.TickSeconds);
    }

    /// <summary>
    /// The level costs (issue #503) must start at level 0, rise from row to row and cost something in every row -
    /// otherwise the whole table goes back to its standard (half a table would leave levels without a cost).
    /// </summary>
    private static void CheckLevelCosts(ExperienceBalance experience, List<string> warnings)
    {
        var problem = LevelCostsProblem(experience.LevelCosts);
        if (problem is null)
        {
            return;
        }

        warnings.Add($"'experience.levelCosts' {problem} - using the standard table.");
        typeof(ExperienceBalance).GetProperty(nameof(ExperienceBalance.LevelCosts))!.SetValue(experience, Balance.Default.Experience.LevelCosts);
    }

    /// <summary>What is wrong with the level costs, or null if nothing.</summary>
    private static string? LevelCostsProblem(IReadOnlyList<LevelCost>? costs)
    {
        if (costs is null || costs.Count == 0)
        {
            return "is empty";
        }

        if (costs.Any(row => row is null))
        {
            return "has an empty row";
        }

        if (costs[0].FromLevel != 0)
        {
            return "must start at level 0";
        }

        if (costs.Zip(costs.Skip(1)).Any(pair => pair.Second.FromLevel <= pair.First.FromLevel))
        {
            return "must rise from row to row";
        }

        return costs.Any(row => row.Cost <= 0) ? "must cost above 0 in every row" : null;
    }

    /// <summary>A table of rows in a section (so far only <see cref="ExperienceBalance.LevelCosts"/>).</summary>
    private static bool IsTable(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);

    /// <summary>The values that can be set (derived ones like gravity cannot).</summary>
    private static IEnumerable<PropertyInfo> SettableProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.SetMethod is { IsPublic: true });

    /// <summary>One of the sections of <see cref="Balance"/> (player, blade, ghoul ...).</summary>
    private static bool IsSection(Type type) => type.IsClass && type.Namespace == typeof(Balance).Namespace;

    private static string JsonName(PropertyInfo property) => JsonNamingPolicy.CamelCase.ConvertName(property.Name);
}
