using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// PROBE #1538, NOT FOR MAIN: films a movement table of design/proben/animation/skelett-bewegungen-1538/ in a bare hall.
/// SILVER_BEW names the table (.bew, drawn by the game), SILVER_BEW_KAM the camera path (one line per tick:
/// stand x z, look-at x y z).
/// </summary>
public static class BewScenes
{
    public static IReadOnlyList<MotionScene> All { get; } =
    [
        new("bew", "Probe #1538: the crossbow skeleton's movements from a table.", Build, FrameEvery: 1),
    ];

    private static PhotoSetup Build(PhotoStudio studio)
    {
        var path = Environment.GetEnvironmentVariable("SILVER_BEW_KAM");
        var camera = string.IsNullOrEmpty(path)
            ? []
            : File.ReadAllLines(path)
                .Select(line => line.Split(' ').Select(word => float.Parse(word, CultureInfo.InvariantCulture)).ToArray())
                .ToArray();

        // Same hall as bewegung.py: 9 x 13 cells, the border is wall.
        var rows = Enumerable.Range(0, 13).Select(z => new string(Enumerable.Range(0, 9)
            .Select(x => x == 0 || z == 0 || x == 8 || z == 12 ? '#' : x == 4 && z == 2 ? 'P' : '.').ToArray()));
        var world = studio.ProbeHall(string.Join('\n', rows));

        void Look(int tick)
        {
            if (camera.Length == 0)
            {
                return;
            }

            var line = camera[Math.Min(tick, camera.Length - 1)];
            world.Player.PlaceAt(new Vector3(line[0], 0f, line[1]));
            PhotoStudio.Face(world.Player, new Vector3(line[2], line[3], line[4]));
        }

        Look(0);
        var tick = 0;
        return new PhotoSetup(world)
        {
            Ticks = Math.Max(camera.Length - 1, 1),
            ShowsOnlyTheWorld = true,
            Input = _ =>
            {
                Look(++tick);
                return PlayerInput.None;
            },
        };
    }
}
