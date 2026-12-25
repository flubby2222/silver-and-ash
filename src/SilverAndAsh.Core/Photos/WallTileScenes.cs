using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Test rooms for the wall pieces (issue #1543): the high ones side by side in a room of 6 m and of 8 m, the low ones of a
/// corridor under 3.5 m, each piece also from 2 m and from 9 m. No fixed light: what shows them is the lantern, as in the
/// levels of the game.
/// </summary>
internal static class WallTileScenes
{
    private const float High = 6f;
    private const float Higher = 8f;
    private const float Low = Cell.DefaultCeilingHeight;

    // Cells of floor from the north wall on; 6 give room to stand 9 m off.
    private const int Deep = 6;

    private static readonly float[] Distances = [2f, 9f];

    private static readonly WallTileKind[] HighKinds =
    [
        WallTileKind.FanTower, WallTileKind.TombHigh, WallTileKind.CollapseHigh, WallTileKind.Gargoyle, WallTileKind.BlindWindow,
        WallTileKind.SkullFrieze,
    ];

    private static readonly WallTileKind[] LowKinds = [WallTileKind.FanStack, WallTileKind.TombLow, WallTileKind.CollapseLow];

    public static PhotoScene[] All() =>
    [
        .. HighKinds.SelectMany(kind => Distances.Select(metres => Close(HighKinds, High, kind, metres))),
        .. LowKinds.SelectMany(kind => Distances.Select(metres => Close(LowKinds, Low, kind, metres))),
        Overview("wall-tiles-6m", HighKinds, High, "The high wall pieces side by side on the wall of a room 6 m high (issue #1543)."),
        Overview("wall-tiles-8m", HighKinds, Higher, "The same wall in a room 8 m high: the pieces end below the ceiling (issue #1543)."),
        Overview("wall-tiles-corridor", LowKinds, Low, "The low wall pieces of a corridor 3.5 m high (issue #1543)."),
        new("wall-tiles-level", "A high wall piece as the game sets it, in a room of level 0, seen along its wall (issue #1543).", InTheLevel),
    ];

    // The first high piece of the run with room enough in front of it; the player stands a little to the side.
    private static PhotoSetup InTheLevel(PhotoStudio studio)
    {
        var world = studio.StartRun();
        var level = world.LevelAsBuilt;
        var (tile, place) = world.WallTiles
            .Where(tile => tile.Shape.Top > Low)
            .Select(tile => (Tile: tile, Place: WallTileLook.Place(level, tile)))
            .First(found => Open(level, found.Place.Position + (found.Place.Facing * Away)));
        var feet = place.Position + (place.Facing * Away);
        world.Player.PlaceAt(feet with { Y = level.CellAt(feet).FloorHeight });
        PhotoStudio.Face(world.Player, place.Position + new Vector3(0f, (tile.Shape.Bottom + tile.Shape.Top) / 2f, 0f));
        return new PhotoSetup(world);
    }

    private const float Away = 5f;

    private static bool Open(Level level, Vector3 point) => !level.CellAt(point).IsSolid;

    /// <summary>The name of a kind in a scene's name, e.g. "fan-tower".</summary>
    private static string Slug(WallTileKind kind)
    {
        var text = new StringBuilder();
        foreach (var letter in kind.ToString())
        {
            if (char.IsUpper(letter) && text.Length > 0)
            {
                text.Append('-');
            }

            text.Append(char.ToLowerInvariant(letter));
        }

        return text.ToString();
    }

    private static PhotoScene Close(WallTileKind[] kinds, float ceiling, WallTileKind kind, float metres) => new(
        $"wall-tile-{Slug(kind)}-{metres:0}m",
        $"The wall piece {kind} from {metres:0} m, by the lantern alone (issue #1543).",
        studio =>
        {
            var world = Room(studio, kinds, ceiling);
            var shape = WallTileShape.Of(kind);
            var x = (ColumnOf(Array.IndexOf(kinds, kind)) + 0.5f) * Level.CellSize;
            world.Player.PlaceAt(new Vector3(x, 0f, Level.CellSize + metres));
            PhotoStudio.Face(world.Player, new Vector3(x, (shape.Bottom + shape.Top) / 2f, Level.CellSize));
            return new PhotoSetup(world);
        });

    // From the south-west, along the wall.
    private static PhotoScene Overview(string name, WallTileKind[] kinds, float ceiling, string description) => new(
        name,
        description,
        studio =>
        {
            var world = Room(studio, kinds, ceiling);
            var width = ColumnOf(kinds.Length) * Level.CellSize;
            world.Player.PlaceAt(new Vector3(Level.CellSize * 1.5f, 0f, Level.CellSize + 6f));
            PhotoStudio.Face(world.Player, new Vector3(width * 0.6f, MathF.Min(ceiling * 0.4f, 2.4f), Level.CellSize));
            return new PhotoSetup(world);
        });

    // One plain field on each side of every piece.
    private static int ColumnOf(int index) => 1 + (index * 2);

    internal static GameWorld Room(PhotoStudio studio, WallTileKind[] kinds, float ceiling)
    {
        var width = ColumnOf(kinds.Length) + 1;
        var map = new StringBuilder();
        for (var z = 0; z < Deep + 2; z++)
        {
            for (var x = 0; x < width; x++)
            {
                var wall = x == 0 || z == 0 || x == width - 1 || z == Deep + 1;
                map.Append(wall ? '#' : x == 1 && z == Deep ? 'P' : '.');
            }

            map.Append('\n');
        }

        var parsed = LevelParser.Parse(map.ToString());
        var level = parsed.WithCells(
            from x in Enumerable.Range(0, parsed.Width)
            from z in Enumerable.Range(0, parsed.Depth)
            where !parsed[x, z].IsSolid
            select (x, z, parsed[x, z] with { CeilingHeight = ceiling }));
        return new GameWorld(level, PhotoStudio.Seed, studio.Balance)
        {
            WallTiles = [.. kinds.Select((kind, i) => new WallTile(ColumnOf(i), 1, RoomSide.North, kind))],
        };
    }
}
