using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The candle stands that burn (issue #1446): in the T-crossing as the game builds it, at both sides of a wall, and twelve
/// of them in one room (more than can shine into one cell).
/// </summary>
internal static class CandleScenes
{
    private const string Crossing = "combat/t-crossing.txt";

    private const float FlameHeight = 0.9f;

    // The walk past the stand: straight on at a third of the speed, the head turning right to the stand on the way.
    private const float Stroll = 0.33f;
    private const int WalkStart = 12;
    private const int WalkEnd = 194;
    private const int TurnStart = 108;
    private const int TurnEnd = 180;
    private const float Turned = 40f * MathF.PI / 180f;

    // Two rooms with a wall between them and no way through.
    private static readonly string[] TwoRooms =
    [
        "#########",
        "#...#...#",
        "#...#...#",
        "#...#...#",
        "#..P#...#",
        "#...#...#",
        "#########",
    ];

    public static PhotoScene[] Photos() =>
    [
        new("candles-3m", "The candle stand of the T-crossing from 3 m (issue #1446).", studio => new PhotoSetup(Before(studio, 3f))),
        new("candles-1m", "The candle stand of the T-crossing from 1.2 m, the weapon in hand beside the flames (issue #1446).",
            studio => new PhotoSetup(Before(studio, 1.2f))),
        new("candles-wall-lit", "A candle stand right at a wall, seen from its side (issue #1446).",
            studio => new PhotoSetup(AtTheWall(studio, stands: true, fromStandSide: true))),
        new("candles-wall-dark", "The other side of that wall: no light comes through (issue #1446).",
            studio => new PhotoSetup(AtTheWall(studio, stands: true, fromStandSide: false))),
        new("candles-wall-empty", "The same without the stand, to compare the dark side with (issue #1446).",
            studio => new PhotoSetup(AtTheWall(studio, stands: false, fromStandSide: false))),
        new("candles-crowd", "Twelve candle stands in one room (issue #1446).", studio => new PhotoSetup(Crowd(studio))),
    ];

    public static MotionScene[] Clips() =>
    [
        new("candles-walk", "Walking past the candle stand of the T-crossing, looking at it on the way (issue #1446).", PassingTheStand),
        new("candles-strike", "Two blows of the blade at the candle stand: iron does not break, it burns on (issue #1446).",
            studio => new PhotoSetup(Before(studio, 1.3f))
            {
                Ticks = 140,
                Input = tick => PlayerInput.None with { Melee = tick == 12 || tick == 72 },
            }),
        new("candles-crowd-walk", "Walking among twelve candle stands: no light jumps (issue #1446).",
            studio => new PhotoSetup(Crowd(studio))
            {
                Ticks = 170,
                Input = tick => PlayerInput.None with { Move = tick >= 12 && tick < 140 ? Vector2.UnitY : Vector2.Zero },
            }),
    ];

    // Up the arm of the crossing past the stand on the right, without changing the way walked while looking at it.
    private static PhotoSetup PassingTheStand(PhotoStudio studio)
    {
        var world = Passing(studio);
        var turnedBefore = 0f;
        return new PhotoSetup(world)
        {
            Ticks = 210,
            Input = tick =>
            {
                var turned = Turned * Math.Clamp((tick - TurnStart) / (float)(TurnEnd - TurnStart), 0f, 1f);
                var mousePixels = (turned - turnedBefore) / ControlSettings.MouseSensitivity;
                turnedBefore = turned;
                world.Player.Look(PlayerInput.None with { Look = new Vector2(mousePixels, 0f) });

                // Strafing to the left by as much as the view is turned to the right.
                var move = tick >= WalkStart && tick < WalkEnd
                    ? new Vector2(-MathF.Sin(turned), MathF.Cos(turned)) * Stroll
                    : Vector2.Zero;
                return PlayerInput.None with { Move = move };
            },
        };
    }

    // South of the stand of the crossing, which has a wall to its north.
    private static GameWorld Before(PhotoStudio studio, float metres)
    {
        var world = studio.Preview(Crossing);
        var stand = StandOf(world);
        var floor = stand.Foot;
        world.Player.PlaceAt(new Vector3(stand.Centre.X, floor, stand.Centre.Y + metres));
        PhotoStudio.Face(world.Player, new Vector3(stand.Centre.X, floor + FlameHeight, stand.Centre.Y));
        return world;
    }

    // South of the stand and beside it, looking up the arm.
    private static GameWorld Passing(PhotoStudio studio)
    {
        var world = studio.Preview(Crossing);
        var stand = StandOf(world);
        var floor = stand.Foot;
        var start = new Vector3(stand.Centre.X - 1.8f, floor, stand.Centre.Y + 7.5f);
        world.Player.PlaceAt(start);
        PhotoStudio.Face(world.Player, start with { Y = floor + 1f, Z = start.Z - 10f });
        return world;
    }

    // The crossing has several stands (issue #1815): the scenes look at the eastern one of those at its north wall.
    private static Prop StandOf(GameWorld world) => world.Level.Props
        .Where(prop => prop.Kind == PropLibrary.CandleStand)
        .OrderBy(prop => prop.Centre.Y)
        .ThenByDescending(prop => prop.Centre.X)
        .First();

    private static GameWorld AtTheWall(PhotoStudio studio, bool stands, bool fromStandSide)
    {
        // The wall is the cell column x = 4, from 8 to 10 m; the stand stands on its west side.
        var stand = new Prop(PropLibrary.CandleStand, 7.74f, 7f);
        var level = LevelParser.Parse(string.Join('\n', TwoRooms));
        var world = new GameWorld(stands ? level.WithProps([stand]) : level, PhotoStudio.Seed, studio.Balance);
        world.Player.PlaceAt(new Vector3(fromStandSide ? 4.2f : 13.8f, 0f, 9f));
        PhotoStudio.Face(world.Player, new Vector3(fromStandSide ? 8f : 10f, FlameHeight, 7f));
        return world;
    }

    // Three rows of four stands ahead of the player.
    private static GameWorld Crowd(PhotoStudio studio)
    {
        var text = new StringBuilder();
        for (var z = 0; z < 14; z++)
        {
            for (var x = 0; x < 9; x++)
            {
                text.Append(x == 0 || z == 0 || x == 8 || z == 13 ? '#' : x == 4 && z == 2 ? 'P' : '.');
            }

            text.Append('\n');
        }

        var stands = Enumerable.Range(0, 12)
            .Select(i => new Prop(PropLibrary.CandleStand, i % 4 is 0 or 1 ? 3f + (i % 4 * 2.6f) : 10f + ((i % 4 - 2) * 2.4f), 9f + (i / 4 * 5f)));
        var world = new GameWorld(LevelParser.Parse(text.ToString()).WithProps(stands), PhotoStudio.Seed, studio.Balance);
        PhotoStudio.Face(world.Player, new Vector3(9f, FlameHeight, 20f));
        return world;
    }
}
