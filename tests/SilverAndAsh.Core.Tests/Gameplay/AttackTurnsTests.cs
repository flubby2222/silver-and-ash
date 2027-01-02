using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1403: the attacks of several enemies on one player land one after the other, everybody gets a turn, and one the
/// player cannot see attacks less often. The tests let the world run tick by tick with the shipped attacks
/// (<see cref="Balance.Default"/>; only the health is changed) and look at when they land.
/// </summary>
public class AttackTurnsTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly AttackTurnsBalance Values = Balance.Default.AttackTurns;
    private static readonly int Gap = Ticks(Values.Gap);
    private static readonly int BehindDelay = Ticks(Values.BehindDelay);

    /// <summary>Everybody survives everything.</summary>
    private static readonly Balance Lasting = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Tough.Bat with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000 },
    };

    private static readonly Balance NoRule = Lasting with { AttackTurns = new AttackTurnsBalance { Gap = 0f, BehindDelay = 0f } };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    /// <summary>A hall of 17 x 17 cells, the player in the middle at (8, 8), looking along +Z.</summary>
    private static GameWorld Hall(string enemies, Balance? balance = null, int seed = 1)
    {
        var hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
        (int, int)[] places = [(8, 10), (10, 10), (6, 10), (10, 8), (6, 8), (8, 6), (10, 6), (6, 6)];
        var cells = enemies.Select((kind, i) => (Kind: kind, Place: places[i])).ToList();
        (int, int)[] Of(char kind) => [.. cells.Where(each => each.Kind == kind).Select(each => each.Place)];
        return new GameWorld(LevelParser.Parse(hall).WithEnemies(Of('G'), Of('B'), null, Of('W')), seed, balance ?? Lasting);
    }

    /// <summary>The ticks in which something matching <paramref name="what"/> happened.</summary>
    private static List<(long Tick, GameEvent Event)> When(GameWorld world, int ticks, Func<GameEvent, bool> what, Func<GameWorld, PlayerInput>? input = null)
    {
        var seen = new List<(long, GameEvent)>();
        for (var i = 0; i < ticks; i++)
        {
            world.Tick(input?.Invoke(world) ?? PlayerInput.None);
            seen.AddRange(world.Events.Where(what).Select(each => (world.Ticks, each)));
        }

        return seen;
    }

    private static bool Lands(GameEvent e) => e is GhoulStruck or CryptWardenStruck or CryptWardenRingReleased or ProjectileHitPlayer or BatBit;

    private static long LeastGap(IEnumerable<long> ticks)
    {
        var sorted = ticks.Order().ToList();
        return sorted.Zip(sorted.Skip(1), (one, next) => next - one).Min();
    }

    private static void Face(GameWorld world, IEnemy enemy) =>
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));

    // ----- One after the other -----

    [Theory]
    [InlineData("GG")]
    [InlineData("GGGGG")]
    [InlineData("WW")]
    [InlineData("GGWW")]
    public void Blows_land_at_least_the_gap_apart(string enemies)
    {
        var blows = When(Hall(enemies), 40 * Second, Lands);

        Assert.True(blows.Count >= 10, $"only {blows.Count} blows");
        Assert.True(LeastGap(blows.Select(each => each.Tick)) >= Gap, $"{LeastGap(blows.Select(each => each.Tick))} ticks apart");
    }

    [Fact]
    public void Blows_land_at_least_the_gap_apart_while_the_player_runs_round()
    {
        // Half a second each way: they lose their reach and get it back again and again.
        var world = Hall("GGGGG");
        var blows = When(world, 60 * Second, Lands, w => PlayerInput.None with { Move = (w.Ticks / 30 % 4) switch { 0 => Vector2.UnitX, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => -Vector2.UnitY } });

        Assert.True(blows.Count >= 20, $"only {blows.Count} blows");
        Assert.True(LeastGap(blows.Select(each => each.Tick)) >= Gap);
    }

    [Theory]
    [InlineData("BB")]
    [InlineData("BBBB")]
    [InlineData("GGBB")]
    [InlineData("GGWBB")]
    public void Spits_and_bites_do_not_land_together_with_anything(string enemies)
    {
        // A bat flies on while it glows, so the way of its bolt can become a little longer or shorter than it was when it began.
        const int Drift = 4;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var landings = When(Hall(enemies, seed: seed), 40 * Second, Lands);

            Assert.Contains(landings, each => each.Event is ProjectileHitPlayer);
            Assert.Contains(landings, each => each.Event is BatBit);
            Assert.True(LeastGap(landings.Select(each => each.Tick)) >= Gap - Drift, $"seed {seed}: {LeastGap(landings.Select(each => each.Tick))} ticks apart");
        }
    }

    [Fact]
    public void Without_the_gap_they_strike_together()
    {
        // The counter-check of the tests above: the hall does bring them to the player at the same time.
        Assert.True(LeastGap(When(Hall("GGGGG", NoRule), 40 * Second, Lands).Select(each => each.Tick)) < 5);
        Assert.True(LeastGap(When(Hall("BBBB", NoRule), 40 * Second, Lands).Select(each => each.Tick)) < 5);
    }

    // ----- Everybody gets a turn -----

    [Theory]
    [InlineData("GGGGGGGG")]
    [InlineData("GGGGBBW")]
    public void Nobody_starves(string enemies)
    {
        var world = Hall(enemies);
        var begun = new Dictionary<int, List<long>>();
        foreach (var (tick, each) in When(world, 60 * Second, e => e is GhoulWindUp or BatSpitWindUp or BatScreeched or CryptWardenWindUp or CryptWardenRingWindUp))
        {
            var id = each switch
            {
                GhoulWindUp ghoul => ghoul.GhoulId,
                BatSpitWindUp spit => spit.BatId,
                BatScreeched screech => screech.BatId,
                CryptWardenWindUp blow => blow.WardenId,
                CryptWardenRingWindUp ring => ring.WardenId,
                _ => throw new InvalidOperationException(),
            };
            (begun.TryGetValue(id, out var list) ? list : begun[id] = []).Add(tick);
        }

        Assert.Equal(world.Enemies.Select(enemy => enemy.Id).Order(), begun.Keys.Order());
        foreach (var (id, ticks) in begun)
        {
            // Once round all the others, its own pause and the longer hold of one unseen.
            var longest = ticks.Append(world.Ticks).Zip(ticks.Prepend(4L * Second), (next, one) => next - one).Max();
            Assert.True(longest <= ((enemies.Length + 2) * Gap) + (4 * Second), $"enemy {id} held back {longest} ticks");
        }
    }

    [Theory]
    [InlineData("BBBGGG")]
    [InlineData("BBBWGG")]
    public void Nobody_on_the_floor_starves_while_the_player_walks(string enemies)
    {
        // Half a second along each side of a square: those on the floor lose their reach again and again, the bats never do.
        foreach (var seed in new[] { 1, 2, 3, 4, 5 })
        {
            var world = Hall(enemies, seed: seed);
            var last = world.Enemies.Where(enemy => enemy.WalksOnTheFloor).ToDictionary(enemy => enemy.Id, _ => 0L);
            Assert.Equal(3, last.Count);
            var longest = 0L;
            var begun = When(world, 60 * Second, e => e is GhoulWindUp or CryptWardenWindUp or CryptWardenRingWindUp, w => PlayerInput.None with
            {
                Move = (w.Ticks / 30 % 4) switch { 0 => Vector2.UnitY, 1 => Vector2.UnitX, 2 => -Vector2.UnitY, _ => -Vector2.UnitX },
            });
            foreach (var (tick, each) in begun)
            {
                var id = each switch { GhoulWindUp ghoul => ghoul.GhoulId, CryptWardenWindUp blow => blow.WardenId, CryptWardenRingWindUp ring => ring.WardenId, _ => throw new InvalidOperationException() };
                longest = Math.Max(longest, tick - last[id]);
                last[id] = tick;
            }

            longest = Math.Max(longest, last.Values.Max(tick => world.Ticks - tick));
            Assert.True(longest <= 12 * Second, $"seed {seed}: one held back {longest} ticks");
        }
    }

    [Fact]
    public void One_that_loses_its_reach_for_a_moment_keeps_its_place()
    {
        var world = Hall("GGG");
        var ghouls = world.Ghouls;
        var turns = new AttackTurns(Values);
        IReadOnlyList<Player> targets = [world.Player];

        // The first strikes, the second has to wait - and then asks no more.
        void SecondWaits(long now)
        {
            turns.Begin(now);
            Assert.True(turns.TryTake(ghouls[0], targets, 10));
            Assert.False(turns.TryTake(ghouls[1], targets, 10));
        }

        bool ThirdMay(long now)
        {
            turns.Begin(now);
            return turns.TryTake(ghouls[2], targets, 10);
        }

        var keeps = Ticks(Values.KeepPlaceTime);
        SecondWaits(100);
        Assert.False(ThirdMay(101));
        Assert.False(ThirdMay(100 + keeps));
        Assert.True(ThirdMay(101 + keeps));

        // A dead one keeps none.
        SecondWaits(1000);
        Assert.False(ThirdMay(1001));
        ghouls[1].TakeDamage(int.MaxValue, new List<GameEvent>());
        Assert.True(ThirdMay(1002));
    }

    [Fact]
    public void A_bat_among_many_dives_as_well_as_spits()
    {
        // A spit is due four times as often as a dive; it must not take every turn away from it.
        var world = Hall("GGGGGGB");
        var bat = world.Bats.Single();
        var attacks = When(world, 60 * Second, e => e is BatSpitWindUp or BatScreeched);

        Assert.True(attacks.Count(each => each.Event is BatSpitWindUp) >= 3, $"{attacks.Count} attacks of bat {bat.Id}");
        Assert.True(attacks.Count(each => each.Event is BatScreeched) >= 3, $"{attacks.Count(each => each.Event is BatScreeched)} dives of bat {bat.Id}");
    }

    [Fact]
    public void One_that_waits_prowls_round_the_player_and_stays_in_reach()
    {
        // Three have room all round the player; more of them stand whenever there is none (ProwlingTests).
        // Half a minute, for how often they meet depends on where they arrived (issue #1816).
        var world = Hall("GGG");
        RunTicks(world, PlayerInput.None, 4 * Second);

        var waited = 0;
        var stood = 0;
        for (var i = 0; i < 30 * Second; i++)
        {
            world.Tick(PlayerInput.None);
            foreach (var ghoul in world.Ghouls.Where(each => each.State == GhoulState.Chasing))
            {
                waited++;
                stood += (ghoul.Velocity with { Y = 0f }).Length() < 0.2f ? 1 : 0;
                Assert.True(FlatDistance(ghoul.Position, world.Player.Position) <= Balance.Default.Ghoul.AttackReach + 0.5f);
            }
        }

        Assert.True(waited > 15 * Second, $"only {waited} ticks of waiting");
        Assert.True(stood < waited / 4, $"stood still in {stood} of {waited} ticks");
    }

    [Theory]
    [InlineData("GGG", false)]
    [InlineData("GGG", true)]
    [InlineData("WWWW", false)]
    [InlineData("WWWW", true)]
    public void One_that_waits_goes_round_at_its_own_pace_and_looks_at_the_player(string enemies, bool chilled)
    {
        var world = Hall(enemies);
        RunTicks(world, PlayerInput.None, 8 * Second);
        var speed = enemies[0] == 'G' ? Balance.Default.Ghoul.Speed : Balance.Default.CryptWarden.Speed;
        var pace = speed * Values.WaitPace * (chilled ? 1f - Balance.Default.StatusEffects.GraveChill.Slow : 1f);

        var (waited, walked) = (0, 0);
        for (var i = 0; i < 20 * Second; i++)
        {
            if (chilled)
            {
                foreach (var enemy in world.Enemies)
                {
                    world.ApplyStatus(enemy, StatusKind.GraveChill, world.Player);
                }
            }

            var before = Ready(world);
            world.Tick(PlayerInput.None);
            foreach (var (id, (place, facing)) in Ready(world).Where(each => before.ContainsKey(each.Key)))
            {
                waited++;
                var towards = Vector3.Normalize((world.Player.Position - place) with { Y = 0f });
                Assert.True(Vector3.Dot(facing, towards) > 0.999f, $"enemy {id} looks past the player in tick {world.Ticks}");
                var went = FlatDistance(place, before[id].Place) * Second;
                Assert.True(went <= pace * 1.05f, $"enemy {id} goes {went:0.00} m/s in tick {world.Ticks}, its pace is {pace:0.00}");
                walked += went > pace * 0.95f ? 1 : 0;
            }
        }

        Assert.True(waited > 5 * Second, $"only {waited} ticks of waiting");
        Assert.True(walked > waited / 2, $"walked in only {walked} of {waited} ticks");

        // Those that could strike from where they are but for their turn, by their number.
        static Dictionary<int, (Vector3 Place, Vector3 Facing)> Ready(GameWorld world) => world.Ghouls
            .Where(each => each.State == GhoulState.Chasing && FlatDistance(each.Position, world.Player.Position) <= Balance.Default.Ghoul.AttackReach)
            .Select(each => (each.Id, each.Position, each.Facing))
            .Concat(world.CryptWardens
                .Where(each => each.State == CryptWardenState.Advancing && FlatDistance(each.Position, world.Player.Position) <= Balance.Default.CryptWarden.AttackReach)
                .Select(each => (each.Id, each.Position, each.Facing)))
            .ToDictionary(each => each.Id, each => (each.Position, each.Facing));
    }

    [Fact]
    public void Prowling_turns_round_at_a_wall_and_when_it_gets_nowhere()
    {
        // A corridor two metres wide along X; the target in its middle, the enemy beside it at the wall.
        var level = LevelParser.Parse("#####\n#.P.#\n#####");
        var target = new Vector3(5f, 0f, 3f);
        var position = target + new Vector3(1.4f, 0f, 0f);
        var prowling = new Prowling(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f);
        var velocity = Vector3.Zero;
        var sides = new HashSet<int>();
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            var wanted = prowling.Next(level, position, velocity, new ProwlRound(target, 1.6f, 1.5f, Ticks(Values.WaitSideTime)), [], 1);
            Assert.True(wanted.Length() <= 1.501f);
            var (next, _) = CharacterCollision.Move(level, position, wanted, BodySizes.Ghoul.Radius, SimulationClock.SecondsPerTick);
            velocity = (next - position) / SimulationClock.SecondsPerTick;
            position = next;
            sides.Add(Math.Sign(MathF.Round(velocity.Z, 2)));
        }

        Assert.Contains(1, sides);
        Assert.Contains(-1, sides);
    }

    // ----- Begun is begun -----

    [Fact]
    public void An_attack_that_has_begun_keeps_its_length()
    {
        var warnings = new Dictionary<int, long>();
        var world = Hall("GGGWBB");
        var checkedBlows = 0;
        for (var i = 0; i < 40 * Second; i++)
        {
            world.Tick(PlayerInput.None);
            foreach (var each in world.Events)
            {
                switch (each)
                {
                    case GhoulWindUp begun: warnings[begun.GhoulId] = world.Ticks; break;
                    case CryptWardenWindUp begun: warnings[begun.WardenId] = world.Ticks; break;
                    case CryptWardenRingWindUp begun: warnings[begun.WardenId] = world.Ticks; break;
                    case BatSpitWindUp begun: warnings[begun.BatId] = world.Ticks; break;
                    case GhoulStruck struck: Check(struck.GhoulId, Balance.Default.Ghoul.WindUpTime); break;
                    case CryptWardenStruck struck: Check(struck.WardenId, Balance.Default.CryptWarden.WindUpTime); break;
                    case CryptWardenRingReleased released: Check(released.WardenId, Balance.Default.CryptWarden.RingWindUpTime); break;
                    case BatSpat spat: Check(spat.BatId, Balance.Default.Bat.SpitWindUpTime); break;
                }
            }
        }

        Assert.True(checkedBlows > 30, $"only {checkedBlows} attacks");

        void Check(int id, float seconds)
        {
            Assert.Equal(Ticks(seconds), world.Ticks - warnings[id]);
            checkedBlows++;
        }
    }

    [Theory]
    [InlineData('G')]
    [InlineData('W')]
    [InlineData('B')]
    public void An_enemy_knows_when_its_attack_lands(char kind)
    {
        // The player stands still. Told in the tick it begins and in every tick after it, with the tick it really lands.
        var world = Hall(kind.ToString());
        IEnemy enemy = world.Enemies.Single();
        var told = new List<long>();
        var ofTheBolt = new List<long>(); // told until it was spat; it may screech for its dive while the bolt still flies
        var attacks = new HashSet<Type>();
        for (var i = 0; i < 40 * Second; i++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.Any(e => e is BatSpat))
            {
                (ofTheBolt, told) = (told, ofTheBolt);
            }

            foreach (var landing in world.Events.Where(Lands))
            {
                // It flies on while it glows, so only the bolt can be a little early or late.
                var bolt = landing is ProjectileHitPlayer;
                var about = bolt ? ofTheBolt : told;
                Assert.NotEmpty(about);
                Assert.All(about, tick => Assert.InRange(tick - world.Ticks, bolt ? -4 : 0, bolt ? 4 : 0));
                attacks.Add(landing.GetType());
                about.Clear();
            }

            if (enemy.TicksToImpact is { } ticks)
            {
                told.Add(world.Ticks + ticks);
            }
        }

        Assert.Equal(kind == 'G' ? 1 : 2, attacks.Count);
    }

    [Fact]
    public void A_push_that_holds_an_attack_up_moves_its_turn()
    {
        var ghoul = new Ghoul(1, new Vector3(0f, 0f, 1.4f), null, Lasting);
        var world = Hall("G");
        IEnemy enemy = world.Enemies.Single();
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
        Assert.Equal(Ticks(Balance.Default.Ghoul.WindUpTime), enemy.TicksToImpact);

        enemy.Knockback!.Start(Vector3.UnitZ, 1f, 0.25f);

        Assert.Equal(Ticks(Balance.Default.Ghoul.WindUpTime) + enemy.Knockback.TicksLeft, enemy.TicksToImpact);
        Assert.Null(((IEnemy)ghoul).TicksToImpact);
    }

    // ----- Given back -----

    [Fact]
    public void A_dead_enemy_gives_its_turn_back_at_once()
    {
        // The first to arrive winds up; another one comes into reach meanwhile and has to wait. They come straight on: one that
        // went round the player (issue #1816) would be out of their view and hold back longer, whoever gives a turn back.
        var world = Hall("GGG", Lasting with { Surround = Lasting.Surround with { Angle = 0f } });
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
        var striker = world.Ghouls.Single(each => each.State == GhoulState.WindingUp);
        Assert.True(RunUntil(world, PlayerInput.None, Gap, w => Waiting(w).Any()));
        world.Tick(PlayerInput.None);
        var waiting = Waiting(world).ToList();
        Assert.NotEmpty(waiting);
        Assert.Equal(GhoulState.WindingUp, striker.State);

        striker.TakeDamage(int.MaxValue, new List<GameEvent>());
        world.Tick(PlayerInput.None);

        Assert.Single(waiting, each => each.State == GhoulState.WindingUp);

        static IEnumerable<Ghoul> Waiting(GameWorld world) => world.Ghouls.Where(each =>
            each.State == GhoulState.Chasing && FlatDistance(each.Position, world.Player.Position) <= Balance.Default.Ghoul.AttackReach - 0.05f);
    }

    // ----- Out of sight -----

    [Fact]
    public void One_behind_the_player_attacks_less_often()
    {
        int Blows(bool seen)
        {
            var world = Hall("G");
            return When(world, 60 * Second, e => e is GhoulStruck, w =>
            {
                Face(w, w.Enemies.Single());
                if (!seen)
                {
                    w.Player.View.ApplyMouse(new Vector2(MathF.PI, 0f), 1f);
                }

                return PlayerInput.None;
            }).Count;
        }

        var ghoul = Balance.Default.Ghoul;
        var cycle = Ticks(ghoul.WindUpTime) + Ticks(ghoul.RecoverTime);
        var ahead = Blows(seen: true);
        var behind = Blows(seen: false);

        Assert.InRange(behind / (double)ahead, (double)cycle / (cycle + BehindDelay) - 0.05, (double)cycle / (cycle + BehindDelay) + 0.05);
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(55f, true)]
    [InlineData(-55f, true)]
    [InlineData(65f, false)]
    [InlineData(-65f, false)]
    [InlineData(180f, false)]
    public void Seen_is_what_lies_within_the_angle_of_view(float degrees, bool seen)
    {
        var player = new Player(LevelParser.Parse("P"), new Random(1));
        var way = Vector3.Transform(player.View.FlatForward, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));
        var turns = new AttackTurns(Values);
        var ghoul = new Ghoul(1, player.Position + way);

        Assert.Equal(seen, turns.TryTake(ghoul, [player], 30));
        for (var tick = 1; tick < BehindDelay; tick++)
        {
            turns.Begin(tick);
            Assert.True(seen || !turns.TryTake(ghoul, [player], 30));
            if (seen)
            {
                return;
            }
        }

        turns.Begin(BehindDelay);
        Assert.True(turns.TryTake(ghoul, [player], 30));
    }

    // ----- For each player, the same every time -----

    [Fact]
    public void Every_player_has_attacks_of_their_own()
    {
        var level = LevelParser.Parse("P");
        var one = new Player(level, new Random(1));
        var two = new Player(level, new Random(2));
        var place = one.Position + one.View.FlatForward;
        var turns = new AttackTurns(Values);

        Assert.True(turns.TryTake(new Ghoul(1, place), [one], 30));
        Assert.True(turns.TryTake(new Ghoul(2, place), [two], 30));
        Assert.False(turns.TryTake(new Ghoul(3, place), [one], 30 + Gap - 1));
        Assert.True(turns.TryTake(new Ghoul(4, place), [two], 30 + Gap));

        // The ring of a warden that reaches both takes the time of both, and needs it from both.
        turns = new AttackTurns(Values);
        Assert.True(turns.TryTake(new Ghoul(1, place), [one, two], 60));
        Assert.False(turns.TryTake(new Ghoul(2, place), [one], 60 - Gap + 1));
        Assert.False(turns.TryTake(new Ghoul(3, place), [two], 60 - Gap + 1));
        turns = new AttackTurns(Values);
        Assert.True(turns.TryTake(new Ghoul(1, place), [two], 60));
        Assert.False(turns.TryTake(new Ghoul(2, place), [one, two], 60));
    }

    [Fact]
    public void The_one_that_attacked_longest_ago_comes_first()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(1));
        var place = player.Position + player.View.FlatForward;
        var turns = new AttackTurns(Values);
        Ghoul first = new(1, place), second = new(2, place);
        turns.Begin(1);
        Assert.True(turns.TryTake(first, [player], 30));

        // Its attack is broken off (the ghoul here never winds up), so the time is free again - but it is the other's turn.
        Assert.False(turns.TryTake(second, [player], 30));
        turns.Begin(2);

        Assert.False(turns.TryTake(first, [player], 30));
        Assert.True(turns.TryTake(second, [player], 30));
    }

    [Fact]
    public void One_that_never_attacked_comes_before_one_that_attacked_in_the_first_tick()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(1));
        var place = player.Position + player.View.FlatForward;
        var turns = new AttackTurns(Values);
        Ghoul attacked = new(1, place), fresh = new(2, place);
        Bat bat = new(3, place, new Random(1));
        turns.Begin(1);
        Assert.True(turns.TryTake(attacked, [player], 30));

        // Its attack is broken off, and a bolt in the air holds both up; the fresh one comes a tick later.
        turns.Begin(2);
        Assert.True(turns.TryTake(bat, [player], 56));
        turns.LetGo(bat, 56); // lands in tick 58
        var free = 58 + Gap - 30;
        for (var tick = 2; tick < free; tick++)
        {
            turns.Begin(tick);
            Assert.False(turns.TryTake(attacked, [player], 30));
            Assert.False(tick > 2 && turns.TryTake(fresh, [player], 30));
        }

        turns.Begin(free);
        Assert.False(turns.TryTake(attacked, [player], 30));
        Assert.True(turns.TryTake(fresh, [player], 30));
    }

    [Fact]
    public void Who_comes_first_holds_back_only_those_that_would_delay_it()
    {
        // A long attack (57 ticks) waits because of a bolt, and it comes before the ghoul with its short one (30 ticks).
        foreach (var (into, may) in new[] { (57 - Gap, true), (57 - Gap + 1, false) })
        {
            var player = new Player(LevelParser.Parse("P"), new Random(1));
            var place = player.Position + player.View.FlatForward;
            var turns = new AttackTurns(Values);
            turns.Begin(1);
            Assert.True(turns.TryTake(new Bat(3, place, new Random(1)), [player], 57 + Gap - 1));
            Assert.False(turns.TryTake(new CryptWarden(1, place), [player], 57));

            Assert.Equal(may, turns.TryTake(new Ghoul(2, place), [player], into));
        }
    }

    [Fact]
    public void A_ring_for_two_players_that_waits_comes_first_with_each_of_them()
    {
        var level = LevelParser.Parse("P");
        var one = new Player(level, new Random(1));
        var two = new Player(level, new Random(2));
        var place = one.Position + one.View.FlatForward;
        foreach (var target in new[] { one, two })
        {
            // Something on the way to the other player holds the ring up; it would be the ghoul's time but for the ring.
            var turns = new AttackTurns(Values);
            turns.Begin(1);
            Assert.True(turns.TryTake(new Ghoul(3, place), [target == one ? two : one], 60));
            Assert.False(turns.TryTake(new CryptWarden(1, place), [one, two], 60));

            Assert.False(turns.TryTake(new Ghoul(2, place), [target], 60));
        }
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(3f, false)]
    public void The_ring_takes_the_time_of_those_who_may_be_in_it_only(float beyond, bool taken)
    {
        // The one it goes after stands just as far away as it begins the ring; the other one there as well or 3 m further on.
        var values = Balance.Default.CryptWarden with { RingInterval = 0f, RingIntervalHurtAllies = 0f };
        var level = LevelParser.Parse("P......\n.......\n.......\n.......\n.......\n.......\n.......");
        Player target = new(level, new Random(1)), other = new(level, new Random(2));
        var place = target.Position + new Vector3(0f, 0f, values.RingTriggerRange);
        other.PlaceAt(place + new Vector3(values.RingTriggerRange + beyond, 0f, 0f));
        PhotoStudio.Face(other, place);
        var turns = new AttackTurns(Values);
        var warden = new CryptWarden(1, place, -Vector3.UnitZ, Balance.Default with { CryptWarden = values });
        ((IEnemy)warden).TakeTurns(turns);
        turns.Begin(1);

        warden.Act(level, [target, other], [], new List<GameEvent>());

        Assert.True(warden.IsAnnouncingRing);
        var ring = Ticks(values.RingWindUpTime);
        Assert.False(turns.TryTake(new Ghoul(2, target.Position + target.View.FlatForward), [target], ring));
        Assert.Equal(!taken, turns.TryTake(new Ghoul(3, other.Position + other.View.FlatForward), [other], ring));
    }

    [Fact]
    public void A_bolt_in_the_air_keeps_its_turn_when_the_bat_dies()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(1));
        var place = player.Position + player.View.FlatForward;
        var turns = new AttackTurns(Values);
        Bat bat = new(1, place, new Random(1));
        Ghoul ghoul = new(2, place);
        turns.Begin(1);
        Assert.True(turns.TryTake(bat, [player], 50));
        turns.LetGo(bat, 20); // lands in tick 21
        bat.TakeDamage(int.MaxValue, new List<GameEvent>());

        turns.Begin(2);
        Assert.False(turns.TryTake(ghoul, [player], 21 + Gap - 1 - 2));
        turns.Begin(3);
        Assert.True(turns.TryTake(ghoul, [player], 21 + Gap - 3));
    }

    [Fact]
    public void The_same_seed_gives_the_same_fight()
    {
        static string Fight() => string.Join('\n', When(Hall("GGGWBB", seed: 7), 30 * Second, _ => true).Select(each => $"{each.Tick} {each.Event}"));

        Assert.Equal(Fight(), Fight());
    }

    // ----- Values -----

    [Fact]
    public void The_file_sets_the_values_and_refuses_impossible_ones()
    {
        var set = BalanceFile.Parse("""{ "attackTurns": { "gap": 0, "viewHalfAngle": 90, "behindDelay": 0, "waitPace": 0 } }""");
        Assert.Empty(set.Warnings);
        Assert.Equal(new AttackTurnsBalance { Gap = 0f, ViewHalfAngle = 90f, BehindDelay = 0f, WaitPace = 0f }, set.Balance.AttackTurns);

        var wrong = BalanceFile.Parse("""{ "attackTurns": { "gap": -1, "viewHalfAngle": 181, "behindDelay": 6, "waitPace": 1.5 } }""");
        Assert.Equal(4, wrong.Warnings.Count);
        Assert.Equal(Values, wrong.Balance.AttackTurns);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void The_file_sets_how_long_one_keeps_its_place(float seconds)
    {
        var set = BalanceFile.Parse(FormattableString.Invariant($"{{ \"attackTurns\": {{ \"keepPlaceTime\": {seconds} }} }}"));
        Assert.Empty(set.Warnings);
        Assert.Equal(Values with { KeepPlaceTime = seconds }, set.Balance.AttackTurns);

        // The first strikes, the second has to wait and asks no more; the third may once the place of the second is given up.
        // One that asks in every tick keeps it even at 0.
        var world = Hall("GGG");
        var turns = new AttackTurns(set.Balance.AttackTurns);
        turns.Begin(100);
        Assert.True(turns.TryTake(world.Ghouls[0], [world.Player], 10));
        Assert.False(turns.TryTake(world.Ghouls[1], [world.Player], 10));
        var keeps = Math.Max(1, Ticks(seconds));
        turns.Begin(100 + keeps);
        Assert.False(turns.TryTake(world.Ghouls[2], [world.Player], 10));
        turns.Begin(101 + keeps);
        Assert.True(turns.TryTake(world.Ghouls[2], [world.Player], 10));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("5.1")]
    public void The_file_refuses_an_impossible_time_to_keep_a_place(string seconds)
    {
        var wrong = BalanceFile.Parse($"{{ \"attackTurns\": {{ \"keepPlaceTime\": {seconds} }} }}");

        Assert.Single(wrong.Warnings);
        Assert.Equal(Values, wrong.Balance.AttackTurns);
    }
}
