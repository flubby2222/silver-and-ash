using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// PROBE (issue #1027, not for main): the clips that compare the trembles of the big enemies. Which variant the game
/// shows is chosen with SILVERANDASH_TREMBLE; the scenes themselves are the same for all runs.
/// </summary>
internal static class TrembleScenes
{
    private const int Rest = 12;

    public static IEnumerable<MotionScene> Clips() =>
    [
        Standing("zittern-ghul-4m", gorm: false, 4f),
        Standing("zittern-ghul-9m", gorm: false, 9f),
        Standing("zittern-gorm-4m", gorm: true, 4f),
        Standing("zittern-gorm-9m", gorm: true, 9f),
        Walking("zittern-ghul-gang", gorm: false, 10f),
        Walking("zittern-gorm-gang", gorm: true, 10f),
        GhoulAnnounced("zittern-ghul-ansage"),
        GormAnnounced("zittern-gorm-ansage"),
        Club("zittern-ghul-keule", gorm: false, 1.9f),
        Club("zittern-gorm-keule", gorm: true, 2.6f),
        Series("zittern-ghul-serie"),
    ];

    // Stands still (no speed, Gorm chooses no attack): a pistol shot (light), then a rifle shot (heavy).
    private static MotionScene Standing(string name, bool gorm, float metres) =>
        new(name, "PROBE #1027: pistol hit, then rifle hit on a standing big enemy.", studio =>
        {
            var world = Build(studio, gorm, metres, speed: false, attacks: false);
            world.Player.Equip(1, WeaponKind.Rifle);
            return new PhotoSetup(world)
            {
                Ticks = Rest + 90,
                Input = tick => PlayerInput.None with
                {
                    Shoot = tick == Rest || tick == Rest + 48,
                    SelectSlot = tick == Rest + 24 ? 1 : null,
                },
            };
        }, FrameEvery: 1);

    // Walks up to the player while being shot: the tremble must not break the gait.
    private static MotionScene Walking(string name, bool gorm, float metres) =>
        new(name, "PROBE #1027: pistol hits on a walking big enemy.", studio =>
        {
            var world = Build(studio, gorm, metres, speed: true, attacks: false);
            world.Player.Equip(1, WeaponKind.Rifle);
            return new PhotoSetup(world)
            {
                Ticks = Rest + 72,
                Input = tick => PlayerInput.None with
                {
                    Shoot = tick == Rest || tick == Rest + 48,
                    SelectSlot = tick == Rest + 24 ? 1 : null,
                },
            };
        }, FrameEvery: 1);

    private static MotionScene GhoulAnnounced(string name) =>
        new(name, "PROBE #1027: hits while the stronger ghoul winds up.", studio =>
        {
            var world = Build(studio, gorm: false, 2f, speed: false, attacks: true);
            var ghoul = world.Ghouls[0];
            world.Player.PlaceAt(At(ghoul.Position, world.Player.Position, 1.4f));
            for (var tick = 0; tick < 600 && ghoul.State != GhoulState.WindingUp; tick++)
            {
                world.Tick(PlayerInput.None);
            }

            Stand(world, ghoul.Position, 3.5f, 0.6f);
            return new PhotoSetup(world)
            {
                Ticks = 60,
                Input = tick => PlayerInput.None with { Shoot = tick == 6 },
            };
        }, FrameEvery: 1);

    private static MotionScene GormAnnounced(string name) =>
        new(name, "PROBE #1027: hits while Gorm winds up his hammer.", studio =>
        {
            var world = Build(studio, gorm: true, 4f, speed: false, attacks: true);
            for (var tick = 0; tick < 3000 && !(world.Gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer }); tick++)
            {
                world.Tick(PlayerInput.None);
            }

            Stand(world, world.Gorm!.Position, 6f, 1.6f);
            world.Player.Equip(1, WeaponKind.Rifle);
            return new PhotoSetup(world)
            {
                Ticks = 70,
                Input = tick => PlayerInput.None with
                {
                    Shoot = tick == 4 || tick == 30,
                    SelectSlot = tick == 12 ? 1 : null,
                },
            };
        }, FrameEvery: 1);

    // A heavy melee hit with the club: hit-stop, camera shake and tremble together, as in the game.
    private static MotionScene Club(string name, bool gorm, float metres) =>
        new(name, "PROBE #1027: a club hit on a big enemy.", studio =>
        {
            var world = Build(studio, gorm, metres, speed: false, attacks: false);
            world.Player.EquipMelee(WeaponKind.Club);
            return new PhotoSetup(world)
            {
                Ticks = Rest + 60,
                Input = tick => PlayerInput.None with { Melee = tick == Rest },
            };
        }, FrameEvery: 1);

    // Blade and pistol together, as fast as both allow: the tremble must not turn into a constant flicker.
    private static MotionScene Series(string name) =>
        new(name, "PROBE #1027: blade and pistol as fast as they go on the stronger ghoul.", studio =>
        {
            var world = Build(studio, gorm: false, 1.9f, speed: false, attacks: false);
            return new PhotoSetup(world)
            {
                Ticks = Rest + 150,
                Input = tick => PlayerInput.None with
                {
                    Melee = tick >= Rest && (tick - Rest) % 24 == 0 && tick < Rest + 120,
                    Shoot = tick >= Rest && (tick - Rest) % 43 == 12 && tick < Rest + 120,
                },
            };
        }, FrameEvery: 1);

    private static GameWorld Build(PhotoStudio studio, bool gorm, float metres, bool speed, bool attacks)
    {
        var cells = (int)Math.Ceiling(metres / Level.CellSize) * (int)Level.CellSize;
        var balance = studio.WithStrongGhouls();
        balance = balance with
        {
            Ghoul = balance.Ghoul with
            {
                MaxHealth = 100_000,
                Speed = speed ? balance.Ghoul.Speed * 0.5f : 0f,
                AttackReach = attacks ? balance.Ghoul.AttackReach : 0f,
            },
            Gorm = balance.Gorm with
            {
                MaxHealth = 100_000,
                Speed = speed ? balance.Gorm.Speed : 0f,
                NearRange = attacks ? balance.Gorm.NearRange : 0f,
                FarRange = attacks ? balance.Gorm.FarRange : 0f,
                StopDistance = 0f,
            },
        };
        var world = studio.Arena(gorm ? 'T' : 'G', Math.Max(4, cells), gorm ? RoomTemplate.RoomCeilingHeight : 3.5f, balance: balance);
        var place = gorm ? world.Gorm!.Position : world.Ghouls[0].Position;
        Stand(world, place, metres, gorm ? 1.7f : 0.6f);
        return world;
    }

    private static Vector3 At(Vector3 enemy, Vector3 player, float metres) =>
        (enemy with { Y = player.Y }) + (Vector3.Normalize(player - enemy with { Y = player.Y }) * metres);

    private static void Stand(GameWorld world, Vector3 enemy, float metres, float lookHeight)
    {
        world.Player.PlaceAt(At(enemy, world.Player.Position, metres));
        PhotoStudio.Face(world.Player, enemy + new Vector3(0f, lookHeight, 0f));
    }
}
