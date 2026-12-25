using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Test rooms for the fixed lights (issue #1409), lit before their models are built in (issues #855, #1446, #1542):
/// only the light shows. Lantern, fog and textures are those of the game.
/// </summary>
internal static class RoomLightScenes
{
    private const float Ceiling = 6f;

    // Metres a torch hangs off its wall, and how high; a candle stand's flames.
    private const float OffWall = 0.15f;
    private const float TorchHeight = 2.3f;
    private const float CandleHeight = 1.05f;

    public static PhotoScene[] All() =>
    [
        new("lights-torches", "A room of 10 x 14 m with two pillars and six torches on its walls: warm pools, the pillars' shadows (issue #1409).",
            studio => Look(Torches(studio), new Vector3(7f, 1.2f, 12f))),
        new("lights-candles", "The same room with six candle stands on the floor along its walls instead of torches (issue #1409).",
            studio => Look(Candles(studio), new Vector3(7f, 0.8f, 12f))),
        new("lights-chests", "The chest place: three chests between two candle stands, a torch on the wall behind them (issue #1409).",
            studio => ChestPlace(studio)),
        new("lights-wall-lit", "Two rooms with a wall between them and a torch 30 cm from it in the left one: seen from the lit room (issue #1409).",
            studio => Divided(studio, 1, new Vector3(8f, 1.5f, 11f))),
        new("lights-wall-dark", "The same two rooms seen from the other side of the wall: no light comes through (issue #1409).",
            studio => Divided(studio, 7, new Vector3(10f, 1.5f, 11f))),
        new("lights-crowd", "Sixty torches and fireplaces in one room, eight of them on every spot: the most the picture ever computes (issue #1409).",
            studio => Look(Room(studio, Map(9, 11, 4, []), Crowd()), new Vector3(9f, 1f, 16f))),
    ];

    private static PhotoSetup Look(GameWorld world, Vector3 point)
    {
        PhotoStudio.Face(world.Player, point);
        return new PhotoSetup(world);
    }

    // A hall of width x depth cells inside its outer walls' ring, the player two cells in, looking south.
    private static string Map(int width, int depth, int playerX, IReadOnlyList<(int X, int Z)> walls)
    {
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < width; x++)
            {
                var wall = x == 0 || z == 0 || x == width - 1 || z == depth - 1 || walls.Contains((x, z));
                text.Append(wall ? '#' : x == playerX && z == 1 ? 'P' : '.');
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    private static GameWorld Room(PhotoStudio studio, string map, IReadOnlyList<RoomLight> lights, IReadOnlyList<ChestPlan>? chests = null)
    {
        var parsed = LevelParser.Parse(map);
        var level = parsed
            .WithCells(
                from x in Enumerable.Range(0, parsed.Width)
                from z in Enumerable.Range(0, parsed.Depth)
                where !parsed[x, z].IsSolid
                select (x, z, parsed[x, z] with { CeilingHeight = Ceiling }))
            .WithLights(lights);
        return new GameWorld(level, PhotoStudio.Seed, studio.Balance, chests: chests);
    }

    // 7 x 9 cells: x 2..12 m, z 2..16 m inside, two pillars.
    private static string PillarHall => Map(7, 9, 3, [(2, 5), (4, 5)]);

    private static RoomLight Torch(float x, float z) => new(new Vector3(x, TorchHeight, z), RoomLightKind.Torch);

    private static RoomLight Candle(float x, float z) => new(new Vector3(x, CandleHeight, z), RoomLightKind.Candelabrum);

    private static GameWorld Torches(PhotoStudio studio) => Room(studio, PillarHall,
    [
        Torch(2f + OffWall, 7f), Torch(12f - OffWall, 7f),
        Torch(2f + OffWall, 13f), Torch(12f - OffWall, 13f),
        Torch(4.5f, 16f - OffWall), Torch(9.5f, 16f - OffWall),
    ]);

    private static GameWorld Candles(PhotoStudio studio) => Room(studio, PillarHall,
    [
        Candle(2.6f, 7f), Candle(11.4f, 7f),
        Candle(2.6f, 13f), Candle(11.4f, 13f),
        Candle(4.5f, 15.4f), Candle(9.5f, 15.4f),
    ]);

    private static PhotoSetup ChestPlace(PhotoStudio studio)
    {
        var chests = new[] { 2, 3, 4 }
            .Select(x => new ChestPlan(x, 3, 0, ItemTier.Common, false, RisesWhenCleared: false, ChestFront.MinusZ))
            .ToList();
        var world = Room(
            studio,
            Map(7, 7, 3, [(1, 5), (2, 5), (3, 5), (4, 5), (5, 5)]),
            [Candle(3.2f, 7f), Candle(10.8f, 7f), Torch(7f, 10f - OffWall)],
            chests);
        return Look(world, new Vector3(7f, 0.6f, 7f));
    }

    // Column 4 (x 8..10 m) is a wall from end to end; the torch hangs 30 cm before it on its left side.
    private static PhotoSetup Divided(PhotoStudio studio, int playerColumn, Vector3 lookAt)
    {
        var wall = Enumerable.Range(1, 7).Select(z => (X: 4, Z: z)).ToList();
        return Look(Room(studio, Map(9, 9, playerColumn, wall), [Torch(7.7f, 11f)]), lookAt);
    }

    // Three rows of twenty along the room, the middle one fireplaces (the farthest reach).
    private static RoomLight[] Crowd() =>
    [
        .. Enumerable.Range(0, 60).Select(i => new RoomLight(
            new Vector3(5f + (4f * (i % 3)), 2.5f, 3f + (16f * (i / 3) / 19f)),
            i % 3 == 1 ? RoomLightKind.Fireplace : RoomLightKind.Torch,
            i)),
    ];
}
