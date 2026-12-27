using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The crypt warden calls ghouls (issue #1567), filmed by the rules of the game in a sealed combat room: a bare hall that is
/// one room without doors. Only the pause before the first call is shorter, and the warden neither walks nor strikes nor
/// plants its staff, so that the film shows the call alone. The world has run for a moment before the film: the room has
/// sealed and the warden is out, which it only comes far from the player - then it is put before them.
/// </summary>
internal static class CryptWardenSummonScenes
{
    private const int Width = 11;
    private const int Depth = 14;

    // Metres from the player to the warden.
    private const float Near = 5f;

    // Seconds the world runs before the film, and from waking up to the announcement.
    private const float Before = 1.2f;
    private const float Pause = 0.9f;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("crypt-warden-summon", "A crypt warden 5 m away calls three ghouls: it raises its lantern, the circle draws in, they rise far behind it and come on (issue #1567).",
            studio => Watched(studio, 420)),
        new("crypt-warden-summon-stunned", "The same call, broken off by a stun halfway: the circle is gone and nobody rises.",
            studio => Stunned(studio)),
        new("crypt-warden-summon-rising", "Three called ghouls rise, seen from close by: the player is put there in the tick of the call.",
            studio => Rising(studio), FrameEvery: 1),
    ];

    private static PhotoSetup Watched(PhotoStudio studio, int ticks)
    {
        var world = Hall(studio.Balance);
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = _ =>
            {
                Aim(world);
                return PlayerInput.None;
            },
        };
    }

    private static PhotoSetup Stunned(PhotoStudio studio)
    {
        var world = Hall(studio.Balance);
        return new PhotoSetup(world)
        {
            Ticks = 260,
            Input = _ =>
            {
                Aim(world);
                if (world.CryptWardens[0].SummonProgress >= 0.5f)
                {
                    world.ApplyStatus(world.CryptWardens[0], StatusKind.Stun, world.Player);
                }

                return PlayerInput.None;
            },
        };
    }

    private static PhotoSetup Rising(PhotoStudio studio)
    {
        var world = Hall(studio.Balance);
        return new PhotoSetup(world)
        {
            Ticks = 230,
            Input = _ =>
            {
                Aim(world);
                if (world.Events.OfType<CryptWardenSummoned>().Any())
                {
                    var middle = world.Ghouls.Aggregate(Vector3.Zero, (sum, ghoul) => sum + ghoul.Position) / world.Ghouls.Count;
                    world.Player.PlaceAt(middle - new Vector3(0f, 0f, 6f));
                    PhotoStudio.Face(world.Player, middle + new Vector3(0f, 0.4f, 0f));
                }

                return PlayerInput.None;
            },
        };
    }

    // Until somebody has come out the player looks at the warden, then the way it stood.
    private static void Aim(GameWorld world)
    {
        if (world.Ghouls.Count == 0)
        {
            PhotoStudio.Face(world.Player, world.CryptWardens[0].Position + new Vector3(0f, CryptWardenLook.Height * 0.5f, 0f));
        }
    }

    private static GameWorld Hall(Balance studio)
    {
        var text = string.Join('\n', Enumerable.Range(0, Depth).Select(z => new string(
            [.. Enumerable.Range(0, Width).Select(x => x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == 1 ? 'P' : '.')])));
        var level = LevelParser.Parse(text).WithEnemies([], [], null, [(Width / 2, 4)]);
        var floor = (from x in Enumerable.Range(1, Width - 2) from z in Enumerable.Range(1, Depth - 2) select (x, z)).ToList();
        var room = new PlacedRoom(0, RoomKind.Combat, "summon", 0, 0, Width, Depth, 0, floor, [], []);
        var balance = studio with
        {
            CryptWarden = studio.CryptWarden with { SummonInterval = Pause, AttackReach = 0.1f, Speed = 0.01f, RingTriggerRange = 0.1f },
        };
        var world = new GameWorld(level, PhotoStudio.Seed, balance, rooms: [room]) { Surfaces = SurfaceVariants.Plain };
        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Before); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var warden = world.CryptWardens[0];
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, Near));
        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.5f, 0f));
        return world;
    }
}
