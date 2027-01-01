using System.Collections.Immutable;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The short sounds of the game (issues #267, #290); the music loops on its own (<see cref="MusicTrack"/>). Which file
/// plays for each is up to the <see cref="SoundPack"/>.
/// </summary>
public enum SoundKind
{
    /// <summary>A pistol shot.</summary>
    Pistol,

    /// <summary>A pistol shot with consecrated ammunition.</summary>
    ConsecratedShot,

    /// <summary>A player starts to reload.</summary>
    ReloadStarted,

    /// <summary>A player's weapon is loaded again.</summary>
    ReloadFinished,

    /// <summary>A swing of the silver blade that hits nothing.</summary>
    BladeSwing,

    /// <summary>The silver blade hitting a target.</summary>
    Blade,

    /// <summary>A player's step with the left foot.</summary>
    StepLeft,

    /// <summary>A player's step with the right foot.</summary>
    StepRight,

    /// <summary>A player is hurt.</summary>
    PlayerHurt,

    /// <summary>A ghoul drawing back for a blow - the warning before it strikes.</summary>
    GhoulWindUp,

    /// <summary>A ghoul dies.</summary>
    GhoulDied,

    /// <summary>A door opens.</summary>
    DoorOpened,

    /// <summary>A chest opens.</summary>
    ChestOpened,

    /// <summary>
    /// The reveal of a chest's contents of tier Common: strike 1 of 5 (issue #1340, <see cref="ChestRevealStarted"/>). Version B2 of the
    /// listening test of issue #1310: soft strokes in a rising run over a fast, driving track, the fanfare A5 as the sound of the find.
    /// Starts when the lid is wide open; the strikes fall on the ticks of <see cref="ChestRevealTiming"/>.
    /// </summary>
    ChestRevealCommon,

    /// <summary>The reveal of a piece of tier Rare: two strikes (issue #1340), the first one is the Common one played through.</summary>
    ChestRevealRare,

    /// <summary>The reveal of a piece of tier Epic: three strikes (issue #1340).</summary>
    ChestRevealEpic,

    /// <summary>The reveal of a piece of tier Legendary: four strikes (issue #1340).</summary>
    ChestRevealLegendary,

    /// <summary>The reveal of a piece of tier Vampiric: five strikes, the last one the highest A5 (issue #1340).</summary>
    ChestRevealVampiric,

    /// <summary>
    /// A piece is found for the first time, over all runs: the sound of "unlocked" (F3 of the listening test of issue #1310, 1.4 s,
    /// not metallic). Played by the game, not by an event: the first find of a piece (issue #1312, <see cref="Discovery.PieceDiscovery"/>).
    /// </summary>
    PieceUnlocked,

    /// <summary>A player picks up silver.</summary>
    SilverTaken,

    /// <summary>A player picks up a blood vial.</summary>
    BloodVialTaken,

    /// <summary>A player picks up consecrated ammunition.</summary>
    ConsecratedAmmoTaken,

    /// <summary>A player picks up a key.</summary>
    KeyTaken,

    /// <summary>A player jumps (issue #291).</summary>
    Jump,

    /// <summary>A player dashes in the air or dodges on the ground - both are the Shift move (issue #291).</summary>
    Dash,

    /// <summary>A player lands after a drop of at least <see cref="SoundBoard.LandingSoundMinimumFallHeight"/> (issue #291).</summary>
    Land,

    /// <summary>A ghoul notices a player and starts to chase (issue #291).</summary>
    GhoulNoticed,

    /// <summary>A player's consecrated ammunition runs out (issue #291).</summary>
    ConsecrationEnded,

    /// <summary>A menu button is selected or chosen - played by the game itself, no event of Core (issue #291).</summary>
    MenuClick,

    /// <summary>A bat's wing beat, near enough to be heard (issue #297).</summary>
    BatFlap,

    /// <summary>A bat starts glowing before a spit - the warning (issue #297).</summary>
    BatSpitWindUp,

    /// <summary>A bat spits a blood bolt (issue #297).</summary>
    BatSpat,

    /// <summary>A bat screeches before its dive - the warning (issue #297).</summary>
    BatScreech,

    /// <summary>A bat bites a player in its dive (issue #297).</summary>
    BatBite,

    /// <summary>A bat dives into empty air (issue #297).</summary>
    BatDiveMissed,

    /// <summary>A bat is hit (issue #297).</summary>
    BatHurt,

    /// <summary>A bat dies (issue #297).</summary>
    BatDied,

    /// <summary>Gorm puts a heavy foot down (issue #298).</summary>
    GormStep,

    /// <summary>Gorm raises his club - the warning before the hammer blow: jump (issue #298).</summary>
    GormHammerWindUp,

    /// <summary>Gorm spins up his chain - the warning before the swing: duck in a dodge (issue #298).</summary>
    GormSwingWindUp,

    /// <summary>Gorm's hook glows - the warning before the throw: step aside (issue #298).</summary>
    GormThrowWindUp,

    /// <summary>Gorm's hammer strikes the floor, the shock wave starts (issue #298).</summary>
    GormSlam,

    /// <summary>Gorm's chain sweeps round (issue #298) - from the start of the sweep, not when it is over.</summary>
    GormChain,

    /// <summary>Gorm throws his hook (issue #298).</summary>
    GormThrow,

    /// <summary>Gorm's hook hits a player (issue #298).</summary>
    GormHookHit,

    /// <summary>Gorm is hit on his body (issue #298).</summary>
    GormHurt,

    /// <summary>Gorm is hit on his head - a critical hit (issue #298).</summary>
    GormHeadHurt,

    /// <summary>Gorm roars at half health: phase 2 (issue #298).</summary>
    GormRoar,

    /// <summary>Gorm dies (issue #298).</summary>
    GormDied,

    /// <summary>A player takes a piece of equipment from the floor with F - any tier below Vampiric (issues #317, #1305).</summary>
    EquipmentTaken,

    /// <summary>
    /// A player takes a Vampiric piece - the top tier gets a sound of its own (issue #317, the human's wish on #195).
    /// Until the audio designer has made it, it plays the same file as <see cref="EquipmentTaken"/>.
    /// </summary>
    VampiricEquipmentTaken,

    /// <summary>
    /// A player levels up: the experience bar is full and starts anew (issue #1333). A church tower bell, "A" of round 2
    /// of the listening test of issue #1589, cut to 2 s and made 5 dB quieter (round 3, the human's "too loud and too long").
    /// </summary>
    LevelUp,

    /// <summary>
    /// A player gains a skill point with a level up (issue #1333; <see cref="SkillPointGained"/>). Set J-b of the listening
    /// test of issue #1262 (0.42 s): it follows the level up's sound after
    /// <see cref="SoundBoard.SkillPointDelaySeconds"/>. Until issue #1333 the level up played the strike with choir of issue #375.
    /// </summary>
    SkillPoint,

    /// <summary>
    /// A free-standing column takes a blow and still has more than one left (Z1, issue #605): a heavy, dull crack with
    /// a short trickle of rubble, chosen by the human in round 4 of the listening test.
    /// </summary>
    ColumnHit1,

    /// <summary>
    /// A column takes the blow before its last one (Z2, issue #605): longer rubble with gaps - deliberately the brighter
    /// take of the listening test, so the last warning before the break stands out.
    /// </summary>
    ColumnHit2,

    /// <summary>
    /// A column breaks (issue #605): grinding, the upper part landing at 0.70 s, then rubble. Plays instead of the blow
    /// that broke it.
    /// </summary>
    ColumnBroke,

    /// <summary>
    /// The boss door swings shut (issue #569): heavy rumbling through the run-up, then the slam - 78 ticks after the
    /// sound begins, where the leaves hit their stop (<see cref="DoorsBalance.BossShutTick"/>) - and a long echo.
    /// Take 2 of round 2 of the listening test of issue #549.
    /// </summary>
    BossDoorClosing,

    /// <summary>
    /// The boss door swings open (issue #569): stone grinding over fine rubble for its 132 ticks of opening, without a
    /// stop. Take 1 of round 2 of the listening test of issue #549. Plays instead of the creak of an ordinary door
    /// (<see cref="DoorOpened"/>) when a player opens the boss door.
    /// </summary>
    BossDoorOpening,

    /// <summary>
    /// A portcullis falls shut at an arena door (issue #558): iron slides rough on stone, stalls twice (ticks 12 and 26),
    /// lands dull at tick 47 and settles - no chain. Take "1 - without chain" of round 2 of the listening test of
    /// issue #540, 63 ticks (<see cref="GratesBalance.FallTicks"/>).
    /// </summary>
    GrateFalling,

    /// <summary>
    /// A portcullis rises at an arena door (issue #558): the same sliding, upwards and evenly, a soft dull knock at the end
    /// (tick 126, <see cref="GratesBalance.LiftTicks"/>). Take "2 - smoother" of round 2 of the listening test of issue #540.
    /// </summary>
    GrateRising,

    /// <summary>The hunter's axe swings and misses (issue #776): a short, heavy push of air, "C" of round 1 of issue #201.</summary>
    AxeSwing,

    /// <summary>The hunter's axe hits a creature (issue #776): a wet, round blow, "C" of round 1 of issue #201.</summary>
    AxeHit,

    /// <summary>
    /// The hunter's axe hits something hard - the wooden training dummy (issue #776): a dull blow, a short splinter and
    /// the haft droning on, "B" of round 1 of issue #201 (0.63 s).
    /// </summary>
    AxeHardHit,

    /// <summary>
    /// The hunter's axe is charged (issue #776): a rising drone, then a dull toneless thump
    /// <see cref="SoundBoard.AxeChargeThumpSeconds"/> into the file - timed so the thump falls on the full charge
    /// (<see cref="SoundCues"/>). "B" of round 2 of issue #201.
    /// </summary>
    AxeCharge,

    /// <summary>
    /// The whip lashes out and misses (issue #786): a long hiss rising up to a small crack 0.55 s in, "C long hiss" of
    /// round 1 of issue #202.
    /// </summary>
    WhipSwing,

    /// <summary>The whip hits a creature (issue #786): the leather's end cracks and drags over skin, "B weal" of round 1 of issue #202.</summary>
    WhipHit,

    /// <summary>
    /// The whip hits something hard - the wooden training dummy (issue #786): a small crack on stone and trickling
    /// dust, "C stone trickles" of round 1 of issue #202.
    /// </summary>
    WhipHardHit,

    /// <summary>
    /// The whip is charged (issue #786): the leather whirls through the air, pulsing ever faster and louder up to its peak
    /// <see cref="SoundBoard.WhipChargePeakSeconds"/> into the file - timed so the peak falls on the full charge - and
    /// fades without a thump. "B whirl" of round 1 of issue #202.
    /// </summary>
    WhipCharge,

    /// <summary>The whip pulls a creature in (issue #786): the line tightens with a short dull jerk, "C leather jerk" of round 1 of issue #202.</summary>
    WhipPull,

    /// <summary>The stake crossbow shoots (issue #793): the string snaps, a dull blow, a band of noise falling as the stake flies off, "A string hiss" of round 2 of issue #203.</summary>
    CrossbowShot,

    /// <summary>The stake crossbow's stake goes into a creature (issue #793): a short blow, a round thud and a wet slide, "A stab" of round 2 of issue #203.</summary>
    CrossbowHit,

    /// <summary>
    /// The stake crossbow's stake hits something hard - the wooden training dummy or a wall (issue #793): a broad burst of
    /// noise, a deep blow and three falling lumps, "B stone breaks" of round 2 of issue #203.
    /// </summary>
    CrossbowHardHit,

    /// <summary>
    /// The stake crossbow is reloaded (issue #793): the grip, one long pull of the rope with a low tone rising, the string
    /// catching 0.6 s and the stake laid in 0.4 s before the end of the file, "B rope pull" of round 2 of issue #203. Built to
    /// the reload time of balance.json (tools/audio/armbrustklang.py); the weapon's pose follows the same two marks
    /// (<see cref="StakeCrossbowPose.CockedAt"/>, <see cref="StakeCrossbowPose.StakeAt"/>).
    /// </summary>
    CrossbowReload,

    /// <summary>
    /// A player throws into Sirius' Relief (issue #815): a short dull tick of metal and a deep bubble rising after it,
    /// "A coin plops" of the listening test of issue #438 (0.80 s). Plays on every throw, lucky or not.
    /// </summary>
    WellThrow,

    /// <summary>
    /// The throw into Sirius' Relief was lucky (issue #815): quiet grains of tone rising over a warm low tone that swells,
    /// "A sparkle rises" of the listening test of issue #438 (2.70 s). A throw without luck has no sound of its own.
    /// </summary>
    WellLuck,

    /// <summary>
    /// A throwing knife leaves the hand (issue #820): "A cloth, whirring" of the listening test of issue #204 (0.46 s).
    /// </summary>
    KnifeThrow,

    /// <summary>
    /// A throwing knife sticks in a target (issue #820): "A stab, quivers" of the listening test of issue #204 (0.29 s).
    /// </summary>
    KnifeHit,

    /// <summary>
    /// A throwing knife sticks in stone - a wall, a column, the floor or the ceiling (issue #820): "B glancing off,
    /// scraping" of the listening test of issue #204 (0.50 s).
    /// </summary>
    KnifeStoneHit,

    /// <summary>
    /// A teleporter wakes: a player steps on it for the first time (issue #854). "A horn with glimmer" of the listening
    /// test of issue #476 (2.15 s): a dark horn blast with a quiet glimmer over it that fades out softly.
    /// </summary>
    TeleporterUnlocked,

    /// <summary>
    /// A player leaves a teleporter (issue #854): "B crystal pull" of the listening test of issue #476, the departure (1.30 s) -
    /// a crystal tone swells while noise draws together, then fades out.
    /// </summary>
    TeleporterDeparture,

    /// <summary>
    /// A player arrives at a teleporter (issue #854): "B crystal pull" of the listening test of issue #476, the arrival
    /// (1.20 s) - a soft crystal strike with a dull thump beneath it.
    /// </summary>
    TeleporterArrival,

    // The breaking props (issue #1443): the takes "passen so" of the listening test of issue #1458, four of each.

    /// <summary>Large wood breaks: the barrel, the table and the large crate (0.98 s).</summary>
    PropBreakLargeWood,

    /// <summary>Small wood breaks: the bucket, the chair and the smaller crates (0.67 s).</summary>
    PropBreakSmallWood,

    /// <summary>Clay breaks: the urn (0.82 s).</summary>
    PropBreakClay,

    /// <summary>Something soft breaks: the pumpkin (0.83 s).</summary>
    PropBreakSoft,

    /// <summary>
    /// The announcement of the crypt warden's light ring (issue #1608, variant A of issue #1332): the lantern glow swells and
    /// is at its peak when the ring goes out (<see cref="SoundBoard.RingWarningPeakSeconds"/>). Breaks off with the announcement.
    /// </summary>
    CryptWardenRingWindUp,

    /// <summary>The light ring goes out of the crypt warden's lantern (issue #1608).</summary>
    CryptWardenRingRelease,

    /// <summary>The ring gave another enemy health back (issue #1608): a little after the release (<see cref="SoundBoard.FollowUpDelaySeconds"/>).</summary>
    CryptWardenRingHeal,

    /// <summary>A player fires the Rifle (issue #1565): version A4 of the listening test.</summary>
    RifleShot,

    /// <summary>A player fires the Blunderbuss (issue #1565): "Donnerbuechse A" of the listening test, a thunderclap with shot rattling on stone.</summary>
    BlunderbussShot,

    /// <summary>A weapon strikes a prop of stone or a chain (issue #1535, "Stein A" of the listening test of #1523, 0.32 to 0.38 s).</summary>
    PropHitStone,

    /// <summary>A weapon strikes a prop of iron: cage, brazier, candle stand (issue #1535, "Eisen A", 0.37 to 0.42 s).</summary>
    PropHitIron,

    /// <summary>A pile of coffins or barrels breaks (issue #1535, "Sargstapel A", 0.86 to 0.89 s).</summary>
    PropBreakWoodPile,

    /// <summary>A bed of straw breaks down (issue #1535, "Stroh B", 0.77 to 0.79 s).</summary>
    PropBreakStraw,

    /// <summary>
    /// A crossbow skeleton spans and takes aim (issue #1559): its peak falls on the shot. A skeleton that breaks off or dies
    /// takes it with it (<see cref="CrossbowSkeletonSpanning"/>).
    /// </summary>
    CrossbowSkeletonWindUp,

    /// <summary>A crossbow skeleton shoots its bolt (issue #1559).</summary>
    CrossbowSkeletonShot,

    /// <summary>A weapon hits a crossbow skeleton (issue #1559), with the weapon's own hit sound; burning is silent.</summary>
    CrossbowSkeletonHurt,

    /// <summary>A crossbow skeleton puts a foot down (issue #1559).</summary>
    CrossbowSkeletonStep,

    /// <summary>A crossbow skeleton turns round to run away (issue #1559).</summary>
    CrossbowSkeletonFlee,

    /// <summary>A crossbow skeleton falls apart (issue #1559): instead of the hit of the killing blow.</summary>
    CrossbowSkeletonDied,

    /// <summary>A crypt warden goes down (issue #1559): one sound over the whole fall, timed to it.</summary>
    CryptWardenDied,

    /// <summary>
    /// A crypt warden calls ghouls (issue #1567, "D1" of the listening test): a choir that begins with the announcement. A call
    /// that breaks off takes it with it (<see cref="CryptWardenCalling"/>), one that brings the ghouls leaves it to ring out.
    /// </summary>
    CryptWardenSummonWindUp,

    /// <summary>
    /// A stronger ghoul gathers itself for a leap (issue #1581, "B Rasseln"): it ends with the take-off, and a leap that breaks off takes it
    /// with it (<see cref="GhoulLeapSounds"/>).
    /// </summary>
    GhoulLeapAnnounced,
}

/// <summary>
/// One sound to play now: which file, at which volume (0 to 1, before <see cref="SoundBoard.MasterVolume"/>) and how far
/// to the side (<see cref="SoundMix.Pan"/>: -1 left, 0 the middle, 1 right; issue #491). With <paramref name="Stop"/>
/// it stops <paramref name="File"/> instead of playing it (a charge sound cut short by an early release, issue #776).
/// <para>
/// <paramref name="Voice"/> is the voice of the file it plays on or stops (issue #1559); <see cref="AnyVoice"/>: the next in
/// turn (<see cref="SoundVoices"/>), and a stop stops them all. A stop with <paramref name="FadeSeconds"/> above 0 does not
/// cut the sound off - that clicks - but fades it from <paramref name="Volume"/> over so long (<see cref="SoundFades"/>).
/// </para>
/// </summary>
public readonly record struct SoundCue(
    SoundKind Kind, string File, float Volume, float Pan = 0f, bool Stop = false, int Voice = SoundCue.AnyVoice, float FadeSeconds = 0f)
{
    /// <summary>No voice of its own.</summary>
    public const int AnyVoice = -1;
}

/// <summary>
/// The files of assets/audio/ and their volumes, as the audio designer handed them over (issues #267, #290; which file
/// plays for which sound is in <see cref="SoundPack"/>). The files
/// already carry the loudness relation between each other, so there are only two groups of short sounds (issue #1582,
/// <see cref="VolumeOf"/>) and one master volume that turns everything down together. The music has values of its own
/// (issue #271), because nobody could judge it in the game yet.
/// </summary>
public static class SoundBoard
{
    /// <summary>Name of the checksum list next to the sounds (same format as the model list).</summary>
    public const string ChecksumFileName = "audio.sha256";

    /// <summary>
    /// The old ambience of the catacombs (issue #267). Since issue #271 the catacomb music plays instead; the file stays
    /// checked in until the new sounds replace or remove it, but the game no longer loads it.
    /// </summary>
    public const string Ambience = "ambiente-katakomben.ogg";

    /// <summary>The theme of the title screen, a seamless loop of 72 s.</summary>
    public const string TitleMusic = "musik-hauptmenue.ogg";

    /// <summary>The music of the catacombs, a seamless loop of 64 s - sparser and quieter, so the sounds stand above it.</summary>
    public const string CatacombsMusic = "musik-katakomben.ogg";

    /// <summary>
    /// The music of the boss fight, "boss-r43" (issue #907): 68 s at 120 BPM, played in sections (phase 1, riser, drop,
    /// phase 2, outro) that <see cref="MusicPieces"/> marks on bar boundaries of this one file (issue #1226).
    /// </summary>
    public const string BossFightMusic = "musik-boss-r43.ogg";

    /// <summary>
    /// The boss music before issue #1226, a loop of 40 s ("b - Basspuls" from the listening test of issue #548). Since
    /// issue #1254 it plays in the boss's antechamber and, after the fight, in the boss room.
    /// </summary>
    public const string AntechamberMusic = "musik-boss.ogg";

    /// <summary>The music of the merchant's room, a loop of 40 s ("b - Chor-Atem" from the listening test of issue #548).</summary>
    public const string MerchantMusic = "musik-haendler.ogg";

    /// <summary>
    /// The factor on everything that is not in the foreground (issue #1582, "version B" of its listening test): -4 dB,
    /// 10^(-4/20). Gorm, the reveal of a chest and the boss music stand out of the mix this way; their files are louder
    /// as well (tools/audio/lautstaerke.py; the boss music: design/proben/audio/bossmusik-1591/bauen.py).
    /// </summary>
    public const float RestVolume = 0.631f;

    /// <summary>Volume of <see cref="AntechamberMusic"/> (before <see cref="MasterVolume"/>): its file's level, times <see cref="RestVolume"/>.</summary>
    public const float AntechamberMusicVolume = RestVolume;

    /// <summary>Volume of everything the game plays (the designer's suggestion).</summary>
    public const float MasterVolume = 0.7f;

    /// <summary>Volume of the title theme (before <see cref="MasterVolume"/>); the louder of the two files.</summary>
    public const float TitleMusicVolume = 0.8f * RestVolume;

    /// <summary>Volume of the catacomb music (before <see cref="MasterVolume"/>); the file itself is about as loud as the title file (-22.5 LUFS, raised by 10 dB in issue #427).</summary>
    public const float CatacombsMusicVolume = RestVolume;

    /// <summary>Volume of the merchant's music (before <see cref="MasterVolume"/>); the file has the catacombs' mean level (issue #427's yardstick).</summary>
    public const float MerchantMusicVolume = RestVolume;

    /// <summary>Seconds a piece of music takes to fade out before the next one starts.</summary>
    public const float MusicFadeOutSeconds = 1.5f;

    /// <summary>Seconds a piece of music takes to fade in from silence.</summary>
    public const float MusicFadeInSeconds = 3f;

    /// <summary>
    /// Volume of every short sound but those of <see cref="ForegroundKinds"/> (before <see cref="MasterVolume"/>). The files
    /// carry their loudness in themselves - the audio designer set the peak per category (tools/audio/paket1/uebersicht.md) -
    /// so there is no volume per kind, only these two groups (<see cref="VolumeOf"/>).
    /// </summary>
    public const float SoundVolume = RestVolume;

    /// <summary>Volume of the short sounds of <see cref="ForegroundKinds"/> (before <see cref="MasterVolume"/>).</summary>
    public const float ForegroundVolume = 1f;

    /// <summary>The short sounds that stand out of the mix (issue #1582): all of Gorm's and the reveal of a chest.</summary>
    public static ImmutableHashSet<SoundKind> ForegroundKinds { get; } =
    [
        SoundKind.GormStep, SoundKind.GormHammerWindUp, SoundKind.GormSwingWindUp, SoundKind.GormThrowWindUp,
        SoundKind.GormSlam, SoundKind.GormChain, SoundKind.GormThrow, SoundKind.GormHookHit, SoundKind.GormHurt,
        SoundKind.GormHeadHurt, SoundKind.GormRoar, SoundKind.GormDied,
        SoundKind.ChestRevealCommon, SoundKind.ChestRevealRare, SoundKind.ChestRevealEpic, SoundKind.ChestRevealLegendary,
        SoundKind.ChestRevealVampiric, SoundKind.PieceUnlocked,
    ];

    /// <summary>The volume of the short sound <paramref name="kind"/> at the player (before <see cref="MasterVolume"/>).</summary>
    public static float VolumeOf(SoundKind kind) => ForegroundKinds.Contains(kind) ? ForegroundVolume : SoundVolume;

    /// <summary>
    /// Metres a player must drop (from the highest point in the air) for a landing to be heard (issue #291). Above the
    /// step height of 0.4 m (<see cref="BodySizes.Player"/>), so walking up and down steps stays silent; a normal jump
    /// on flat ground drops about 1.3 m and is heard. Presentation, not a game rule - so not in balance.json.
    /// </summary>
    public const float LandingSoundMinimumFallHeight = 0.6f;

    /// <summary>
    /// Metres from the listener (a player's eyes) within which a bat's wing beat is heard (issue #297). The game has no
    /// spatial sound yet (#225), so this is a plain threshold: a bat circling a player (4 to 6 m) is heard, one across
    /// the room is not. Presentation, not a game rule - so not in balance.json.
    /// </summary>
    public const float BatFlapHearingDistance = 8f;

    /// <summary>
    /// Seconds at least between two wing beats that are heard (issue #297), whichever bat beats: several bats round a
    /// player flap out of step, and without this they would add up to a rattle. One bat beats every
    /// <see cref="Bat.FlapInterval"/>, which is longer, so a single bat is heard on every beat.
    /// </summary>
    public const float BatFlapMinimumGap = 0.25f;

    /// <summary>
    /// The kinds that are a creature's own sound of being hit (issue #297). When one of them plays, the blade's hit
    /// of the same tick does not: both are short knocks and would smear into one, and the creature's own one says what
    /// was hit. (Without a file for it in a pack, the blade's hit plays as before.)
    /// </summary>
    public static ImmutableArray<SoundKind> OwnHitKinds =>
        [SoundKind.BatHurt, SoundKind.GormHurt, SoundKind.GormHeadHurt];

    /// <summary>
    /// The seconds that must at least pass between two flights heard from one crossbow skeleton (issue #1559): cornered, it
    /// turns to flee again and again. Only the sound waits, the skeleton runs as ever. Provisional until it is listened to.
    /// </summary>
    public const float CrossbowSkeletonFleeGap = 2f;

    /// <summary>The seconds that must at least pass between two sounds of <paramref name="kind"/> (0: no limit).</summary>
    public static float MinimumGap(SoundKind kind) => kind == SoundKind.BatFlap ? BatFlapMinimumGap : 0f;

    /// <summary>
    /// Whether <paramref name="gameEvent"/> happens near enough to <paramref name="listener"/> to be heard. Only the
    /// wing beat has a range (<see cref="BatFlapHearingDistance"/>); without a listener everything counts as near.
    /// </summary>
    public static bool IsInEarshot(GameEvent gameEvent, Vector3? listener) => gameEvent switch
    {
        BatFlapped flap when listener is { } ear => Vector3.Distance(flap.At, ear) <= BatFlapHearingDistance,
        _ => true,
    };

    /// <summary>Every short sound in assets/audio/: the files of every <see cref="SoundPack"/>.</summary>
    public static ImmutableArray<string> SoundFiles => [.. SoundPack.All.SelectMany(pack => pack.Files).Distinct()];

    /// <summary>
    /// The short sounds the game loads: those of <see cref="SoundPack.Default"/>, the only pack it plays since the key that
    /// switched packs is gone (issue #1572).
    /// </summary>
    public static ImmutableArray<string> GameFiles => SoundPack.Default.Files;

    /// <summary>The short sounds of the menus: heard while the world is paused.</summary>
    public static ImmutableArray<string> MenuFiles { get; } = [.. SoundPack.Default.Variants(SoundKind.MenuClick)];

    /// <summary>
    /// Every other short sound the game loads - the sounds of the world, all held where they are while the pause menu is open
    /// (issue #1851) and going on from there afterwards. A new sound of the world is held without a line here.
    /// </summary>
    public static ImmutableArray<string> WorldFiles { get; } = [.. GameFiles.Except(MenuFiles, StringComparer.Ordinal)];

    /// <summary>The file of <paramref name="track"/>, or null for no music.</summary>
    public static string? MusicFile(MusicTrack track) => track switch
    {
        MusicTrack.None => null,
        MusicTrack.Title => TitleMusic,
        MusicTrack.Catacombs => CatacombsMusic,
        MusicTrack.BossFight => BossFightMusic,
        MusicTrack.Antechamber => AntechamberMusic,
        MusicTrack.Merchant => MerchantMusic,
        _ => throw new ArgumentOutOfRangeException(nameof(track), track, "No file for this track."),
    };

    /// <summary>The volume of <paramref name="track"/> (before <see cref="MasterVolume"/>) with the standard balancing, 0 for no music.</summary>
    public static float MusicVolume(MusicTrack track) => MusicVolume(track, Balance.Default.Music);

    /// <summary>
    /// The volume of <paramref name="track"/> (before <see cref="MasterVolume"/>), 0 for no music. The boss fight music
    /// takes its volume from <paramref name="music"/> (<see cref="MusicBalance.BossVolume"/>, issue #1229) and is not
    /// turned down with the rest (issue #1582).
    /// </summary>
    public static float MusicVolume(MusicTrack track, MusicBalance music) => track switch
    {
        MusicTrack.None => 0f,
        MusicTrack.Title => TitleMusicVolume,
        MusicTrack.Catacombs => CatacombsMusicVolume,
        MusicTrack.BossFight => music.BossVolume,
        MusicTrack.Antechamber => AntechamberMusicVolume,
        MusicTrack.Merchant => MerchantMusicVolume,
        _ => throw new ArgumentOutOfRangeException(nameof(track), track, "No volume for this track."),
    };

    /// <summary>Every piece of music the game loads (every <see cref="MusicTrack"/> but <see cref="MusicTrack.None"/>).</summary>
    public static ImmutableArray<MusicTrack> MusicTracks => [.. Enum.GetValues<MusicTrack>().Where(track => track != MusicTrack.None)];

    /// <summary>
    /// Every file of assets/audio/: the short sounds, the files of sound pack 1 that wait for their events, the loops of
    /// things in the world (<see cref="SoundLoops"/>, issue #815), the music and the old ambience (no longer played).
    /// </summary>
    public static ImmutableArray<string> AllFiles =>
        [.. SoundFiles, .. SoundPack.Pack1WithoutEvent, .. SoundLoops.Files, .. MusicTracks.Select(track => MusicFile(track)!), Ambience];

    /// <summary>
    /// Which music <paramref name="situation"/> asks for (issue #271): the title theme on the title screen; while a run is
    /// played the piece of its part (<see cref="TrackFor"/>, issue #552), held where it is while the Esc menu holds the
    /// world; none on the end screen - the run is over, the silence marks it, and the title theme belongs to the title.
    /// <para>
    /// More parts of a run come in as a value of <see cref="RunPart"/> and one line in <see cref="TrackFor"/>.
    /// </para>
    /// </summary>
    public static MusicWish MusicFor(MusicSituation situation) =>
        situation.OnTitle ? new MusicWish(MusicTrack.Title, false)
        : situation.RunOver ? new MusicWish(MusicTrack.None, false)
        : new MusicWish(TrackFor(situation.Part), situation.Paused);

    /// <summary>The piece that <paramref name="part"/> of a run plays (issue #552).</summary>
    public static MusicTrack TrackFor(RunPart part) => part switch
    {
        RunPart.Level => MusicTrack.Catacombs,
        RunPart.BossFight => MusicTrack.BossFight,
        RunPart.Merchant => MusicTrack.Merchant,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "No music for this part of a run."),
    };

    /// <summary>
    /// Which sound <paramref name="gameEvent"/> asks for, or null for none: a pistol shot (consecrated or not), reloading,
    /// a swing and a hit of a melee weapon from <see cref="SwingKinds"/> and <see cref="HitKinds"/> (the silver blade and
    /// the hunter's axe, issue #776; not the pistol or the club), a footstep per foot, a hurt player,
    /// a ghoul's wind-up and death, a door or chest opening, picking up silver, a consumable or a key; a jump, a dash or
    /// dodge, a landing from high enough (<see cref="LandingSoundMinimumFallHeight"/>), a ghoul noticing a player and
    /// the end of the consecration (issue #291); a bat's wing beat, warnings, spit, bite, missed dive, hit and death
    /// (issue #297); Gorm's steps, a warning of its own for each of his three attacks, the hammer's impact, the chain,
    /// the throw and the hook's hit, a hit on his body or head, his roar and his death (issue #298); taking equipment,
    /// a Vampiric piece with a sound of its own (issue #317); a level up and the skill point it brings, one after the other (issue #1333); the events
    /// of <see cref="KindsByEventType"/> - a blow on a column by its stage and the column's break (issue #605), the boss
    /// door swinging shut or open (issue #569), a portcullis falling or rising (issue #558), a throw into Sirius' Relief
    /// and its luck (issue #815), a thrown knife sticking in a target or in stone (issue #820) and glancing off stone (issue #822).
    /// </summary>
    public static SoundKind? KindFor(GameEvent gameEvent) =>
        KindsByEventType.TryGetValue(gameEvent.GetType(), out var kindOf) ? kindOf(gameEvent) : null;

    /// <summary>
    /// The sound of each event type, one entry per type (issues #605, #1162): a new event gets a line in
    /// <see cref="BuildKindsByEventType"/> instead of another arm in a branch. An entry says which sound the event asks
    /// for, or null for none; an event type without an entry is silent. All event types are sealed, so the exact type
    /// finds the entry.
    /// </summary>
    private static readonly ImmutableDictionary<Type, Func<GameEvent, SoundKind?>> KindsByEventType = BuildKindsByEventType();

    private static ImmutableDictionary<Type, Func<GameEvent, SoundKind?>> BuildKindsByEventType()
    {
        var table = new Dictionary<Type, Func<GameEvent, SoundKind?>>();

        // Shots and reloading: other ranged weapons get files of their own later; the tables below say which already have them.
        Sound<ShotFired>(table, ShotKind);
        Sound<ReloadStarted>(table, started => ReloadStartKinds.GetValueOrDefault(started.Weapon, SoundKind.ReloadStarted));
        Sound<ReloadFinished>(table, finished => SilentReloadEnds.Contains(finished.Weapon) ? null : SoundKind.ReloadFinished);

        // Swings and hits by weapon from the tables below (issue #776); the club has no sound yet.
        Sound<MeleeSwung>(table, swung => Lookup(SwingKinds, swung.Weapon));
        Sound<TargetHitBy>(table, hit => Lookup(HitKinds, (hit.Weapon, hit.Hard)));
        Sound<MeleePulled>(table, PullKind);
        Sound<BulletImpact>(table, ImpactKind);

        // The player.
        Sound<PlayerStepped>(table, step => step.Foot == Foot.Left ? SoundKind.StepLeft : SoundKind.StepRight);
        Sound<PlayerHit>(table, SoundKind.PlayerHurt);
        Sound<PlayerJumped>(table, SoundKind.Jump);
        Sound<PlayerDashed>(table, SoundKind.Dash);
        Sound<PlayerDodged>(table, SoundKind.Dash);
        Sound<PlayerLanded>(table, landed => landed.FallHeight >= LandingSoundMinimumFallHeight ? SoundKind.Land : null);
        Sound<ConsecrationEnded>(table, SoundKind.ConsecrationEnded);
        Sound<LevelUp>(table, SoundKind.LevelUp);
        Sound<SkillPointGained>(table, SoundKind.SkillPoint);

        // Ghouls.
        Sound<GhoulWindUp>(table, SoundKind.GhoulWindUp);
        Sound<GhoulDied>(table, SoundKind.GhoulDied);
        Sound<GhoulNoticed>(table, SoundKind.GhoulNoticed);
        Sound<GhoulLeapAnnounced>(table, SoundKind.GhoulLeapAnnounced);

        // Doors, chests and what is picked up.
        Sound<DoorOpened>(table, SoundKind.DoorOpened);
        Sound<ChestOpened>(table, SoundKind.ChestOpened);
        Sound<ChestRevealStarted>(table, started => Lookup(ChestRevealKinds, started.Tier));
        Sound<SilverTaken>(table, SoundKind.SilverTaken);
        Sound<PickupTaken>(table, taken => Lookup(PickupKinds, taken.Kind));
        Sound<KeyTaken>(table, SoundKind.KeyTaken);
        Sound<EquipmentTaken>(table, taken => taken.Tier == ItemTier.Vampiric ? SoundKind.VampiricEquipmentTaken : SoundKind.EquipmentTaken);

        // Bats; the flame burns silently (issue #771) until its own sound has been listened to.
        Sound<BatFlapped>(table, SoundKind.BatFlap);
        Sound<BatSpitWindUp>(table, SoundKind.BatSpitWindUp);
        Sound<BatSpat>(table, SoundKind.BatSpat);
        Sound<BatScreeched>(table, SoundKind.BatScreech);
        Sound<BatBit>(table, SoundKind.BatBite);
        Sound<BatDiveMissed>(table, SoundKind.BatDiveMissed);
        Sound<BatHit>(table, hit => hit.Kind == DamageKind.Burn ? null : SoundKind.BatHurt);
        Sound<BatDied>(table, SoundKind.BatDied);

        // Gorm; a burn is silent here too.
        Sound<GormStepped>(table, SoundKind.GormStep);
        Sound<GormWindUp>(table, windUp => GormWindUpKinds.GetValueOrDefault(windUp.Attack, SoundKind.GormThrowWindUp));
        Sound<GormSlammed>(table, SoundKind.GormSlam);
        Sound<GormSwingStarted>(table, SoundKind.GormChain);
        Sound<GormThrew>(table, SoundKind.GormThrow);
        Sound<HookHit>(table, SoundKind.GormHookHit);
        Sound<GormHit>(table, GormHitKind);
        Sound<GormRoarBroke>(table, SoundKind.GormRoar);
        Sound<GormDied>(table, SoundKind.GormDied);

        // Issue #1231: his charge crashing into a wall or column thuds like his hammer until it has a sound of its own;
        // its start is heard in his steps, a hit on a player in their hurt sound.
        Sound<GormChargeCrashed>(table, SoundKind.GormSlam);

        // Columns, the boss door and portcullises.
        Sound<ColumnHit>(table, ColumnHitKind);
        Sound<ColumnBroke>(table, SoundKind.ColumnBroke);
        Sound<DoorSwingStarted>(table, swing => swing.Closing ? SoundKind.BossDoorClosing : SoundKind.BossDoorOpening);
        Sound<GrateStarted>(table, grate => grate.Falling ? SoundKind.GrateFalling : SoundKind.GrateRising);

        // Issue #815: every throw into the well is heard, the luck on top of it; no luck has no sound of its own.
        Sound<WellOfSiriusUsed>(table, SoundKind.WellThrow);
        Sound<WellOfSiriusGave>(table, SoundKind.WellLuck);

        // Issue #820: a thrown knife is heard where it sticks, and (issue #822) where it glances off stone.
        Sound<KnifeStuck>(table, StuckKind);
        Sound<KnifeRicocheted>(table, RicochetKind);
        Sound<AttackDeflected>(table, DeflectKind);

        // Issue #1443: a prop breaks, by what it is made of and how big it is. A hit that only damages it (the table) has
        // no sound of its own: a melee weapon's hit (StrikeKindFor), a shot's own sounds. A dash (issue #1737) has neither, so
        // the wood cracks - the small wood for the table too, provisional until it is listened to. Issue #1535: what never
        // breaks rings by its material.
        Sound<PropBroken>(table, broken => PropBreakKind(broken.Prop.Kind));
        Sound<PropDamaged>(table, damaged => damaged.Weapon is null ? SoundKind.PropBreakSmallWood : StrikeKindFor(damaged));
        Sound<PropStruck>(table, struck => Lookup(MaterialHitKinds, struck.Prop.Kind.Material));

        // Issue #854: a teleporter wakes, and a journey is heard at both ends - the leaving where the traveller stood,
        // the arrival where they land (each event has its own place).
        Sound<TeleporterUnlocked>(table, SoundKind.TeleporterUnlocked);
        Sound<PlayerTeleported>(table, SoundKind.TeleporterDeparture);
        Sound<PlayerArrived>(table, SoundKind.TeleporterArrival);
        Sound<CryptWardenRingWindUp>(table, SoundKind.CryptWardenRingWindUp);
        Sound<CryptWardenRingReleased>(table, SoundKind.CryptWardenRingRelease);
        Sound<CryptWardenRingHealed>(table, SoundKind.CryptWardenRingHeal);

        // Issue #1559: the crossbow skeleton, and the death of the crypt warden.
        Sound<CrossbowSkeletonWindUp>(table, SoundKind.CrossbowSkeletonWindUp);
        Sound<CrossbowSkeletonShot>(table, SoundKind.CrossbowSkeletonShot);
        Sound<CrossbowSkeletonHit>(table, hit => hit.Kind == DamageKind.Burn ? null : SoundKind.CrossbowSkeletonHurt);
        Sound<CrossbowSkeletonStepped>(table, SoundKind.CrossbowSkeletonStep);
        Sound<CrossbowSkeletonTurnedToFlee>(table, SoundKind.CrossbowSkeletonFlee);
        Sound<CrossbowSkeletonDied>(table, SoundKind.CrossbowSkeletonDied);
        Sound<CryptWardenDied>(table, SoundKind.CryptWardenDied);

        // Issue #1567: the crypt warden calls ghouls.
        Sound<CryptWardenSummonWindUp>(table, SoundKind.CryptWardenSummonWindUp);

        return table.ToImmutableDictionary();
    }

    /// <summary>
    /// The sound of each kind of prop that breaks (issue #1443). Table and large crate take the large wood, the smaller
    /// crates the small wood - provisional: only barrel, bucket, chair, urn and pumpkin were listened to (issue #1458).
    /// </summary>
    private static readonly ImmutableDictionary<PropKind, SoundKind> PropBreakKinds =
        new Dictionary<PropKind, SoundKind>
        {
            [PropLibrary.Barrel] = SoundKind.PropBreakLargeWood,
            [PropLibrary.Table] = SoundKind.PropBreakLargeWood,
            [PropLibrary.LargeCrate] = SoundKind.PropBreakLargeWood,
            [PropLibrary.MediumCrate] = SoundKind.PropBreakSmallWood,
            [PropLibrary.SmallCrate] = SoundKind.PropBreakSmallWood,
            [PropLibrary.Chair] = SoundKind.PropBreakSmallWood,
            [PropLibrary.Bucket] = SoundKind.PropBreakSmallWood,
            [PropLibrary.Urn] = SoundKind.PropBreakClay,
            [PropLibrary.Jug] = SoundKind.PropBreakClay,   // as the urn, the same clay (issue #1867)
            [PropLibrary.Pumpkin] = SoundKind.PropBreakSoft,
            [PropLibrary.Pew] = SoundKind.PropBreakLargeWood,   // as the table, the nearest piece (issue #1531)
        }.ToImmutableDictionary();

    /// <summary>The sound of a break by material (issue #1535), for the pieces without an entry in <see cref="PropBreakKinds"/>.</summary>
    private static readonly ImmutableDictionary<PropMaterial, SoundKind> MaterialBreakKinds =
        new Dictionary<PropMaterial, SoundKind>
        {
            [PropMaterial.WoodPile] = SoundKind.PropBreakWoodPile,
            [PropMaterial.Straw] = SoundKind.PropBreakStraw,
        }.ToImmutableDictionary();

    /// <summary>
    /// The sound of a hit on a prop that never breaks, by material (issue #1535). Chains take the stone's: their own sound
    /// was dropped in the listening test.
    /// </summary>
    private static readonly ImmutableDictionary<PropMaterial, SoundKind> MaterialHitKinds =
        new Dictionary<PropMaterial, SoundKind>
        {
            [PropMaterial.Stone] = SoundKind.PropHitStone,
            [PropMaterial.Chain] = SoundKind.PropHitStone,
            [PropMaterial.Iron] = SoundKind.PropHitIron,
            [PropMaterial.Straw] = SoundKind.PropBreakStraw,   // provisional (issue #1475): the straw bed does not break yet
            [PropMaterial.Cloth] = SoundKind.PropBreakStraw,   // the nearest (issue #1531); nothing strikes the flat rug
        }.ToImmutableDictionary();

    // A piece's own entry first (wood has a large and a small sound), else what it is made of.
    private static SoundKind? PropBreakKind(PropKind prop) =>
        Lookup(PropBreakKinds, prop) ?? Lookup(MaterialBreakKinds, prop.Material);

    /// <summary>
    /// The hit sound of the weapon that struck a prop (issue #1443), played with it - or null. Only a weapon that swings
    /// has one here: the listening test played every break together with the blade's or the axe's hit; a shot is heard by
    /// its own sounds.
    /// </summary>
    public static SoundKind? StrikeKindFor(GameEvent gameEvent)
    {
        WeaponKind? weapon = gameEvent switch
        {
            PropDamaged damaged => damaged.Weapon,
            PropBroken broken => broken.Weapon,
            PropStruck struck => struck.Weapon,
            _ => null,
        };
        return weapon is { } swung && PropImpact.Swings(swung) && HitKinds.TryGetValue((Weapons.ForDamage(swung), true), out var kind)
            ? kind
            : null;
    }

    /// <summary>
    /// The swing whose hit <paramref name="kind"/> is, heard with <paramref name="gameEvent"/>: a swing that hits a creature too
    /// leaves that sound out, one swing, one hit (issue #1443). A weapon's hit, and what a prop that stays answers to a blow
    /// (issue #1535). Null: heard in any case, as a prop that breaks, or anything a shot or a thrown knife does.
    /// </summary>
    public static SoundKind? SwingBehind(GameEvent gameEvent, SoundKind kind)
    {
        var hit = gameEvent is PropStruck ? StrikeKindFor(gameEvent) : kind;
        return hit is { } struck && SwingOfHit.TryGetValue(struck, out var swing) ? swing : null;
    }

    /// <summary>
    /// How many ticks the sounds of <paramref name="gameEvent"/> wait: a hit on a prop is heard when it is seen
    /// (<see cref="PropImpact.DelayTicks"/>, issue #1443). Everything else plays in the tick of its event.
    /// </summary>
    public static int ImpactDelayTicks(GameEvent gameEvent, Balance balance) => gameEvent switch
    {
        PropDamaged damaged => PropImpact.DelayTicks(damaged.Weapon, balance),
        PropBroken broken => PropImpact.DelayTicks(broken.Weapon, balance),
        PropStruck struck => PropImpact.DelayTicks(struck.Weapon, balance),
        _ => 0,
    };

    /// <summary>Enters the sound <typeparamref name="TEvent"/> asks for; two entries for one event type throw.</summary>
    private static void Sound<TEvent>(Dictionary<Type, Func<GameEvent, SoundKind?>> table, Func<TEvent, SoundKind?> kindOf)
        where TEvent : GameEvent =>
        table.Add(typeof(TEvent), gameEvent => kindOf((TEvent)gameEvent));

    /// <summary>Enters the one sound <typeparamref name="TEvent"/> always asks for.</summary>
    private static void Sound<TEvent>(Dictionary<Type, Func<GameEvent, SoundKind?>> table, SoundKind kind)
        where TEvent : GameEvent =>
        table.Add(typeof(TEvent), _ => kind);

    /// <summary>The pistol's shot, consecrated or not; the other ranged weapons by <see cref="ShotKinds"/>.</summary>
    private static SoundKind? ShotKind(ShotFired shot) =>
        shot.Weapon != WeaponKind.Pistol ? Lookup(ShotKinds, shot.Weapon)
        : shot.Consecrated ? SoundKind.ConsecratedShot
        : SoundKind.Pistol;

    /// <summary>The sound of a hit on Gorm: a burn is silent, a blow on his head and one on his body differ.</summary>
    private static SoundKind? GormHitKind(GormHit hit) =>
        hit.Kind == DamageKind.Burn ? null
        : hit.Critical ? SoundKind.GormHeadHurt
        : SoundKind.GormHurt;

    /// <summary>The sound of the reveal of a chest's contents by the tier of the piece (issue #1340): one file per tier, no branch.</summary>
    private static readonly ImmutableDictionary<ItemTier, SoundKind> ChestRevealKinds =
        new Dictionary<ItemTier, SoundKind>
        {
            [ItemTier.Common] = SoundKind.ChestRevealCommon,
            [ItemTier.Rare] = SoundKind.ChestRevealRare,
            [ItemTier.Epic] = SoundKind.ChestRevealEpic,
            [ItemTier.Legendary] = SoundKind.ChestRevealLegendary,
            [ItemTier.Vampiric] = SoundKind.ChestRevealVampiric,
        }.ToImmutableDictionary();

    /// <summary>True for the sound of a chest's reveal (issue #1340): of these only one sounds at a time, see <see cref="SoundCues"/>.</summary>
    public static bool IsChestReveal(SoundKind kind) => ChestRevealKinds.Values.Contains(kind);

    /// <summary>The sound of picking up a consumable; one without an entry is silent.</summary>
    private static readonly ImmutableDictionary<ConsumableKind, SoundKind> PickupKinds =
        new Dictionary<ConsumableKind, SoundKind>
        {
            [ConsumableKind.BloodVial] = SoundKind.BloodVialTaken,
            [ConsumableKind.ConsecratedAmmo] = SoundKind.ConsecratedAmmoTaken,
        }.ToImmutableDictionary();

    /// <summary>The warning of each of Gorm's attacks; an attack without an entry warns with the throw's.</summary>
    private static readonly ImmutableDictionary<GormAttack, SoundKind> GormWindUpKinds =
        new Dictionary<GormAttack, SoundKind>
        {
            [GormAttack.Hammer] = SoundKind.GormHammerWindUp,
            [GormAttack.Swing] = SoundKind.GormSwingWindUp,
            [GormAttack.Charge] = SoundKind.GormRoar,   // issue #1231: provisional until the charge has a sound of its own (listening test)
        }.ToImmutableDictionary();

    private static SoundKind? RicochetKind(KnifeRicocheted ricochet) => Lookup(RicochetKinds, ricochet.Weapon);

    // The scraping glance off stone also for an attack bouncing off a body (issue #1584); a knife's ricochet already
    // sounds it.
    private static SoundKind? DeflectKind(AttackDeflected off) =>
        off.Weapon == WeaponKind.ThrowingKnives ? null : SoundKind.KnifeStoneHit;

    private static SoundKind? StuckKind(KnifeStuck stuck) => Lookup(StuckKinds, (stuck.Weapon, stuck.TargetId is not null));

    /// <summary>
    /// The sound of a thrown weapon sticking (<see cref="KnifeStuck"/>, issue #820) by weapon and by whether it sticks in
    /// a target or in stone; a weapon without an entry sticks silently. The <see cref="BulletImpact"/> a knife in stone
    /// reports as well stays silent (no entry in <see cref="ImpactKinds"/>), and so does its <see cref="TargetHitBy"/>
    /// (no entry in <see cref="HitKinds"/>): one sound per knife.
    /// </summary>
    private static readonly ImmutableDictionary<(WeaponKind Weapon, bool InTarget), SoundKind> StuckKinds =
        new Dictionary<(WeaponKind Weapon, bool InTarget), SoundKind>
        {
            [(WeaponKind.ThrowingKnives, true)] = SoundKind.KnifeHit,
            [(WeaponKind.ThrowingKnives, false)] = SoundKind.KnifeStoneHit,
        }.ToImmutableDictionary();

    /// <summary>
    /// The sound of a thrown weapon glancing off stone (<see cref="KnifeRicocheted"/>, issue #822) by weapon; a weapon
    /// without an entry glances off silently. The knives make the sound of sticking in stone - "B glancing off, scraping"
    /// of the listening test of issue #204 - until a ricochet has a sound of its own.
    /// </summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> RicochetKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.ThrowingKnives] = SoundKind.KnifeStoneHit,
        }.ToImmutableDictionary();

    /// <summary>The sound of a shot by ranged weapon besides the pistol's (issue #793); a weapon without an entry shoots silently.</summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> ShotKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.Rifle] = SoundKind.RifleShot,
            [WeaponKind.Blunderbuss] = SoundKind.BlunderbussShot,
            [WeaponKind.StakeCrossbow] = SoundKind.CrossbowShot,
            [WeaponKind.ThrowingKnives] = SoundKind.KnifeThrow,
        }.ToImmutableDictionary();

    /// <summary>The sound of starting to reload by ranged weapon; a weapon without an entry makes the pistol's (issue #793).</summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> ReloadStartKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.StakeCrossbow] = SoundKind.CrossbowReload,
        }.ToImmutableDictionary();

    /// <summary>The weapons whose reload is one sound that already ends with the weapon ready: no extra sound at the end (issue #793).</summary>
    private static readonly ImmutableHashSet<WeaponKind> SilentReloadEnds = [WeaponKind.StakeCrossbow];

    /// <summary>True if the reload of <paramref name="weapon"/> is one sound that runs as long as the reload (issue #800): it stops when the reload breaks off.</summary>
    public static bool ReloadIsOneSound(WeaponKind weapon) => SilentReloadEnds.Contains(weapon);

    private static SoundKind? ImpactKind(BulletImpact impact) => Lookup(ImpactKinds, impact.Weapon);

    /// <summary>The sound of a shot ending in a wall, a column, the floor or the ceiling (<see cref="BulletImpact"/>) by ranged weapon; a weapon without an entry makes none (the pistol leaves its mark only).</summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> ImpactKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.StakeCrossbow] = SoundKind.CrossbowHardHit,
        }.ToImmutableDictionary();

    /// <summary>
    /// The sound of pulling a creature in (<see cref="MeleePulled"/>, issue #786) by melee weapon; a weapon without an
    /// entry pulls silently. The same sound however far the creature is pulled.
    /// </summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> PullKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.Whip] = SoundKind.WhipPull,
        }.ToImmutableDictionary();

    private static SoundKind? PullKind(MeleePulled pulled) => Lookup(PullKinds, pulled.Weapon);

    /// <summary>The sound of a swing (<see cref="MeleeSwung"/>) by melee weapon; a weapon without an entry swings silently.</summary>
    private static readonly ImmutableDictionary<WeaponKind, SoundKind> SwingKinds =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.SilverBlade] = SoundKind.BladeSwing,
            [WeaponKind.HuntersAxe] = SoundKind.AxeSwing,
            [WeaponKind.Whip] = SoundKind.WhipSwing,
        }.ToImmutableDictionary();

    /// <summary>
    /// The sound of a hit (<see cref="TargetHitBy"/>) by weapon and by whether the target is hard (the wooden dummy) or a
    /// creature; a weapon without an entry hits silently (the pistol: the shot is its sound).
    /// </summary>
    private static readonly ImmutableDictionary<(Weapon Weapon, bool Hard), SoundKind> HitKinds =
        new Dictionary<(Weapon Weapon, bool Hard), SoundKind>
        {
            [(Weapon.Blade, false)] = SoundKind.Blade,
            [(Weapon.Blade, true)] = SoundKind.Blade,
            [(Weapon.HuntersAxe, false)] = SoundKind.AxeHit,
            [(Weapon.HuntersAxe, true)] = SoundKind.AxeHardHit,
            [(Weapon.Whip, false)] = SoundKind.WhipHit,
            [(Weapon.Whip, true)] = SoundKind.WhipHardHit,
            [(Weapon.StakeCrossbow, false)] = SoundKind.CrossbowHit,
            [(Weapon.StakeCrossbow, true)] = SoundKind.CrossbowHardHit,
        }.ToImmutableDictionary();

    /// <summary>
    /// The hit sounds of a melee weapon and the swing sound each of them stands in for: a swing that hits something in
    /// the same tick plays only the hit (<see cref="SoundCues"/>).
    /// </summary>
    public static ImmutableDictionary<SoundKind, SoundKind> SwingOfHit { get; } =
        new Dictionary<SoundKind, SoundKind>
        {
            [SoundKind.Blade] = SoundKind.BladeSwing,
            [SoundKind.AxeHit] = SoundKind.AxeSwing,
            [SoundKind.AxeHardHit] = SoundKind.AxeSwing,
            [SoundKind.WhipHit] = SoundKind.WhipSwing,
            [SoundKind.WhipHardHit] = SoundKind.WhipSwing,
        }.ToImmutableDictionary();

    /// <summary>
    /// The sound of charging a melee weapon (<see cref="MeleeChargeStarted"/>), by weapon; a weapon without an entry
    /// charges silently.
    /// </summary>
    public static ImmutableDictionary<WeaponKind, SoundKind> ChargeKinds { get; } =
        new Dictionary<WeaponKind, SoundKind>
        {
            [WeaponKind.HuntersAxe] = SoundKind.AxeCharge,
            [WeaponKind.Whip] = SoundKind.WhipCharge,
        }.ToImmutableDictionary();

    /// <summary>Seconds into axt-aufladen.wav where the drone ends in the thump (bauen.py of round 2: the pull lasts 1.0 s, the thump starts 0.01 s later).</summary>
    public const float AxeChargeThumpSeconds = 1.01f;

    /// <summary>
    /// Seconds into peitsche-aufladen.wav where the whirl is loudest (bauen.py of round 1 of issue #202, aufladen_b:
    /// "Gipfel bei 0,95 s"); it has no thump, so its peak says "full".
    /// </summary>
    public const float WhipChargePeakSeconds = 0.95f;

    /// <summary>
    /// Where the end mark of a charge sound lies in its file (seconds): the thump that says "full". The sound starts so
    /// long before the charge is full; a kind without an entry starts with the charge.
    /// </summary>
    public static ImmutableDictionary<SoundKind, float> ChargeMarkSeconds { get; } =
        new Dictionary<SoundKind, float>
        {
            [SoundKind.AxeCharge] = AxeChargeThumpSeconds,
            [SoundKind.WhipCharge] = WhipChargePeakSeconds,
        }.ToImmutableDictionary();

    /// <summary>How many ticks the charge sound of <paramref name="kind"/> runs before its end mark (<see cref="ChargeMarkSeconds"/>).</summary>
    public static int ChargeLeadTicks(SoundKind kind) =>
        SimulationClock.SecondsToTicks(ChargeMarkSeconds.GetValueOrDefault(kind));

    /// <summary>
    /// How long after the level up's sound the skill point's follows (issue #1333, as the human heard it). A value of its
    /// own, not the length of the level up's file: the bell of issue #1589 rings on beneath the point.
    /// </summary>
    public const float SkillPointDelaySeconds = 0.96f;

    /// <summary>
    /// The sounds that wait before they play (issue #1333): a skill point does not play with the level up but
    /// <see cref="SkillPointDelaySeconds"/> later. A kind without an entry plays in the tick of its event. Of several events of one kind within the wait only
    /// the last counts, so a jump over several levels gives one sequence, not a pile of sounds - except for the kinds of
    /// <see cref="StackingFollowUps"/>.
    /// </summary>
    public static ImmutableDictionary<SoundKind, float> FollowUpDelaySeconds { get; } =
        new Dictionary<SoundKind, float>
        {
            [SoundKind.SkillPoint] = SkillPointDelaySeconds,
            [SoundKind.CryptWardenRingHeal] = RingHealDelaySeconds,
            [SoundKind.WellThrow] = WellThrowDelaySeconds,
            [SoundKind.WellLuck] = WellLuckDelaySeconds,
        }.ToImmutableDictionary();

    /// <summary>
    /// The waiting sounds of which a later event does not take the place of an earlier one (issue #1608): two rings each keep
    /// their own announcement and their own healing. Those of one tick still play once, the loudest.
    /// </summary>
    public static ImmutableHashSet<SoundKind> StackingFollowUps { get; } = [SoundKind.CryptWardenRingWindUp, SoundKind.CryptWardenRingHeal];

    /// <summary>The throw into Sirius' Relief is heard when the coins hit the water (issue #438, <see cref="WellThrowTiming.CoinLand"/>).</summary>
    public const float WellThrowDelaySeconds = WellThrowTiming.CoinLand / (float)SimulationClock.TicksPerSecond;

    /// <summary>The luck is heard when the light rises in the deep (issue #438, <see cref="WellThrowTiming.LightStart"/>).</summary>
    public const float WellLuckDelaySeconds = WellThrowTiming.LightStart / (float)SimulationClock.TicksPerSecond;

    /// <summary>How long after the release the healing sounds (issue #1608): as in the accepted sequence of the listening test of #1332.</summary>
    public const float RingHealDelaySeconds = 0.45f;

    /// <summary>
    /// Where in the announcement file of the light ring its swell is at its peak (issue #1608, variant A): 1.2 s. The
    /// announcement in the game is longer (<see cref="CryptWardenBalance.RingWindUpTime"/>), so the sound starts late enough for
    /// the peak to fall on the release ("a warning is a clock", audio bible).
    /// </summary>
    public const float RingWarningPeakSeconds = 1.2f;

    /// <summary>How many ticks the announcement sound waits, for a ring that goes out <paramref name="ticksToRelease"/> ticks after it starts.</summary>
    public static int RingWarningDelayTicks(int ticksToRelease) =>
        Math.Max(0, ticksToRelease - SimulationClock.SecondsToTicks(RingWarningPeakSeconds));

    /// <summary>How many ticks the sound of <paramref name="kind"/> waits after its event (<see cref="FollowUpDelaySeconds"/>), rounded up so it never overlaps; 0 plays at once.</summary>
    public static int FollowUpDelayTicks(SoundKind kind) =>
        FollowUpDelaySeconds.TryGetValue(kind, out var seconds) ? (int)Math.Ceiling(seconds * SimulationClock.TicksPerSecond) : 0;

    private static SoundKind? Lookup<TKey>(ImmutableDictionary<TKey, SoundKind> table, TKey key)
        where TKey : notnull =>
        table.TryGetValue(key, out var kind) ? kind : null;

    /// <summary>
    /// Whether <paramref name="gameEvent"/> stays silent because another event of the same tick (<paramref name="tick"/>)
    /// plays the sound of the same thing in <paramref name="pack"/>: a player opening the boss door raises both
    /// <see cref="DoorOpened"/> and <see cref="DoorSwingStarted"/> - only the boss door's grinding plays, not the creak of
    /// an ordinary door on top (issue #569). Without a file for the grinding in the pack, the creak plays as before.
    /// </summary>
    public static bool IsReplacedIn(GameEvent gameEvent, IReadOnlyList<GameEvent> tick, SoundPack pack)
    {
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentNullException.ThrowIfNull(pack);
        return gameEvent switch
        {
            DoorOpened opened => !pack.Variants(SoundKind.BossDoorOpening).IsEmpty
                && tick.Any(other => other is DoorSwingStarted { Closing: false } swing && swing.DoorId == opened.DoorId),

            // The fall of a crossbow skeleton begins with the knock of the blow that kills it (issue #1559).
            CrossbowSkeletonHit hit => !pack.Variants(SoundKind.CrossbowSkeletonDied).IsEmpty
                && tick.Any(other => other is CrossbowSkeletonDied died && died.SkeletonId == hit.SkeletonId),
            _ => false,
        };
    }

    /// <summary>
    /// The sound of a blow on a column (issue #605), by the stage it leaves the column in (<see cref="ColumnBreakLook.StageOf"/>,
    /// the same stages the models show): Z1 or Z2. The blow that breaks it plays nothing - <see cref="ColumnBroke"/> of
    /// the same tick plays the break instead.
    /// </summary>
    private static SoundKind? ColumnHitKind(ColumnHit hit) =>
        hit.Hits >= hit.HitsToBreak ? null
        : ColumnBreakLook.StageOf(hit.Hits, hit.HitsToBreak) switch
        {
            ColumnStage.Hit1 => SoundKind.ColumnHit1,
            ColumnStage.Hit2 => SoundKind.ColumnHit2,
            _ => null,
        };
}

