using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Level 0, the catacombs (ADR 0005): every run is a freshly generated level from the room templates, with enemies
/// placed by distance and chests in the treasure and secret rooms. A lost run is followed by a new one with a new seed - so a new layout.
/// </summary>
public sealed class LevelZero
{
    /// <summary>Shown briefly when the level is entered.</summary>
    public const string Name = "THE CATACOMBS";

    private readonly IReadOnlyList<RoomTemplate> _templates;

    /// <summary>Level 0 built from <paramref name="templates"/> (needs start, combat and boss rooms).</summary>
    public LevelZero(IReadOnlyList<RoomTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        _templates = templates;
    }

    /// <summary>A new run: level and world both start from <paramref name="seed"/>; the player stands in the start room.</summary>
    public GameWorld NewRun(int seed, Balance balance)
    {
        var generated = Build(seed, balance);
        return new GameWorld(generated.Level, seed, balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well, generated.Teleporters)
        {
            LevelName = Name,
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
    }

    /// <summary>
    /// The level of a run with <paramref name="seed"/>, exactly as <see cref="NewRun"/> uses it: rooms, then the boss
    /// room's columns (issue #597, nothing rolled), then enemies, then chests, then the teleporters of the start room and
    /// the boss door, then Sirius' Relief (which keeps clear of them), then the midway teleporter (issue #979, which keeps
    /// clear of the relief), then the grates of the arena doors (issue #558, nothing rolled), then the props (issue #1443;
    /// enemies, teleporters and Sirius' Relief keep their places free), last the fixed fittings of the rooms that have some
    /// (issue #1585, nothing rolled either), and after those the far teleporter where a level calls for one (issue #1825,
    /// which keeps off everything placed before, so nothing moves for it). The balance report builds its levels with this,
    /// too.
    /// </summary>
    public GeneratedLevel Build(int seed, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        var built = BossRoomColumns.Place(LevelGenerator.Generate(_templates, seed, balance.Layout), balance.Columns);
        var withChests = ChestPlacement.Place(EnemyPlacement.Populate(built, balance.Difficulty), balance.Chests);
        var withWell = WellPlacement.Place(TeleporterPlacement.Place(withChests), balance.Well);
        var grated = GratePlacement.Place(TeleporterPlacement.PlaceMidway(withWell));
        var fitted = RoomFittingsPlacement.Place(PropScatter.Place(grated, balance.Props));
        return TeleporterPlacement.PlaceFar(fitted);
    }

    /// <summary>The run after <paramref name="finished"/>: a new seed taken from its seed, the same balancing values.</summary>
    public GameWorld NextRun(GameWorld finished)
    {
        ArgumentNullException.ThrowIfNull(finished);
        return NewRun(SeedStreams.Next(finished.Seed), finished.Balance);
    }
}
