using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// PROBE (issue #1022, not for main): the clips that compare the hit reactions. Which variant the game shows is chosen with
/// SILVERANDASH_RECOIL; the scenes themselves are the same for all runs.
/// </summary>
internal static class HitReactScenes
{
    private const int Shot = 12;

    public static IEnumerable<MotionScene> Clips() =>
    [
        Ghoul("treffer-ghul-vorn", 0f, melee: false),
        Ghoul("treffer-ghul-seite", 90f, melee: false),
        Ghoul("treffer-ghul-hinten", 180f, melee: false),
        Ghoul("treffer-ghul-keule", 0f, melee: true),
        GhoulSeries("treffer-ghul-serie"),
        GhoulCrawling("treffer-ghul-kriechen"),
        GhoulStunned("treffer-vg-ghul-stun"),
        GhoulAttack("treffer-vg-ghul-angriff"),
        Bat("treffer-fledermaus", melee: false),
        Bat("treffer-fledermaus-keule", melee: true),
        BatSeries("treffer-fledermaus-serie"),
        BatScreech("treffer-vg-fledermaus-kreischen"),
    ];

    // A ghoul that has not noticed the player, shot from `angle` degrees off the way it faces (0: from the front).
    private static MotionScene Ghoul(string name, float angle, bool melee) =>
        new(name, "PROBE #1022: one hit on a lurking ghoul.", studio =>
        {
            var world = GhoulHall(studio, melee ? 1.8f : 3.8f, angle, attacks: false, speed: 0f, sight: 0f);
            if (melee)
            {
                world.Player.EquipMelee(WeaponKind.Club);
            }

            return new PhotoSetup(world)
            {
                Ticks = 60,
                Input = tick => PlayerInput.None with { Shoot = !melee && tick == Shot, Melee = melee && tick == Shot },
            };
        }, FrameEvery: 1);

    // Three hits within 34 ticks: pistol, blade, blade.
    private static MotionScene GhoulSeries(string name) =>
        new(name, "PROBE #1022: three quick hits on a ghoul.", studio =>
        {
            var world = GhoulHall(studio, 1.9f, 0f, attacks: false, speed: 0f, sight: 12f);
            return new PhotoSetup(world)
            {
                Ticks = 80,
                Input = tick => PlayerInput.None with { Shoot = tick == Shot, Melee = tick == Shot + 10 || tick == Shot + 34 },
            };
        }, FrameEvery: 1);

    private static MotionScene GhoulCrawling(string name) =>
        new(name, "PROBE #1022: hits on a crawling ghoul - the gait goes on underneath.", studio =>
        {
            var world = GhoulHall(studio, 9f, 0f, attacks: false, speed: 0.4f, sight: 12f);
            return new PhotoSetup(world)
            {
                Ticks = 100,
                Input = tick => PlayerInput.None with { Shoot = tick == Shot || tick == Shot + 44 },
            };
        }, FrameEvery: 1);

    private static MotionScene GhoulStunned(string name) =>
        new(name, "PROBE #1022: a stunned ghoul, to compare.", studio =>
        {
            var world = GhoulHall(studio, 3.8f, 0f, attacks: false, speed: 0f, sight: 12f);
            for (var tick = 0; tick < 20; tick++)
            {
                world.Tick(PlayerInput.None);
            }

            world.Ghouls[0].Status.Apply(StatusKind.Stun, SimulationClock.SecondsToTicks(studio.Balance.StatusEffects.Stun.Seconds), world.Player.Id);
            return new PhotoSetup(world) { Ticks = 60 };
        }, FrameEvery: 1);

    private static MotionScene GhoulAttack(string name) =>
        new(name, "PROBE #1022: the ghoul winds up and strikes, to compare.", studio =>
        {
            var world = GhoulHall(studio, 1.5f, 0f, attacks: true, speed: 1f, sight: 12f);
            return new PhotoSetup(world) { Ticks = 60 };
        }, FrameEvery: 1);

    private static GameWorld GhoulHall(PhotoStudio studio, float metres, float angle, bool attacks, float speed, float sight)
    {
        var balance = studio.Balance;
        balance = balance with
        {
            Ghoul = balance.Ghoul with
            {
                MaxHealth = 100_000,
                Speed = balance.Ghoul.Speed * speed,
                AttackReach = attacks ? balance.Ghoul.AttackReach : 0f,
                SightRange = sight,
            },
        };
        var cells = Math.Max(4, (int)Math.Ceiling(metres / Level.CellSize) * (int)Level.CellSize);
        var world = studio.Arena('G', cells, 3.5f, balance: balance);
        var ghoul = world.Ghouls[0];
        var way = Vector3.Transform(ghoul.Facing, Matrix4x4.CreateRotationY(angle * MathF.PI / 180f));
        world.Player.PlaceAt((ghoul.Position with { Y = world.Player.Position.Y }) + (way * metres));
        PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, 0.55f, 0f));
        return world;
    }

    private static MotionScene Bat(string name, bool melee) =>
        new(name, "PROBE #1022: one hit on a hovering bat.", studio =>
        {
            var (world, hold) = BatHall(studio, melee ? 1.7f : 4f, melee ? 1.55f : 2f, dives: false);
            if (melee)
            {
                world.Player.EquipMelee(WeaponKind.Club);
            }

            return new PhotoSetup(world)
            {
                Ticks = 60,
                Input = tick =>
                {
                    hold();
                    return PlayerInput.None with { Shoot = !melee && tick == Shot, Melee = melee && tick == Shot };
                },
            };
        }, FrameEvery: 1);

    private static MotionScene BatSeries(string name) =>
        new(name, "PROBE #1022: three quick hits on a bat.", studio =>
        {
            var (world, hold) = BatHall(studio, 1.8f, 1.55f, dives: false);
            return new PhotoSetup(world)
            {
                Ticks = 80,
                Input = tick =>
                {
                    hold();
                    return PlayerInput.None with { Shoot = tick == Shot, Melee = tick == Shot + 10 || tick == Shot + 34 };
                },
            };
        }, FrameEvery: 1);

    private static MotionScene BatScreech(string name) =>
        new(name, "PROBE #1022: the screech before a dive, to compare.", studio =>
        {
            var (world, hold) = BatHall(studio, 4f, 2f, dives: true);
            for (var tick = 0; tick < 600 && world.Bats[0].State != BatState.Screeching; tick++)
            {
                hold();
                world.Tick(PlayerInput.None);
            }

            return new PhotoSetup(world)
            {
                Ticks = 40,
                Input = _ =>
                {
                    hold();
                    return PlayerInput.None;
                },
            };
        }, FrameEvery: 1);

    // A bat held at `height` above the floor, `metres` in front of the player.
    private static (GameWorld World, Action Hold) BatHall(PhotoStudio studio, float metres, float height, bool dives)
    {
        var balance = studio.Balance;
        balance = balance with
        {
            Bat = balance.Bat with { MaxHealth = 100_000, SpitInterval = 1000f, DiveInterval = dives ? 0.5f : 1000f },
        };
        var world = studio.Arena('B', 6, 3.5f, balance: balance);
        var bat = world.Bats[0];
        var at = world.Player.Position;
        var forward = Vector3.Normalize((bat.Position - at) with { Y = 0f });
        var place = new Vector3(at.X, at.Y + height, at.Z) + (forward * metres);
        void Hold() => ((IEnemy)bat).PlaceAt(place);
        Hold();
        PhotoStudio.Face(world.Player, place + new Vector3(0f, 0.2f, 0f));
        return (world, Hold);
    }
}