/// <summary>
/// Turns the events of a tick into the sounds to play (issues #267, #290) - pure logic, testable without a sound device.
/// <list type="bullet">
/// <item>Each set of files plays at most once per tick (a charged blade that hits three ghouls is one sound, not three
/// at once - without spatial sound they would only add up to one louder one). Kinds that share their files in a pack
/// (the old pack has one set for both feet) count as one.</item>
/// <item>A melee swing that hits something in the same tick plays only the hit (<see cref="SoundBoard.SwingOfHit"/>):
/// Core resolves the swing in the tick it is made, so a <see cref="TargetHitBy"/> with the weapon comes in the same
/// events. The swing sound is the sound of a miss; both together would smear into one.</item>
/// <item>A creature's own hit sound (<see cref="SoundBoard.OwnHitKinds"/>, e.g. a bat's or Gorm's) replaces the
/// melee weapon's hit of the same tick (issues #297, #298).</item>
/// <item>A charge sound starts so that its thump falls on the full charge and stops on an early release (issue #776).</item>
/// <item>The boss door's grinding replaces the creak of an ordinary door of the same tick (<see cref="SoundBoard.IsReplacedIn"/>,
/// issue #569).</item>
/// <item>Of several files it picks one at random, never the one it picked last time from that set.</item>
/// <item>A wing beat plays only near the listener (<see cref="SoundBoard.IsInEarshot"/>) and not sooner than
/// <see cref="SoundBoard.MinimumGap"/> after the last one, from whichever bat (issue #297). For that it counts the
/// ticks: call it once per tick.</item>
/// <item>A crossbow skeleton turning to flee is heard not sooner than <see cref="SoundBoard.CrossbowSkeletonFleeGap"/>
/// after it was last heard doing so; another skeleton has a wait of its own.</item>
/// </list>
/// <para>
/// The random choice has its own generator, started from the world's seed: the world's own random numbers (spread,
/// loot, boons) stay untouched, so the same seed gives the same run with or without sound (online co-op rule 3).
/// </para>
/// </summary>
public sealed class SoundCues
{
    private readonly Random _random;

