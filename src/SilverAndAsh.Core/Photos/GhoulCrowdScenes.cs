using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Ghouls round a player: how they pass the time until each may strike (issue #1403), and from which sides they come at one
/// (issue #1816). They come on and strike by the rules; only the player has more health, so that the scene lasts.
/// </summary>
internal static class GhoulCrowdScenes
{
    private const int Ticks = 18 * SimulationClock.TicksPerSecond;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("ghouls-wait-open", "Five ghouls strike one after the other in the open; who waits goes round the player.",
            studio => Crowd(studio, seed: 1, Open(), [(8, 10), (10, 10), (6, 10), (10, 8), (6, 8)], look: new Vector2(0f, 1f))),
        new("ghouls-wait-corner", "Four ghouls round a player in a corner: without room who waits stands instead of swinging to and fro.",
            studio => Crowd(studio, seed: 3, Corner(), [(3, 1), (1, 3), (3, 3), (5, 2)], look: new Vector2(1f, 1f))),
        new("ghouls-surround-walk", "Five ghouls come one behind the other at a player who backs away from them: they part to both sides (issue #1816).",
            studio => Row(studio, fromAbove: false)),
        new("ghouls-surround-above", "The same row at a player who stands, seen from behind and above: they close in from all sides (issue #1816).",
            studio => Row(studio, fromAbove: true)),
    ];

    // A lit hall of 17 x 27 cells, five ghouls in a row before the player, who looks at them.
    private static PhotoSetup Row(PhotoStudio studio, bool fromAbove)
    {
        const int Wide = 17;
        const int Long = 27;
        const int Player = 15;
        var balance = studio.Balance with { Player = studio.Balance.Player with { MaxHealth = 2000 } };
        var map = string.Join('\n', Enumerable.Range(0, Long).Select(z => string.Concat(Enumerable.Range(0, Wide).Select(
            x => x is 0 or Wide - 1 || z is 0 or Long - 1 ? '#' : (x, z) == (Wide / 2, Player) ? 'P' : '.'))));
        var level = LevelParser.Parse(map).WithEnemies([.. Enumerable.Range(0, 5).Select(i => (Wide / 2, Player + 4 + i))], []).WithLights(
        [
            .. from z in Enumerable.Range(1, Long - 2).Where(z => z % 3 == 1)
               from x in new[] { 3, 6, 10, 13 }
               select new RoomLight(new Vector3((x + 0.5f) * Level.CellSize, 1.05f, (z + 0.5f) * Level.CellSize), RoomLightKind.Candelabrum),
        ]);
        var world = new GameWorld(level, seed: 1, balance);
        var start = world.Player.Position;
        PhotoStudio.Face(world.Player, world.Player.EyePosition + new Vector3(0f, -0.5f, 2.5f));
        return new PhotoSetup(world)
        {
            Ticks = 8 * SimulationClock.TicksPerSecond,
            Input = fromAbove ? null : tick => PlayerInput.None with { Move = tick < 60 ? Vector2.Zero : new Vector2(0f, -0.6f) },
            Onlooker = fromAbove ? (start + new Vector3(0f, 2.8f, -6.5f), start + new Vector3(0f, 0.3f, 0.5f)) : null,
        };
    }

    private static PhotoSetup Crowd(PhotoStudio studio, int seed, string map, (int X, int Z)[] ghouls, Vector2 look)
    {
        var balance = studio.Balance with { Player = studio.Balance.Player with { MaxHealth = 2000 } };
        var world = new GameWorld(LevelParser.Parse(map).WithEnemies(ghouls, []), seed, balance);
        var ahead = Vector2.Normalize(look) * 2.5f;
        PhotoStudio.Face(world.Player, world.Player.EyePosition + new Vector3(ahead.X, -1.1f, ahead.Y));
        return new PhotoSetup(world) { Ticks = Ticks };
    }

    // A closed room of 6 x 5 cells, the player in its corner.
    private static string Corner() =>
        string.Join('\n', "########", "#P.....#", "#......#", "#......#", "#......#", "#......#", "########");

    // 17 x 17 cells without walls, the player in the middle.
    private static string Open() =>
        string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
}
