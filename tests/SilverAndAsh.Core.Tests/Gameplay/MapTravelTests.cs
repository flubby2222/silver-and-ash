using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

// Issue #980: travel to an unlocked teleporter from the map, driven through the real tick with Balance.Default.
public class MapTravelTests
{
    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly PlayerInput OpenMap = PlayerInput.None with { PressMenu = MenuKey.Map };

    private static PlayerInput To(int teleporter) => PlayerInput.None with { TravelFromMapTo = teleporter };

    private static Vector2 Ground(Vector3 position) => new(position.X, position.Z);

    // A hall without rooms. Teleporter 0 stands on the player's start, 1 further south, 2 aside in a corner.
    private const string Hall = "#####\n#.P.#\n#...#\n#...#\n#...#\n#...#\n#...#\n#...#\n#...#\n#####";

    private static readonly TeleporterPlan[] HallTeleporters =
    [
        new(2, 1, 0, TeleporterSite.Start),
        // Open towards the start, where the player comes from: the mirrors are solid (issue #1611).
        new(2, 5, 0, TeleporterSite.Start) { Facing = new Vector2(0f, -1f) },
        new(1, 8, 0, TeleporterSite.Start),
    ];

    private static GameWorld HallWorld() => new(LevelParser.Parse(Hall), 1, Balance.Default, teleporters: HallTeleporters);

