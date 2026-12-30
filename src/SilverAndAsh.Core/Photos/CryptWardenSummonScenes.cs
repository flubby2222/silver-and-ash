using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The crypt warden calls ghouls (issue #1567), filmed by the rules of the game in a sealed combat room: a bare hall that is
/// one room without doors. Only the pause before the first call is shorter, and except in the fight the warden neither walks
/// nor strikes nor plants its staff, so that the film shows the call alone. The world has run for a moment before the film: the room has
/// sealed and the warden is out, which it only comes far from the player - then it is put before them.
/// </summary>
internal static class CryptWardenSummonScenes
{
    private const int Width = 11;
    private const int Depth = 14;

    // Metres from the player to the warden.
    private const float Near = 5f;
    private const float Close = 2.2f;

    // Metres: the player strikes this near, and a ghoul that draws back does not reach him from here. Ticks between two presses.
    private const float StrikeFrom = 2.2f;
    private const float SafeFrom = 2.8f;
    private const int PressEvery = 6;

    // Seconds the world runs before the film, and from waking up to the announcement.
    private const float Before = 1.2f;
    private const float Pause = 0.9f;

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("crypt-warden-summon", "A crypt warden 5 m away calls three ghouls: it throws both arms up, the circle draws in, they rise in a ring round it and come on (issue #1567).",
            studio => Watched(studio, 320)),
        new("crypt-warden-summon-stunned", "The same call, broken off by a stun halfway: the circle is gone and nobody rises.",
            studio => Stunned(studio)),
        new("crypt-warden-summon-rising", "The same call with the player in the ring himself, 2.2 m before the warden: they rise round both and wait a moment before their first blow.",
            Rising),
        new("crypt-warden-summon-fight", "The call in a fight: the warden comes on, calls, swells its ring and calls again as in the game, the player goes at the ghouls with the blade.",
            Fight),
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
        var world = Hall(studio.Balance, Close);
        return new PhotoSetup(world)
        {
            Ticks = 330,
            Input = _ =>
            {
                Aim(world);
                return PlayerInput.None;
            },
        };
    }

    // The warden as in the game: it comes on, strikes and swells its ring; only its first call comes sooner. The player waits
    // for the call, then fights the ghouls with the blade: out of reach of whoever draws back, at the nearest in between.
    private static PhotoSetup Fight(PhotoStudio studio)
    {
        var world = Hall(studio.Balance, Near, still: false, playerCell: 6);
        return new PhotoSetup(world)
        {
            Ticks = 720,
            Input = _ =>
            {
                Aim(world);
                var foes = world.Ghouls.Where(ghoul => ghoul.IsHittable).ToList();
                if (foes.Count == 0)
                {
                    return PlayerInput.None;
                }

                float Away(Ghoul ghoul) => Vector3.Distance(ghoul.Position, world.Player.Position);
                var next = foes.MinBy(Away)!;
                PhotoStudio.Face(world.Player, next.Position + new Vector3(0f, 0.6f, 0f));
                var inDanger = foes.Any(ghoul => ghoul.State == GhoulState.WindingUp && Away(ghoul) < SafeFrom)
                    || foes.Count(ghoul => Away(ghoul) < SafeFrom) > 1;
                var way = inDanger ? new Vector2(0.4f, -1f) : Away(next) > StrikeFrom ? Vector2.UnitY : Vector2.Zero;
                return PlayerInput.None with { Melee = Away(next) < StrikeFrom && world.Ticks % PressEvery == 0, Move = way };
            },
        };
    }

    // Until somebody is out the player looks at the warden, then the way it stood.
    private static void Aim(GameWorld world)
    {
        if (!world.Ghouls.Any(ghoul => ghoul.IsHittable))
        {
            PhotoStudio.Face(world.Player, world.CryptWardens[0].Position + new Vector3(0f, CryptWardenLook.Height * 0.5f, 0f));
        }
    }

    private static GameWorld Hall(Balance studio, float distance = Near, bool still = true, int playerCell = 1)
    {
        var text = string.Join('\n', Enumerable.Range(0, Depth).Select(z => new string(
            [.. Enumerable.Range(0, Width).Select(x => x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == playerCell ? 'P' : '.')])));
        var level = LevelParser.Parse(text).WithEnemies([], [], null, [(Width / 2, 4)]);
        var floor = (from x in Enumerable.Range(1, Width - 2) from z in Enumerable.Range(1, Depth - 2) select (x, z)).ToList();
        var room = new PlacedRoom(0, RoomKind.Combat, "summon", 0, 0, Width, Depth, 0, floor, [], []);
        var balance = studio with
        {
            CryptWarden = still
                ? studio.CryptWarden with { SummonInterval = Pause, AttackReach = 0.1f, Speed = 0.01f, RingTriggerRange = 0.1f }
                : studio.CryptWarden with { SummonInterval = Pause },
        };
        var world = new GameWorld(level, PhotoStudio.Seed, balance, rooms: [room]) { Surfaces = SurfaceVariants.Plain };
        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Before); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var warden = world.CryptWardens[0];
        warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, distance));
        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.5f, 0f));
        return world;
    }
}
