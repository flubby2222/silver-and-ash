using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The props of paket 1 (issue #1443): each whole and in pieces, all side by side from 10 m and in pairs from 2 m, and the
/// table with the harm of one and two hits. The hits are those of the blade, through the normal rules; the scenes run long
/// enough for every piece to have come to rest.
/// </summary>
internal static class PropScenes
{
    // Longer than the slowest break and the fall of the top crate.
    private const int SettleTicks = 120;

    private const int PlayerRow = 2;

    // Prop symbols of a level file, in the order of the row from the player's left (the larger x) to the right.
    private static readonly string All10m = "btcseupk";

    private static readonly (string Name, string Symbols, string What)[] Pairs =
    [
        ("table-stack", "tc", "the table and the stack of crates"),
        ("barrel-chair", "bs", "the barrel and the chair"),
        ("bucket-urn", "eu", "the bucket and the urn"),
        ("pumpkin-candle", "pk", "the pumpkin and the iron candle stand, which nothing breaks"),
    ];

    public static PhotoScene[] All() =>
    [
        new("props-10m", "Every prop of paket 1, whole, from 10 m (issue #1443).", studio => Row(studio, All10m, 10, hits: 0)),
        new("props-10m-broken", "Every prop of paket 1 in pieces, from 10 m: the candle stand stays whole (issue #1443).",
            studio => Row(studio, All10m, 10, hits: int.MaxValue)),
        .. Pairs.SelectMany(pair => new PhotoScene[]
        {
            new($"props-2m-{pair.Name}", $"From 2 m: {pair.What}, whole (issue #1443).", studio => Row(studio, pair.Symbols, 2, hits: 0)),
            new($"props-2m-{pair.Name}-broken", $"From 2 m: {pair.What}, after the blows (issue #1443).",
                studio => Row(studio, pair.Symbols, 2, hits: int.MaxValue)),
        }),
        new("props-2m-table-hit-1", "The table from 2 m after one blow of the blade: damaged where it was hit (issue #1443).",
            studio => Row(studio, "t", 2, hits: 1)),
        new("props-2m-table-hit-2", "The table from 2 m after two blows of the blade: more damaged, still standing (issue #1443).",
            studio => Row(studio, "t", 2, hits: 2)),
    ];

    // A bare hall with the props side by side `metres` in front of the player, each of them hit `hits` times.
    private static PhotoSetup Row(PhotoStudio studio, string symbols, int metres, int hits)
    {
        var width = symbols.Length + 4;
        var first = 2;
        var propRow = PlayerRow + (metres / (int)Level.CellSize);
        var depth = propRow + 4;
        var player = first + (symbols.Length / 2);
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < width; x++)
            {
                var wall = x == 0 || z == 0 || x == width - 1 || z == depth - 1;
                text.Append(wall ? '#'
                    : x == player && z == PlayerRow ? 'P'
                    : z == propRow && x >= first && x < first + symbols.Length ? symbols[^(x - first + 1)]
                    : '.');
            }

            text.Append('\n');
        }

        var world = new GameWorld(LevelParser.Parse(text.ToString()), PhotoStudio.Seed, studio.Balance) { Surfaces = SurfaceVariants.Plain };

        // Look at the middle of the row, half a metre above the floor.
        var middle = (first + (symbols.Length / 2f)) * Level.CellSize;
        PhotoStudio.Face(world.Player, new Vector3(middle, 0.5f, (propRow + 0.5f) * Level.CellSize));

        // The upper ones first, so that a stack is not left to fall.
        foreach (var piece in world.Props.OrderByDescending(piece => piece.Prop.Foot).ToList())
        {
            world.HitAtOnce(piece, hits, Vector3.UnitZ);
        }

        return new PhotoSetup(world) { Ticks = hits > 0 ? SettleTicks : 1, ShowsOnlyTheWorld = true };
    }
}
