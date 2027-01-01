using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The props of paket 1 (issue #1443): each whole and in pieces, all side by side from 10 m and in pairs from 2 m, and the
/// table with the harm of one and two hits. The hits are those of the blade, through the normal rules; the scenes run long
/// enough for every piece to have come to rest. Then the pieces of the dungeon cell (issue #1475), each from 2 m and from 9 m,
/// those of Paket 4 (issue #1531), each from 2 m, from 5 m and from 9 m, and those of Paket 5 (issue #1544), from 2 m and
/// from 9 m.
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

    // The pieces of the dungeon cell (issue #1475) and the height at which one looks at them from 2 m.
    private static readonly (string Name, char Symbol, float Aim, string What)[] Dungeon =
    [
        ("chained-wall", 'w', 1.4f, "the wall with the shackles"),
        ("ball-and-chain", 'f', 0.2f, "the ball and its chain"),
        ("straw-bed", 'r', 0.3f, "the straw bed"),
        ("iron-cage", 'i', 1.2f, "the iron cage"),
        ("hanging-chain", 'h', 2.2f, "the chain from the ceiling"),
        ("grille-door", 'g', 1.6f, "the grille door in its passage"),
    ];

    // The pieces of Paket 4 (issue #1531): how often the blade has hit them, and the height at which one looks from 2 m.
    private static readonly (string Name, char Symbol, int Hits, float Aim, string What)[] Paket4 =
    [
        ("pew", 'v', 0, 0.6f, "the pew"),
        ("pew-damaged", 'v', 1, 0.6f, "the pew after one blow"),
        ("pew-broken", 'v', 2, 0.4f, "the pew in pieces"),
        ("grave-cross", 'y', 0, 0.8f, "the cross on its grave"),
        ("rug", 'm', 0, 0.1f, "the old rug"),
    ];

    // What came of Paket 5 after the jug (issue #1544), and the height at which one looks at it from 2 m.
    private static readonly (string Name, char Symbol, float Aim, string What)[] Paket5 =
    [
        ("candle-group", 'l', 0.3f, "the candles on the floor"),
        ("rubble-heap", 'q', 0.5f, "the heap of rubble"),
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
        .. new[] { 2, 9 }.SelectMany(metres => Dungeon.Select(piece => new PhotoScene(
            $"dungeon-{metres}m-{piece.Name}", $"From {metres} m: {piece.What} (issue #1475).", studio => Piece(studio, piece.Symbol, metres, piece.Aim)))),
        .. new[] { 2, 5, 9 }.SelectMany(metres => Paket4.Select(piece => new PhotoScene(
            $"paket4-{metres}m-{piece.Name}", $"From {metres} m: {piece.What} (issue #1531).",
            studio => Piece(studio, piece.Symbol, metres, piece.Aim, piece.Hits)))),
        .. new[] { 2, 9 }.SelectMany(metres => Paket5.Select(piece => new PhotoScene(
            $"paket5-{metres}m-{piece.Name}", $"From {metres} m: {piece.What} (issue #1544).", studio => Piece(studio, piece.Symbol, metres, piece.Aim)))),
    ];

    public static MotionScene[] Clips() =>
    [
        new("dungeon-ball-and-chain-past", "One walks through the iron ball, strikes at the chain from the ceiling and walks through it too (issue #1475).", Past),
        new("dungeon-ball-through-and-shot", "One walks through the iron ball, turns round and shoots at it: the shot ends at the ball (issue #1475).", ThroughTheBall),
        new("dungeon-straw-bed-struck", "Three blows of the blade at the straw bed, which stays whole: for its sound (issue #1475).", StruckBed),
    ];

    // Straight on, first through the ball, then through the chain, with one blow of the blade right before it.
    private static PhotoSetup Past(PhotoStudio studio)
    {
        const int Length = 130;
        const float BallBeforeChain = 6f;
        const int BlowAt = 84;
        string[] rows = ["#######", "#.....#", "#.....#", "#..h..#", "#.....#", "#.....#", "#.....#", "#.....#", "#..P..#", "#######"];
        var level = LevelParser.Parse(string.Join('\n', rows));
        var chain = level.Props.Single(prop => prop.Kind == PropLibrary.HangingChain).Centre;

        // Right in the player's way: the level symbol puts the ball beside the middle of its cell.
        level = level.WithProps([.. level.Props, new Prop(PropLibrary.BallAndChain, chain.X, chain.Y + BallBeforeChain)]);
        var world = new GameWorld(level, PhotoStudio.Seed, studio.Balance) { Surfaces = SurfaceVariants.Plain };
        PhotoStudio.Face(world.Player, new Vector3(chain.X, 0f, chain.Y));
        return new PhotoSetup(world)
        {
            Ticks = Length,
            Input = tick => PlayerInput.None with { Move = Vector2.UnitY, PlainPace = true, Melee = tick == BlowAt },
        };
    }

    // The eyes on the ball up to its near side, straight through and on, a half turn back to it and one shot of the pistol.
    private static PhotoSetup ThroughTheBall(PhotoStudio studio)
    {
        const int WalkFrom = 30;
        const int TurnTicks = 45;
        const int ShotAfterTurn = 25;
        const float LooksUntil = 1f;
        const float WalksOn = 2.4f;
        string[] rows = ["#######", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#..P..#", "#.....#", "#######"];
        var level = LevelParser.Parse(string.Join('\n', rows));
        var ball = level.CellCenter(3, 4);
        level = level.WithProps([new Prop(PropLibrary.BallAndChain, ball.X, ball.Z)]);
        var world = new GameWorld(level, PhotoStudio.Seed, studio.Balance) { Surfaces = SurfaceVariants.Plain };
        var player = world.Player;
        var middle = new Vector3(ball.X, PropLibrary.BallAndChain.Body.Height / 2f, ball.Z);
        PhotoStudio.Face(player, middle);
        var (stoodAt, lookedDown) = (int.MaxValue, 0f);
        return new PhotoSetup(world)
        {
            Ticks = 250,
            Input = tick =>
            {
                var past = ball.Z - player.Position.Z;
                if (past < -LooksUntil)
                {
                    PhotoStudio.Face(player, middle);
                }
                else if (past >= WalksOn && stoodAt == int.MaxValue)
                {
                    (stoodAt, lookedDown) = (tick, player.View.PitchRadians);
                }

                if (tick >= stoodAt && tick <= stoodAt + TurnTicks)
                {
                    TurnBackTo(player, middle, lookedDown, (tick - stoodAt) / (float)TurnTicks);
                }

                return PlayerInput.None with
                {
                    Move = tick >= WalkFrom && tick < stoodAt ? Vector2.UnitY : Vector2.Zero,
                    PlainPace = true,
                    Shoot = stoodAt != int.MaxValue && tick == stoodAt + TurnTicks + ShotAfterTurn,
                };
            },
        };
    }

    // Close before the bed at its wall, three blows with a pause between them.
    private static PhotoSetup StruckBed(PhotoStudio studio)
    {
        const float Before = 1.2f;
        int[] blows = [45, 135, 225];
        string[] rows = ["#######", "#..r..#", "#.....#", "#..P..#", "#.....#", "#######"];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), PhotoStudio.Seed, studio.Balance) { Surfaces = SurfaceVariants.Plain };
        var bed = world.Level.Props.Single();
        world.Player.TeleportTo(new Vector3(bed.Centre.X, 0f, bed.Ground.Max.Y + Before));
        PhotoStudio.Face(world.Player, new Vector3(bed.Centre.X, bed.Top, bed.Centre.Y));
        return new PhotoSetup(world)
        {
            Ticks = 320,
            Input = tick => PlayerInput.None with { Melee = blows.Contains(tick) },
        };
    }

    // Turns from north to `target` in the south, starting and ending softly, and from the pitch `from` to the one at which
    // the eyes are on it.
    private static void TurnBackTo(Player player, Vector3 target, float from, float done)
    {
        var soft = done * done * (3f - (2f * done));
        var to = target - player.EyePosition;
        var yaw = MathF.PI * (1f - soft);
        var pitch = float.Lerp(from, MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()), soft);
        PhotoStudio.Face(player, player.EyePosition
            + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));
    }

    // A bare hall with one piece at its north end - at the wall, before it or in a passage through it -, facing the player
    // `metres` before its front.
    private static PhotoSetup Piece(PhotoStudio studio, char symbol, int metres, float aim, int hits = 0)
    {
        const int Depth = 9;
        const int Middle = 3;
        var atTheWall = PropLibrary.SetFor(symbol)!.Alignment == PropAlignment.Wall;
        var inPassage = PropLibrary.SetFor(symbol)!.Alignment == PropAlignment.Passage;
        var row = atTheWall ? 1 : 2;
        var text = new StringBuilder();
        for (var z = 0; z < Depth; z++)
        {
            for (var x = 0; x <= Middle * 2; x++)
            {
                var wall = x is 0 or Middle * 2 || z is 0 or Depth - 1 || (inPassage && z == row);
                text.Append(x == Middle && z == row ? symbol : x == Middle && z == Depth - 2 ? 'P' : wall ? '#' : '.');
            }

            text.Append('\n');
        }

        var world = new GameWorld(LevelParser.Parse(text.ToString()), PhotoStudio.Seed, studio.Balance) { Surfaces = SurfaceVariants.Plain };
        var middle = world.Level.CellCenter(Middle, row);
        world.Player.TeleportTo(new Vector3(middle.X, 0f, world.Level.Props.Max(prop => prop.Ground.Max.Y) + metres));
        PhotoStudio.Face(world.Player, new Vector3(middle.X, metres > 4 ? 1f : aim, middle.Z));

        // The blows of the blade from where the player stands, through the normal rules.
        foreach (var piece in world.Props.ToList())
        {
            world.HitAtOnce(piece, hits, -Vector3.UnitZ);
        }

        return new PhotoSetup(world) { Ticks = hits > 0 ? SettleTicks : 1, ShowsOnlyTheWorld = true };
    }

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