    // The last pick of each set of files, keyed by the files themselves: kinds sharing them share it, too.
    private readonly Dictionary<string, int> _lastVariant = new(StringComparer.Ordinal);

    // The tick of the last call (the world's clock, or one more per call of For with events) and the tick each kind
    // with a minimum gap last played.
    private long _tick;
    private readonly Dictionary<SoundKind, long> _lastPlayedTick = [];

    // Charge sounds by player (issue #776): planned, or playing and not yet at their end mark.
    private readonly Dictionary<int, PendingCharge> _charges = [];

    // Sounds that wait for their time (issue #1333): kind, the tick it plays and its mix.
    private readonly List<PendingFollowUp> _followUps = [];

    // The reveal sound that plays (issue #1340): only one chest reveals at a time. A second one stops it first, whichever tier
    // it is, so no reveal cuts itself off unheard or plays over another. Kept until replaced or the run ends; its file also
    // stands still with the world (PlayingChargeFiles).
    private SoundCue? _reveal;

    // The announcement of a light ring that plays (issue #1608) and the crypt wardens it stands for: one voice, so a later
    // one starts it anew. Stopped when the last of them breaks off; left to ring out when its ring goes out.
    private SoundCue? _ringWarning;
    private readonly HashSet<int> _ringWarners = [];

