using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The wound on the back of the crypt warden (issue #1802), filmed by the rules of the game in a bare hall. He turns to a player at
/// once while he walks and never while he draws back, calls or recovers; so every clip but the one of his front begins with him in his
/// announcement and the player already behind him. He does not walk, so that the clips always show him from the same place.
/// </summary>
internal static class CryptWardenWoundScenes
{
    private const int Width = 11;
    private const int Depth = 13;

    // Metres from him: where he strikes, and where the player looks on from.
    private const float InFront = 1.9f;
    private const float Far = 8f;
    private const float Near = 2.2f;
    private const float Close = 1.7f;

    // The wound above his feet, and his back below it (metres), as he stands at rest.
    private static readonly Vector3 Back = new(0f, 0.75f, 0f);

    public static IEnumerable<MotionScene> Clips() =>
    [
        new("crypt-warden-wound-far", "A crypt warden draws back, strikes and recovers, seen from behind and 8 m away: the wound on his back glows (issue #1802).",
            studio => Watched(studio.Balance, Far)),
        new("crypt-warden-wound-near", "The same from 2.2 m: the stake, the hollow and the ember that breathes.",
            studio => Watched(studio.Balance, Near)),
        new("crypt-warden-wound-call", "He calls ghouls with both arms up while the player comes nearer behind him, from 8 m to 2 m.",
            Calling),
        new("crypt-warden-wound-hits", "From behind while he strikes and recovers: a pistol shot into his back, one into the wound (critical), a blow of the blade into the wound.",
            Hits),
        new("crypt-warden-wound-front", "From before him: three pistol shots and a blow of the blade glance off his armour with sparks, hardly any damage.",
            Front),
        new("crypt-warden-wound-death", "A shot into the wound kills him from behind: the ember goes out while he falls.",
            Dying),
    ];

    private static PhotoSetup Watched(Balance balance, float metres)
    {
        var world = Hall(balance);
        Behind(world, metres);
        return new PhotoSetup(world)
        {
            // To the end of his recovery: then he turns round.
            Ticks = Turned(balance) - 2,
            Input = _ =>
            {
                AimAt(world, world.CryptWardens[0].WoundMiddle);
                return PlayerInput.None;
            },
        };
    }

    private static PhotoSetup Calling(PhotoStudio studio)
    {
        var world = Hall(studio.Balance, calls: true);
        Behind(world, Far);
        return new PhotoSetup(world)
        {
            Ticks = SimulationClock.SecondsToTicks(studio.Balance.CryptWarden.SummonWindUpTime + studio.Balance.CryptWarden.RecoverTime) - 4,
            Input = tick =>
            {
                var warden = world.CryptWardens[0];
                AimAt(world, warden.WoundMiddle);
                var comes = tick > 40 && Vector3.Distance(world.Player.Position, warden.Position) > Near;
                return PlayerInput.None with { Move = comes ? Vector2.UnitY : Vector2.Zero };
            },
        };
    }

    private static PhotoSetup Hits(PhotoStudio studio)
    {
        var world = Hall(studio.Balance);
        Behind(world, Close);
        return new PhotoSetup(world)
        {
            ShowsDamageNumbers = true,
            Ticks = Turned(studio.Balance) - 2,
            Input = tick =>
            {
                var warden = world.CryptWardens[0];
                AimAt(world, tick < 40 ? warden.Position + Back : warden.WoundMiddle);
                return PlayerInput.None with { Shoot = tick is 20 or 65, Melee = tick == 105 };
            },
        };
    }

    private static PhotoSetup Front(PhotoStudio studio)
    {
        var world = Hall(studio.Balance);
        Before(3f);
        return new PhotoSetup(world)
        {
            ShowsDamageNumbers = true,
            Ticks = Turned(studio.Balance) - 2,
            Input = tick =>
            {
                // Out of the blow of his lantern, and back when it is over.
                Before(tick < 100 ? 3f : Close);
                return PlayerInput.None with { Shoot = tick is 5 or 48 or 91, Melee = tick == 118 };
            },
        };

        void Before(float metres)
        {
            var warden = world.CryptWardens[0];
            world.Player.PlaceAt(warden.Position + (metres * warden.Facing));
            AimAt(world, warden.Position + new Vector3(0f, 1.35f, 0f));
        }
    }

    private static PhotoSetup Dying(PhotoStudio studio)
    {
        var world = Hall(studio.Balance with { CryptWarden = studio.Balance.CryptWarden with { MaxHealth = 1 } });
        Behind(world, 2.8f);
        return new PhotoSetup(world)
        {
            Ticks = 200,
            Input = tick =>
            {
                var warden = world.CryptWardens[0];
                if (!warden.IsDead)
                {
                    AimAt(world, warden.WoundMiddle);
                }
                else if (tick == 60)
                {
                    AimAt(world, warden.Position + new Vector3(0f, 0.9f, 0f));
                }

                return PlayerInput.None with { Shoot = tick == 30 };
            },
        };
    }

    // The ticks from the start of his blow until he turns to the player again.
    private static int Turned(Balance balance) => SimulationClock.SecondsToTicks(balance.CryptWarden.WindUpTime + balance.CryptWarden.RecoverTime);

    private static void Behind(GameWorld world, float metres)
    {
        var warden = world.CryptWardens[0];
        world.Player.PlaceAt(warden.Position - (metres * warden.Facing));
        AimAt(world, warden.WoundMiddle);
    }

    private static void AimAt(GameWorld world, Vector3 point) => PhotoStudio.Face(world.Player, point);

    // A hall in which he has just begun to draw back - or to call - with the player before him.
    private static GameWorld Hall(Balance studio, bool calls = false)
    {
        var text = string.Join('\n', Enumerable.Range(0, Depth).Select(z => new string(
            [.. Enumerable.Range(0, Width).Select(x => x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == 6 ? 'P' : '.')])));
        var level = LevelParser.Parse(text).WithEnemies([], [], null, [(Width / 2, 9)]);
        var floor = (from x in Enumerable.Range(1, Width - 2) from z in Enumerable.Range(1, Depth - 2) select (x, z)).ToList();
        PlacedRoom[] rooms = calls ? [new(0, RoomKind.Combat, "wound", 0, 0, Width, Depth, 0, floor, [], [])] : [];
        var balance = studio with
        {
            CryptWarden = studio.CryptWarden with { Speed = 0.01f, RingTriggerRange = 0.1f, SummonInterval = calls ? 0.9f : 1000f, AttackReach = calls ? 0.1f : studio.CryptWarden.AttackReach },
        };
        var world = new GameWorld(level, PhotoStudio.Seed, balance, rooms: rooms) { Surfaces = SurfaceVariants.Plain };
        var warden = world.CryptWardens[0];
        var announces = calls ? CryptWardenState.WindingUpSummon : CryptWardenState.WindingUp;
        for (var tick = 0; tick < 300 && warden.State != announces; tick++)
        {
            // Out of the floor he comes far from the player; then he is put before him.
            if (warden.IsHittable)
            {
                warden.PlaceAt(world.Player.Position + new Vector3(0f, 0f, InFront));
            }

            world.Tick(PlayerInput.None);
        }

        return world;
    }
}