    // Teleporters 0 and 1 unlocked by walking, the player a good way past 1 and on no teleporter; 2 still locked.
    private static GameWorld PastTheTeleporters()
    {
        var world = HallWorld();
        Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);
        // Off the way it came: behind the plate stands a solid mirror (issue #1611).
        Run(world, Forward with { Move = new Vector2(0f, -1f) }, 120, () => world.TeleporterUnder(world.Player) is null);
        Run(world, PlayerInput.None, 30);   // coming to a halt
        Assert.True(world.Teleporters[0].IsUnlocked && world.Teleporters[1].IsUnlocked);
        Assert.False(world.Teleporters[2].IsUnlocked);
        Assert.Null(world.TeleporterUnder(world.Player));
        return world;
    }

    // Two equal worlds get the same tick, once with the request and once without: a refused request must leave the
    // world exactly as no request would.
    private static void AssertRefused(Func<GameWorld> arrange, int target)
    {
        var asked = arrange();
        var notAsked = arrange();

        asked.Tick(To(target));
        notAsked.Tick(PlayerInput.None);

        Assert.DoesNotContain(asked.Events, e => e is PlayerTeleported or PlayerArrived);
        Assert.Equal(notAsked.Player.Position, asked.Player.Position);
        Assert.Equal(notAsked.Player.Menu, asked.Player.Menu);
        Assert.Equal(notAsked.Events, asked.Events);
    }

    private static void AssertTravels(GameWorld world, int target)
    {
        world.Tick(To(target));

        Assert.Single(world.Events.OfType<PlayerTeleported>());
        Assert.Equal(Ground(world.Teleporters[target].Position), Ground(world.Player.Position));
    }

    [Fact]
    public void From_anywhere_the_map_carries_a_player_to_an_unlocked_teleporter_with_the_events_of_a_journey()
    {
        var world = PastTheTeleporters();
        world.Tick(OpenMap);
        var from = world.Player.Position;
        Assert.Equal(MapTravelBlock.None, world.MapTravelBlockOf(world.Player));

        world.Tick(To(0));

        var to = world.Teleporters[0].Position;
        Assert.Equal(Ground(to), Ground(world.Player.Position));
        Assert.Equal(new PlayerTeleported(world.Player.Id, null, 0, from, to), Assert.Single(world.Events.OfType<PlayerTeleported>()));
        Assert.Equal(from, world.Events.OfType<PlayerTeleported>().Single().Place);
        var arrived = Assert.Single(world.Events.OfType<PlayerArrived>());
        Assert.Equal((world.Player.Id, 0, (Vector3?)to), (arrived.PlayerId, arrived.TeleporterId, arrived.Place));
        Assert.False(world.Player.Menu.IsOpen, "the map stayed open after the journey");
    }

    [Fact]
    public void From_a_teleporter_the_map_names_it_as_the_one_left_and_does_not_offer_it()
    {
        var world = HallWorld();
        Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);
        Assert.Equal(
            [new TravelChoice(world.Teleporters[0], TravelState.Ready), new TravelChoice(world.Teleporters[1], TravelState.Here)],
            world.MapTravelChoices(world.Player));

        world.Tick(To(0));

        Assert.Equal(1, Assert.Single(world.Events.OfType<PlayerTeleported>()).FromId);
    }

    [Theory]
    [InlineData(2)]   // not unlocked
    [InlineData(-1)]
    [InlineData(3)]
    public void A_locked_or_unknown_teleporter_is_refused_and_the_map_stays_open(int target)
    {
        static GameWorld MapOpen()
        {
            var world = PastTheTeleporters();
            world.Tick(OpenMap);
            return world;
        }

        AssertRefused(MapOpen, target);
    }

    [Fact]
    public void The_map_lists_unlocked_teleporters_only()
    {
        var world = PastTheTeleporters();

        Assert.Equal([0, 1], world.MapTravelChoices(world.Player).Select(choice => choice.Teleporter.Id));
    }

    [Fact]
    public void With_only_the_teleporter_under_the_feet_there_is_nowhere_to_go()
    {
        var world = HallWorld();
        world.Tick(PlayerInput.None);

        Assert.Equal(MapTravelBlock.NoDestination, world.MapTravelBlockOf(world.Player));
        AssertRefused(() =>
        {
            var again = HallWorld();
            again.Tick(PlayerInput.None);
            return again;
        }, 0);
    }

    [Fact]
    public void A_dead_player_cannot_travel_from_the_map()
    {
        static GameWorld Dead()
        {
            var world = PastTheTeleporters();
            world.Player.TakeDamage(10_000, []);
            return world;
        }

        var dead = Dead();
        Assert.Equal(MapTravelBlock.Dead, dead.MapTravelBlockOf(dead.Player));
        AssertRefused(Dead, 0);
    }

    // A long hall with a ghoul at its far end, or walled off from the rest of it. The teleporter stands on the start;
    // the player walks two cells south, off it.
    private const string SeenHall = "#####\n#.P.#\n#...#\n#...#\n#...#\n#.G.#\n#####";
    private const string WalledHall = "#####\n#.P.#\n#...#\n#...#\n#####\n#.G.#\n#####";

    private static GameWorld WithGhoul(string map) => PastTheStart(LevelParser.Parse(map));

    // A teleporter on the start; the player walks off it, whoever waits in the hall.
    private static GameWorld PastTheStart(Level level)
    {
        TeleporterPlan[] teleporters = [new(2, 1, 0, TeleporterSite.Start)];
        var world = new GameWorld(level, 1, Balance.Default, teleporters: teleporters);
        world.Tick(PlayerInput.None);   // unlocks the teleporter under the start
        Run(world, Forward, 120, () => world.TeleporterUnder(world.Player) is null);
        Assert.True(world.Teleporters[0].IsUnlocked);
        Assert.Null(world.TeleporterUnder(world.Player));
        return world;
    }

    [Fact]
    public void An_enemy_that_has_seen_the_player_holds_them_until_it_is_dead()
    {
        var seen = WithGhoul(SeenHall);
        Assert.Contains(seen.Ghouls[0].State, new[] { GhoulState.Chasing, GhoulState.WindingUp });
        Assert.Equal(MapTravelBlock.Hunted, seen.MapTravelBlockOf(seen.Player));
        AssertRefused(() => WithGhoul(SeenHall), 0);

        seen.Ghouls[0].TakeDamage(10_000, []);

        Assert.Equal(MapTravelBlock.None, seen.MapTravelBlockOf(seen.Player));
        AssertTravels(seen, 0);
    }

    // The ghoul's place in SeenHall, taken by another enemy.
    private static GameWorld WithInTheGhoulsPlace(string kind) => PastTheStart(kind switch
    {
        "bat" => LevelParser.Parse(SeenHall.Replace('G', 'B')),
        "crossbow skeleton" => LevelParser.Parse(SeenHall.Replace('G', '.')).WithEnemies([], [], null, null, [(2, 5)]),
        _ => LevelParser.Parse(SeenHall.Replace('G', '.')).WithEnemies([], [], null, [(2, 5)]),
    });

    [Theory]
    [InlineData("bat")]
    [InlineData("crypt warden")]
    public void A_bat_or_a_crypt_warden_that_has_seen_the_player_holds_them_until_it_is_dead(string kind)
    {
        var seen = WithInTheGhoulsPlace(kind);
        var enemy = Assert.Single(seen.Enemies);
        Assert.Equal(kind == "bat" ? typeof(Bat) : typeof(CryptWarden), enemy.GetType());
        Assert.Equal(MapTravelBlock.Hunted, seen.MapTravelBlockOf(seen.Player));
        AssertRefused(() => WithInTheGhoulsPlace(kind), 0);

        enemy.TakeDamage(10_000, []);

        Assert.Equal(MapTravelBlock.None, seen.MapTravelBlockOf(seen.Player));
        AssertTravels(seen, 0);
    }

    // Issue #334: whether it takes aim or runs away - it knows of the player.
    [Fact]
    public void A_crossbow_skeleton_that_has_seen_the_player_holds_them_until_it_is_dead()
    {
        var seen = WithInTheGhoulsPlace("crossbow skeleton");
        var skeleton = Assert.IsType<CrossbowSkeleton>(Assert.Single(seen.Enemies));
        Assert.NotEqual(CrossbowSkeletonState.Lurking, skeleton.State);
        Assert.Equal(MapTravelBlock.Hunted, seen.MapTravelBlockOf(seen.Player));
        AssertRefused(() => WithInTheGhoulsPlace("crossbow skeleton"), 0);

        skeleton.TakeDamage(10_000, []);

        Assert.Equal(MapTravelBlock.None, seen.MapTravelBlockOf(seen.Player));
        AssertTravels(seen, 0);
    }

    // Two rooms with a wall between them: one player in the upper one with the enemy, another in the lower one.
    private const string TwoRooms = "#####\n#.P.#\n#...#\n#...#\n#####\n#...#\n#####";

    // Co-op: a world holds one player today (GameWorld.Players), so this drives the enemy's own tick with two and asks it
    // what the travel rule asks it.
    [Theory]
    [InlineData("ghoul")]
    [InlineData("bat")]
    [InlineData("crypt warden")]
    [InlineData("crossbow skeleton")]
    public void An_enemy_after_another_player_is_not_after_this_one(string kind)
    {
        var level = LevelParser.Parse(TwoRooms);
        var hunted = new Player(level, new Random(0), balance: Balance.Default);
        var other = new Player(level, new Random(0), balance: Balance.Default);
        other.PlaceAt(level.CellCenter(2, 5));
        Player[] players = [other, hunted];
        var at = level.CellCenter(2, 3);
        IEnemy enemy;
        switch (kind)
        {
            case "ghoul":
                var ghoul = new Ghoul(1, at, -Vector3.UnitZ);
                ghoul.Act(level, players, [], []);
                enemy = ghoul;
                break;
            case "bat":
                var bat = new Bat(1, at, new Random(1));
                bat.Act(level, players, []);
                enemy = bat;
                break;
            case "crossbow skeleton":
                var skeleton = new CrossbowSkeleton(1, at, -Vector3.UnitZ);
                skeleton.Act(level, players, [], []);
                enemy = skeleton;
                break;
            default:
                var warden = new CryptWarden(1, at, -Vector3.UnitZ);
                warden.Act(level, players, [], []);
                enemy = warden;
                break;
        }

        Assert.True(enemy.HasNoticed(hunted));
        Assert.False(enemy.HasNoticed(other));

        enemy.TakeDamage(1, []);   // hit by whoever: it keeps after the one it chose

        Assert.True(enemy.HasNoticed(hunted));
        Assert.False(enemy.HasNoticed(other));
    }

    [Fact]
    public void An_enemy_that_has_not_seen_the_player_does_not_hold_them()
    {
        var world = WithGhoul(WalledHall);
        Assert.Equal(GhoulState.Lurking, world.Ghouls[0].State);

        Assert.Equal(MapTravelBlock.None, world.MapTravelBlockOf(world.Player));
        AssertTravels(world, 0);
    }

    [Fact]
    public void An_enemy_that_was_hit_is_after_the_player_before_it_has_looked_for_them()
    {
        static GameWorld Hit()
        {
            var world = WithGhoul(WalledHall);
            world.Ghouls[0].TakeDamage(1, []);
            return world;
        }

        var world = Hit();
        Assert.Equal(GhoulState.Lurking, world.Ghouls[0].State);
        Assert.Equal(MapTravelBlock.Hunted, world.MapTravelBlockOf(world.Player));
        AssertRefused(Hit, 0);
    }

    // An antechamber with a teleporter, the boss door, and Gorm's room beyond it.
    private const string BossMap = "#.P..#\n##..##\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#...T#";

    private static List<(int X, int Z)> Rows(int from, int to, int width) =>
        Enumerable.Range(from, to - from + 1).SelectMany(z => Enumerable.Range(1, width).Select(x => (x, z))).ToList();

    // Teleporter 0 in the antechamber (on the start), teleporter 1 in the corner of it.
    private static GameWorld BeforeGorm()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Antechamber, "antechamber", 0, 0, 6, 1, 0, Rows(0, 0, 4), [], []),
            new(1, RoomKind.Boss, "boss", 0, 2, 6, 8, 1, Rows(2, 9, 4), [(4, 9)], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(3, 1)] }];
        TeleporterPlan[] teleporters = [new(2, 0, 0, TeleporterSite.BossGate), new(4, 0, 0, TeleporterSite.BossGate)];
        var world = new GameWorld(LevelParser.Parse(BossMap), 1, Balance.Default, doors, rooms, teleporters: teleporters);
        world.Tick(PlayerInput.None);
        world.Teleporters[1].Unlock();
        Assert.True(world.Teleporters[0].IsUnlocked);
        return world;
    }

    [Fact]
    public void A_sleeping_boss_does_not_hold_the_player_a_woken_one_does()
    {
        var world = BeforeGorm();
        Assert.NotNull(world.Gorm);
        Assert.True(world.IsAsleep(world.Gorm!));
        Assert.Equal(MapTravelBlock.None, world.MapTravelBlockOf(world.Player));

        static GameWorld Woken()
        {
            var woken = BeforeGorm();
            Run(woken, PressF, 1);
            Run(woken, Forward, 240, () => woken.Rooms[1].IsSealed);
            Assert.True(woken.Rooms[1].IsSealed);
            Assert.False(woken.IsAsleep(woken.Gorm!));
            return woken;
        }

        var sealedIn = Woken();
        Assert.Equal(MapTravelBlock.SealedRoom, sealedIn.MapTravelBlockOf(sealedIn.Player));
        AssertRefused(Woken, 1);
    }

    // From the antechamber a shot through the open boss door wakes Gorm without sealing anything, so only the hunt can
    // refuse the journey - for a single player in a generated level the case where it matters.
    [Fact]
    public void Gorm_woken_by_a_shot_from_outside_holds_the_player_although_no_room_is_sealed()
    {
        static GameWorld Shot()
        {
            var world = BeforeGorm();
            Run(world, PressF, 1);
            Run(world, PlayerInput.None, 60);   // the door swings open
            var gorm = world.Gorm!;
            Assert.True(world.IsAsleep(gorm));
            var aim = Vector3.Normalize(gorm.Body.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f) - world.Player.EyePosition);
            world.Player.Look(PlayerInput.None with
            {
                Look = new Vector2(
                    -(MathF.Atan2(aim.X, aim.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                    -(MathF.Asin(aim.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
            });
            Run(world, PlayerInput.None with { Shoot = true }, 1);
            Run(world, PlayerInput.None, 1);
            Assert.False(world.IsAsleep(gorm));
            Assert.DoesNotContain(world.Rooms, room => room.IsSealed);
            return world;
        }

        var shot = Shot();
        Assert.Equal(TravelState.Ready, shot.MapTravelChoices(shot.Player).Single(choice => choice.Teleporter.Id == 1).State);
        Assert.Equal(MapTravelBlock.Hunted, shot.MapTravelBlockOf(shot.Player));
        AssertRefused(Shot, 1);

        shot.Gorm!.TakeDamage(shot.Gorm.Health, []);

        Assert.Equal(MapTravelBlock.None, shot.MapTravelBlockOf(shot.Player));
        AssertTravels(shot, 1);
    }

    // As in TeleporterTests: start room, door, a combat room with one ghoul, door, corridor. Teleporter 0 on the start,
    // teleporter 1 inside the combat room.
    private const string Arena = "#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#...#";

    // The player walked into the combat room, which sealed in this tick: its ghoul is still coming out.
    private static GameWorld JustSealedIn()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0, 3), [], []),
            new(1, RoomKind.Combat, "middle", 0, 2, 5, 4, 1, Rows(2, 5, 3), [(2, 4)], []),
            new(2, RoomKind.Corridor, "corridor", 0, 7, 5, 2, 2, Rows(7, 8, 3), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South)];
        TeleporterPlan[] teleporters = [new(2, 0, 0, TeleporterSite.Start), new(2, 3, 1, TeleporterSite.BossGate)];
        var world = new GameWorld(LevelParser.Parse(Arena), 1, Balance.Default, doors, rooms, teleporters: teleporters);
        Run(world, PressF, 1);
        Run(world, Forward, 240, () => world.Rooms[1].IsSealed);
        Assert.True(world.Rooms[1].IsSealed);
        Assert.True(world.Teleporters[0].IsUnlocked);
        return world;
    }

    [Fact]
    public void Out_of_a_sealed_room_the_map_carries_nobody_even_before_an_enemy_has_seen_them()
    {
        var world = JustSealedIn();
        Assert.Equal(GhoulState.Lurking, world.Ghouls[0].State);
        Assert.Equal(MapTravelBlock.SealedRoom, world.MapTravelBlockOf(world.Player));
        AssertRefused(JustSealedIn, 0);

        // Counter-check: the same place works once the room is cleared.
        world.Ghouls[0].TakeDamage(10_000, []);
        Run(world, PlayerInput.None, 60, () => !world.Rooms[1].IsSealed);
        Assert.False(world.Rooms[1].IsSealed);
        AssertTravels(world, 0);
    }

    // A combat room without doors: walked in it seals, walked out again the fight behind goes on (co-op seals a
    // destination the same way).
    private const string OpenArena = "#####\n#.P.#\n#...#\n#...#\n#...#\n#...#\n#...#\n#.G.#\n#####";

    [Fact]
    public void A_destination_in_a_sealed_room_is_shown_as_sealed_on_the_map()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 1, 5, 2, 0, Rows(1, 2, 3), [], []),
            new(1, RoomKind.Combat, "middle", 0, 3, 5, 5, 1, Rows(3, 7, 3), [(2, 7)], []),
        ];
        TeleporterPlan[] teleporters = [new(2, 1, 0, TeleporterSite.Start), new(2, 3, 1, TeleporterSite.BossGate) { Facing = new Vector2(0f, -1f) }];
        var world = new GameWorld(LevelParser.Parse(OpenArena), 1, Balance.Default, [], rooms, teleporters: teleporters);
        Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);
        Run(world, Forward with { Move = new Vector2(0f, -1f) }, 240, () => world.TeleporterUnder(world.Player) is not null);
        Assert.True(world.Rooms[1].IsSealed);

        var choice = world.MapTravelChoices(world.Player).Single(entry => entry.Teleporter.Id == 1);
        Assert.Equal(TravelState.Sealed, choice.State);
        world.Tick(To(1));
        Assert.DoesNotContain(world.Events, e => e is PlayerTeleported);
    }

    [Fact]
    public void The_teleporter_under_the_feet_is_refused_although_another_one_is_free()
    {
        static GameWorld OnTeleporterOne()
        {
            var world = HallWorld();
            Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);
            world.Tick(OpenMap);
            return world;
        }

        var there = OnTeleporterOne();
        Assert.Equal(MapTravelBlock.None, there.MapTravelBlockOf(there.Player));
        Assert.Equal(TravelState.Here, there.MapTravelChoices(there.Player).Single(choice => choice.Teleporter.Id == 1).State);
        AssertRefused(OnTeleporterOne, 1);

        AssertTravels(there, 0);
    }

    // OpenArena with a wall in the combat room: its ghoul never sees anybody, and the room stays sealed behind a player
    // who walks out again. So neither the player's own room nor a hunt refuses anything, only the destination does -
    // the way another player's fight seals it in co-op.
    private const string HiddenArena = "#####\n#.P.#\n#...#\n#...#\n#...#\n#####\n#.G.#\n#####";

    private static GameWorld OutOfTheSealedRoomAgain()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 1, 5, 2, 0, Rows(1, 2, 3), [], []),
            new(1, RoomKind.Combat, "middle", 0, 3, 5, 4, 1, [.. Rows(3, 4, 3), .. Rows(6, 6, 3)], [(2, 6)], []),
        ];
        TeleporterPlan[] teleporters = [new(2, 1, 0, TeleporterSite.Start), new(2, 3, 1, TeleporterSite.BossGate) { Facing = new Vector2(0f, -1f) }];
        var level = LevelParser.Parse(HiddenArena);
        var world = new GameWorld(level, 1, Balance.Default, [], rooms, teleporters: teleporters);
        Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);
        Run(world, Forward with { Move = new Vector2(0f, -1f) }, 240, () => world.Player.Position.Z < level.CellCenter(2, 2).Z);
        Run(world, PlayerInput.None, 30);   // coming to a halt
        Assert.True(world.Rooms[1].IsSealed);
        Assert.Null(world.TeleporterUnder(world.Player));
        world.Tick(OpenMap);
        return world;
    }

    [Fact]
    public void A_destination_in_a_sealed_room_is_refused_to_a_player_outside_of_it()
    {
        var outside = OutOfTheSealedRoomAgain();
        Assert.Equal(MapTravelBlock.None, outside.MapTravelBlockOf(outside.Player));
        Assert.Equal(TravelState.Sealed, outside.MapTravelChoices(outside.Player).Single(choice => choice.Teleporter.Id == 1).State);
        AssertRefused(OutOfTheSealedRoomAgain, 1);

        // Counter-check: the free destination works, and the sealed one does once its room is cleared.
        var cleared = OutOfTheSealedRoomAgain();
        cleared.Ghouls[0].TakeDamage(10_000, []);
        Run(cleared, PlayerInput.None, 60, () => !cleared.Rooms[1].IsSealed);
        AssertTravels(cleared, 1);
        AssertTravels(outside, 0);
    }

    [Fact]
    public void An_attack_in_the_travel_tick_happens_here_and_the_journey_is_refused()
    {
        var asked = PastTheTeleporters();
        var notAsked = PastTheTeleporters();

        asked.Tick(To(0) with { Shoot = true });
        notAsked.Tick(PlayerInput.None with { Shoot = true });

        Assert.Contains(asked.Events, e => e is ShotFired);
        Assert.DoesNotContain(asked.Events, e => e is PlayerTeleported);
        Assert.Equal(notAsked.Events, asked.Events);
    }

    [Fact]
    public void Both_ways_of_travelling_in_one_tick_make_one_journey()
    {
        var world = HallWorld();
        Run(world, Forward, 240, () => world.Teleporters[1].IsUnlocked);

        world.Tick(To(1) with { TeleportTo = 0 });

        Assert.Equal(0, Assert.Single(world.Events.OfType<PlayerTeleported>()).ToId);
    }

    [Fact]
    public void The_same_inputs_give_the_same_journey_tick_for_tick()
    {
        static List<(Vector3 Position, GameEvent[] Events)> Play()
        {
            var world = HallWorld();
            var steps = new List<(Vector3, GameEvent[])>();
            for (var tick = 0; tick < 200; tick++)
            {
                var input = tick < 90 ? Forward : tick == 100 ? OpenMap : tick == 110 ? To(0) : PlayerInput.None;
                world.Tick(input);
                steps.Add((world.Player.Position, [.. world.Events]));
            }

            Assert.Contains(steps, step => step.Item2.Any(e => e is PlayerTeleported));
            return steps;
        }

        var first = Play();
        var second = Play();

        Assert.Equal(first.Select(step => step.Position), second.Select(step => step.Position));
        Assert.Equal(first.SelectMany(step => step.Events), second.SelectMany(step => step.Events));
    }
}
