using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The third attack of the crypt warden (issue #1567): it calls ghouls out of the floor of its sealed room. Everything runs
/// through real ticks of a world; only the pause between two calls is shortened where a test is not about it.
/// </summary>
public partial class CryptWardenSummonTests
{
    private const int Second = SimulationClock.TicksPerSecond;
    private const int Width = 11;

    private static readonly LevelZero LevelZero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;

    /// <summary>The player and the enemies survive everything; the warden stays where it is and does nothing but call, one second after it woke.</summary>
    private static readonly Balance OnlyCalls = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with
        {
            MaxHealth = 1_000_000, Speed = 0.01f, AttackReach = 0.01f, RingTriggerRange = 0.01f, SummonInterval = 1f,
        },
    };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    /// <summary>
    /// A bare combat room without doors: the player at one end, the wardens two cells before it. It seals in the first tick.
    /// With <paramref name="blindAlley"/> its far half is an alley one cell wide. Only a <paramref name="kind"/> that is an arena seals.
    /// </summary>
    private static GameWorld Hall(
        Balance balance, int seed = 1, int depth = 16, int wardens = 1, bool isRoom = true, bool blindAlley = false, Func<Level, Level>? furnish = null,
        RoomKind kind = RoomKind.Combat, IReadOnlyList<ChestPlan>? chests = null, IReadOnlyList<TeleporterPlan>? teleporters = null, WellPlan? well = null)
    {
        var map = string.Join('\n', Enumerable.Range(0, depth).Select(z => string.Concat(Enumerable.Range(0, Width).Select(x =>
            !IsFloor(x, z) ? '#' : x == Width / 2 && z == 1 ? 'P' : '.'))));
        var level = LevelParser.Parse(map).WithEnemies([], [], null, Enumerable.Range(0, wardens).Select(i => ((Width / 2) + (2 * i), 3)).ToList());
        level = furnish?.Invoke(level) ?? level;
        var floor = (from x in Enumerable.Range(0, Width) from z in Enumerable.Range(0, depth) where IsFloor(x, z) select (x, z)).ToList();
        PlacedRoom[] rooms = isRoom ? [new(0, kind, "test", 0, 0, Width, depth, 0, floor, [], [])] : [];
        return new GameWorld(level, seed, balance, rooms: rooms, chests: chests, well: well, teleporters: teleporters);

        bool IsFloor(int x, int z) =>
            x > 0 && z > 0 && x < Width - 1 && z < depth - 1 && (!blindAlley || z < depth / 2 || x == Width / 2);
    }

    /// <summary>The warden at the end of the blind alley, the player in it, so many metres before the warden.</summary>
    private static void PutAtTheEndOfTheAlley(GameWorld world, float toPlayer)
    {
        world.CryptWardens[0].PlaceAt(world.Level.CellCenter(Width / 2, 14));
        world.Player.PlaceAt(world.CryptWardens[0].Position - new Vector3(0f, 0f, toPlayer));
    }

    private static bool Announces(GameWorld world) => world.CryptWardens.Any(warden => warden.IsAnnouncingSummon);

    private static bool Called(GameWorld world) => world.Events.OfType<CryptWardenSummoned>().Any();

    private static void UntilAnnounced(GameWorld world) =>
        Assert.True(RunUntil(world, PlayerInput.None, 60 * Second, w => w.Events.OfType<CryptWardenSummonWindUp>().Any()), "It never announced a call.");

    private static List<Ghoul> UntilCalled(GameWorld world, int maxTicks = 60 * Second)
    {
        Assert.True(RunUntil(world, PlayerInput.None, maxTicks, Called), "It never called.");
        var ids = world.Events.OfType<CryptWardenSummoned>().SelectMany(call => call.GhoulIds).ToList();
        return ids.Select(id => world.Ghouls.Single(ghoul => ghoul.Id == id)).ToList();
    }

    private static void Kill(IEnemy enemy) => enemy.TakeDamage(2_000_000, new List<GameEvent>());

    private static (int X, int Z) Cell(Vector3 place) => Level.ToGrid(place.X, place.Z);

    [Fact]
    public void The_first_call_comes_after_the_pause_and_a_fixed_announcement_and_brings_three()
    {
        var world = Hall(OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonInterval = Values.SummonInterval } });
        var warden = world.CryptWardens[0];
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => warden.State == CryptWardenState.Advancing));

        var wait = 0;
        while (!Announces(world))
        {
            world.Tick(PlayerInput.None);
            Assert.True(++wait < 30 * Second, "It never announced a call.");
        }

        Assert.InRange(wait, Ticks(Values.SummonInterval) - 1, Ticks(Values.SummonInterval) + 1);
        Assert.Equal(Ticks(Values.SummonWindUpTime), Assert.Single(world.Events.OfType<CryptWardenSummonWindUp>()).TicksToCall);
        Assert.Empty(world.Ghouls);

        var last = warden.SummonProgress;
        for (var tick = 1; tick < Ticks(Values.SummonWindUpTime); tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.True(warden.SummonProgress > last, "The announcement stands still.");
            last = warden.SummonProgress;
            Assert.False(Called(world));
        }

        world.Tick(PlayerInput.None);
        var call = Assert.Single(world.Events.OfType<CryptWardenSummoned>());
        Assert.Equal(warden.Id, call.WardenId);
        Assert.Equal(3, call.GhoulIds.Count);
        Assert.All(world.Ghouls, ghoul => Assert.True(ghoul.Emergence.IsEmerging));
        Assert.Equal(CryptWardenState.Recovering, warden.State);
    }

    [Fact]
    public void Called_ghouls_come_for_the_player_and_strike()
    {
        var world = Hall(OnlyCalls);
        UntilCalled(world);

        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, w => w.Events.OfType<GhoulStruck>().Any()), "No called ghoul ever struck.");
    }

    [Fact]
    public void A_stun_breaks_the_call_off_and_it_tries_again()
    {
        var world = Hall(OnlyCalls);
        UntilAnnounced(world);
        RunTicks(world, PlayerInput.None, Ticks(Values.SummonWindUpTime) / 2);

        Assert.True(world.ApplyStatus(world.CryptWardens[0], StatusKind.Stun, world.Player));
        world.Tick(PlayerInput.None);
        Assert.False(Announces(world), "The stun only held the call up.");
        var events = Run(world, PlayerInput.None, Ticks(Values.SummonWindUpTime), () => Announces(world));

        Assert.False(events.OfType<CryptWardenSummoned>().Any());
        Assert.Empty(world.Ghouls);
        Assert.Equal(3, UntilCalled(world).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_charged_blow_counters_the_call_only_at_its_end(bool inTheWindow)
    {
        // One second is enough for the full charge before the call is announced.
        var world = Hall(OnlyCalls);
        var warden = world.CryptWardens[0];
        var held = PlayerInput.None with { Melee = true };
        void Tick(PlayerInput input)
        {
            PhotoStudio.Face(world.Player, warden.Position + new Vector3(0f, 1f, 0f));
            world.Tick(input);
        }

        for (var tick = 0; !Announces(world); tick++)
        {
            Assert.True(tick < 10 * Second, "It never announced a call.");
            Tick(held);
        }

        // Only now: a warden that comes out next to a player comes out somewhere else.
        world.Player.PlaceAt(warden.Position - new Vector3(0f, 0f, 1.5f));
        var before = inTheWindow ? Ticks(Values.SummonWindUpTime) - 5 : Ticks(Values.SummonWindUpTime) / 2;
        for (var tick = 1; tick < before; tick++)
        {
            Tick(held);
        }

        Assert.Equal(inTheWindow, warden.CounterWindow.IsOpen);
        Tick(PlayerInput.None);
        Assert.Contains(world.Events, e => e is TargetHitBy hit && hit.TargetId == warden.Id);

        Assert.Equal(inTheWindow, world.Events.OfType<EnemyCountered>().Any());
        Assert.Equal(inTheWindow, world.Events.OfType<CryptWardenSummonBroken>().Any());
        Assert.Equal(!inTheWindow, warden.IsAnnouncingSummon);
    }

    [Fact]
    public void A_stagger_keeps_it_from_beginning_but_does_not_break_a_running_call()
    {
        var lasting = Balance.Default.Stagger.Heavy with { Seconds = 3f };
        var world = Hall(OnlyCalls);
        var warden = world.CryptWardens[0];
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => warden.State == CryptWardenState.Advancing));
        Assert.True(((IEnemy)warden).Stagger.TryStart(lasting, 0));
        Assert.DoesNotContain(Run(world, PlayerInput.None, Ticks(3f) - 2), e => e is CryptWardenSummonWindUp);

        UntilAnnounced(world);
        ((IEnemy)warden).Stagger.Start(lasting, 0);
        Assert.Equal(3, UntilCalled(world, Ticks(Values.SummonWindUpTime)).Count);
    }

    [Fact]
    public void The_death_of_its_target_breaks_the_call_off()
    {
        var world = Hall(OnlyCalls);
        UntilAnnounced(world);
        world.Hurt(world.Player, 1_000_000);

        var events = Run(world, PlayerInput.None, 5 * Second);

        Assert.Single(events.OfType<CryptWardenSummonBroken>());
        Assert.Empty(world.Ghouls);
    }

    [Fact]
    public void Its_own_death_breaks_the_call_off()
    {
        var world = Hall(OnlyCalls);
        UntilAnnounced(world);
        Kill(world.CryptWardens[0]);

        Assert.DoesNotContain(Run(world, PlayerInput.None, 5 * Second), e => e is CryptWardenSummoned);
        Assert.Empty(world.Ghouls);
        Assert.True(world.Rooms[0].IsCleared);
    }

    [Fact]
    public void At_most_three_live_at_once_and_the_next_call_fills_up()
    {
        var world = Hall(OnlyCalls);
        var first = UntilCalled(world);
        Assert.Equal(3, first.Count);

        // All three live: it does not even announce another call.
        Assert.DoesNotContain(Run(world, PlayerInput.None, 10 * Second), e => e is CryptWardenSummonWindUp);

        Kill(first[0]);
        Kill(first[1]);
        Assert.Equal(2, UntilCalled(world).Count);
        Assert.Equal(3, world.Ghouls.Count(ghoul => !ghoul.IsDead));
    }

    [Fact]
    public void Between_two_calls_lies_at_least_the_pause()
    {
        var world = Hall(OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonInterval = Values.SummonInterval } });
        UntilCalled(world).ForEach(Kill);
        var called = world.Ticks;
        UntilCalled(world);

        Assert.InRange(
            world.Ticks - called, Ticks(Values.SummonInterval), Ticks(Values.SummonInterval) + Ticks(Values.SummonWindUpTime) + 2);
    }

    [Fact]
    public void Without_a_place_it_does_not_announce_and_fights_on()
    {
        // No place in the whole hall is as far from the player as they must stay.
        var values = Tough.CryptWarden with { MaxHealth = 1_000_000, SummonInterval = 1f, SummonPlayerDistance = 100f };
        var world = Hall(Tough with { CryptWarden = values }, depth: 9);
        var events = Run(world, PlayerInput.None, 30 * Second);

        Assert.DoesNotContain(events, e => e is CryptWardenSummonWindUp);
        Assert.True(events.OfType<CryptWardenStruck>().Count() > 3, "It hardly struck.");
    }

    [Fact]
    public void If_the_places_vanish_during_the_announcement_nobody_comes_and_it_goes_on()
    {
        var world = Hall(OnlyCalls, blindAlley: true);
        var warden = world.CryptWardens[0];
        UntilAnnounced(world);
        PutAtTheEndOfTheAlley(world, toPlayer: Values.SummonRingMin + Values.SummonPlayerDistance - 0.3f);

        Assert.Empty(UntilCalled(world, Ticks(Values.SummonWindUpTime)));

        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => warden.State == CryptWardenState.Advancing), "It hangs.");
        Assert.DoesNotContain(Run(world, PlayerInput.None, 5 * Second), e => e is CryptWardenSummonWindUp);
        warden.PlaceAt(world.Level.CellCenter(Width / 2, 5));
        Assert.Equal(3, UntilCalled(world).Count);
    }

    [Fact]
    public void With_room_for_one_only_one_comes()
    {
        // At the end of an alley the player leaves a strip of the ring free: too little for two bodies.
        var world = Hall(OnlyCalls, blindAlley: true);
        var warden = world.CryptWardens[0];
        UntilAnnounced(world);
        PutAtTheEndOfTheAlley(world, toPlayer: Values.SummonRingMin + Values.SummonPlayerDistance + 0.3f);

        var ghoul = Assert.Single(UntilCalled(world, Ticks(Values.SummonWindUpTime)));
        Assert.InRange(FlatDistance(ghoul.Position, warden.Position), Values.SummonRingMin - 0.001f, Values.SummonRingMin + 0.3f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_room_is_cleared_only_when_the_called_ghouls_are_dead_too(bool wardenFirst)
    {
        var world = Hall(OnlyCalls);
        var ghouls = UntilCalled(world);
        if (wardenFirst)
        {
            Kill(world.CryptWardens[0]);
        }

        Kill(ghouls[0]);
        Kill(ghouls[1]);
        RunTicks(world, PlayerInput.None, 5 * Second);
        Assert.False(ghouls[2].IsDead);
        Assert.False(world.Rooms[0].IsCleared);

        // A living warden has filled up by now.
        world.Ghouls.ToList().ForEach(Kill);
        Kill(world.CryptWardens[0]);
        world.Tick(PlayerInput.None);
        Assert.True(world.Rooms[0].IsCleared);
    }

    /// <summary>One swing that kills three ghouls side by side: called ones or the same ones of the level.</summary>
    private static (List<GameEvent> Events, GameWorld World) KillThree(bool called)
    {
        var balance = OnlyCalls with
        {
            Ghoul = OnlyCalls.Ghoul with { MaxHealth = 1 },
            Blade = OnlyCalls.Blade with { Angle = 180, Range = 6 },
            Drops = OnlyCalls.Drops with { GhoulChance = 1f },
            Silver = OnlyCalls.Silver with { GhoulChance = 1f },
        };
        var world = Hall(balance);
        List<Ghoul> ghouls;
        if (called)
        {
            ghouls = UntilCalled(world);
        }
        else
        {
            var level = world.Level.WithEnemies([(2, 12), (4, 12), (6, 12)], [], null, []);
            world = new GameWorld(level, 1, balance);
            ghouls = [.. world.Ghouls];
        }

        RunTicks(world, PlayerInput.None, Ticks(balance.Difficulty.EmergeTime) + 2);
        var before = world.Player.Position + new Vector3(0f, 0f, 1.6f);
        for (var i = 0; i < 3; i++)
        {
            ghouls[i].PlaceAt(before + new Vector3(1.2f * (i - 1), 0f, 0f));
        }

        PhotoStudio.Face(world.Player, before + new Vector3(0f, 1f, 0f));
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 30));
        Assert.Equal(3, events.OfType<GhoulDied>().Count());
        return (events, world);
    }

    [Fact]
    public void Called_ghouls_give_neither_experience_nor_a_multi_kill_nor_loot()
    {
        var (events, world) = KillThree(called: true);
        Assert.Empty(events.OfType<ExperienceGained>());
        Assert.Empty(events.OfType<MultiKill>());
        Assert.Empty(world.Loot);

        // The same swing at ghouls of the level gives all three - or the lines above prove nothing.
        var (usual, usualWorld) = KillThree(called: false);
        Assert.NotEmpty(usual.OfType<ExperienceGained>());
        Assert.NotEmpty(usual.OfType<MultiKill>());
        Assert.NotEmpty(usualWorld.Loot);
    }

    [Fact]
    public void Two_wardens_in_one_room_call_three_each_on_cells_of_their_own()
    {
        var world = Hall(OnlyCalls, wardens: 2);
        RunTicks(world, PlayerInput.None, 10 * Second);

        Assert.Equal(6, world.Ghouls.Count);
        Assert.Equal(6, world.Ghouls.Select(ghoul => ghoul.Id).Distinct().Count());
        Assert.Equal(world.Enemies.Count(), world.Enemies.Select(enemy => enemy.Id).Distinct().Count());
        Assert.All(world.CryptWardens, warden => Assert.Equal(3, world.Ghouls.Count(ghoul => ghoul.SummonedBy == warden.Id)));

        Kill(world.CryptWardens[0]);
        world.Ghouls.Where(ghoul => ghoul.SummonedBy == world.CryptWardens[0].Id).ToList().ForEach(Kill);
        RunTicks(world, PlayerInput.None, 10 * Second);
        Assert.Equal(6, world.Ghouls.Count);
    }

    [Fact]
    public void Two_wardens_that_call_in_the_same_tick_take_different_cells()
    {
        var world = Hall(OnlyCalls, wardens: 2);
        var places = UntilCalled(world).Select(ghoul => Cell(ghoul.Position)).ToList();

        Assert.Equal(6, places.Count);
        Assert.Equal(6, places.Distinct().Count());
        AssertClearOfEachOther(world);
    }

    [Fact]
    public void The_same_seed_calls_to_the_same_places_and_another_one_to_others()
    {
        static string Places(int seed) => string.Join(' ', UntilCalled(Hall(OnlyCalls, seed)).Select(ghoul => Cell(ghoul.Position)));

        Assert.Equal(Places(3), Places(3));
        Assert.True(Enumerable.Range(1, 8).Select(Places).Distinct().Count() > 4, "The seed hardly matters.");
    }

    [Fact]
    public void Outside_a_sealed_room_it_never_calls()
    {
        var world = Hall(OnlyCalls, isRoom: false);
        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.Equal(CryptWardenState.Advancing, world.CryptWardens[0].State);
        Assert.DoesNotContain(events, e => e is CryptWardenSummonWindUp);
    }

    [Theory]
    [InlineData(RoomKind.Combat, true)]
    [InlineData(RoomKind.Corridor, false)]
    public void In_a_room_that_does_not_seal_it_never_calls(RoomKind kind, bool seals)
    {
        // The same hall, the warden in it from the start and after the player: only the seal is missing.
        var world = Hall(OnlyCalls, kind: kind);
        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.Contains(world.CryptWardens[0], world.Rooms[0].Enemies);
        Assert.Equal(seals, world.Rooms[0].IsSealed);
        Assert.Equal(seals, events.Any(e => e is CryptWardenSummonWindUp));
        Assert.Equal(seals, events.Any(e => e is CryptWardenSummoned));
        if (!seals)
        {
            Assert.Equal(CryptWardenState.Advancing, world.CryptWardens[0].State);
        }
    }

    [Fact]
    public void In_real_rooms_they_rise_on_free_floor_of_the_room_in_the_ring_and_not_beside_the_player()
    {
        var balance = OnlyCalls;
        var calls = 0;
        var came = 0;
        var without = new List<string>();
        for (var seed = 0; seed < 14; seed++)
        {
            var world = LevelZero.NewRun(seed, balance);
            foreach (var warden in world.CryptWardens)
            {
                var room = world.Rooms.Single(room => room.Kind == RoomKind.Combat && room.Enemies.Contains(warden));
                var others = room.Enemies.Where(enemy => enemy != warden).ToList();
                var start = room.Cells.Where(cell => !CharacterCollision.Overlaps(world.Level, world.Level.CellCenter(cell.X, cell.Z), 0.6f, 1.8f))
                    .OrderBy(cell => cell.X + cell.Z).First();
                world.Player.PlaceAt(world.Level.CellCenter(start.X, start.Z));
                Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, _ => room.IsSealed), "The room never sealed.");
                RunTicks(world, PlayerInput.None, Ticks(balance.Difficulty.EmergeTime) + 1);

                // The warden must see the player, or it goes for nobody and never calls: as near as a fight is, in its sight.
                var eyes = new Vector3(0f, 1.5f, 0f);
                var seen = room.Cells.Select(cell => world.Level.CellCenter(cell.X, cell.Z))
                    .Where(cell => !CharacterCollision.Overlaps(world.Level, cell, 0.6f, 1.8f) && LineOfSight.IsClear(world.Level, warden.Position + eyes, cell + eyes))
                    .MinBy(cell => MathF.Abs(FlatDistance(cell, warden.Position) - 3f));
                world.Player.PlaceAt(seen);
                if (!RunUntil(world, PlayerInput.None, 10 * Second, Called))
                {
                    without.Add($"seed {seed} {room.TemplateName}");
                    break; // no place in the ring: allowed, but rare
                }

                var ids = world.Events.OfType<CryptWardenSummoned>().Single().GhoulIds;
                calls++;
                came += ids.Count;
                var ghouls = ids.Select(id => world.Ghouls.Single(ghoul => ghoul.Id == id)).ToList();
                Assert.All(ghouls, ghoul =>
                {
                    Assert.Contains(Cell(ghoul.Position), room.Cells);
                    Assert.DoesNotContain(others, enemy => FlatDistance(enemy.Body.Position, ghoul.Position) < enemy.Body.Radius + BodySizes.Ghoul.Radius);
                    Assert.False(CharacterCollision.Overlaps(world.Level, ghoul.Position, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));
                    Assert.InRange(FlatDistance(ghoul.Position, warden.Position), Values.SummonRingMin - 0.001f, Values.SummonRingMax + 0.001f);
                    Assert.True(
                        FlatDistance(ghoul.Position, world.Player.Position) >= Values.SummonPlayerDistance - 0.001f, $"seed {seed}: a called ghoul rises beside the player.");
                });

                // At least one of them comes out, gets at the player and strikes. That each one could is not checked here.
                Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, w => w.Events.OfType<GhoulStruck>().Any(blow => ids.Contains(blow.GhoulId))), $"seed {seed}: no called ghoul came through.");
                break; // one room per run: the player now stands in it
            }
        }

        Assert.True(calls >= 10, $"Only {calls} calls. None in: {string.Join(", ", without)}");
        Assert.True(came >= calls * 2, $"Only {came} ghouls in {calls} calls.");
    }

    [Fact]
    // Issue #1567, verdict of 2026-12-28 ("for the call it raises both arms"): the call no longer borrows the pose of the
    // blow. The film of the call is as long as the announcement and the recovery of the balance, and it reaches the recovery
    // exactly when the ghouls rise.
    public void The_film_of_the_call_is_as_long_as_the_announcement_and_the_recovery_of_the_balance()
    {
        Assert.Equal((int)CryptWardenSwing.CallTicks, Ticks(Values.SummonWindUpTime));
        Assert.Equal((int)CryptWardenSwing.CallEndTick, Ticks(Values.SummonWindUpTime) + Ticks(Values.RecoverTime));
    }
}
