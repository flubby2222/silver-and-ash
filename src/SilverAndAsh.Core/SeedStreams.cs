namespace SilverAndAsh.Core;

/// <summary>
/// One stream of random numbers of a run (issue #484, finding 6 of the architecture review at the end of v0.11). Every
/// part of a run that rolls dice has a stream of its own, so a roll in one part never moves what another part gets.
/// A new part that needs chance gets a new entry here and in <see cref="SeedStreams.Of"/> - never the seed itself and
/// never another part's stream.
/// </summary>
public enum SeedStream
{
    /// <summary>The level generator: which rooms, where, which way they lie (<c>LevelGenerator</c>).</summary>
    Level,

    /// <summary>Which enemies stand in which room, and on which cells (<c>EnemyPlacement</c>).</summary>
    Enemies,

    /// <summary>The chests of the treasure and secret rooms: which cell, which lock, which tier (<c>ChestPlacement</c>).</summary>
    Chests,

    /// <summary>Whether a level gets Sirius' Relief, and where (<c>WellPlacement</c>).</summary>
    WellPlace,

    /// <summary>
    /// The world's own chance while it runs: the bats' and Gorm's moves, the boons a level up offers, the consumables
    /// enemies drop (<c>GameWorld</c>).
    /// </summary>
    World,

    /// <summary>How much silver drops (<c>GameWorld</c>).</summary>
    Silver,

    /// <summary>The spread of shots (<c>GameWorld</c>).</summary>
    Shots,

    /// <summary>What Sirius' Relief gives (<c>GameWorld</c>).</summary>
    WellGifts,

    /// <summary>Which ghouls are the stronger variant (<c>WorldBuilder.Figures</c>).</summary>
    Variants,

    /// <summary>Which equipment is found next (<c>LootPool</c>).</summary>
    Equipment,

    /// <summary>Which chests hold equipment (<c>LootPlan.ChestsWithEquipment</c>).</summary>
    ChestEquipment,

    /// <summary>Which combat rooms drop the keys of the treasure rooms (<c>LootPlan.GuaranteedKeys</c>).</summary>
    Keys,

    /// <summary>Which found weapon carries a status effect (<c>WeaponEffects</c>).</summary>
    WeaponFinds,

    /// <summary>Whether a hit of such a weapon sets its effect (<c>WeaponEffects</c>).</summary>
    WeaponHits,

    /// <summary>Which variant of a sound plays (<c>SoundCues</c>; picture and sound only, no rule of the game).</summary>
    Sound,

    /// <summary>The seed of the run after this one (<c>LevelZero.NextRun</c>, <c>GameWorld.Restarted</c>).</summary>
    NextRun,

    /// <summary>Which chests must give a weapon and which an item (<c>LootPlan.Guarantee</c>).</summary>
    ChestKinds,

    /// <summary>Which iron doors of the treasure rooms have a padlock (<c>LevelGenerator</c>).</summary>
    DoorLocks,

    /// <summary>Which death a ghoul dies (<c>GhoulDeathChoice</c>; picture only, no rule of the game).</summary>
    DeathLooks,

    /// <summary>Which props hold silver, and how much (<c>GameWorld</c>, issue #1443).</summary>
    PropSilver,

    /// <summary>Which places of the small props are taken (<c>PropScatter</c>, issue #1443).</summary>
    PropPlace,

    /// <summary>Which wall pieces stand where (<c>WallTilePlacement</c>; picture only, no rule of the game).</summary>
    WallTiles,

    /// <summary>Whether a charged melee blow staggers the enemy it hits (<c>GameWorld</c>, issue #1086).</summary>
    Stagger,

    /// <summary>Which rooms get a crypt warden when more could than a level may hold (<c>EnemyPlacement</c>, issue #1518).</summary>
    Wardens,

    /// <summary>Where the ghouls a crypt warden calls come out (<c>GameWorld</c>, issue #1567).</summary>
    Summons,

    /// <summary>When a stronger ghoul leaps (<c>WorldBuilder.Figures</c>, issue #1581); every ghoul gets a seed of its own from it.</summary>
    Leaps,