    // The tick each crossbow skeleton was last heard turning to flee (SoundBoard.CrossbowSkeletonFleeGap).
    private readonly Dictionary<int, long> _fledTick = [];

    // The crossbow skeletons that span (issue #1559), the crypt wardens that call (issue #1567) and the ghouls that announce a
    // leap (issue #1581): each sound stands for its own, and ends with them.
    private readonly ImmutableArray<AnnouncementSounds> _announcements =
        [new CrossbowSkeletonSpanning(), new CryptWardenCalling(), new GhoulLeapSounds()];

    // Reload sounds by player (issue #800): the cue that plays until the weapon is ready, to stop it when the reload breaks off.
    private readonly Dictionary<int, SoundCue> _reloads = [];

    /// <summary>
    /// Starts the choice of variants from <paramref name="seed"/> (the world's seed), with a stream of its own
    /// (<see cref="SeedStream.Sound"/>) that never runs in step with the world's.
    /// </summary>
    public SoundCues(int seed) => _random = SeedStreams.Start(SeedStream.Sound, seed);

    /// <summary>
    /// The sounds of <paramref name="pack"/> to play for <paramref name="events"/> (the events of one tick), in the order
    /// they first appear. <paramref name="listener"/>: where the listening player's ears are (their eyes) - sounds
    /// with a range (<see cref="SoundBoard.IsInEarshot"/>) farther away stay silent; without one, all count as near.
    /// </summary>
    public IReadOnlyList<SoundCue> For(IEnumerable<GameEvent> events, SoundPack pack, Vector3? listener = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        return Cues(
            events.Where(gameEvent => SoundBoard.IsInEarshot(gameEvent, listener)), pack, _ => SoundMix.Centre, _tick + 1, Balance.Default);
    }

