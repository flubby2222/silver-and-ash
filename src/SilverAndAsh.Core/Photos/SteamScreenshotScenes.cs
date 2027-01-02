using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Scenes for the Steam screenshots (issue #957, round 2), only reachable by name (<c>--photo steam-...</c>): they are not
/// part of <see cref="PhotoScenes.All"/>, so <c>--photo all</c> and the pinned scene list stay as they are. Everything goes
/// through the normal rules: the scene builds a level as a run does, gives the player the state of a run some rooms in,
/// chooses where everybody starts and when the buttons are pressed, and turns the view the way a player would aim.
/// Each motif exists six times (<c>steam-combo-0</c> ... <c>-5</c>): another seed or another moment, to choose from.
/// Branch only, not for main.
/// </summary>
public static class SteamScreenshotScenes
{
    // The variants of each motif.
    private const int Ranks = 6;

    public static IReadOnlyList<PhotoScene> All { get; } = Build();

    private static List<PhotoScene> Build()
    {
        var scenes = new List<PhotoScene>();
        for (var rank = 0; rank < Ranks; rank++)
        {
            var r = rank;
            scenes.Add(new($"steam-combo-{r}", "Blade thrust and pistol shot into ghouls, mid run.", studio => Combo(studio, r)));
            scenes.Add(new($"steam-crossbow-{r}", "A crossbow skeleton takes aim in a combat room while the hunter fights.", studio => Crossbow(studio, r)));
            scenes.Add(new($"steam-warden-{r}", "A crypt warden calls ghouls out of the floor.", studio => Warden(studio, r)));
            scenes.Add(new($"steam-gorm-{r}", "Gorm attacks in his hall between the fire bowls.", studio => GormScene(studio, r)));
            scenes.Add(new($"steam-blast-{r}", "The blunderbuss into a burning pack.", studio => Blast(studio, r)));
            scenes.Add(new($"steam-chest-{r}", "A chest opens in the treasure room.", studio => Treasure(studio, r)));
            scenes.Add(new($"steam-well-{r}", "A throw into Sirius' Relief that hits.", studio => Well(studio, r)));
            scenes.Add(new($"steam-teleporter-{r}", "A found teleporter, mid run.", studio => TeleporterScene(studio, r)));
            scenes.Add(new($"steam-inventory-{r}", "The equipment page of a run some rooms in.", studio => Inventory(studio, r)));
            scenes.Add(new($"steam-levelup-{r}", "The level up window over a fight.", studio => LevelUpScene(studio, r)));
        }

        return scenes;
    }

    // ---- The world of a run ----------------------------------------------------------------------------------------

    private static IReadOnlyList<RoomTemplate> Templates() =>
        RoomTemplateParser.LoadAll(Path.Combine(AppContext.BaseDirectory, "assets", "rooms"));

    // A run of level 0 as NewRun builds it, without the level name over the picture.
    private static GameWorld Run(IReadOnlyList<RoomTemplate> templates, int seed, Balance balance)
    {
        var generated = new LevelZero(templates).Build(seed, balance);
        return new GameWorld(generated.Level, seed, balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well,
            generated.Teleporters)
        {
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
    }

    // The player some rooms into a run: levels with chosen boons, items, silver, a key, a second and third gun, some wounds,
    // and the way from the start to here on the map, its teleporters found.
    private static void MidRun(GameWorld world, RoomState here, WeaponKind melee = WeaponKind.SilverBlade,
        WeaponKind second = WeaponKind.Rifle, int levels = 4)
    {
        var player = world.Player;
        var events = new List<GameEvent>();
        for (var i = 0; i < levels; i++)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, events);
            while (player.CurrentOffer.Count > 0)
            {
                player.Choose(player.CurrentOffer.MinBy(player.BoonCount), events);
            }
        }

        player.AddExperience(player.ExperienceToNextLevel * 3 / 5, events);
        foreach (var item in new[] { ItemKind.IronFlask, ItemKind.HuntersEye, ItemKind.SilverRosary, ItemKind.QuickdrawHolster })
        {
            player.Take(item);
        }

        player.AddSilver(135);
        player.AddKeys(1);
        player.EquipMelee(melee);
        player.Equip(1, second);
        player.Equip(2, second == WeaponKind.Blunderbuss ? WeaponKind.Rifle : WeaponKind.Blunderbuss);
        player.TakeDamage(player.MaxHealth * 28 / 100, events);
        Discover(world, here);
    }

    // The rooms on the shortest way from the start room to `here`, and their neighbours.
    private static void Discover(GameWorld world, RoomState here)
    {
        var rooms = world.Rooms;
        var from = new Dictionary<int, int> { [0] = -1 };
        var open = new Queue<int>([0]);
        while (open.Count > 0)
        {
            var index = open.Dequeue();
            foreach (var other in rooms.Where(room => !from.ContainsKey(room.Index)
                && room.DoorIds.Intersect(rooms[index].DoorIds).Any()))
            {
                from[other.Index] = index;
                open.Enqueue(other.Index);
            }
        }

        var way = new List<RoomState>();
        for (var index = here.Index; index >= 0; index = from.GetValueOrDefault(index, -1))
        {
            way.Add(rooms[index]);
        }

        foreach (var room in way.SelectMany(room => rooms.Where(other => other.DoorIds.Intersect(room.DoorIds).Any())).Concat(way))
        {
            room.Discover();
        }

        foreach (var teleporter in world.Teleporters.Where(teleporter =>
            way.Any(room => room.Cells.Contains(Cell2(world, teleporter.Position)))))
        {
            teleporter.Unlock();
        }
    }

    private static (int X, int Z) Cell2(GameWorld world, Vector3 position)
    {
        var grid = Level.ToGrid(position.X, position.Z);
        return (grid.X, grid.Z);
    }

    // ---- Looking at a room -----------------------------------------------------------------------------------------

    private readonly record struct Foe(Vector3 Aim, float Distance, Vector3 Feet);

    // The living enemies, nearest first, with the point a player would aim at.
    private static List<Foe> Foes(GameWorld world)
    {
        var from = world.Player.Position;
        return world.Ghouls.Where(ghoul => !ghoul.IsDead).Select(ghoul => (Aim: ghoul.Position + new Vector3(0f, 0.95f, 0f), ghoul.Position))
            .Concat(world.Bats.Where(bat => !bat.IsDead).Select(bat => (Aim: bat.Position, bat.Position)))
            .Concat(world.CrossbowSkeletons.Where(one => !one.IsDead).Select(one => (Aim: one.Position + new Vector3(0f, 1.1f, 0f), one.Position)))
            .Concat(world.CryptWardens.Where(one => !one.IsDead).Select(one => (Aim: one.Position + new Vector3(0f, 1.3f, 0f), one.Position)))
            .Select(foe => new Foe(foe.Aim, Flat(foe.Aim, from), foe.Position))
            .Where(foe => foe.Distance <= 20f && LineOfSight.IsClear(world.Level, world.Player.EyePosition, foe.Aim))
            .OrderBy(foe => foe.Distance)
            .ToList();
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static Vector3 Toward(Vector3 from, Vector3 to)
    {
        var way = (to - from) with { Y = 0f };
        return way.LengthSquared() < 1e-4f ? Vector3.UnitZ : Vector3.Normalize(way);
    }

    private static bool InCone(Vector3 from, Vector3 ahead, Vector3 point, float reach, float cos = 0.8f) =>
        Flat(from, point) <= reach && Vector3.Dot(ahead, Toward(from, point)) > cos;

    // What makes the background of a picture from here towards `ahead`: lamps and props in view.
    private static float Scenery(GameWorld world, Vector3 from, Vector3 ahead)
    {
        var lamps = world.Level.Lights().Count(light => InCone(from, ahead, light.Position, 11f, 0.78f));
        var props = world.Props.Count(piece => InCone(from, ahead, Centre(piece), 9f, 0.78f));
        var niches = world.WallTiles.Count(tile => InCone(from, ahead, world.Level.CellCenter(tile.X, tile.Z), 9f, 0.8f));
        return (Math.Min(lamps, 4) * 6f) + (Math.Min(props, 6) * 2f) + (Math.Min(niches, 3) * 2f);
    }

    private static Vector3 Centre(PropPiece piece) => new(piece.Prop.Centre.X, 0f, piece.Prop.Centre.Y);

    private static bool Free(GameWorld world, Vector3 place) =>
        world.Props.All(piece => Flat(place, Centre(piece)) > 1.1f)
        && world.Chests.All(chest => Flat(place, chest.Position) > 1.4f)
        && (world.Well is null || Flat(place, world.Well.Position) > 1.6f)
        && world.Teleporters.All(teleporter => Flat(place, teleporter.Position) > 1.8f);

    private static IEnumerable<Vector3> Places(GameWorld world, RoomState room) =>
        room.Cells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X).Select(cell => world.Level.CellCenter(cell.X, cell.Z))
            .Where(place => Free(world, place));

    private sealed record Spot(int Seed, int Room, Vector3 Position, Vector3 At, float Score);

    // The seeds of each motif, best first (found once with Scout over seeds 1..60; a changed generator needs a new run).
    private static readonly Dictionary<string, int[]> SeedTable = new()
    {
        ["fight"] = [48, 57, 51, 21, 13, 1],
        ["crossbow"] = [26, 3, 13, 23, 51, 54],
        ["warden"] = [27, 52, 1, 2, 9, 12],
        ["blast"] = [11, 42, 48, 47, 29, 2],
        ["chest"] = [4, 8, 10, 20, 40, 46],
        ["well"] = [10, 1, 3, 35, 43, 55],
        ["teleporter"] = [21, 29, 37, 41, 36, 1],
        ["inventory"] = [29, 8, 6, 42, 35, 4],
    };

    // How good the spots of a world are, by motif.
    private static IEnumerable<Spot> Rate(string motif, GameWorld world) => motif switch
    {
        "fight" => InRooms(world, RoomKind.Combat, room => FightSpots(world, room, 4f, 9f)),
        "blast" => InRooms(world, RoomKind.Combat, room => FightSpots(world, room, 5f, 10f)),
        "inventory" => InRooms(world, RoomKind.Combat, room => FightSpots(world, room, 7f, 12f)),
        "crossbow" => InRooms(world, RoomKind.Combat, room => CrossbowSpots(world, room)),
        "warden" => InRooms(world, RoomKind.Combat, room => WardenSpots(world, room)),
        "chest" => InRooms(world, RoomKind.Treasure, room => ChestSpots(world, room)),
        "well" => world.Rooms.SelectMany(room => WellSpots(world, room)),
        "teleporter" => TeleporterSpots(world),
        _ => throw new ArgumentOutOfRangeException(nameof(motif), motif, null),
    };

    private static IEnumerable<Spot> InRooms(GameWorld world, RoomKind kind, Func<RoomState, IEnumerable<Spot>> rate) =>
        world.Rooms.Where(room => room.Kind == kind).SelectMany(rate);

    /// <summary>The seeds from 1 to <paramref name="seeds"/> with the best spot for <paramref name="motif"/>, best first, with the room and score.</summary>
    public static IReadOnlyList<(int Seed, float Score, string Room)> Scout(
        string motif, IReadOnlyList<RoomTemplate> templates, Balance balance, int seeds)
    {
        var found = new List<(int, float, string)>();
        for (var seed = 1; seed <= seeds; seed++)
        {
            var world = Run(templates, seed, balance);
            if (Rate(motif, world).MaxBy(spot => spot.Score) is { } best)
            {
                found.Add((seed, best.Score, world.Rooms[best.Room].TemplateName));
            }
        }

        return [.. found.OrderByDescending(one => one.Item2).ThenBy(one => one.Item1)];
    }

    // The best spot of the seed this rank names.
    private static Spot Best(IReadOnlyList<RoomTemplate> templates, Balance balance, string motif, int rank)
    {
        var seeds = SeedTable[motif];
        var seed = seeds[rank % seeds.Length];
        return Rate(motif, Run(templates, seed, balance)).MaxBy(spot => spot.Score)
            ?? throw new InvalidOperationException($"Seed {seed} gives no spot for {motif}.");
    }

    // The share of the highest health the picture shows: a hunter who has taken some wounds.
    private const float ShownHealth = 0.68f;

    // Keeps the hunter standing through the wait for the moment (a heal, as a blood vial gives it) and takes the picture
    // only some while after the last blow, so no hit veil lies over it; then the health is set to what a run shows.
    private static PhotoSetup Kept(PhotoSetup setup)
    {
        var player = setup.World.Player;
        var input = setup.Input;
        var stop = setup.StopWhen;
        var (tick, lastHit) = (0, -100);
        return setup with
        {
            Input = now =>
            {
                tick = now;
                lastHit = setup.World.Events.OfType<PlayerHit>().Any() ? now : lastHit;
                if (player.Health < player.MaxHealth / 2)
                {
                    SetHealth(player, ShownHealth);
                }

                return input?.Invoke(now) ?? PlayerInput.None;
            },
            StopWhen = world =>
            {
                // A bolt or a bat's spit right before the eyes covers half the picture.
                var done = stop?.Invoke(world) == true && tick - lastHit >= 20
                    && !world.Projectiles.Any(flying => Vector3.Distance(flying.Position, player.EyePosition) < 5f);
                if (done)
                {
                    SetHealth(player, ShownHealth);
                }

                return done;
            },
        };
    }

    private static void SetHealth(Player player, float share)
    {
        var wanted = (int)(player.MaxHealth * share);
        var events = new List<GameEvent>();
        if (wanted > player.Health)
        {
            player.Heal(wanted - player.Health, events);
        }
        else
        {
            player.TakeDamage(player.Health - wanted, events);
        }
    }

    // Ghouls near the hunter that the picture has no use for have fallen before it.
    private static void Fell(GameWorld world, Func<Ghoul, bool> which)
    {
        foreach (var ghoul in world.Ghouls.Where(ghoul => !ghoul.IsDead && Flat(ghoul.Position, world.Player.Position) < 25f && which(ghoul)).ToList())
        {
            ghoul.TakeDamage(ghoul.Health, new List<GameEvent>());
        }
    }

    // ---- Spots ----------------------------------------------------------------------------------------------------

    private static IEnumerable<Spot> CrossbowSpots(GameWorld world, RoomState room)
    {
        var spots = new List<Spot>();
        foreach (var skeleton in world.CrossbowSkeletons.Where(one => room.Cells.Contains(Cell2(world, one.Position))))
        {
            var aim = skeleton.Position + new Vector3(0f, 1.1f, 0f);
            foreach (var position in Places(world, room))
            {
                var distance = Flat(position, aim);
                world.Player.PlaceAt(position);
                if (distance is < 5f or > 8f || !LineOfSight.IsClear(world.Level, world.Player.EyePosition, aim))
                {
                    continue;
                }

                var ahead = Toward(position, aim);
                var others = world.Ghouls.Count(ghoul => InCone(position, ahead, ghoul.Position, 13f));
                spots.Add(new Spot(world.Seed, room.Index, position, aim,
                    (Math.Min(others, 3) * 8f) + Scenery(world, position, ahead) - distance));
            }
        }

        return spots;
    }

    private static IEnumerable<Spot> WardenSpots(GameWorld world, RoomState room)
    {
        var spots = new List<Spot>();
        if (!world.CryptWardens.Any(warden => room.Cells.Contains(Cell2(world, warden.Position))))
        {
            return spots;
        }

        var places = Places(world, room).ToList();
        foreach (var position in places)
        {
            world.Player.PlaceAt(position);
            foreach (var stand in places)
            {
                var distance = Flat(position, stand);
                var aim = stand + new Vector3(0f, CryptWardenLook.Height * 0.55f, 0f);
                if (distance is < 5f or > 6.5f || !LineOfSight.IsClear(world.Level, world.Player.EyePosition, aim))
                {
                    continue;
                }

                var ahead = Toward(position, stand);
                spots.Add(new Spot(world.Seed, room.Index, position, stand, Scenery(world, position, ahead)));
            }
        }

        return spots;
    }

    private static IEnumerable<Spot> WellSpots(GameWorld world, RoomState room)
    {
        var spots = new List<Spot>();
        if (world.Well is not { } well || !room.Cells.Contains(Cell2(world, well.Position)))
        {
            return spots;
        }

        foreach (var angle in Enumerable.Range(0, 24))
        {
            var from = well.Position + (new Vector3(MathF.Cos(angle * MathF.Tau / 24f), 0f, MathF.Sin(angle * MathF.Tau / 24f)) * 2.5f);
            if (!room.Cells.Contains(Cell2(world, from)) || world.Props.Any(other => Flat(from, Centre(other)) < 0.9f))
            {
                continue;
            }

            spots.Add(new Spot(world.Seed, room.Index, from, well.Position + new Vector3(0f, 1.05f, 0f),
                Scenery(world, from, Toward(from, well.Position))));
        }

        return spots;
    }

    private static IEnumerable<Spot> ChestSpots(GameWorld world, RoomState room)
    {
        foreach (var chest in world.Chests.Where(chest => room.Cells.Contains(Cell2(world, chest.Position))))
        {
            var front = Front(chest);
            var from = chest.Position + (front * 2f);
            if (room.Cells.Contains(Cell2(world, from)))
            {
                var crypt = room.TemplateName.Contains("crypt", StringComparison.Ordinal) ? 10f : 0f;
                yield return new Spot(world.Seed, room.Index, from, chest.Position + new Vector3(0f, 0.85f, 0f),
                    Scenery(world, from, -front) + crypt);
            }
        }
    }

    private static IEnumerable<Spot> TeleporterSpots(GameWorld world)
    {
        foreach (var teleporter in world.Teleporters)
        {
            var room = world.Rooms.FirstOrDefault(one => one.Cells.Contains(Cell2(world, teleporter.Position)));
            var from = teleporter.Position + (teleporter.Facing * 3.6f);
            if (room is not null && room.Kind is not (RoomKind.Boss or RoomKind.Start) && room.Cells.Contains(Cell2(world, from)))
            {
                yield return new Spot(world.Seed, room.Index, from, teleporter.Position + new Vector3(0f, 1.25f, 0f),
                    Scenery(world, from, -teleporter.Facing));
            }
        }
    }

    // ---- The motifs ------------------------------------------------------------------------------------------------

    // Foes in one direction, the nearest a few metres away, with lamps and things behind them.
    private static IEnumerable<Spot> FightSpots(GameWorld world, RoomState room, float nearest, float farthest)
    {
        foreach (var position in Places(world, room))
        {
            world.Player.PlaceAt(position);
            var seen = Foes(world).Where(foe => foe.Distance <= 15f).ToList();
            if (seen.Count == 0 || seen[0].Distance < nearest)
            {
                continue;
            }

            foreach (var first in seen.Where(foe => foe.Distance <= farthest))
            {
                var ahead = Toward(position, first.Aim);
                var inView = seen.Count(foe => InCone(position, ahead, foe.Aim, 15f, 0.86f));
                var bats = world.Bats.Count(bat => InCone(position, ahead, bat.Position, 12f, 0.86f));
                var score = (Math.Min(inView, 4) * 12f) + (bats * 5f) + Scenery(world, position, ahead) - first.Distance;
                yield return new Spot(world.Seed, room.Index, position, first.Aim, score);
            }
        }
    }

    private static GameWorld At(IReadOnlyList<RoomTemplate> templates, Balance balance, Spot spot, WeaponKind melee = WeaponKind.SilverBlade,
        WeaponKind second = WeaponKind.Rifle)
    {
        var world = Run(templates, spot.Seed, balance);
        MidRun(world, world.Rooms[spot.Room], melee, second);
        world.Player.PlaceAt(spot.Position);
        PhotoStudio.Face(world.Player, spot.At);
        return world;
    }

    // Blade and pistol in turns at the nearest foe; the picture shows the second thrust with the muzzle still flashing.
    private static PhotoSetup Combo(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "fight", rank);
        var world = At(templates, studio.Balance, spot);
        int? start = null;
        var now = 0;
        return Kept(new PhotoSetup(world)
        {
            Ticks = 3600,
            Input = tick =>
            {
                now = tick;
                // A bat in the face fills the picture with the flash of its eyes: it goes behind the hunter.
                var player = world.Player;
                var back = Vector3.Normalize(player.View.FlatForward * -1f);
                foreach (var bat in world.Bats.Where(bat => !bat.IsDead && Flat(bat.Position, player.Position) < 5f))
                {
                    bat.PlaceAt(player.Position + (back * 7f) + new Vector3(0f, 2f, 0f));
                }

                start = now - start > 60 ? null : start;
                var foes = Foes(world);
                if (foes.Count > 0)
                {
                    PhotoStudio.Face(world.Player, foes[0].Aim);
                    start ??= foes[0].Distance <= 2.3f ? tick : null;
                }

                var since = tick - start;
                if (since == 8 && foes.Count > 1)
                {
                    // Shoot past the nearest, so it does not flash white under the thrust.
                    PhotoStudio.Face(world.Player, foes[1].Aim);
                }

                return PlayerInput.None with { Melee = since == 0, Shoot = since == 8 };
            },
            StopWhen = _ => now - start == 9,
        });
    }

    // The skeleton aims; ghouls that would claw from behind the picture have already fallen.
    private static PhotoSetup Crossbow(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "crossbow", rank);
        var world = At(templates, studio.Balance, spot, second: WeaponKind.StakeCrossbow);
        // The first tick wakes the room and may set the skeleton elsewhere: it then goes to where the search saw it.
        world.Tick(PlayerInput.None);
        var one = world.CrossbowSkeletons.MinBy(skeleton => Flat(skeleton.Position, spot.At))!;
        one.PlaceAt(spot.At with { Y = spot.At.Y - 1.1f });
        PhotoStudio.Face(world.Player, one.Position + new Vector3(0f, 1.15f, 0f));
        Fell(world, ghoul => Vector3.Dot(
            Vector3.Normalize((ghoul.Position - world.Player.Position) with { Y = 0f }), world.Player.View.FlatForward) < 0.8f);
        return Kept(new PhotoSetup(world)
        {
            Ticks = 900,
            Input = tick =>
            {
                // It steps back to shoot; for the picture it comes near again once it aims, still out of reach of the blade.
                if (one is { State: CrossbowSkeletonState.Announcing, WindUpProgress: >= 0.6f })
                {
                    var toward = Vector3.Normalize((one.Position - world.Player.Position) with { Y = 0f });
                    one.PlaceAt((world.Player.Position + (toward * 5.4f)) with { Y = one.Position.Y });
                }

                PhotoStudio.Face(world.Player, one.Position + new Vector3(0f, 1.15f, 0f));
                return PlayerInput.None;
            },
            StopWhen = _ => one is { State: CrossbowSkeletonState.Announcing, WindUpProgress: >= 0.9f },
        });
    }

    // The warden 5.5 m ahead raises both arms; taken late in the wind up of its call or as the ghouls rise.
    private static PhotoSetup Warden(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var balance = studio.Balance with { CryptWarden = studio.Balance.CryptWarden with { SummonInterval = 0.9f } };
        var spot = Best(templates, balance, "warden", rank / 2);

        var world = Run(templates, spot.Seed, balance);
        var room = world.Rooms[spot.Room];
        MidRun(world, room, second: WeaponKind.Rifle);
        var warden = world.CryptWardens.First(one => room.Cells.Contains(Cell2(world, one.Position)));
        world.Player.PlaceAt(Places(world, room).MaxBy(place => Flat(place, warden.Position)));
        for (var tick = 0; tick < 75; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        world.Player.PlaceAt(spot.Position);
        warden.PlaceAt(spot.At);
        PhotoStudio.Face(world.Player, spot.At + new Vector3(0f, CryptWardenLook.Height * 0.5f, 0f));
        var reached = false;
        var after = 0;
        return Kept(new PhotoSetup(world)
        {
            Ticks = 900,
            Input = _ =>
            {
                PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.48f, 0f));
                return PlayerInput.None;
            },
            StopWhen = _ =>
            {
                reached |= rank % 2 == 0 ? warden.SummonProgress >= 0.85f : world.Events.OfType<CryptWardenSummoned>().Any();
                return reached && after++ >= (rank % 2 == 0 ? 0 : 45);
            },
        });
    }

    // Gorm between the two fire bowls of the gate, the hunter out in the hall; the moment by rank.
    private static PhotoSetup GormScene(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var world = Run(templates, 1, studio.Balance);
        var room = world.Rooms.First(one => one.Kind == RoomKind.Boss);
        MidRun(world, room, melee: WeaponKind.SilverBlade, second: WeaponKind.Blunderbuss, levels: 6);
        var gorm = world.Gorm ?? throw new InvalidOperationException("No Gorm.");

        // The two lamps of the hall that stand closest to each other on one line: the pair at the gate.
        var lamps = world.Level.Lights().Where(light => light.Kind == RoomLightKind.Brazier
            && room.Cells.Contains(Cell2(world, light.Position))).Select(light => light.Position with { Y = 0f }).ToList();
        var middle = new Vector3((float)room.Cells.Average(cell => cell.X) + 0.5f, 0f, (float)room.Cells.Average(cell => cell.Z) + 0.5f) * Level.CellSize;
        var pair = (from a in lamps from b in lamps where a != b && Flat(a, b) is > 4f and < 20f select (a, b))
            .OrderByDescending(two => Flat((two.a + two.b) / 2f, middle)).First();
        var gate = (pair.a + pair.b) / 2f;
        var inward = Toward(gate, middle);
        var floor = world.Level.CellCenter(room.Cells.First().X, room.Cells.First().Z).Y;
        var (near, far) = rank switch { 1 => (5f, 10f), 2 => (4.5f, 9f), 3 => (7f, 13f), 4 => (3.5f, 8.5f), _ => (4f, 9.5f) };
        ((IEnemy)gorm).PlaceAt((gate + (inward * near)) with { Y = floor });
        world.Player.PlaceAt((gate + (inward * far)) with { Y = floor });
        PhotoStudio.Face(world.Player, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.72f, 0f));
        Func<bool> moment = rank switch
        {
            0 => () => gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.7f },
            1 => () => gorm is { State: GormState.Swinging, StateProgress: >= 0.2f },
            2 => () => gorm is { State: GormState.WindingUp, StateProgress: >= 0.6f },
            3 => () => gorm is { State: GormState.Walking } && Flat(gorm.Body.Position, world.Player.Position) < 5.5f,
            4 => () => gorm is { State: GormState.Swinging, StateProgress: >= 0.5f },
            _ => () => gorm is { State: GormState.WindingUp, Attack: GormAttack.Hammer, StateProgress: >= 0.95f },
        };
        var reached = false;
        return Kept(new PhotoSetup(world)
        {
            Ticks = 2400,
            Input = _ =>
            {
                PhotoStudio.Face(world.Player, gorm.Body.Position + new Vector3(0f, gorm.Body.Height * 0.72f, 0f));
                return PlayerInput.None;
            },
            StopWhen = _ => reached = reached || moment(),
        });
    }

    // Three foes close, one of them burning; the blunderbuss has just gone off.
    private static PhotoSetup Blast(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "blast", rank);
        var world = At(templates, studio.Balance, spot, second: WeaponKind.Blunderbuss);
        int? start = null;
        var now = 0;
        return Kept(new PhotoSetup(world)
        {
            Ticks = 3600,
            Input = tick =>
            {
                now = tick;
                start = now - start > 80 ? null : start;
                var foes = Foes(world);
                if (foes.Count > 0)
                {
                    PhotoStudio.Face(world.Player, foes[0].Aim);
                }

                if (start is null && tick > 40 && foes.Count >= 2 && foes[1].Distance <= 5f)
                {
                    start = tick;
                    var burning = world.Ghouls.Where(ghoul => !ghoul.IsDead)
                        .OrderBy(ghoul => Vector3.Distance(ghoul.Position, world.Player.Position)).Skip(1).FirstOrDefault();
                    if (burning is not null)
                    {
                        world.ApplyStatus(burning, StatusKind.CleansingFlame, world.Player);
                    }
                }

                // The second slot is drawn early, the shot comes when the pack is close.
                return PlayerInput.None with { SelectSlot = tick == 1 ? 1 : null, Shoot = tick - start == 2 };
            },
            StopWhen = _ => now - start == 4,
        });
    }

    // The chest of the treasure room with its sarcophagi, opened from 1.9 m; the moment and the piece by rank.
    private static PhotoSetup Treasure(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "chest", rank / 2);
        var world = At(templates, studio.Balance, spot);
        var chest = world.Chests.MinBy(one => Flat(one.Position, spot.At))!;
        var piece = rank % 2 == 0 ? Equipment.Of(ItemKind.AshenHeart) : Equipment.Of(WeaponKind.Whip);
        var strike = rank % 2 == 0 ? ChestReveal.StrikeTick(5) : ChestReveal.StrikeTick(ChestRevealTiming.StrikeCount(piece.Tier));
        world.FillChest(chest, piece);
        if (chest.IsLocked)
        {
            chest.Unlock();
        }

        chest.Open(world.Player.Position);
        return new PhotoSetup(world) { Ticks = Chest.TotalOpeningTicks(chest.HadLock) + strike + (rank < 2 ? 45 : 30) };
    }

    private static Vector3 Front(Chest chest) => chest.Plan.Front switch
    {
        ChestFront.PlusX => Vector3.UnitX,
        ChestFront.MinusX => -Vector3.UnitX,
        ChestFront.PlusZ => Vector3.UnitZ,
        _ => -Vector3.UnitZ,
    };

    // A throw that hits: the light climbs and the piece rises out of the water.
    private static PhotoSetup Well(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var tier = rank % 2 == 0 ? ItemTier.Vampiric : ItemTier.Legendary;
        var shares = new ItemTierValues
        {
            Legendary = tier == ItemTier.Legendary ? 1 : 0,
            Vampiric = tier == ItemTier.Vampiric ? 1 : 0,
        };
        var balance = studio.Balance with { Well = studio.Balance.Well with { HitChance = 1f, Shares = shares } };
        var spot = Best(templates, balance, "well", rank / 2);
        var world = At(templates, balance, spot);

        // The enemies of the room are gone, as after the fight.
        foreach (var target in world.Ghouls.Where(ghoul => world.Rooms[spot.Room].Cells.Contains(Cell2(world, ghoul.Position))))
        {
            target.TakeDamage(target.Health, new List<GameEvent>());
        }

        var moment = rank < 4 ? WellThrowTiming.SettleTick(tier) + 20 : WellThrowTiming.SurfaceTick(tier) + 25;
        return new PhotoSetup(world)
        {
            Ticks = 40 + moment,
            Input = tick => PlayerInput.None with { Interact = tick == 40 },
        };
    }

    // A found teleporter with its cold flames, a few metres away.
    private static PhotoSetup TeleporterScene(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "teleporter", rank);
        var picture = At(templates, studio.Balance, spot, second: WeaponKind.Blunderbuss);
        foreach (var teleporter in picture.Teleporters)
        {
            teleporter.Unlock();
        }

        foreach (var ghoul in picture.Ghouls.Where(ghoul => picture.Rooms[spot.Room].Cells.Contains(Cell2(picture, ghoul.Position))))
        {
            ghoul.TakeDamage(ghoul.Health, new List<GameEvent>());
        }

        return new PhotoSetup(picture) { Ticks = 240 };
    }

    private static PhotoSetup Inventory(PhotoStudio studio, int rank)
    {
        var templates = Templates();
        var spot = Best(templates, studio.Balance, "inventory", rank / 3);
        var world = At(templates, studio.Balance, spot, second: WeaponKind.StakeCrossbow);
        return new PhotoSetup(world)
        {
            InventoryPointed = (rank % 3) switch
            {
                0 => new InventorySpot(InventoryPlace.Ranged, 1),
                1 => new InventorySpot(InventoryPlace.Melee, 0),
                _ => new InventorySpot(InventoryPlace.Ranged, 2),
            },
            Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
        };
    }

    // The boon window over the running fight: a level up whose boon waits.
    private static PhotoSetup LevelUpScene(PhotoStudio studio, int rank)
    {
        var fight = Combo(studio, rank);
        var player = fight.World.Player;
        var stop = fight.StopWhen!;
        var raised = false;
        return fight with
        {
            Menu = PhotoMenu.LevelUp,
            BoonPointed = 1,
            StopWhen = world =>
            {
                var done = stop(world);
                if (done && !raised)
                {
                    raised = true;
                    player.AddExperience(player.ExperienceToNextLevel - player.Experience, new List<GameEvent>());
                }

                return done;
            },
        };
    }
}
