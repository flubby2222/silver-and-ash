using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Clips for the Steam trailer draft (issue #958), only reachable by name (<c>--clip trailer-...</c>): not part of
/// <see cref="MotionScenes.All"/>. A scripted hunter plays through the normal rules - he turns with the mouse, walks,
/// strikes and shoots; the scene only chooses the room, the weapons and the order of the buttons. Branch only, not for main.
/// </summary>
public static class SteamTrailerScenes
{
    public static IReadOnlyList<MotionScene> All { get; } =
    [
        new("trailer-combo", "Blade and pistol on the same ghoul, both orders.",
            studio => Fight(Lookout(studio, seed: 4), new Plan(Reach: 2.3f, ShotFirstAt: 6f), start: 6.5f, seconds: 9)),
        new("trailer-axe", "Hunter's axe and pistol.",
            studio => Fight(Armed(Lookout(studio, seed: 5), WeaponKind.HuntersAxe, null), new Plan(2.4f, 6f), 5.5f, 6)),
        new("trailer-whip", "The whip pulls a ghoul in, the pistol follows.",
            studio => Fight(Armed(Lookout(studio, seed: 3), WeaponKind.Whip, null), new Plan(5.2f, 0f), 7f, 6)),
        new("trailer-blunderbuss", "Blade and blunderbuss.",
            studio => Fight(Armed(Lookout(studio, seed: 6), WeaponKind.SilverBlade, WeaponKind.Blunderbuss), new Plan(2.3f, 0f), 5f, 6)),
        new("trailer-horde", "Three ghouls close in, one burning; rifle and blade.",
            studio => Burning(Fight(Armed(Lookout(studio, seed: 8), WeaponKind.SilverBlade, WeaponKind.Rifle),
                new Plan(2.4f, 7f), 7f, 7))),
        new("trailer-horde-b", "A second crowd: blade and pistol.",
            studio => Burning(Fight(Lookout(studio, seed: 11), new Plan(2.3f, 6f), 6f, 7))),
        new("trailer-bats", "Bats and ghouls.",
            studio => Fight(Lookout(studio, FindSeed(studio, FoeKind.Bat), FoeKind.Bat), new Plan(2.4f, 9f), 8f, 6)),
        new("trailer-strong", "The stronger ghoul.",
            studio => Fight(Lookout(studio, FindSeed(studio, FoeKind.StrongGhoul), FoeKind.StrongGhoul), new Plan(2.4f, 7f), 7f, 6)),
        new("trailer-warden", "The crypt warden winds up, the hunter shoots and gets out of its way.",
            studio => Warden(BeforeWarden(studio, FindSeed(studio, FoeKind.Warden)))),
        new("trailer-chest", "A chest in a treasure room: the reveal of a Vampiric piece.",
            studio => Treasure(studio.InRoom(RoomKind.Treasure))),
        new("trailer-levelup", "The level up window over a fight.",
            studio => LevelUp(Fight(Lookout(studio, seed: 8), new Plan(2.3f, 6f), 5f, 3))),
        new("trailer-portal", "The boss portal opens, Gorm stands behind it.",
            studio => Portal(studio)),
        new("trailer-gorm", "Gorm in his boss room.",
            studio => Boss(studio.BeforeGorm(7f), seconds: 10)),
        new("trailer-gorm-near", "Gorm close: shot and blade.",
            studio => Boss(studio.BeforeGorm(4f), seconds: 9)),
    ];

    private enum FoeKind
    {
        Ghoul,
        StrongGhoul,
        Bat,
        Warden,
        Gorm,
    }

    /// <summary>How the hunter goes about a foe: melee reach, and from how far he opens with a shot (0: never).</summary>
    private sealed record Plan(float Reach, float ShotFirstAt);

    private sealed record Foe(object Who, FoeKind Kind, Vector3 Aim, float Distance);

    private static List<Foe> Foes(GameWorld world, float within = 30f)
    {
        var from = world.Player.Position;
        var all = world.Ghouls.Where(g => !g.IsDead)
            .Select(g => (Who: (object)g, Kind: g.IsVariant ? FoeKind.StrongGhoul : FoeKind.Ghoul, Aim: g.Position + new Vector3(0f, 0.62f, 0f) + (g.Facing * 0.1f)))
            .Concat(world.Bats.Where(b => !b.IsDead).Select(b => (Who: (object)b, Kind: FoeKind.Bat, Aim: b.Position + new Vector3(0f, 0.1f, 0f))))
            .Concat(world.CryptWardens.Where(w => !w.IsDead).Select(w => (Who: (object)w, Kind: FoeKind.Warden, Aim: w.Position + new Vector3(0f, 1.3f, 0f))));
        if (world.Gorm is { IsDead: false } gorm)
        {
            all = all.Append((gorm, FoeKind.Gorm, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.55f, 0f)));
        }

        return all.Select(f => new Foe(f.Who, f.Kind, f.Aim,
                Vector2.Distance(new Vector2(f.Aim.X, f.Aim.Z), new Vector2(from.X, from.Z))))
            .Where(f => f.Distance <= within && LineOfSight.IsClear(world.Level, world.Player.EyePosition, f.Aim))
            .OrderBy(f => f.Distance)
            .ToList();
    }

    private static GameWorld World(PhotoStudio studio, int seed)
    {
        var level = studio.GeneratedFor(seed);
        return new GameWorld(level.Level, level.Seed, studio.Balance, level.Doors, level.Rooms, level.Chests, level.Well,
            level.Teleporters)
        {
            Surfaces = SurfaceVariants.For(level),
        };
    }

    // The first seed from 1 on whose level has a foe of this kind in a combat room.
    private static int FindSeed(PhotoStudio studio, FoeKind kind)
    {
        for (var seed = 1; seed < 80; seed++)
        {
            var world = World(studio, seed);
            var any = kind switch
            {
                FoeKind.Bat => world.Bats.Count >= 3,
                FoeKind.StrongGhoul => world.Ghouls.Any(g => g.IsVariant),
                FoeKind.Warden => world.CryptWardens.Count > 0,
                _ => world.Ghouls.Count > 0,
            };
            if (any)
            {
                return seed;
            }
        }

        throw new InvalidOperationException($"No seed with {kind}.");
    }

    // The floor cell of a combat room from which the most foes (the wanted kind counting more) stand in one direction, the
    // nearest wanted one between 5 and 10 m away.
    private static GameWorld Lookout(PhotoStudio studio, int seed, FoeKind wanted = FoeKind.Ghoul)
    {
        var world = World(studio, seed);
        var level = studio.GeneratedFor(seed);
        var best = (Score: float.MinValue, Position: Vector3.Zero, Aim: Vector3.Zero);
        foreach (var cell in level.Rooms.Where(room => room.Kind == RoomKind.Combat).SelectMany(room => room.FloorCells))
        {
            var position = level.Level.CellCenter(cell.X, cell.Z);
            world.Player.PlaceAt(position);
            var seen = Foes(world, 16f);
            if (seen.Any(f => f.Distance < 4f))
            {
                continue;
            }

            foreach (var first in seen.Where(f => f.Distance <= 10f && (f.Kind == wanted || wanted == FoeKind.Ghoul)))
            {
                var ahead = Vector3.Normalize((first.Aim - position) with { Y = 0f });
                var inView = seen.Where(f => Vector3.Dot(ahead, Vector3.Normalize((f.Aim - position) with { Y = 0f })) > 0.85f)
                    .Sum(f => f.Kind == wanted ? 1.5f : 1f);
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

    // Turns the view towards a point with the mouse, as the game does it once per drawn frame: at most `speed` radians a
    // tick in each direction. Returns how far off the view still is.
    private static float Turn(GameWorld world, Vector3 point, float speed = 0.09f)
    {
        var player = world.Player;
        var to = point - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
        var nod = player.View.PitchRadians - pitch;
        var off = MathF.Max(MathF.Abs(turn), MathF.Abs(nod));
        var eased = new Vector2(Math.Clamp(turn * 0.25f, -speed, speed), Math.Clamp(nod * 0.25f, -speed, speed));
        world.Look(player, PlayerInput.None with { Look = eased / ControlSettings.MouseSensitivity });
        return off;
    }

    // Waits without buttons (aiming at the nearest foe) until one is within `start`, then lets the hunter fight for
    // `seconds`.
    private static PhotoSetup Fight(GameWorld world, Plan plan, float start, int seconds)
    {
        for (var tick = 0; tick < 3600; tick++)
        {
            var foes = Foes(world);
            if (foes.Count > 0 && foes[0].Distance <= start)
            {
                break;
            }

            if (foes.Count > 0)
            {
                Turn(world, foes[0].Aim);
            }

            world.Tick(PlayerInput.None);
        }

        var hunter = new Hunter(world, plan);
        return new PhotoSetup(world) { Ticks = SimulationClock.SecondsToTicks(seconds), Input = hunter.Input };
    }

    private sealed class Hunter(GameWorld world, Plan plan)
    {
        private object? target;
        private int opened = -1000;
        private bool openedWithShot;
        private int lastMelee = -1000;
        private int lastShot = -1000;
        private int kills;
        private int lastDash = -1000;

        public PlayerInput Input(int tick)
        {
            var foes = Foes(world);
            var foe = foes.FirstOrDefault(f => ReferenceEquals(f.Who, target));
            if (foe is null)
            {
                if (target is not null)
                {
                    kills++;
                    target = null;
                }

                foe = foes.FirstOrDefault();
                if (foe is null)
                {
                    return PlayerInput.None;
                }

                target = foe.Who;
                opened = -1000;
                openedWithShot = false;
            }

            var off = Turn(world, foe.Aim);
            var melee = false;
            var shoot = false;
            var aimed = off < 0.12f;

            // Odd foes are opened with a shot (if the plan has one), even foes with the blow.
            var shotFirst = plan.ShotFirstAt > 0f && kills % 2 == 1;
            var open = tick - opened > SimulationClock.SecondsToTicks(1.4f);
            if (open)
            {
                if (shotFirst && foe.Distance <= plan.ShotFirstAt && foe.Distance > plan.Reach && aimed && tick - lastShot > 45)
                {
                    shoot = true;
                    openedWithShot = true;
                    opened = lastShot = tick;
                }
                else if (foe.Distance <= plan.Reach && aimed && tick - lastMelee > 30)
                {
                    melee = true;
                    openedWithShot = false;
                    opened = lastMelee = tick;
                }
            }
            else if (openedWithShot)
            {
                if (foe.Distance <= plan.Reach && aimed && tick - opened > 12 && tick - lastMelee > 30)
                {
                    melee = true;
                    lastMelee = tick;
                }
            }
            else if (tick - opened >= 16 && aimed && tick - lastShot > 45)
            {
                shoot = true;
                lastShot = tick;
            }

            // Gives ground while they press, and gets out from under a blow (dodge).
            var close = foes.Count(f => f.Distance < 2.6f);
            var forward = foe.Distance > plan.Reach + 1.2f ? 0.6f : foe.Distance < 2.0f || close > 1 ? -1f : 0f;
            var dash = !melee && !shoot && tick - lastDash > 80
                && world.Ghouls.Any(g => g.State == GhoulState.WindingUp && Vector3.Distance(g.Position, world.Player.Position) < 2.4f);
            lastDash = dash ? tick : lastDash;
            return PlayerInput.None with { Melee = melee, Shoot = shoot, Dash = dash, Move = new Vector2(0f, dash ? -1f : forward) };
        }
    }

    // Sets the second nearest ghoul on fire before the first tick.
    private static PhotoSetup Burning(PhotoSetup fight)
    {
        var world = fight.World;
        var burning = world.Ghouls.Where(g => !g.IsDead)
            .OrderBy(g => Vector3.Distance(g.Position, world.Player.Position)).Skip(1).FirstOrDefault();
        if (burning is not null)
        {
            world.ApplyStatus(burning, StatusKind.CleansingFlame, world.Player);
        }

        return fight;
    }

    // The warden does not stand in a combat room, so the floor cell is picked from every room: about 6 m away, in sight.
    private static GameWorld BeforeWarden(PhotoStudio studio, int seed)
    {
        var world = World(studio, seed);
        var level = studio.GeneratedFor(seed);
        var warden = world.CryptWardens[0];
        var spot = level.Rooms.SelectMany(room => room.FloorCells)
            .Select(cell => level.Level.CellCenter(cell.X, cell.Z))
            .OrderBy(position => MathF.Abs(Vector3.Distance(position, warden.Position) - 6f))
            .First(position =>
            {
                world.Player.PlaceAt(position);
                return Foes(world).Any(f => f.Kind == FoeKind.Warden);
            });
        world.Player.PlaceAt(spot);
        PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, 1.3f, 0f));
        return world;
    }

    private static PhotoSetup Warden(GameWorld world)
    {
        float Away() => Vector2.Distance(
            new Vector2(world.CryptWardens[0].Position.X, world.CryptWardens[0].Position.Z),
            new Vector2(world.Player.Position.X, world.Player.Position.Z));

        for (var tick = 0; tick < 3600 && Away() > 6f; tick++)
        {
            var seen = Foes(world).FirstOrDefault(f => f.Kind == FoeKind.Warden);
            if (seen is not null)
            {
                Turn(world, seen.Aim);
            }

            world.Tick(PlayerInput.None with { Move = new Vector2(0f, seen is not null ? 0.5f : 0f) });
        }

        return new PhotoSetup(world)
        {
            Ticks = 300,
            Input = tick =>
            {
                var warden = world.CryptWardens[0];
                var off = Turn(world, warden.Position + new Vector3(0f, 1.3f, 0f));
                var distance = Away();
                var danger = warden.State == CryptWardenState.WindingUp;
                return PlayerInput.None with
                {
                    Shoot = off < 0.15f && tick % 45 == 20,
                    Melee = !danger && distance < 3.2f && tick % 40 == 0,
                    Move = new Vector2(0f, distance < 3f || (danger && distance < 4.5f) ? -1f : distance > 4f ? 0.6f : 0f),
                    Dash = danger && distance < 3.2f && tick % 30 == 5,
                };
            },
        };
    }

    private static PhotoSetup LevelUp(PhotoSetup fight)
    {
        fight.Run();
        var player = fight.World.Player;
        player.AddExperience(player.ExperienceToNextLevel, new List<GameEvent>());
        return new PhotoSetup(fight.World) { Ticks = 120, Menu = PhotoMenu.LevelUp, BoonPointed = 1 };
    }

    private static PhotoSetup Treasure(GameWorld world)
    {
        var chest = world.Chests.OrderBy(c => Vector3.Distance(c.Position, world.Player.Position)).First();
        var front = chest.Plan.Front switch
        {
            ChestFront.PlusX => Vector3.UnitX,
            ChestFront.MinusX => -Vector3.UnitX,
            ChestFront.PlusZ => Vector3.UnitZ,
            _ => -Vector3.UnitZ,
        };
        world.Player.PlaceAt(chest.Position + (front * 2.3f));
        PhotoStudio.Face(world.Player, chest.Position + new Vector3(0f, 0.9f, 0f));
        world.FillChest(chest, Equipment.Of(ItemKind.AshenHeart));
        if (chest.IsLocked)
        {
            chest.Unlock();
        }

        chest.Open(world.Player.Position);
        return new PhotoSetup(world) { Ticks = Chest.TotalOpeningTicks(chest.HadLock) + ChestReveal.StrikeTick(5) + 100 };
    }

    // The antechamber's portal still shut; the hunter walks up and opens it (F).
    private static PhotoSetup Portal(PhotoStudio studio)
    {
        var world = studio.BeforeBossPortal(2.6f, open: false, gormInDoorway: true);
        return new PhotoSetup(world)
        {
            Ticks = SimulationClock.SecondsToTicks(studio.Balance.Doors.BossOpenTime) + 90,
            Input = tick => PlayerInput.None with { Interact = tick == 20 },
        };
    }

    // Gorm fights; the hunter shoots, steps in with the blade and dodges back when Gorm winds up.
    private static PhotoSetup Boss(GameWorld world, int seconds)
    {
        var lastShot = -1000;
        var lastMelee = -1000;
        var lastDash = -1000;
        return new PhotoSetup(world)
        {
            Ticks = SimulationClock.SecondsToTicks(seconds),
            Input = tick =>
            {
                var gorm = world.Gorm!;
                var off = Turn(world, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.55f, 0f));
                var distance = Vector2.Distance(new Vector2(gorm.Body.Position.X, gorm.Body.Position.Z),
                    new Vector2(world.Player.Position.X, world.Player.Position.Z));
                var shoot = off < 0.1f && tick - lastShot > 50 && distance > 2.5f;
                var melee = off < 0.2f && distance <= 3.0f && tick - lastMelee > 40;
                lastShot = shoot ? tick : lastShot;
                lastMelee = melee ? tick : lastMelee;
                var back = gorm is { State: GormState.WindingUp, StateProgress: >= 0.55f } && distance < 4.5f;
                var dash = back && tick - lastDash > 90;
                lastDash = dash ? tick : lastDash;
                var forward = back ? -1f : distance > 3.0f ? 0.4f : 0f;
                return PlayerInput.None with { Shoot = shoot, Melee = melee, Dash = dash, Move = new Vector2(0f, forward) };
            },
        };
    }
}