    /// <summary>Which skills an altar offers (<c>GameWorld</c>, issue #513); every player gets a seed of their own from it.</summary>
    Skills,

    /// <summary>Which status effects an altar offers for a skill (<c>GameWorld</c>, issue #514); every player gets a seed of their own from it.</summary>
    SkillEffects,
}

/// <summary>
/// The seeds of the streams of a run (see <see cref="SeedStream"/>), all derived from the run's seed (online co-op rule 3:
/// chance only from the seed in the game's state). The same seed always gives the same streams, and every stream of a
/// seed starts differently. The derivations that were already in the game before issue #484 are kept exactly, so the
/// rooms, the chests and the equipment of a seed stayed the same; <see cref="SeedStream.Enemies"/>,
/// <see cref="SeedStream.World"/> and <see cref="SeedStream.NextRun"/> used the seed itself (the level generator's
/// numbers) until then and got streams of their own.
/// </summary>
public static class SeedStreams
{
    /// <summary>The seed of <paramref name="stream"/> in the run with <paramref name="seed"/>.</summary>
    public static int Of(SeedStream stream, int seed) => unchecked(stream switch
    {
        SeedStream.Level => seed,
        SeedStream.Enemies => (seed * 5843) ^ 0x0E4E_31E5,
        SeedStream.Chests => (seed * 31) + 0xC4E57,
        SeedStream.WellPlace => (seed * 53) + 0x3E11,
        SeedStream.World => (seed * 1913) ^ 0x3077_1D50,
        SeedStream.Silver => (seed * 397) ^ 0x5117E2,
        SeedStream.Shots => (seed * 7919) ^ 0x5407,
        SeedStream.WellGifts => (seed * 2861) ^ 0x51B1_05,
        SeedStream.Variants => (seed * 6469) ^ 0x7A21_E3,
        SeedStream.Equipment => (seed * 6007) ^ 0x7EA5_0194,
        SeedStream.ChestEquipment => (seed * 4513) ^ 0x1007_A5,
        SeedStream.Keys => (seed * 3089) ^ 0x6E75_0A11,
        SeedStream.WeaponFinds => (seed * 4513) ^ 0x3FFEC7,
        SeedStream.WeaponHits => (seed * 8191) ^ 0x2B1E57,
        SeedStream.Sound => seed ^ 0x50554E44,
        SeedStream.NextRun => (seed * 7307) ^ 0x2E87_0B1,
        SeedStream.ChestKinds => (seed * 2377) ^ 0x4B1D_5C3,
        SeedStream.DoorLocks => (seed * 9173) ^ 0x1D0C_4E7,
        SeedStream.DeathLooks => (seed * 7351) ^ 0x0DEA_D126,
        SeedStream.WallTiles => (seed * 5381) ^ 0x71E5_0001,
        SeedStream.Stagger => (seed * 6779) ^ 0x57A6_6E12,
        SeedStream.PropSilver => (seed * 4177) ^ 0x5A1C_0443,
        SeedStream.PropPlace => (seed * 5209) ^ 0x3B0C_1443,
        SeedStream.Wardens => (seed * 4691) ^ 0x3A4D_1518,
        SeedStream.Summons => (seed * 7027) ^ 0x6C0D_1567,
        SeedStream.Leaps => (seed * 5639) ^ 0x1EA9_1581,
        SeedStream.Skills => (seed * 6221) ^ 0x2C1D_0513,
        SeedStream.SkillEffects => (seed * 7561) ^ 0x4E1F_0514,
        _ => throw new ArgumentOutOfRangeException(nameof(stream), stream, "No such seed stream."),
    });

    /// <summary>A fresh generator for <paramref name="stream"/> in the run with <paramref name="seed"/>.</summary>
    public static Random Start(SeedStream stream, int seed) => new(Of(stream, seed));

    /// <summary>The seed of the run after the one with <paramref name="seed"/> (a new layout after a lost run).</summary>
    public static int Next(int seed) => Start(SeedStream.NextRun, seed).Next();
}
