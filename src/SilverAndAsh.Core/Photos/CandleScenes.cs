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

    // The walk past the stand: forward at half speed until WalkEnd, and from TurnStart on turning right to the stand.
    private const float HalfSpeed = 0.5f;
    private const int TurnStart = 60;
    private const int WalkEnd = 108;
    private const float Turned = 0.9f * MathF.PI / 2f / ControlSettings.MouseSensitivity; // in mouse pixels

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
        new("candles-walk", "Walking up the T-crossing to its candle stand and turning to it in passing (issue #1446).",
            studio => new PhotoSetup(Passing(studio))
            {
                Ticks = 150,
                Input = tick => PlayerInput.None with
                {
                    Move = tick >= 12 && tick < WalkEnd ? Vector2.UnitY * HalfSpeed : Vector2.Zero,
                    Look = tick >= TurnStart && tick < WalkEnd
                        ? new Vector2(Turned / (WalkEnd - TurnStart), 0f)
                        : Vector2.Zero,
                },
            }),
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

    // In front of the stand of the crossing, which has a wall to its east.
    private static GameWorld Before(PhotoStudio studio, float metres)
    {
        var world = studio.Preview(Crossing);
        var stand = StandOf(world);
        var floor = stand.Foot;
        world.Player.PlaceAt(new Vector3(stand.Centre.X - metres, floor, stand.Centre.Y));
        PhotoStudio.Face(world.Player, new Vector3(stand.Centre.X, floor + FlameHeight, stand.Centre.Y));
        return world;
    }

    // South of the stand and beside it, looking up the arm past it.
    private static GameWorld Passing(PhotoStudio studio)
    {
        var world = studio.Preview(Crossing);
        var stand = StandOf(world);
        var floor = stand.Foot;
        world.Player.PlaceAt(new Vector3(stand.Centre.X - 2.4f, floor, stand.Centre.Y + 8f));
        PhotoStudio.Face(world.Player, new Vector3(stand.Centre.X - 2f, floor + 1f, stand.Centre.Y - 2f));
        return world;
    }

    private static Prop StandOf(GameWorld world) => world.Level.Props.Single(prop => prop.Kind == PropLibrary.CandleStand);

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
