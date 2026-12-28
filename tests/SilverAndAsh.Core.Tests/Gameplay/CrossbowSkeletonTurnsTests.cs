using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton keeps to the turns of issue #1403 (issue #334; the rule itself: <see cref="AttackTurnsTests"/>): its
/// bolt arrives at least the gap away from the attack of anybody else. It waits for that before it spans, never while it
/// spans, and what it breaks off is free for the others at once. The world runs tick by tick with the shipped attacks.
/// </summary>
public class CrossbowSkeletonTurnsTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;
    private static readonly int Gap = Ticks(Balance.Default.AttackTurns.Gap);
    private static readonly int WindUp = Ticks(Values.WindUpTime);

    // From one shot to where it wants to span again, if nobody else is there.
    private static readonly int Cycle = WindUp + (2 * Ticks(Values.RecoverTime)) + Ticks(Values.PauseTime);

    /// <summary>Everybody survives everything.</summary>
    private static readonly Balance Lasting = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Bat = Tough.Bat with { MaxHealth = 1_000_000 },
        CryptWarden = Tough.CryptWarden with { MaxHealth = 1_000_000 },
        CrossbowSkeleton = Values with { MaxHealth = 1_000_000 },
    };

    private static readonly Balance NoRule = Lasting with { AttackTurns = new AttackTurnsBalance { Gap = 0f, BehindDelay = 0f } };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    /// <summary>
    /// A hall of 17 x 17 cells (2 m each), the player in the middle at (8, 8), looking along +Z. The skeletons (S) stand
    /// four cells ahead of him, ghouls (G), wardens (W) and bats (B) nearer.
    /// </summary>
    private static GameWorld Hall(string enemies, Balance? balance = null, int seed = 1)
    {
        var hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
        (int, int)[] near = [(8, 10), (10, 10), (6, 10), (10, 8), (6, 8)];
        (int, int)[] far = [(7, 12), (9, 12), (11, 11)];
        (int, int)[] Of(char kind) => [.. enemies.Where(each => each != 'S').Zip(near).Where(each => each.First == kind).Select(each => each.Second)];
        var level = LevelParser.Parse(hall).WithEnemies(Of('G'), Of('B'), null, Of('W'), far[..enemies.Count(each => each == 'S')]);
        return new GameWorld(level, seed, balance ?? Lasting);
    }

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

    private static long LeastGap(IEnumerable<(long Tick, GameEvent Event)> landings)
    {
        var sorted = landings.Select(each => each.Tick).Order().ToList();
        return sorted.Zip(sorted.Skip(1), (one, next) => next - one).Min();
    }

    private static int Bolts(IEnumerable<(long Tick, GameEvent Event)> landings) =>
        landings.Count(each => each.Event is ProjectileHitPlayer { Kind: ProjectileKind.CrossbowBolt });

    // ----- One after the other -----

    [Theory]
    [InlineData(6f)]
    [InlineData(8f)]
    [InlineData(11f)]
    public void It_knows_when_its_bolt_arrives(float metres)
    {
        // Told in the tick it begins to span and in every tick until the shot, with the tick in which it really hits.
        var world = Hall("S");
        var skeleton = world.CrossbowSkeletons.Single();
        skeleton.PlaceAt(world.Player.Position + new Vector3(0f, 0f, metres));
        var told = new List<long>();
        var hits = 0;
        for (var i = 0; i < 30 * Second; i++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.Any(e => e is ProjectileHitPlayer))
            {
                Assert.Equal(WindUp, told.Count);
                Assert.All(told, tick => Assert.InRange(tick - world.Ticks, -1, 1));
                told.Clear();
                hits++;
            }

            if (((IEnemy)skeleton).TicksToImpact is { } ticks)
            {
                told.Add(world.Ticks + ticks);
            }
        }

        Assert.True(hits >= 5, $"only {hits} hits");
    }

    [Theory]
    [InlineData("SG")]
    [InlineData("SS")]
    [InlineData("SSS")]
    [InlineData("SSGGG")]
    [InlineData("SGW")]
    public void Its_bolt_does_not_arrive_together_with_another_attack(string enemies)
    {
        var landings = When(Hall(enemies), 60 * Second, Lands);

        Assert.True(Bolts(landings) >= 5, $"only {Bolts(landings)} bolts");
        Assert.True(landings.Count > Bolts(landings) || enemies.All(each => each == 'S'));
        Assert.True(LeastGap(landings) >= Gap - 1, $"{LeastGap(landings)} ticks apart");
    }

    [Fact]
    public void Without_the_gap_its_bolt_arrives_together_with_others()
    {
        // The counter-check of the test above: the hall does bring them to the player at the same time.
        Assert.All(new[] { "SG", "SS", "SSS", "SSGGG", "SGW" }, enemies =>
            Assert.True(LeastGap(When(Hall(enemies, NoRule), 60 * Second, Lands)) < Gap / 2, enemies));
    }

    [Fact]
    public void Its_bolt_in_the_air_keeps_its_turn_when_it_dies()
    {
        // A ghoul stands ready all the time; the skeleton dies in the tick after its shot.
        var world = Hall("SG");
        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, w => w.Ticks > 5 * Second && w.Events.Any(e => e is CrossbowSkeletonShot)));
        world.CrossbowSkeletons.Single().TakeDamage(int.MaxValue, new List<GameEvent>());
        var landings = When(world, 3 * Second, Lands);

        Assert.Equal(1, Bolts(landings));
        Assert.True(LeastGap(landings) >= Gap - 1, $"{LeastGap(landings)} ticks apart");
    }

    // ----- Everybody gets a turn -----

    [Theory]
    [InlineData("SG")]
    [InlineData("SS")]
    [InlineData("SSSGGGGG")]
    [InlineData("SSSGGBBW")]
    public void Nobody_waits_for_good_beside_it(string enemies)
    {
        var world = Hall(enemies);
        AssertNobodyIsHeldBack(world, PlayerInput.None, world.Enemies.Select(enemy => enemy.Id));
    }

    // Only the skeletons: a player who walks about keeps getting out of the reach of the ghouls, with or without skeletons.
    [Theory]
    [InlineData("SG")]
    [InlineData("SGGGBB")]
    [InlineData("SSSGGGGG")]
    [InlineData("SSSGGBBW")]
    public void It_does_not_wait_for_good_either_when_the_player_walks_about(string enemies)
    {
        var world = Hall(enemies);
        AssertNobodyIsHeldBack(world, null, world.CrossbowSkeletons.Select(skeleton => skeleton.Id));
    }

    // Without an input he walks a square, half a second along each side.
    private static void AssertNobodyIsHeldBack(GameWorld world, PlayerInput? input, IEnumerable<int> ids)
    {
        static PlayerInput Walk(GameWorld now) => PlayerInput.None with { Move = (now.Ticks / 30 % 4) switch { 0 => Vector2.UnitX, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => -Vector2.UnitY } };
        var begun = world.Enemies.ToDictionary(enemy => enemy.Id, _ => new List<long>());
        foreach (var (tick, each) in When(world, 90 * Second, _ => true, now => input ?? Walk(now)))
        {
            var id = each switch
            {
                CrossbowSkeletonWindUp span => span.SkeletonId,
                GhoulWindUp ghoul => ghoul.GhoulId,
                BatSpitWindUp spit => spit.BatId,
                BatScreeched screech => screech.BatId,
                CryptWardenWindUp blow => blow.WardenId,
                CryptWardenRingWindUp ring => ring.WardenId,
                _ => (int?)null,
            };
            if (id is { } one)
            {
                begun[one].Add(tick);
            }
        }

        Assert.All(ids, id =>
        {
            // Once round all the others, its own pause and the longer hold of one unseen.
            var longest = begun[id].Append(world.Ticks).Zip(begun[id].Prepend(4L * Second), (next, one) => next - one).Max();
            Assert.True(longest <= Cycle + ((begun.Count + 2) * Gap) + (2 * Second), $"enemy {id} held back {longest} ticks");
        });
    }

    [Theory]
    [InlineData(1f, true)]
    [InlineData(0f, false)]
    public void One_that_cannot_ask_for_a_moment_keeps_its_place(float keepPlaceTime, bool keeps)
    {
        // The first spans, the other two wait. The one whose turn is next is stunned until after that turn has come.
        var balance = Lasting with { AttackTurns = Lasting.AttackTurns with { KeepPlaceTime = keepPlaceTime } };
        var world = Hall("SSS", balance);
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is CrossbowSkeletonWindUp)));
        RunTicks(world, PlayerInput.None, 3);
        var waiting = world.CrossbowSkeletons.Where(each => each.State == CrossbowSkeletonState.Ready).ToList();
        Assert.Equal(2, waiting.Count);
        waiting[0].Status.Apply(StatusKind.Stun, Gap + 15, 0);

        var next = When(world, 2 * Second, e => e is CrossbowSkeletonWindUp).Select(each => ((CrossbowSkeletonWindUp)each.Event).SkeletonId);

        Assert.Equal(waiting[keeps ? 0 : 1].Id, next.First());
    }

    [Fact]
    public void Against_a_crypt_warden_the_warden_goes_first_unless_the_skeleton_has_waited_longer()
    {
        // The ghoul strikes; warden and skeleton want to land at the same time after it, and the skeleton asks first.
        var world = Hall("SGW");
        IReadOnlyList<Player> targets = [world.Player];
        IEnemy skeleton = world.CrossbowSkeletons.Single();
        IEnemy warden = world.CryptWardens.Single();
        var turns = new AttackTurns(Balance.Default.AttackTurns);
        turns.Begin(100);
        Assert.True(turns.TryTake(world.Ghouls.Single(), targets, WindUp));
        Assert.False(turns.TryTake(skeleton, targets, WindUp));
        Assert.False(turns.TryTake(warden, targets, WindUp));

        // The ghoul does not really strike, so its turn is free again.
        turns.Begin(101);
        Assert.False(turns.TryTake(skeleton, targets, WindUp));
        Assert.True(turns.TryTake(warden, targets, WindUp));

        // The warden has had its turn: now the skeleton is first.
        turns.Begin(102);
        Assert.False(turns.TryTake(warden, targets, WindUp));
        Assert.True(turns.TryTake(skeleton, targets, WindUp));
    }

    // ----- How it waits -----

    [Fact]
    public void While_it_waits_it_stands_still_with_the_crossbow_lowered_and_then_spans_as_long_as_ever()
    {
        var world = Hall("SS");
        var waited = 0;
        var shots = 0;
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is CrossbowSkeletonWindUp)));

        // The tick of that has counted already.
        var spanning = world.CrossbowSkeletons.ToDictionary(each => each.Id, each => each.State == CrossbowSkeletonState.Announcing ? 1 : 0);
        for (var i = 0; i < 60 * Second; i++)
        {
            var before = world.CrossbowSkeletons.Select(each => (each.State, each.Position, each.Facing)).ToList();
            world.Tick(PlayerInput.None);
            foreach (var (skeleton, was) in world.CrossbowSkeletons.Zip(before))
            {
                Assert.Equal(was.Position, skeleton.Position);
                if (skeleton.State == CrossbowSkeletonState.Announcing)
                {
                    spanning[skeleton.Id]++;
                    Assert.True(spanning[skeleton.Id] <= WindUp, "It spans for longer than its announcement.");
                }
                else if (was.State == CrossbowSkeletonState.Announcing)
                {
                    Assert.Equal(WindUp, spanning[skeleton.Id]);
                    Assert.Contains(world.Events, e => e is CrossbowSkeletonShot shot && shot.SkeletonId == skeleton.Id);
                    spanning[skeleton.Id] = 0;
                    shots++;
                }
                else if (skeleton.State == CrossbowSkeletonState.Ready && was.State == CrossbowSkeletonState.Ready)
                {
                    waited++;
                    Assert.True(Vector3.Dot(was.Facing, skeleton.Facing) > 0.999f, "It fidgets.");
                }

                Assert.True(skeleton.State is CrossbowSkeletonState.Ready or CrossbowSkeletonState.Announcing or CrossbowSkeletonState.Settling);
            }
        }

        Assert.True(shots >= 20 && waited > 0, $"{shots} shots, {waited} ticks of waiting");
    }

    [Fact]
    public void While_it_waits_it_still_runs_from_a_player_who_comes_near()
    {
        // One spans, the other has to wait: the player steps up to the one that waits.
        var (world, _, waiting) = OneSpansOneWaits();
        world.Player.PlaceAt(waiting.Position - new Vector3(0f, 0f, Values.EvadeRange - 0.5f));

        world.Tick(PlayerInput.None);

        Assert.Equal(CrossbowSkeletonState.Evading, waiting.State);
    }

    // ----- Given back -----

    [Theory]
    [InlineData("dies")]
    [InlineData("stun")]
    [InlineData("counter")]
    [InlineData("near")]
    public void What_breaks_its_shot_off_gives_its_turn_to_the_next_at_once(string how)
    {
        var (world, spans, waiting) = OneSpansOneWaits();
        var within = 3;
        switch (how)
        {
            case "dies":
                spans.TakeDamage(int.MaxValue, new List<GameEvent>());
                break;
            case "stun":
                spans.Status.Apply(StatusKind.Stun, Second, 0);
                break;
            case "counter":
                Assert.True(((IEnemy)spans).BreakOffAttack(new List<GameEvent>()));
                break;
            default:
                // Near the one that spans, still far enough from the one that waits - that one has to turn to him first.
                within = 15;
                world.Player.PlaceAt(spans.Position + new Vector3(-3.5f, 0f, -2.5f));
                PhotoStudio.Face(world.Player, waiting.Position + new Vector3(0f, 1f, 0f));
                break;
        }

        // It breaks off in its own tick, the turn is given back in the next. Without that the other waits until the gap is over.
        Assert.Contains(When(world, within, e => e is CrossbowSkeletonWindUp), each => ((CrossbowSkeletonWindUp)each.Event).SkeletonId == waiting.Id);
    }

    [Fact]
    public void A_counter_gives_its_turn_back_in_the_tick_of_the_blow()
    {
        // The whip, charged all the time, let go of in the first tick of the window.
        var world = Hall("S");
        IEnemy skeleton = world.CrossbowSkeletons.Single();
        skeleton.PlaceAt(world.Player.Position + new Vector3(0f, 0f, 5.8f));
        world.Player.EquipMelee(WeaponKind.Whip);
        for (var tick = 0; !world.Events.Any(e => e is EnemyCountered); tick++)
        {
            Assert.True(tick < 20 * Second, "It was never countered.");
            Assert.Equal(world.CrossbowSkeletons.Single().State == CrossbowSkeletonState.Announcing, skeleton.TicksToImpact is not null);
            PhotoStudio.Face(world.Player, skeleton.Body.Position + new Vector3(0f, 1f, 0f));
            world.Tick(PlayerInput.None with { Melee = !world.CrossbowSkeletons.Single().CounterWindow.IsOpen });
        }

        Assert.Null(skeleton.TicksToImpact);
    }

    [Fact]
    public void A_stagger_does_not_break_its_shot_off_and_so_does_not_give_its_turn_back()
    {
        var (world, spans, waiting) = OneSpansOneWaits();
        spans.Stagger.Start(Balance.Default.Stagger.Heavy, 0);

        Assert.DoesNotContain(When(world, 5, e => e is CrossbowSkeletonWindUp or CrossbowSkeletonBrokeOff), each => true);
        Assert.Equal(CrossbowSkeletonState.Announcing, spans.State);
        Assert.Equal(CrossbowSkeletonState.Ready, waiting.State);
    }

    [Fact]
    public void A_pull_that_holds_its_spanning_up_moves_its_turn()
    {
        var (world, spans, _) = OneSpansOneWaits();
        IEnemy enemy = spans;
        var before = enemy.TicksToImpact;

        spans.Knockback.Start(-Vector3.UnitZ, 0.5f, 0.25f);

        Assert.True(spans.Knockback.TicksLeft > 0);
        Assert.Equal(before + spans.Knockback.TicksLeft, enemy.TicksToImpact);
        Assert.Null(((IEnemy)new CrossbowSkeleton(9, spans.Position)).TicksToImpact);
        Assert.NotNull(world);
    }

    /// <summary>Two skeletons, both ready: one has just begun to span, the other has to wait for the gap.</summary>
    private static (GameWorld World, CrossbowSkeleton Spans, CrossbowSkeleton Waits) OneSpansOneWaits()
    {
        var world = Hall("SS");
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is CrossbowSkeletonWindUp)));
        RunTicks(world, PlayerInput.None, 3);
        var spans = Assert.Single(world.CrossbowSkeletons, each => each.State == CrossbowSkeletonState.Announcing);
        var waits = Assert.Single(world.CrossbowSkeletons, each => each.State == CrossbowSkeletonState.Ready);
        return (world, spans, waits);
    }
}
