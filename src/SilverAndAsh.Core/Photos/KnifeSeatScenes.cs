using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The clips of throwing knives in the enemies (issue #1875): three knives one after the other - into the middle of the body,
/// into its edge and just past it, as a bad aim does - at an enemy they do not fell. From beside the enemy, which stays where
/// it is, and out of the player's eyes at some that move as in the game. Four more clips show the deadly hit: a ghoul and a bat
/// with the health of the game.
/// </summary>
internal static class KnifeSeatScenes
{
    private const int Width = 9;
    private const int Row = 2;

    // Health of both, so nobody falls during the clip - but for the enemies of the clips of deadly hits.
    private const int Tough = 1_000_000;

    // Ticks of stillness before the first throw, and after the last one.
    private const int Rest = 20;
    private const int Afterwards = 70;

    // Where the three knives go: to the side of the middle of the body (in its radii) and up (in its heights).
    private static readonly Vector2[] Aims = [new(0f, 0.62f), new(0.95f, 0.5f), new(-1.05f, 0.72f)];

    // The bat is small and its wings are wide: nearer to its middle.
    private static readonly Vector2[] BatAims = [new(0f, 0.5f), new(0.8f, 0.5f), new(-1.1f, 0.6f)];

    // A deadly hit: the ghoul falls to one knife in its weak spot, or to the second of two; the bat to the first.
    private static readonly Vector2[] DeadlyAims = [new(0f, 0.62f), new(0.95f, 0.5f)];
    private static readonly Vector2[] DeadlyWeakSpotAims = [new(0f, 0.62f)];
    private static readonly Vector2[] DeadlyBatAims = [new(0.8f, 0.5f)];

    public static MotionScene[] Clips() =>
    [
        Near("ghoul", "a ghoul"),
        Near("strong-ghoul", "a stronger ghoul"),
        Near("bat", "a bat"),
        Near("skeleton", "a crossbow skeleton"),
        Near("warden", "a crypt warden"),
        Near("gorm", "Gorm"),
        View("ghoul", "a ghoul that runs at the player", 10),
        View("bat", "a flying bat", 6),
        View("warden", "a crypt warden that walks at the player", 8),
        Deadly("ghoul", "a ghoul, which falls to one in its weak spot", 6, DeadlyWeakSpotAims, near: true),
        Deadly("bat", "a bat, which falls to the first", 6, DeadlyBatAims, near: true),
        Deadly("ghoul", "a ghoul, which falls to the second", 12, DeadlyAims, near: false),
        Deadly("bat", "a bat, which falls to the first", 6, DeadlyBatAims, near: false),
    ];

    private static MotionScene Near(string enemy, string words) =>
        new($"knives-in-{enemy}-near", $"Three throwing knives one after the other in {words}, seen from beside it: they sit in the figure and go with it (issue #1875).",
            studio => Thrown(World(studio, enemy, 6, moves: false), near: true),
            FrameEvery: 1);

    private static MotionScene View(string enemy, string words, int metres) =>
        new($"knives-in-{enemy}-view", $"Three throwing knives one after the other at {words}, out of the player's eyes: they fly into the figure and sit in it (issue #1875).",
            studio => Thrown(World(studio, enemy, metres, moves: true), near: false),
            FrameEvery: 1);

    private static MotionScene Deadly(string enemy, string words, int metres, Vector2[] aims, bool near) =>
        new($"knives-in-{enemy}-deadly-{(near ? "near" : "view")}", $"Throwing knives at {words}, seen {(near ? "from beside it" : "out of the player's eyes")}: the trail of the deadly one goes straight on into the figure (issue #1875).",
            studio => Thrown(World(studio, enemy, metres, moves: !near, mortal: true), near, aims),
            FrameEvery: 1);

    private static PhotoSetup Thrown(GameWorld world, bool near, Vector2[]? only = null)
    {
        var aims = only ?? (world.Bats.Count > 0 ? BatAims : Aims);
        var every = SimulationClock.SecondsToTicks(world.Balance.ThrowingKnives.Cooldown) + 2;
        var target = world.Targets.Single();
        var body = target.Body;
        var middle = body.Position + new Vector3(0f, body.Height * 0.6f, 0f);
        var away = 1.1f + (body.Height * 0.55f);
        var (last, thrown) = (body.Position, 0);
        return new PhotoSetup(world)
        {
            Ticks = Rest + ((aims.Length - 1) * every) + Afterwards,
            Input = tick =>
            {
                // The view stays on the enemy, and before a throw on the place the knife is to go to, where that will be then.
                var (now, moved) = (target.Body, target.Body.Position - last);
                last = now.Position;
                var aim = aims[Math.Min(thrown, aims.Length - 1)];
                var towards = Vector3.Normalize((now.Position - world.Player.Position) with { Y = 0f });
                var flight = Vector3.Distance(now.Position, world.Player.Position) / (world.Balance.KnifeFlight.Speed * SimulationClock.SecondsPerTick);
                PhotoStudio.Face(
                    world.Player,
                    now.Position + (moved * flight) + new Vector3(0f, now.Height * aim.Y, 0f) + (new Vector3(-towards.Z, 0f, towards.X) * aim.X * now.Radius));
                var throws = tick >= Rest && (tick - Rest) % every == 0 && thrown < aims.Length;
                thrown += throws ? 1 : 0;
                return PlayerInput.None with { Shoot = throws };
            },
            Onlooker = near ? (middle + new Vector3(away * 0.75f, 0.25f, -away * 0.75f), middle) : null,
        };
    }

    // The bare hall, the enemy `metres` in front of the player: it strikes and shoots as ever, but only one that `moves` leaves
    // its place, and a ghoul or bat that is `mortal` has the health of the game.
    private static GameWorld World(PhotoStudio studio, string enemy, int metres, bool moves, bool mortal = false)
    {
        var own = enemy == "strong-ghoul" ? studio.WithStrongGhouls() : studio.Balance;
        var pace = moves ? 1f : 0.001f;
        own = own with
        {
            Player = own.Player with { MaxHealth = Tough },
            Ghoul = own.Ghoul with { MaxHealth = mortal ? own.Ghoul.MaxHealth : Tough, Speed = own.Ghoul.Speed * pace },
            GhoulLeap = own.GhoulLeap with { MinDistance = 1000f, MaxDistance = 1000f },
            Bat = own.Bat with { MaxHealth = mortal ? own.Bat.MaxHealth : Tough, FlySpeed = own.Bat.FlySpeed * pace, CircleSpeed = own.Bat.CircleSpeed * pace },
            CrossbowSkeleton = own.CrossbowSkeleton with { MaxHealth = Tough, WalkSpeed = own.CrossbowSkeleton.WalkSpeed * pace },
            CryptWarden = own.CryptWarden with { MaxHealth = Tough, Speed = own.CryptWarden.Speed * pace },
            Gorm = own.Gorm with { MaxHealth = Tough, Speed = own.Gorm.Speed * pace },
        };

        var there = (X: Width / 2, Z: Row + (metres / (int)Level.CellSize));
        char? symbol = enemy switch { "ghoul" or "strong-ghoul" => 'G', "bat" => 'B', "gorm" => 'T', _ => null };
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, there.Z + 6).Select(z => string.Concat(Enumerable.Range(0, Width).Select(
            x => (x, z) == (Width / 2, Row) ? 'P' : (x, z) == there && symbol is { } figure ? figure : '.')))));
        level = enemy switch
        {
            "skeleton" => level.WithEnemies([], [], skeletonCells: [there]),
            "warden" => level.WithEnemies([], [], wardenCells: [there]),
            _ => level,
        };
        var world = new GameWorld(level, 1, own) { Surfaces = SurfaceVariants.Plain };
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        return world;
    }
}
