using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Photos;

/// <summary>Probe #1581, only for films, never on main: the room "pillars" as the game builds it, one strong ghoul, a player who stands or gets out of the way.</summary>
public static class GhoulLeapFilm
{
    public const float StartsAt = 6.2f;

    // Here the ghoul puts down the hand the new version begins with (measured with LEAP_LOG and anschluss.py takt).
    public const float StartsInStep = 6.42f;
    public const float CrawlsBefore = 10.4f - StartsInStep;
    private static readonly Vector3 PlayerAt = new(19f, 0f, 14f);

    /// <summary>How a player gets out of the way: not at all, jump and dash, the dodge on the ground, or just walking.</summary>
    public enum Way
    {
        Stands,
        Dash,
        Dodge,
        Walk,
    }

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("leap-a-hit", "x", studio => Scene(studio, 'A', Way.Stands, 0), FrameEvery: 1),
        new("leap-a-miss", "x", studio => Scene(studio, 'A', Way.Dash, 10), FrameEvery: 1),
        new("leap-n-hit", "x", studio => Scene(studio, 'N', Way.Stands, 0, StartsInStep), FrameEvery: 1),
        new("leap-n-miss", "x", studio => Scene(studio, 'N', Way.Dash, 10, StartsInStep), FrameEvery: 1),
        new("leap-d-hit", "x", studio => Scene(studio, 'D', Way.Stands, 0, StartsInStep), FrameEvery: 1),
        new("leap-d-miss", "x", studio => Scene(studio, 'D', Way.Dash, 10, StartsInStep), FrameEvery: 1),
        // Round 4, version B ("Y"): the same step of the crawl whatever the distance.
        new("leap-y-hit", "x", studio => Scene(studio, 'Y', Way.Stands, 0, StartsInStep), FrameEvery: 1),
        new("leap-y-hit4", "x", studio => Scene(studio, 'Y', Way.Stands, 0, 4f, 4f + CrawlsBefore), FrameEvery: 1),
        new("leap-y-hit7", "x", studio => Scene(studio, 'Y', Way.Stands, 0, 7f, 7f + CrawlsBefore), FrameEvery: 1),
        new("leap-y-miss", "x", studio => Scene(studio, 'Y', Way.Dash, 10, StartsInStep), FrameEvery: 1),
        new("leap-b-hit", "x", studio => Scene(studio, 'B', Way.Stands, 0), FrameEvery: 1),
        new("leap-b-miss", "x", studio => Scene(studio, 'B', Way.Dash, 20), FrameEvery: 1),
    ];

    /// <summary><paramref name="after"/>: ticks from take-off until the player begins to get out of the way.</summary>
    public static PhotoSetup Scene(PhotoStudio studio, char version, Way way, int after, float startsAt = StartsAt, float from = 10.4f)
    {
        ArgumentNullException.ThrowIfNull(studio);
        var world = studio.Preview("combat/pillars.txt");
        world.Player.PlaceAt(PlayerAt);
        var ghoul = new Ghoul(900, PlayerAt - new Vector3(from, 0f, 0f), Vector3.UnitX, studio.WithStrongGhouls(), isVariant: true)
        {
            Leap = new GhoulLeapProbe(version, startsAt),
        };
        world.AddProbeGhoul(ghoul);
        PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, 0.7f, 0f));
        var leap = ghoul.Leap;
        var late = 0;      // round 5: a second more of round 4, for the comparison
        return new PhotoSetup(world)
        {
            Ticks = 260,
            ShowsOnlyTheWorld = Environment.GetEnvironmentVariable("LEAP_SIDE") is "1" or "2",
            Input = _ => Follow(world, ghoul, GetOut(way, leap.Tick - GhoulLeapProbe.AnnounceTicks - after)),
            StopWhen = _ => leap.Tick >= leap.LandsAt + (leap.Hit == true ? 42 : 84) && (version != 'Y' || ++late > 60),
        };
    }

    internal static PlayerInput GetOut(Way way, int tick)
    {
        if (tick < 0 || way == Way.Stands)
        {
            return PlayerInput.None;
        }

        var side = PlayerInput.None with { Move = -Vector2.UnitX };
        return way switch
        {
            Way.Walk => side,
            Way.Dodge => tick < 24 ? side with { Dash = tick == 0 } : PlayerInput.None,
            _ => tick < 11 ? side with { Jump = tick == 0, Dash = tick == 2 } : PlayerInput.None,
        };
    }

    // The eyes follow the ghoul like a hand on a mouse: 5 degrees a tick at most.
    internal static PlayerInput Follow(GameWorld world, Ghoul ghoul, PlayerInput input)
    {
        var player = world.Player;
        var to = ghoul.Position + new Vector3(0f, 0.75f, 0f) - player.EyePosition;
        var turn = MathF.IEEERemainder(player.View.YawRadians - MathF.Atan2(to.X, to.Z), MathF.Tau);
        var nod = player.View.PitchRadians - MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        const float Most = 5f * MathF.PI / 180f;
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(Math.Clamp(turn * 0.35f, -Most, Most), Math.Clamp(nod * 0.35f, -Most, Most)) / ControlSettings.MouseSensitivity,
        });

        // Out of the way always means the same way in the room (+z), wherever the eyes are by now.
        return input.Move == Vector2.Zero ? input : input with { Move = Aside(player) };
    }

    private static Vector2 Aside(Player player)
    {
        var forward = player.View.FlatForward;
        var right = new Vector3(-forward.Z, 0f, forward.X);
        return new Vector2(Vector3.Dot(Vector3.UnitZ, right), Vector3.Dot(Vector3.UnitZ, forward));
    }
}
