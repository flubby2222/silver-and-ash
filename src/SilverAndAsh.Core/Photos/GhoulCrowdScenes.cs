using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Ghouls round a player who stands still (issue #1403): how they pass the time until each may strike. They come on and
/// strike by the rules; only the player has more health, so that the scene lasts.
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
    ];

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