    /// <summary>
    /// Like the other <see cref="For(IEnumerable{GameEvent}, SoundPack, Vector3?)"/>, but placed (issue #491): every
    /// sound with a place is heard from there by <paramref name="listener"/> (<see cref="Hearing.MixFor"/>) - quieter
    /// with distance, silent beyond <see cref="HearingBalance.Range"/>, to the side it comes from. A sound without a place
    /// and the listener's own body sounds stay in the middle at full volume. Of several events of one kind in a tick the
    /// loudest decides.
    /// </summary>
    public IReadOnlyList<SoundCue> For(
        IEnumerable<GameEvent> events, SoundPack pack, SoundListener listener, HearingBalance hearing)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(hearing);
        return Placed(events, pack, listener, hearing, _tick + 1, Balance.Default);
    }

    /// <summary>
    /// The placed sounds (<see cref="For(IEnumerable{GameEvent}, SoundPack, SoundListener, HearingBalance)"/>) of the
    /// last tick of <paramref name="world"/>, on the world's own clock (<see cref="GameWorld.Ticks"/>): a paused tick does
    /// not move it, so a planned charge sound neither starts in the pause nor runs out its plan there, and its stop on
    /// a release after the pause still comes (issue #776). A call without a new world tick plays nothing.
    /// </summary>
    public IReadOnlyList<SoundCue> For(GameWorld world, SoundPack pack, SoundListener listener)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.Ticks == _tick ? [] : Placed(world.Events, pack, listener, world.Balance.Hearing, world.Ticks, world.Balance);
    }

    /// <summary>
    /// The same with the events as this player hears them: the hits of axe and blade with their impact (<see cref="HeldBlows"/>, issue #1541).
    /// <paramref name="blows"/> has read the last tick of <paramref name="world"/>.
    /// </summary>
    public IReadOnlyList<SoundCue> For(GameWorld world, HeldBlows blows, SoundPack pack, SoundListener listener)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(blows);
        return world.Ticks == _tick ? [] : Placed(blows.Heard, pack, listener, world.Balance.Hearing, world.Ticks, world.Balance, blows.SilentSwing);
    }

    /// <summary>
    /// The charge sounds that play and have not yet reached their end mark (issue #776): the game holds them while the
    /// world stands still (menu, lost focus), so their thump still falls on the full charge. The reveal of a chest and the
    /// announcement of a light ring (issue #1608) stand with the world in the same way, and so do the spanning of a
    /// crossbow skeleton (issue #1559), the call of a crypt warden (issue #1567) and the rattle of a ghoul (issue #1581).
    /// </summary>
    public IReadOnlyList<string> PlayingChargeFiles =>
        _charges.Values.Where(charge => charge.File is not null).Select(charge => charge.File!)
            .Concat(_reveal is { } reveal ? [reveal.File] : [])
            .Concat(_ringWarning is { } warning ? [warning.File] : [])
            .Concat(_announcements.SelectMany(sounds => sounds.Files)).ToList();

    /// <summary>
    /// Stops every charge sound, reload sound, chest reveal, ring announcement, spanning, call and rattle that plays
    /// (a new run replaces the world it belonged to) and forgets the plans.
    /// </summary>
    public IReadOnlyList<SoundCue> StopCharges()
    {
        _followUps.Clear();
        var cues = new List<SoundCue>();
        if (_reveal is { } reveal)
        {
            // The reveal of the old run must not ring on into the new one (issue #1340).
            cues.Add(reveal with { Volume = 0f, Stop = true });
            _reveal = null;
        }

        StopRingWarning(cues);
        _ringWarners.Clear();
        foreach (var sounds in _announcements)
        {
            sounds.EndAll(cues);
        }

        foreach (var playerId in _charges.Keys.ToList())
        {
            EndCharge(playerId, cues);
        }

        foreach (var playerId in _reloads.Keys.ToList())
        {
            StopReload(playerId, cues);
        }

        return cues;
    }

    private List<SoundCue> Placed(
        IEnumerable<GameEvent> events, SoundPack pack, SoundListener listener, HearingBalance hearing, long tick, Balance balance,
        GameEvent? silent = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(hearing);
        return Cues(
            events.Where(gameEvent => SoundBoard.IsInEarshot(gameEvent, listener.Ears)),
            pack,
            gameEvent => ReferenceEquals(gameEvent, silent) ? default : Hearing.MixFor(gameEvent, listener, hearing),
            tick,
            balance);
    }

    /// <summary>
    /// The cues for <paramref name="events"/> (already filtered by earshot) of tick <paramref name="now"/>, each kind
    /// with the loudest of its <paramref name="mixFor"/>.
    /// </summary>
    private List<SoundCue> Cues(
        IEnumerable<GameEvent> events, SoundPack pack, Func<GameEvent, SoundMix> mixFor, long now, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(pack);
        _tick = now;
        var mixes = new Dictionary<SoundKind, SoundMix>();
        var kinds = new List<SoundKind>();
        var tick = events.ToList();
        var late = new List<(SoundKind Kind, long Due, SoundMix Mix, SoundKind? Swing)>();
        var cues = new List<SoundCue>();
        foreach (var gameEvent in tick)
        {
            // In the order of the tick (issue #1608): a ring that breaks off takes back only what was planned before it, so
            // the announcement it starts anew in the same tick stays.
            EndRingWarning(gameEvent, cues);
            foreach (var sounds in _announcements)
            {
                sounds.End(gameEvent, cues);
            }

            if (SoundBoard.KindFor(gameEvent) is not { } kind || SoundBoard.IsReplacedIn(gameEvent, tick, pack))
            {
                continue;
            }

            var mix = mixFor(gameEvent);
            if (mix.Volume <= 0f || FledTooSoon(gameEvent) || _announcements.Any(sounds => sounds.Begins(gameEvent, mix)))
            {
                continue;
            }

            if (SoundBoard.ImpactDelayTicks(gameEvent, balance) is var delay and > 0)
            {
                late.Add((kind, now + delay, mix, SoundBoard.SwingBehind(gameEvent, kind)));
                if (SoundBoard.StrikeKindFor(gameEvent) is { } strike && strike != kind)
                {
                    late.Add((strike, now + delay, mix, SoundBoard.SwingBehind(gameEvent, strike)));
                }

                continue;
            }

            PushWaitingBehind(kind, now);
            if (PlanFollowUp(gameEvent, kind, mix, now))
            {
                continue;
            }

            if (!mixes.TryGetValue(kind, out var heard))
            {
                kinds.Add(kind);
                mixes[kind] = mix;
            }
            else if (mix.Volume > heard.Volume)
            {
                mixes[kind] = mix;
            }
        }

        // The weapons whose hit on a target is heard in this tick, by their swing sound - also if the target's own sound replaces it.
        var struck = SoundBoard.SwingOfHit.Where(pair => kinds.Contains(pair.Key)).Select(pair => pair.Value).ToHashSet();
        foreach (var (hit, swing) in SoundBoard.SwingOfHit.Where(pair => kinds.Contains(pair.Key)))
        {
            kinds.Remove(swing);
            if (kinds.Any(kind => SoundBoard.OwnHitKinds.Contains(kind) && !pack.Variants(kind).IsEmpty))
            {
                kinds.Remove(hit);
            }
        }

        PlanImpacts(late, kinds, struck);
        var setsPlayed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var kind in kinds)
        {
            var files = pack.Variants(kind);
            var set = string.Join('|', files);
            if (files.IsEmpty || TooSoon(kind) || !setsPlayed.Add(set))
            {
                continue;
            }

            if (SoundBoard.MinimumGap(kind) > 0f)
            {
                _lastPlayedTick[kind] = _tick;
            }

            var mix = mixes[kind];
            cues.Add(new SoundCue(kind, files[NextVariant(set, files.Length)], SoundBoard.VolumeOf(kind) * mix.Volume, mix.Pan));
        }

        foreach (var sounds in _announcements)
        {
            sounds.Start(pack, files => files[NextVariant(string.Join('|', files), files.Length)], cues);
        }

        AddDueFollowUps(pack, cues, struck);
        AddRevealStops(cues);
        AddChargeCues(tick, pack, mixFor, cues);
        AddReloadStops(tick, cues);
        return cues;
    }

    /// <summary>
    /// Keeps the sounds of a hit that is seen later (issue #1443) until then, each kind once per tick at the loudest. A
    /// swing that hits a prop plays only the hit, as with a target (<see cref="SoundBoard.SwingOfHit"/>). If a weapon's hit on
    /// a target is heard at once (<paramref name="struck"/>, the whip's), the same swing's blow on the prop adds no hit of its own
    /// (<see cref="SoundBoard.SwingBehind"/>).
    /// </summary>
    private void PlanImpacts(List<(SoundKind Kind, long Due, SoundMix Mix, SoundKind? Swing)> late, List<SoundKind> now, HashSet<SoundKind> struck)
    {
        foreach (var (kind, due, mix, swing) in late)
        {
            if (swing is { } swung)
            {
                now.Remove(swung);
                if (struck.Contains(swung))
                {
                    continue;
                }
            }

            var at = _followUps.FindIndex(pending => pending.Kind == kind && pending.DueTick == due && pending.Swing == swing);
            if (at < 0)
            {
                _followUps.Add(new PendingFollowUp(kind, due, mix, null, swing));
            }
            else if (mix.Volume > _followUps[at].Mix.Volume)
            {
                _followUps[at] = _followUps[at] with { Mix = mix };
            }
        }
    }

    /// <summary>
    /// Only one chest reveal sounds at a time (issue #1340): a reveal that starts while the last one still rings stops it first
    /// (a cue with <see cref="SoundCue.Stop"/> ahead of the new one), whether it is the same tier or another. Provisional until the playtest.
    /// </summary>
    private void AddRevealStops(List<SoundCue> cues)
    {
        for (var i = 0; i < cues.Count; i++)
        {
            if (cues[i].Stop || !SoundBoard.IsChestReveal(cues[i].Kind))
            {
                continue;
            }

            var started = cues[i];
            if (_reveal is { } old)
            {
                cues.Insert(i, old with { Volume = 0f, Stop = true });
                i++;
            }

            _reveal = started;
        }
    }

    /// <summary>
    /// Plans <paramref name="kind"/> for later if it has a wait and returns true then. The wait is the kind's
    /// (<see cref="SoundBoard.FollowUpDelaySeconds"/>, issue #1333); that of a ring's announcement comes from when its ring goes
    /// out (<see cref="SoundBoard.RingWarningDelayTicks"/>, issue #1608), and it is planned even without one, so that it can be
    /// broken off. A kind already planned moves to the new time, so there is never more than one, unless it is one of
    /// <see cref="SoundBoard.StackingFollowUps"/>. Out of earshot (no volume) it is never planned.
    /// </summary>
    private bool PlanFollowUp(GameEvent gameEvent, SoundKind kind, SoundMix mix, long now)
    {
        var ring = gameEvent as CryptWardenRingWindUp;
        var delay = ring is null ? SoundBoard.FollowUpDelayTicks(kind) : SoundBoard.RingWarningDelayTicks(ring.TicksToRelease);
        if (ring is null && delay == 0)
        {
            return false;
        }

        // A level up that comes while the point waits starts its own sound: the one point sound moves back behind it.
        if (!SoundBoard.StackingFollowUps.Contains(kind))
        {
            _followUps.RemoveAll(pending => pending.Kind == kind);
        }

        _followUps.Add(new PendingFollowUp(kind, now + delay, mix, ring?.WardenId, null));
        return true;
    }

    /// <summary>
    /// A level up without a point that comes while the point sound waits starts its own sound (issue #1333): the waiting
    /// point sound moves back, so it waits its full time after the newest level up sound.
    /// </summary>
    private void PushWaitingBehind(SoundKind kind, long now)
    {
        if (kind != SoundKind.LevelUp)
        {
            return;
        }

        var behind = now + SoundBoard.FollowUpDelayTicks(SoundKind.SkillPoint);
        for (var i = 0; i < _followUps.Count; i++)
        {
            if (_followUps[i].Kind == SoundKind.SkillPoint && _followUps[i].DueTick < behind)
            {
                _followUps[i] = _followUps[i] with { DueTick = behind };
            }
        }
    }

    /// <summary>The planned sounds (<see cref="PlanFollowUp"/>) whose tick has come: one per kind, the loudest, in the order they were planned.</summary>
    private void AddDueFollowUps(SoundPack pack, List<SoundCue> cues, HashSet<SoundKind> struck)
    {
        // A swing of the axe or the blade that hits a creature and a prop: the hit on the creature arrives in the same
        // tick (HeldBlows, issue #1541) and has just sounded. One swing, one hit: the creature's stands for the one on the
        // prop as well. Another weapon's hit is another swing and stays.
        var due = _followUps.Where(pending => _tick >= pending.DueTick && !(pending.Swing is { } swing && struck.Contains(swing))).ToList();
        _followUps.RemoveAll(pending => _tick >= pending.DueTick);
        foreach (var sameKind in due.GroupBy(pending => pending.Kind))
        {
            var files = pack.Variants(sameKind.Key);
            if (files.IsEmpty)
            {
                continue;
            }

            var mix = sameKind.MaxBy(pending => pending.Mix.Volume).Mix;
            var cue = new SoundCue(
                sameKind.Key, files[NextVariant(string.Join('|', files), files.Length)], SoundBoard.VolumeOf(sameKind.Key) * mix.Volume, mix.Pan);
            cues.Add(cue);
            if (sameKind.Key == SoundKind.CryptWardenRingWindUp)
            {
                // The one voice starts anew, but the ones it rang for already still announce: it stands for them too.
                _ringWarning = cue;
                _ringWarners.UnionWith(sameKind.Select(pending => pending.WardenId!.Value));
            }
        }
    }

    /// <summary>
    /// The end of a ring announcement (issue #1608), if <paramref name="gameEvent"/> is one. A warden that breaks off (stun,
    /// lost target) or dies takes its announcement with it: a waiting one is dropped, a playing one stopped once no warden
    /// it stands for still announces. A ring that goes out leaves the sound to ring out.
    /// </summary>
    private void EndRingWarning(GameEvent gameEvent, List<SoundCue> cues)
    {
        switch (gameEvent)
        {
            case CryptWardenRingBroken broken when ForgetRingWarner(broken.WardenId):
                StopRingWarning(cues);
                break;
            case CryptWardenDied died when ForgetRingWarner(died.WardenId):
                StopRingWarning(cues);
                break;
            case CryptWardenRingReleased released when ForgetRingWarner(released.WardenId):
                _ringWarning = null;
                break;
        }
    }

    // Drops what waits for warden `wardenId` and takes it off the announcement that plays. True if it was the last one of those.
    private bool ForgetRingWarner(int wardenId)
    {
        _followUps.RemoveAll(pending => pending.WardenId == wardenId);
        return _ringWarners.Remove(wardenId) && _ringWarners.Count == 0;
    }

    private void StopRingWarning(List<SoundCue> cues)
    {
        if (_ringWarning is { } warning)
        {
            cues.Add(warning with { Volume = 0f, Stop = true });
            _ringWarning = null;
        }
    }

    /// <summary>A sound that waits (issue #1333): <paramref name="DueTick"/> is the tick it plays; <paramref name="WardenId"/> the crypt warden whose ring announcement it is (issue #1608), if it is one; <paramref name="Swing"/> the swing whose hit it is (<see cref="SoundBoard.SwingBehind"/>).</summary>
    private readonly record struct PendingFollowUp(SoundKind Kind, long DueTick, SoundMix Mix, int? WardenId, SoundKind? Swing);

    /// <summary>
    /// The charge sounds (<see cref="SoundBoard.ChargeKinds"/>, issue #776): a <see cref="MeleeChargeStarted"/> plans
    /// the sound so that its end mark (<see cref="SoundBoard.ChargeMarkSeconds"/>, the thump) falls on the tick the charge
    /// is full. A release (<see cref="MeleeSwung"/>), a stall (<see cref="MeleeChargeStalled"/>: the stamina ran out, the
    /// charge will not become full) or death (<see cref="PlayerDied"/>) before that drops a planned
    /// sound that has not started yet - a short tap stays silent - and stops one that is playing (a cue with
    /// <see cref="SoundCue.Stop"/>); after the mark the tail rings on.
    /// </summary>
    private void AddChargeCues(
        List<GameEvent> tick, SoundPack pack, Func<GameEvent, SoundMix> mixFor, List<SoundCue> cues)
    {
        foreach (var gameEvent in tick)
        {
            switch (gameEvent)
            {
                case MeleeChargeStarted started:
                    PlanCharge(started, mixFor(started));
                    break;
                case MeleeSwung swung:
                    EndCharge(swung.PlayerId, cues);
                    break;
                case MeleeChargeStalled stalled:
                    // The charge stays short of full in this hold: no thump may say "full".
                    EndCharge(stalled.PlayerId, cues);
                    break;
                case MeleeChargeDropped dropped:
                    EndCharge(dropped.PlayerId, cues);
                    break;
                case PlayerDied died:
                    EndCharge(died.PlayerId, cues);
                    break;
            }
        }

        foreach (var (playerId, charge) in _charges.ToList())
        {
            if (charge.File is null && _tick >= charge.StartTick)
            {
                var files = pack.Variants(charge.Kind);
                if (files.IsEmpty)
                {
                    _charges.Remove(playerId);
                    continue;
                }

                var file = files[NextVariant(string.Join('|', files), files.Length)];
                cues.Add(new SoundCue(charge.Kind, file, SoundBoard.VolumeOf(charge.Kind) * charge.Mix.Volume, charge.Mix.Pan));
                _charges[playerId] = charge with { File = file };
            }
            else if (charge.File is not null && _tick >= charge.MarkTick)
            {
                _charges.Remove(playerId);
            }
        }
    }

    /// <summary>
    /// The reload sounds that are one long sound (<see cref="SoundBoard.ReloadIsOneSound"/>, issue #800): the cue made for
    /// a <see cref="ReloadStarted"/> is kept until the reload is done (<see cref="ReloadFinished"/>); a break
    /// (<see cref="ReloadCancelled"/>) or death (<see cref="PlayerDied"/>) before that stops the file (a cue with
    /// <see cref="SoundCue.Stop"/>). A reload nobody heard (no cue) has nothing to stop.
    /// </summary>
    private void AddReloadStops(List<GameEvent> tick, List<SoundCue> cues)
    {
        foreach (var gameEvent in tick)
        {
            switch (gameEvent)
            {
                case ReloadStarted started when SoundBoard.ReloadIsOneSound(started.Weapon)
                    && SoundBoard.KindFor(started) is { } kind
                    && cues.FindIndex(cue => cue.Kind == kind && !cue.Stop) is var at and >= 0:
                    _reloads[started.PlayerId] = cues[at];
                    break;
                case ReloadFinished finished:
                    _reloads.Remove(finished.PlayerId);
                    break;
                case ReloadCancelled cancelled:
                    StopReload(cancelled.PlayerId, cues);
                    break;
                case PlayerDied died:
                    StopReload(died.PlayerId, cues);
                    break;
            }
        }
    }

    private void StopReload(int playerId, List<SoundCue> cues)
    {
        if (_reloads.Remove(playerId, out var reload))
        {
            cues.Add(reload with { Volume = 0f, Stop = true });
        }
    }

    /// <summary>Plans the charge sound of <paramref name="started"/> (none for a weapon without one or out of earshot).</summary>
    private void PlanCharge(MeleeChargeStarted started, SoundMix mix)
    {
        if (!SoundBoard.ChargeKinds.TryGetValue(started.Weapon, out var kind) || mix.Volume <= 0f)
        {
            return;
        }

        var mark = _tick + started.TicksToFull;
        _charges[started.PlayerId] = new PendingCharge(kind, mark - SoundBoard.ChargeLeadTicks(kind), mark, mix, null);
    }

    /// <summary>Ends the charge of <paramref name="playerId"/>: stops its sound if it plays and has not reached its mark.</summary>
    private void EndCharge(int playerId, List<SoundCue> cues)
    {
        if (!_charges.Remove(playerId, out var charge))
        {
            return;
        }

        if (charge.File is not null && _tick < charge.MarkTick)
        {
            cues.Add(new SoundCue(charge.Kind, charge.File, 0f, charge.Mix.Pan, Stop: true));
        }
    }

    /// <summary>
    /// A charge sound planned or playing: <paramref name="StartTick"/> when it starts, <paramref name="MarkTick"/> when
    /// its end mark plays (the charge is full), <paramref name="File"/> the file once it has started.
    /// </summary>
    private readonly record struct PendingCharge(SoundKind Kind, long StartTick, long MarkTick, SoundMix Mix, string? File);

    /// <summary>
    /// The sound of <paramref name="pack"/> for <paramref name="kind"/> without an event of Core - the game's own
    /// sounds such as <see cref="SoundKind.MenuClick"/> (issue #291). Empty if the pack has none.
    /// </summary>
    public IReadOnlyList<SoundCue> For(SoundKind kind, SoundPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var files = pack.Variants(kind);
        return files.IsEmpty ? [] : [new SoundCue(kind, files[NextVariant(string.Join('|', files), files.Length)], SoundBoard.VolumeOf(kind))];
    }

    /// <summary>True if <paramref name="kind"/> played less than its <see cref="SoundBoard.MinimumGap"/> ago.</summary>
    private bool FledTooSoon(GameEvent gameEvent)
    {
        if (gameEvent is not CrossbowSkeletonTurnedToFlee fled)
        {
            return false;
        }

        if (_fledTick.TryGetValue(fled.SkeletonId, out var last)
            && _tick - last < SimulationClock.SecondsToTicks(SoundBoard.CrossbowSkeletonFleeGap))
        {
            return true;
        }

        _fledTick[fled.SkeletonId] = _tick;   // heard now: the next wait counts from here
        return false;
    }

    private bool TooSoon(SoundKind kind)
    {
        var gap = SoundBoard.MinimumGap(kind);
        return gap > 0f && _lastPlayedTick.TryGetValue(kind, out var last)
            && _tick - last < SimulationClock.SecondsToTicks(gap);
    }

    /// <summary>A random one of the <paramref name="count"/> files of <paramref name="set"/>, never the same as last time (if it has more than one).</summary>
    private int NextVariant(string set, int count)
    {
        int choice;
        if (count == 1)
        {
            choice = 0;
        }
        else if (_lastVariant.TryGetValue(set, out var last))
        {
            // One of the others: draw among count - 1 and skip over the last one.
            choice = _random.Next(count - 1);
            if (choice >= last)
            {
                choice++;
            }
        }
        else
        {
            choice = _random.Next(count);
        }

        _lastVariant[set] = choice;
        return choice;
    }
}
