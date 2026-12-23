using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Scenes for the Steam screenshots (issue #957), only reachable by name (<c>--photo steam-...</c>): they are not part of
/// <see cref="PhotoScenes.All"/>, so <c>--photo all</c> and the pinned scene list stay as they are. Everything goes through
/// the normal rules; the scene chooses the room, the weapons, a status and when the buttons are pressed, and turns the
/// view towards the foe the way a player would aim. Branch only, not for main.
/// </summary>
public static class SteamScreenshotScenes
{
    public static IReadOnlyList<PhotoScene> All { get; } =
    [
        new("steam-combo", "A combat room: a ghoul within reach, the silver blade mid thrust and the pistol just fired.",
            studio => Strike(Lookout(studio, seed: 4), reach: 2.0f, shotAfter: 8, snapAfter: 9, behind: true)),
        new("steam-combo-axe", "A combat room: the hunter's axe swinging and the pistol just fired into the ghouls.",
            studio => Strike(Armed(Lookout(studio, seed: 5), WeaponKind.HuntersAxe, null),
                reach: 2.2f, shotAfter: 1, snapAfter: 3)),
        new("steam-combo-whip", "A combat room: the whip lashing out at a ghoul while the pistol fires.",
            studio => Strike(Armed(Lookout(studio, seed: 3), WeaponKind.Whip, null), reach: 3.6f, shotAfter: 8, snapAfter: 10)),
        new("steam-horde", "A combat room: the ghouls close in, one of them burning, the hunter with blade and rifle.",
            studio => Horde(Armed(Lookout(studio, seed: 8), WeaponKind.SilverBlade, WeaponKind.Rifle))),
        new("steam-levelup", "The level up window with its three boons over a fight in a combat room.",
            studio => LevelUp(Horde(Armed(Lookout(studio, seed: 8), WeaponKind.SilverBlade, WeaponKind.Rifle)))),
        new("steam-gorm-swing", "Gorm sweeping his chain in his boss room, the hunter facing him.",
            studio => Boss(studio.BeforeGorm(6f), gorm => gorm is { State: GormState.Swinging, StateProgress: >= 0.2f })),
        new("steam-gorm-hammer", "Gorm raising his club over the hunter, close.",
            studio => Boss(studio.BeforeGorm(4f),
                gorm => gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.75f })),
        new("steam-boss-door", "The boss portal of the catacombs, open, Gorm waiting behind it.",
            studio => new PhotoSetup(studio.BeforeBossPortal(5f, open: true, gormInDoorway: true)) { Ticks = 600 }),
        new("steam-treasure", "A treasure room: a chest just opened, the Ashen Heart rising in its Vampiric rays.",
            studio => Treasure(studio.InRoom(RoomKind.Treasure))),
    ];

    private readonly record struct Foe(Vector3 Aim, float Distance);

    // The living ghouls and bats of the world, nearest first, with the point a player would aim at.
    private static List<Foe> Foes(GameWorld world)
    {
        var from = world.Player.Position;
        return world.Ghouls.Where(ghoul => !ghoul.IsDead)
            .Select(ghoul => ghoul.Position + new Vector3(0f, 0.95f, 0f))
            .Concat(world.Bats.Where(bat => !bat.IsDead).Select(bat => bat.Position))
            .Select(aim => new Foe(aim, Vector2.Distance(new Vector2(aim.X, aim.Z), new Vector2(from.X, from.Z))))
            .Where(foe => LineOfSight.IsClear(world.Level, world.Player.EyePosition, foe.Aim))
            .OrderBy(foe => foe.Distance)
            .ToList();
    }

    // Level 0 of this seed, the player put on the floor cell of a combat room from which the most foes stand in one
    // direction, the nearest of them a few metres away. They wake when they see the player, as in the game.
    private static GameWorld Lookout(PhotoStudio studio, int seed)
    {
        var level = studio.GeneratedFor(seed);
        var world = new GameWorld(level.Level, level.Seed, studio.Balance, level.Doors, level.Rooms, level.Chests, level.Well,
            level.Teleporters)
        {
            Surfaces = SurfaceVariants.For(level),
        };

        var best = (Score: float.MinValue, Position: Vector3.Zero, Aim: Vector3.Zero);
        foreach (var cell in level.Rooms.Where(room => room.Kind == RoomKind.Combat).SelectMany(room => room.FloorCells))
        {
            var position = level.Level.CellCenter(cell.X, cell.Z);
            world.Player.PlaceAt(position);
            var seen = Foes(world).Where(foe => foe.Distance <= 16f).ToList();
            foreach (var first in seen.Any(foe => foe.Distance < 4f) ? [] : seen.Where(foe => foe.Distance <= 9f))
            {
                var ahead = Vector3.Normalize((first.Aim - position) with { Y = 0f });
                var inView = Foes(world).Count(foe => foe.Distance <= 16f
                    && Vector3.Dot(ahead, Vector3.Normalize((foe.Aim - position) with { Y = 0f })) > 0.85f);
                var score = (inView * 10f) - first.Distance;
                if (score > best.Score)
                {
                    best = (score, position, first.Aim);
                }
            }
        }

        world.Player.PlaceAt(best.Position);
        PhotoStudio.Face(world.Player, best.Aim);
        return world;
    }

    private static GameWorld Armed(GameWorld world, WeaponKind melee, WeaponKind? ranged)
    {
        world.Player.EquipMelee(melee);
        if (ranged is { } kind)
        {
            world.Player.Equip(world.Player.SelectedSlot, kind);
        }

        return world;
    }

    // Waits, aiming at the nearest ghoul, until it is within reach; then the melee button, a shot shotAfter ticks later,
    // and the picture snapAfter ticks after the melee button.
    private static PhotoSetup Strike(GameWorld world, float reach, int shotAfter, int snapAfter, bool behind = false)
    {
        int? start = null;
        var now = 0;
        return new PhotoSetup(world)
        {
            Ticks = 3600,
            Input = tick =>
            {
                now = tick;
                var foes = Foes(world);
                if (foes.Count > 0)
                {
                    PhotoStudio.Face(world.Player, foes[0].Aim);
                    start ??= foes[0].Distance <= reach ? tick : null;
                }

                var since = tick - start;
                if (behind && since == shotAfter && foes.Count > 1)
                {
                    // Shoot past the nearest, so it does not flash white under the thrust.
                    PhotoStudio.Face(world.Player, foes[1].Aim);
                }

                return PlayerInput.None with { Melee = since == 0, Shoot = since == shotAfter };
            },
            StopWhen = _ => now - start >= snapAfter,
        };
    }

    // Waits until three ghouls are close, sets the second nearest on fire and shoots at the nearest.
    private static PhotoSetup Horde(GameWorld world)
    {
        int? start = null;
        var now = 0;
        return new PhotoSetup(world)
        {
            Ticks = 3600,
            Input = tick =>
            {
                now = tick;
                var foes = Foes(world);
                if (foes.Count > 0)
                {
                    PhotoStudio.Face(world.Player, foes[0].Aim);
                }

                if (start is null && foes.Count >= 3 && foes[2].Distance <= 5.5f)
                {
                    start = tick;
                    var burning = world.Ghouls.Where(ghoul => !ghoul.IsDead)
                        .OrderBy(ghoul => Vector3.Distance(ghoul.Position, world.Player.Position)).Skip(1).First();
                    world.ApplyStatus(burning, StatusKind.CleansingFlame, world.Player);
                }

                return PlayerInput.None with { Shoot = tick - start == 1 };
            },
            StopWhen = _ => now - start >= 3,
        };
    }

    // The boon window over the running fight: a level up whose boon waits.
    private static PhotoSetup LevelUp(PhotoSetup fight)
    {
        var player = fight.World.Player;
        player.AddExperience(player.ExperienceToNextLevel, new List<GameEvent>());
        return fight with { Menu = PhotoMenu.LevelUp, BoonPointed = 1 };
    }

    // No shot here: the hit flash would turn Gorm white in the picture.
    private static PhotoSetup Boss(GameWorld world, Func<Gorm, bool> moment)
    {
        var reached = false;
        return new PhotoSetup(world)
        {
            Ticks = 6000,
            Input = _ =>
            {
                if (world.Gorm is { } gorm)
                {
                    PhotoStudio.Face(world.Player, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.55f, 0f));
                }

                return PlayerInput.None;
            },
            StopWhen = _ => reached = reached || (world.Gorm is { } gorm && moment(gorm)),
        };
    }

    // The nearest chest of the treasure room, filled with the Ashen Heart, opened from 2.2 m in front of it, and then the
    // reveal at its last strike.
    private static PhotoSetup Treasure(GameWorld world)
    {
        var chest = world.Chests.OrderBy(c => Vector3.Distance(c.Position, world.Player.Position)).First();
        var out_ = chest.Plan.Front switch
        {
            ChestFront.PlusX => Vector3.UnitX,
            ChestFront.MinusX => -Vector3.UnitX,
            ChestFront.PlusZ => Vector3.UnitZ,
            _ => -Vector3.UnitZ,
        };
        world.Player.PlaceAt(chest.Position + (out_ * 2.3f));
        PhotoStudio.Face(world.Player, chest.Position + new Vector3(0f, 0.9f, 0f));
        world.FillChest(chest, Equipment.Of(ItemKind.AshenHeart));
        if (chest.IsLocked)
        {
            chest.Unlock();
        }

        chest.Open(world.Player.Position);
        return new PhotoSetup(world) { Ticks = Chest.TotalOpeningTicks(chest.HadLock) + ChestReveal.StrikeTick(5) + 30 };
    }
}
