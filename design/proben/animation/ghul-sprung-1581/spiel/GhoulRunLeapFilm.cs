using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>Probe #1581, round 5, only for films: two seconds of the game's own run, the leap, two seconds of run after it.</summary>
public static class GhoulRunLeapFilm
{
    // Two seconds of run before the leap begins; west wall at x = 4, east wall at x = 28.
    private const float RunsBefore = 10.1f;
    private const float StartsAtX = 4.7f;

    // So it passes the hunter on a line nearly along the room and stays as far from the camera.
    private const float StartsAside = 1f;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("run-hit55", "x", studio => Scene(studio, "hit55", 5.5f), FrameEvery: 1),
        new("run-miss55", "x", studio => Scene(studio, "miss55", 5.5f), FrameEvery: 1),
        new("run-hit4", "x", studio => Scene(studio, "hit4", 4f), FrameEvery: 1),
        new("run-hit7", "x", studio => Scene(studio, "hit7", 7f), FrameEvery: 1),
        new("run-miss7", "x", studio => Scene(studio, "miss7", 7f), FrameEvery: 1),
    ];

    private static PhotoSetup Scene(PhotoStudio studio, string table, float startsAt)
    {
        var world = studio.Preview("combat/pillars.txt");
        var playerAt = new Vector3(StartsAtX + RunsBefore + startsAt, 0f, 14f);
        world.Player.PlaceAt(playerAt);
        var leap = new GhoulRunLeapProbe(table, startsAt, RunsBefore, startsAt > 6f ? 16 : 26);
        var ghoul = new Ghoul(900, playerAt - new Vector3(startsAt + RunsBefore, 0f, StartsAside), Vector3.UnitX, studio.WithStrongGhouls(), isVariant: true) { Leap = leap };
        world.AddProbeGhoul(ghoul);
        PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, 0.7f, 0f));
        var way = table.StartsWith("miss", StringComparison.Ordinal) ? GhoulLeapFilm.Way.Dash : GhoulLeapFilm.Way.Stands;
        var ticks = 0;
        return new PhotoSetup(world)
        {
            Ticks = 420,
            ShowsOnlyTheWorld = Environment.GetEnvironmentVariable("LEAP_SIDE") is "1" or "2",
            Input = _ => GhoulLeapFilm.Follow(world, ghoul, GhoulLeapFilm.GetOut(way, leap.Tick - GhoulRunLeapProbe.TakesOffAt - 10)),
            StopWhen = _ => (ticks += leap.Tick >= leap.LandsAt ? 1 : 0) > 180,
        };
    }
}
