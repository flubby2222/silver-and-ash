using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1231: Gorm's charge in phase 2 - his answer to a player who keeps away. Each test runs the real flow tick by
/// tick: the player's input, then Gorm's act.
/// </summary>
public class GormChargeTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly GormBalance Values = Balance.Default.Gorm;

    /// <summary>A charge right after another one, as soon as the player is far enough away.</summary>
    private static readonly Balance NoWait = Tough with { Gorm = Tough.Gorm with { ChargeCooldown = 0f } };

    /// <summary>No hammer, swing or throw: no player is ever within a near or far range of 0.</summary>
    private static readonly Balance OnlyCharge = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };

    private static readonly PlayerInput Back = PlayerInput.None with { Move = new Vector2(0f, -1f) };
    private static readonly PlayerInput Across = PlayerInput.None with { Move = new Vector2(1f, 0f) };

    /// <summary>Farther away than he needs for a charge - but not by much.</summary>
    private static float Far => Values.ChargeMinDistance + 4f;

    /// <summary>An open hall (15 cells wide unless set); the player in its middle column, row <paramref name="row"/>, looking along +Z.</summary>
    private static Level Hall(int depth, int row, int width = 15)
    {
        var rows = Enumerable.Range(0, depth).Select(z => new string(Enumerable.Range(0, width).Select(x => (x, z) == (width / 2, row) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    /// <summary>A long hall: room behind the player to run back, room in front for a whole charge.</summary>
    private static Level LongHall() => Hall(70, 40);

    /// <summary>Gorm and one player facing each other along Z, ticked together.</summary>
    private sealed class Duel
    {
        public Duel(float distance, Balance? balance = null, Level? level = null, ColumnWear? wear = null)
        {
            Level = level ?? LongHall();
            Balance = balance ?? Tough;
            Wear = wear;
            Player = new Player(Level, new Random(0), balance: Balance);
            Gorm = new Gorm(9, Player.Position + new Vector3(0f, 0f, distance), new Random(1), -Vector3.UnitZ, Balance);
        }

        public Level Level { get; }

        /// <summary>The wear of the columns he acts with (issue #1232); null: they never break, as before #590.</summary>
        public ColumnWear? Wear { get; }

        public Balance Balance { get; }

        public Player Player { get; }

        public Gorm Gorm { get; }

        public List<GameEvent> Events { get; } = [];

        public int Ticks { get; private set; }

        public void Tick(PlayerInput input)
        {
            Player.Tick(input);
            Events.AddRange(Player.Events);
            var events = new List<GameEvent>();
            Gorm.Act(Level, [Player], [Player.Body], events, columns: Wear);
            Events.AddRange(events);
            Ticks++;
        }

        public void Run(int ticks, PlayerInput? input = null, Func<bool>? until = null)
        {
            for (var tick = 0; tick < ticks && until?.Invoke() != true; tick++)
            {
                Tick(input ?? PlayerInput.None);
            }
        }

        /// <summary>Wounds him to half his health and lets him roar into phase 2 (the roar is over afterwards).</summary>
        public void IntoPhase2()
        {
            Gorm.TakeDamage(Balance.Gorm.MaxHealth / 2, Events);
            Gorm.BeginPhase2(Events);
            Run(SimulationClock.SecondsToTicks(Balance.Gorm.RoarTime));
            Assert.NotEqual(GormState.Roaring, Gorm.State);
        }

        /// <summary>Runs until his charge's warning is over and he starts to run (at most <paramref name="seconds"/>).</summary>
        public void UntilChargeStarts(PlayerInput? input = null, int seconds = 10)
        {
            Run(seconds * Second, input, () => Gorm.State == GormState.Charging);
            Assert.Equal(GormState.Charging, Gorm.State);
        }

        /// <summary>Runs until the charge is over (at most 10 s) with <paramref name="input"/> each tick.</summary>
        public void UntilChargeEnds(PlayerInput? input = null) => UntilChargeEnds(_ => input ?? PlayerInput.None);

        /// <summary>Runs until the charge is over (at most 10 s); <paramref name="input"/> decides each tick's input.</summary>
        public void UntilChargeEnds(Func<Duel, PlayerInput> input)
        {
            for (var tick = 0; tick < 10 * Second && Gorm.State == GormState.Charging; tick++)
            {
                Tick(input(this));
            }

            Assert.Equal(GormState.Recovering, Gorm.State);
        }

        public bool WasHit => Events.OfType<GormChargeHit>().Any();

        /// <summary>The ticks at which he began to wind up a charge.</summary>
        public int ChargesWoundUp => Events.OfType<GormWindUp>().Count(w => w.Attack == GormAttack.Charge);

        /// <summary>The charges that began to run (issue #1239: a later one has no wind-up to count).</summary>
        public int ChargesStarted => Events.OfType<GormChargeStarted>().Count();
    }

    // ---- When he charges ------------------------------------------------------------------------------------------

    [Fact]
    public void The_first_charge_follows_right_on_his_roar_even_close_up()
    {
        var duel = new Duel(3f);
        duel.IntoPhase2();

        duel.Run(1);

        Assert.Equal(GormAttack.Charge, duel.Events.OfType<GormWindUp>().First().Attack);
        Assert.Equal(GormState.WindingUp, duel.Gorm.State);
    }

    [Fact]
    public void He_does_not_charge_at_a_player_a_column_hides_from_him()
    {
        // A column right on the line between them hides the player; without it he charges at once.
        var level = LongHall();
        var probe = new Player(level, new Random(0));
        var column = new Column(probe.Position.X, probe.Position.Z + (Far / 2f));
        var hidden = new Duel(Far, level: level.WithColumns([column]));
        var open = new Duel(Far);
        hidden.IntoPhase2();
        open.IntoPhase2();

        hidden.Run(1);
        open.Run(1);

        Assert.Contains(open.Events, e => e is GormWindUp { Attack: GormAttack.Charge });
        Assert.DoesNotContain(hidden.Events, e => e is GormWindUp { Attack: GormAttack.Charge });
    }

    [Fact]
    public void His_warning_before_a_charge_lasts_the_set_time_also_in_phase_2()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.Run(Second, until: () => duel.ChargesWoundUp == 1);
        var woundUp = duel.Ticks;

        duel.Run(10 * Second, until: () => duel.Events.OfType<GormChargeStarted>().Any());

        Assert.Single(duel.Events.OfType<GormChargeStarted>());
        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeWindUp), duel.Ticks - woundUp);
    }

    [Fact]
    public void In_phase_1_he_never_charges_however_far_away_the_player_stays()
    {
        var duel = new Duel(Far);

        // Back until the wall behind, then standing - long enough for many attacks.
        duel.Run(30 * Second, Back);

        Assert.Contains(duel.Events, e => e is GormWindUp);
        Assert.DoesNotContain(duel.Events, e => e is GormWindUp { Attack: GormAttack.Charge } or GormChargeStarted);
    }

    [Fact]
    public void After_a_charge_he_charges_again_only_at_a_player_beyond_the_set_distance()
    {
        // The opening charge hits and knocks the player away - still well within the set distance.
        var close = new Duel(Far, NoWait);
        close.IntoPhase2();
        close.UntilChargeStarts();
        close.UntilChargeEnds();
        Assert.True(close.WasHit);
        Assert.InRange(FlatDistance(close.Gorm.Position, close.Player.Position), 0f, Values.ChargeMinDistance);

        close.Run(10 * Second);

        Assert.Equal(1, close.ChargesStarted);

        // The same, but the player runs back during his rest - beyond the set distance he charges at once.
        var away = new Duel(Far, NoWait);
        away.IntoPhase2();
        away.UntilChargeStarts();
        away.UntilChargeEnds();
        away.Run(10 * Second, Back, () => away.ChargesStarted == 2);

        Assert.Equal(2, away.ChargesStarted);
        Assert.True(FlatDistance(away.Gorm.Position, away.Player.Position) > Values.ChargeMinDistance);
    }

    [Fact]
    public void The_next_charge_waits_the_set_time_after_the_last_one_ended()
    {
        // No other attack in between: a hook would pull the player back into his near range.
        var duel = new Duel(Far, OnlyCharge);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        duel.UntilChargeEnds();
        var ended = duel.Ticks;

        // The player keeps between the set distance and his reach all the while.
        for (var tick = 0; tick < 60 * Second && duel.ChargesStarted < 2; tick++)
        {
            var distance = FlatDistance(duel.Gorm.Position, duel.Player.Position);
            duel.Tick(distance < (Values.ChargeMinDistance + Values.ChargeRange) / 2f ? Back : PlayerInput.None);
        }

        Assert.Equal(2, duel.ChargesStarted);
        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeCooldown), duel.Ticks - ended);
    }

    // ---- Issue #1239: later charges without a warning ---------------------------------------------------------------

    private static readonly Balance RepeatWarns = OnlyCharge with
    {
        Gorm = OnlyCharge.Gorm with { ChargeRepeatWindUp = 0.5f, ChargeCooldown = 0f },
    };

    private static float Mid => (Values.ChargeMinDistance + Values.ChargeRange) / 2f;

    private static float Least => Values.ChargeMinDistance + 0.5f;

    /// <summary>
    /// The opening charge runs and misses (the player runs across); then the player runs back whenever he is nearer than
    /// <paramref name="hold"/> until the next charge begins to run. Returns the tick on which the first one ended.
    /// </summary>
    private static int UntilSecondChargeStarts(Duel duel, float hold, bool firstHits = false)
    {
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        duel.UntilChargeEnds(firstHits ? PlayerInput.None : Across);
        var ended = duel.Ticks;
        Assert.Equal(firstHits, duel.WasHit);

        for (var tick = 0; tick < 60 * Second && duel.ChargesStarted < 2; tick++)
        {
            var distance = FlatDistance(duel.Gorm.Position, duel.Player.Position);
            duel.Tick(distance < hold ? Back : PlayerInput.None);
            Assert.NotEqual(GormState.WindingUp, duel.Gorm.State);
        }

        Assert.Equal(2, duel.ChargesStarted);
        Assert.InRange(FlatDistance(duel.Gorm.Position, duel.Player.Position), Values.ChargeMinDistance, hold + 1.5f);
        return ended;
    }

    [Fact]
    public void The_roar_and_the_warning_come_only_before_the_first_charge()
    {
        var duel = new Duel(Far, OnlyCharge);

        UntilSecondChargeStarts(duel, Mid);

        Assert.Single(duel.Events.OfType<GormRoared>());
        Assert.Equal(1, duel.ChargesWoundUp);
    }

    [Fact]
    public void A_later_charge_starts_to_run_in_the_tick_he_chooses_it_after_the_waiting_time()
    {
        var duel = new Duel(Far, OnlyCharge);

        // The first one hits and knocks the player away: he stands near Gorm, so only the waiting time is left to pass.
        var ended = UntilSecondChargeStarts(duel, Mid, firstHits: true);

        // The waiting time is the whole delay: no warning on top of it.
        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeCooldown), duel.Ticks - ended);
        Assert.True(FlatDistance(duel.Gorm.Position, duel.Player.Position) > Values.ChargeMinDistance);
    }

    [Fact]
    public void A_later_charge_warns_as_long_as_set_when_the_value_is_above_zero()
    {
        var duel = new Duel(Far, RepeatWarns);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        duel.UntilChargeEnds(Across);

        duel.Run(10 * Second, Back, () => duel.ChargesWoundUp == 2);
        var woundUp = duel.Ticks;
        duel.Run(10 * Second, until: () => duel.ChargesStarted == 2);

        Assert.Equal(2, duel.ChargesWoundUp);
        Assert.Equal(SimulationClock.SecondsToTicks(RepeatWarns.Gorm.ChargeRepeatWindUp), duel.Ticks - woundUp);
    }

    [Fact]
    public void At_the_least_distance_a_dash_aside_is_missed_by_a_charge_without_warning()
    {
        var duel = new Duel(Far, OnlyCharge);
        UntilSecondChargeStarts(duel, Least);
        var dodged = false;

        duel.UntilChargeEnds(d =>
        {
            if (dodged || FlatDistance(d.Gorm.Position, d.Player.Position) > 4f)
            {
                return PlayerInput.None;
            }

            dodged = true;
            return Across with { Dash = true };
        });

        Assert.True(dodged);
        Assert.False(duel.WasHit, "He caught the player who dodged.");
    }

    [Fact]
    public void At_the_least_distance_a_player_who_runs_straight_back_is_hit_by_a_charge_without_warning()
    {
        var duel = new Duel(Far, OnlyCharge);
        UntilSecondChargeStarts(duel, Least);

        duel.UntilChargeEnds(Back);

        Assert.True(duel.WasHit, $"He ended at {duel.Gorm.Position}, the player at {duel.Player.Position}.");
    }

    // ---- Who is hit -----------------------------------------------------------------------------------------------

    [Fact]
    public void A_player_who_stands_still_is_hit_hurt_and_knocked_away()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var health = duel.Player.Health;

        duel.UntilChargeEnds();

        var hit = Assert.Single(duel.Events.OfType<GormChargeHit>());
        Assert.Equal(duel.Player.Id, hit.PlayerId);
        Assert.Equal(health - Values.ChargeDamage, duel.Player.Health);
        Assert.True(duel.Player.IsPulled);

        // Knocked straight away from him (-Z) by the set distance.
        var at = duel.Player.Position;
        duel.Run(SimulationClock.SecondsToTicks(Values.ChargeKnockbackTime));
        Assert.Equal(Values.ChargeKnockback, at.Z - duel.Player.Position.Z, 0.05f);
        Assert.Equal(at.X, duel.Player.Position.X, 0.05f);
    }

    [Fact]
    public void A_player_who_runs_straight_back_is_hit()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts(Back);

        duel.UntilChargeEnds(Back);

        Assert.True(duel.WasHit, $"He ended at {duel.Gorm.Position}, the player at {duel.Player.Position}.");
    }

    [Fact]
    public void A_player_who_runs_across_as_he_starts_is_missed()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();

        duel.UntilChargeEnds(Across);

        Assert.False(duel.WasHit, "He caught the player running across.");
        Assert.DoesNotContain(duel.Events, e => e is PlayerHit);
    }

    [Fact]
    public void A_player_who_dodges_aside_just_before_he_arrives_is_missed()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var dodged = false;

        // A single press of the dodge key, sideways, once he is a few metres off; then the player stands.
        duel.UntilChargeEnds(d =>
        {
            if (dodged || FlatDistance(d.Gorm.Position, d.Player.Position) > 4f)
            {
                return PlayerInput.None;
            }

            dodged = true;
            return Across with { Dash = true };
        });

        Assert.True(dodged);
        Assert.Contains(duel.Events, e => e is PlayerDodged);
        Assert.False(duel.WasHit, "He caught the player who dodged.");
    }

    [Fact]
    public void A_player_who_dodges_aside_as_he_starts_and_then_stands_is_hit()
    {
        // The counter-check to the dodge: too early, he still turns after the player.
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        duel.Tick(Across with { Dash = true });

        duel.UntilChargeEnds();

        Assert.Contains(duel.Events, e => e is PlayerDodged);
        Assert.True(duel.WasHit);
    }

    // ---- His arms (issue #1250) -----------------------------------------------------------------------------------

    // He runs along -Z, so his Right (the chain side) is +X and his club arm (his left) hangs out towards -X. The player
    // looks along +Z, where Move.X goes through FlatRight = -X: Across (1, 0) walks to the club side, (-1, 0) to the chain side.

    /// <summary>
    /// A charge that does not turn after the player, with the player put exactly <paramref name="sideways"/> metres off
    /// his line (positive: the chain side, negative: the club side) as the run begins, in front of him where they
    /// stood or, with <paramref name="behind"/>, that many metres behind him; the player then stands still.
    /// </summary>
    private static Duel ChargeWithPlayerAt(float sideways, float? behind = null, Balance? balance = null)
    {
        var duel = new Duel(Far, balance ?? Tough with { Gorm = Tough.Gorm with { ChargeTurnRate = 0f } });
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        Assert.Equal(-1f, duel.Gorm.Facing.Z, 3);
        var z = behind is { } back ? duel.Gorm.Position.Z + back : duel.Player.Position.Z;
        duel.Player.PlaceAt(new Vector3(duel.Gorm.Position.X + sideways, duel.Player.Position.Y, z));
        duel.UntilChargeEnds();
        return duel;
    }

    private const float Slim = 0.05f; // well under the 0.15 m the first version of these tests allowed

    [Fact]
    public void A_player_on_the_club_side_is_hit_within_the_club_reach()
    {
        // Past his round body (0.9 + 0.35 + 0.1 m), at the club's reach less a hair: only the club arm can hit.
        var edge = Values.ChargeClubReach + BodySizes.Player.Radius;
        Assert.True(edge - Slim > BodySizes.Gorm.Radius + BodySizes.Player.Radius + 0.1f);

        var duel = ChargeWithPlayerAt(-(edge - Slim));

        Assert.True(duel.WasHit, "He ran past a player within the reach of his club.");
        Assert.Equal(Values.ChargeDamage, duel.Player.MaxHealth - duel.Player.Health);
    }

    [Fact]
    public void A_player_just_beyond_the_club_reach_is_missed()
    {
        // The player's own width counts: they are missed once clear of the club by more than their radius.
        var duel = ChargeWithPlayerAt(-(Values.ChargeClubReach + BodySizes.Player.Radius + Slim));

        Assert.False(duel.WasHit, "The club reached further than set.");
        Assert.DoesNotContain(duel.Events, e => e is PlayerHit);
    }

    [Fact]
    public void A_player_on_the_chain_side_is_hit_only_by_his_body()
    {
        // The chain arm is held forward and stays inside his body, so it adds no strip: the round body's edge is the edge.
        var edge = BodySizes.Gorm.Radius + BodySizes.Player.Radius + 0.1f;

        Assert.True(ChargeWithPlayerAt(edge - Slim).WasHit, "His body did not hit at its edge.");
        Assert.False(ChargeWithPlayerAt(edge + Slim).WasHit, "Something besides his body hit on the chain side.");
    }

    [Fact]
    public void The_same_spot_is_hit_on_the_club_side_and_missed_on_the_chain_side()
    {
        // Beyond his body, within the club's reach: the two sides differ, as the figure does.
        var sideways = BodySizes.Gorm.Radius + BodySizes.Player.Radius + 0.5f;
        Assert.True(sideways < Values.ChargeClubReach + BodySizes.Player.Radius);

        Assert.True(ChargeWithPlayerAt(-sideways).WasHit);
        Assert.False(ChargeWithPlayerAt(sideways).WasHit);
    }

    [Fact]
    public void Without_a_club_reach_only_his_body_hits_a_player_beside_his_line()
    {
        // The counter-check: the stance of the first test, with the reach set to 0 (his body alone, as before #1250).
        var noClub = Tough with { Gorm = Tough.Gorm with { ChargeTurnRate = 0f, ChargeClubReach = 0f } };

        var duel = ChargeWithPlayerAt(-(Values.ChargeClubReach + BodySizes.Player.Radius - Slim), balance: noClub);

        Assert.False(duel.WasHit, "His body alone hit a player this far beside his line.");
    }

    [Fact]
    public void A_player_behind_his_shoulders_is_not_hit_by_the_club()
    {
        // Within the club's width on the club side, but a metre behind him as he runs off: the strip lies ahead only.
        var duel = ChargeWithPlayerAt(-(Values.ChargeClubReach - 0.5f), behind: 1f);

        Assert.False(duel.WasHit, "He hit a player behind his shoulders.");
    }

    [Fact]
    public void A_dodge_to_the_club_side_from_the_middle_of_his_line_clears_his_arms()
    {
        // Dodging stays possible: the ground dodge (10 m/s for 0.4 s) goes further than the club reaches. The dodge walks
        // to the club side (Across): the test says where the player is, so a strip that is too wide turns it red.
        var dodge = Balance.Default.Player;
        Assert.True(dodge.DodgeSpeed * dodge.DodgeDuration > Values.ChargeClubReach + BodySizes.Player.Radius);
        var duel = new Duel(Far, Tough with { Gorm = Tough.Gorm with { ChargeTurnRate = 0f } });
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var dodged = false;

        duel.UntilChargeEnds(d =>
        {
            if (dodged || FlatDistance(d.Gorm.Position, d.Player.Position) > 4f)
            {
                return PlayerInput.None;
            }

            dodged = true;
            return Across with { Dash = true };
        });

        Assert.True(dodged);
        Assert.True(duel.Player.Position.X < duel.Gorm.Position.X - Values.ChargeClubReach, "The player did not dodge to the club side.");
        Assert.False(duel.WasHit, "He caught the player who dodged to the club side.");
    }

    // ---- How he runs ----------------------------------------------------------------------------------------------

    [Fact]
    public void While_running_he_turns_at_most_by_the_set_turn_rate()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var limit = Values.ChargeTurnRate * MathF.PI / 180f * SimulationClock.SecondsPerTick;
        var turns = new List<float>();

        while (duel.Gorm.State == GormState.Charging && duel.Ticks < 60 * Second)
        {
            var before = duel.Gorm.Facing;
            duel.Tick(Across);
            turns.Add(MathF.Acos(Math.Clamp(Vector3.Dot(before, duel.Gorm.Facing), -1f, 1f)));
        }

        Assert.All(turns, turn => Assert.InRange(turn, 0f, limit + 1e-4f));
        // He did turn after the player as fast as he may: the limit is what held him back.
        Assert.Contains(turns, turn => turn > limit - 1e-4f);
    }

    [Fact]
    public void He_runs_at_his_charge_speed()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var start = duel.Gorm.Position;

        duel.Run(10);

        Assert.Equal(GormState.Charging, duel.Gorm.State);
        Assert.Equal(Values.ChargeSpeed * 10 * SimulationClock.SecondsPerTick, FlatDistance(start, duel.Gorm.Position), 0.01f);
    }

    [Fact]
    public void Missing_everything_he_stops_after_the_set_distance()
    {
        // A hall wide enough that the wall beside does not stop him first.
        var duel = new Duel(Far, level: Hall(70, 40, width: 61));
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        // The way he ran, tick by tick: he bends after the player.
        var run = 0f;
        var last = duel.Gorm.Position;

        duel.UntilChargeEnds(d =>
        {
            run += FlatDistance(last, d.Gorm.Position);
            last = d.Gorm.Position;
            return Across;
        });
        run += FlatDistance(last, duel.Gorm.Position);

        Assert.False(duel.WasHit);
        Assert.DoesNotContain(duel.Events, e => e is GormChargeCrashed);
        Assert.InRange(run, Values.ChargeRunLength, Values.ChargeRunLength + (Values.ChargeSpeed * SimulationClock.SecondsPerTick));
    }

    [Fact]
    public void A_wall_ends_his_run_with_a_crash()
    {
        // The player near the back wall runs across; he runs past into the wall.
        var duel = new Duel(Far, level: Hall(25, 3));
        duel.IntoPhase2();
        duel.UntilChargeStarts();

        duel.UntilChargeEnds(Across);

        Assert.False(duel.WasHit);
        var crash = Assert.Single(duel.Events.OfType<GormChargeCrashed>());
        Assert.Null(crash.Column);
        Assert.InRange(duel.Gorm.Position.Z, 0f, BodySizes.Gorm.Radius + 0.1f);
    }

    [Fact]
    public void Without_column_wear_a_column_ends_his_run_like_a_wall()
    {
        // Issue #1232: in a world a column breaks under his charge (the tests below). Acting without column wear (its
        // columns never break, issue #590) he still crashes into it as before.
        // A column half way, a little off the line, so he still sees the player past it - but his body does not fit.
        var level = LongHall();
        var probe = new Player(level, new Random(0));
        var column = new Column(probe.Position.X + 0.7f, probe.Position.Z + (Far / 2f));
        var duel = new Duel(Far, level: level.WithColumns([column]));
        duel.IntoPhase2();
        duel.UntilChargeStarts();

        duel.UntilChargeEnds();

        Assert.False(duel.WasHit);
        var crash = Assert.Single(duel.Events.OfType<GormChargeCrashed>());
        Assert.Equal(column, crash.Column);
        Assert.Contains(column, duel.Level.Columns);
    }

    // ---- Issue #1232: columns break under his charge ----------------------------------------------------------------

    /// <summary>
    /// The long hall with a column half way, a little off the line: he still sees the player past it, but his body does
    /// not fit by it.
    /// </summary>
    private static (Level Level, Column Column) HallWithAColumnOnHisWay()
    {
        var level = LongHall();
        var probe = new Player(level, new Random(0));
        var column = new Column(probe.Position.X + 0.7f, probe.Position.Z + (Far / 2f));
        return (level.WithColumns([column]), column);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void A_column_on_his_way_breaks_at_the_first_touch_and_he_keeps_his_direction_and_pace(int hitsToBreak)
    {
        var (level, column) = HallWithAColumnOnHisWay();
        var balance = Tough with { Columns = Tough.Columns with { HitsToBreak = hitsToBreak } };
        var through = new Duel(Far, balance, level, new ColumnWear(hitsToBreak));
        var open = new Duel(Far, balance);
        through.IntoPhase2();
        open.IntoPhase2();
        through.UntilChargeStarts();
        open.UntilChargeStarts();
        Assert.Equal(open.Ticks, through.Ticks);
        var reach = BodySizes.Gorm.Radius + Column.Radius;

        // Tick by tick he runs as he would in the same hall without the column.
        var brokeAt = -1;
        var touchedAt = -1;
        while (open.Gorm.State == GormState.Charging && open.Ticks < 60 * Second)
        {
            open.Tick(PlayerInput.None);
            through.Tick(PlayerInput.None);
            var centre = new Vector3(column.X, open.Gorm.Position.Y, column.Z);
            if (touchedAt < 0 && FlatDistance(open.Gorm.Position, centre) <= reach)
            {
                touchedAt = open.Ticks;
            }

            if (brokeAt < 0 && through.Wear!.IsBroken(column))
            {
                brokeAt = through.Ticks;
            }

            Assert.Equal(open.Gorm.Position, through.Gorm.Position);
            Assert.Equal(open.Gorm.Facing, through.Gorm.Facing);
            Assert.Equal(open.Gorm.State, through.Gorm.State);
        }

        // It broke in the tick his body first reached it - with the same events as under its last blow.
        Assert.True(touchedAt > 0, "His run never reached the column - the test would prove nothing.");
        Assert.Equal(touchedAt, brokeAt);
        Assert.Equal<GameEvent>(
            [new ColumnHit(column, hitsToBreak, hitsToBreak), new ColumnBroke(column)],
            through.Events.Where(e => e is ColumnHit or ColumnBroke));
        // Heard where the column stands.
        Assert.All(
            through.Events.Where(e => e is ColumnHit or ColumnBroke),
            e => Assert.Equal(new Vector2(column.X, column.Z), new Vector2(e.Place!.Value.X, e.Place.Value.Z)));
        Assert.DoesNotContain(through.Events, e => e is GormChargeCrashed);
        Assert.True(open.WasHit);
        Assert.True(through.WasHit);
    }

    [Fact]
    public void A_player_behind_a_column_on_his_way_is_hit_if_he_stays_on_it()
    {
        var (level, column) = HallWithAColumnOnHisWay();
        var duel = new Duel(Far, level: level, wear: new ColumnWear(Balance.Default.Columns.HitsToBreak));
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var health = duel.Player.Health;

        duel.UntilChargeEnds();

        Assert.True(duel.Wear!.IsBroken(column));
        var hit = Assert.Single(duel.Events.OfType<GormChargeHit>());
        Assert.Equal(duel.Player.Id, hit.PlayerId);
        Assert.Equal(health - Values.ChargeDamage, duel.Player.Health);
        Assert.DoesNotContain(duel.Events, e => e is GormChargeCrashed);
    }

    [Fact]
    public void A_wall_still_ends_his_run_where_columns_break()
    {
        // As A_wall_ends_his_run_with_a_crash, with column wear: walls do not break.
        var duel = new Duel(Far, level: Hall(25, 3), wear: new ColumnWear(Balance.Default.Columns.HitsToBreak));
        duel.IntoPhase2();
        duel.UntilChargeStarts();

        duel.UntilChargeEnds(Across);

        Assert.False(duel.WasHit);
        var crash = Assert.Single(duel.Events.OfType<GormChargeCrashed>());
        Assert.Null(crash.Column);
        Assert.InRange(duel.Gorm.Position.Z, 0f, BodySizes.Gorm.Radius + 0.1f);
    }

    [Fact]
    public void In_the_world_a_column_he_charges_through_leaves_the_level_for_the_way_and_the_cover()
    {
        // The Gorm hall: the player comes in at the south end, Gorm stands at the north end. A column between them, a
        // little off the line - he sees the player past it, but his body does not fit by it.
        var column = new Column(7.7f, 13f);
        var world = GormHallWorld(LevelParser.Parse(GormHallMap).WithColumns([column]), balance: Tough);
        EnterGormHall(world);
        var across = (From: new Vector3(column.X, 1f, column.Z - 3f), To: new Vector3(column.X, 1f, column.Z + 3f));
        Assert.False(LineOfSight.IsClear(world.Level, across.From, across.To));
        var gorm = world.Gorm!;
        gorm.BeginPhase2([]);

        var events = new List<GameEvent>();
        for (var tick = 0; tick < 10 * Second && !events.Any(e => e is GormChargeHit); tick++)
        {
            world.Tick(PlayerInput.None);
            events.AddRange(world.Events);
        }

        Assert.Contains(events, e => e is GormChargeStarted);
        var hitsToBreak = Balance.Default.Columns.HitsToBreak;
        Assert.Equal<GameEvent>(
            [new ColumnHit(column, hitsToBreak, hitsToBreak), new ColumnBroke(column)],
            events.Where(e => e is ColumnHit or ColumnBroke));
        Assert.DoesNotContain(events, e => e is GormChargeCrashed);
        Assert.Single(events.OfType<GormChargeHit>());
        Assert.Empty(world.Level.Columns);
        Assert.Empty(world.EnemyLevel.Columns);
        Assert.Empty(world.LevelAsBuilt.Columns);
        Assert.True(LineOfSight.IsClear(world.Level, across.From, across.To));
    }

    /// <summary>
    /// Runs <paramref name="through"/> and <paramref name="open"/> (the same hall without columns) side by side through
    /// a whole charge and checks every tick that the columns do not change his way; returns the tick each column
    /// broke at in <paramref name="through"/> (-1: never).
    /// </summary>
    private static int[] RunBesideAnOpenHall(Duel through, Duel open, IReadOnlyList<Column> columns)
    {
        through.IntoPhase2();
        open.IntoPhase2();
        through.UntilChargeStarts();
        open.UntilChargeStarts();
        Assert.Equal(open.Ticks, through.Ticks);
        var brokeAt = columns.Select(_ => -1).ToArray();
        while (open.Gorm.State == GormState.Charging && open.Ticks < 60 * Second)
        {
            open.Tick(PlayerInput.None);
            through.Tick(PlayerInput.None);
            for (var i = 0; i < columns.Count; i++)
            {
                if (brokeAt[i] < 0 && through.Wear!.IsBroken(columns[i]))
                {
                    brokeAt[i] = through.Ticks;
                }
            }

            Assert.Equal(open.Gorm.Position, through.Gorm.Position);
            Assert.Equal(open.Gorm.Facing, through.Gorm.Facing);
            Assert.Equal(open.Gorm.State, through.Gorm.State);
        }

        return brokeAt;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_columns_on_his_way_break_one_after_the_other_and_he_runs_on_as_in_an_open_hall(bool firstBrokenBefore)
    {
        // Two columns a third and two thirds of the way, a little off the line on either side.
        var level = LongHall();
        var probe = new Player(level, new Random(0));
        var first = new Column(probe.Position.X + 0.7f, probe.Position.Z + (Far * 2f / 3f));
        var second = new Column(probe.Position.X - 0.7f, probe.Position.Z + (Far / 3f));
        var hitsToBreak = Balance.Default.Columns.HitsToBreak;
        var wear = new ColumnWear(hitsToBreak);
        if (firstBrokenBefore)
        {
            // Broken earlier (by his hammer, say), but still in this duel's level: it must not stand in his way.
            wear.Shatter(first, 1.6f, []);
        }

        var through = new Duel(Far, level: level.WithColumns([first, second]), wear: wear);
        var open = new Duel(Far);

        var brokeAt = RunBesideAnOpenHall(through, open, [first, second]);

        Assert.True(wear.IsBroken(first));
        Assert.True(wear.IsBroken(second));
        if (!firstBrokenBefore)
        {
            Assert.True(brokeAt[0] > 0 && brokeAt[0] < brokeAt[1], $"First broke at {brokeAt[0]}, second at {brokeAt[1]}.");
        }

        IEnumerable<GameEvent> expected = firstBrokenBefore
            ? [new ColumnHit(second, hitsToBreak, hitsToBreak), new ColumnBroke(second)]
            : [new ColumnHit(first, hitsToBreak, hitsToBreak), new ColumnBroke(first), new ColumnHit(second, hitsToBreak, hitsToBreak), new ColumnBroke(second)];
        Assert.Equal(expected, through.Events.Where(e => e is ColumnHit or ColumnBroke));
        Assert.DoesNotContain(through.Events, e => e is GormChargeCrashed);
        Assert.True(through.WasHit);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    public void A_column_breaks_at_the_first_touch_wherever_in_his_step_that_touch_falls(float partOfAStep)
    {
        // As the column half way, moved towards him by part of one tick's step: the first touch then falls at another
        // point within a step.
        var (level, column) = HallWithAColumnOnHisWay();
        var step = Values.ChargeSpeed * SimulationClock.SecondsPerTick;
        var moved = new Column(column.X, column.Z + (step * partOfAStep));
        var through = new Duel(Far, level: level.WithColumns([moved]), wear: new ColumnWear(Balance.Default.Columns.HitsToBreak));
        var open = new Duel(Far);

        var brokeAt = Assert.Single(RunBesideAnOpenHall(through, open, [moved]));

        Assert.True(brokeAt > 0, "The column never broke.");
        Assert.DoesNotContain(through.Events, e => e is GormChargeCrashed);
        Assert.True(through.WasHit);
    }

    [Fact]
    public void A_column_he_breaks_is_heard_at_his_middle_height()
    {
        var (level, column) = HallWithAColumnOnHisWay();
        var duel = new Duel(Far, level: level, wear: new ColumnWear(Balance.Default.Columns.HitsToBreak));
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        var height = float.NaN;
        while (duel.Gorm.State == GormState.Charging && !duel.Wear!.IsBroken(column))
        {
            // Where he stands as the tick begins: the column breaks before he moves.
            height = duel.Gorm.Position.Y + (BodySizes.Gorm.Height / 2f);
            duel.Tick(PlayerInput.None);
        }

        var heard = duel.Events.Where(e => e is ColumnHit or ColumnBroke).ToList();
        Assert.Equal(2, heard.Count);
        Assert.All(heard, e => Assert.Equal(new Vector3(column.X, height, column.Z), e.Place));
        Assert.Equal(BodySizes.Gorm.Height / 2f, height, 0.01f);
    }

    [Fact]
    public void After_his_run_he_rests_for_the_set_time_then_walks_on()
    {
        var duel = new Duel(Far);
        duel.IntoPhase2();
        duel.UntilChargeStarts();
        duel.UntilChargeEnds();

        var rest = 0;
        duel.Run(10 * Second, Back, () => { rest++; return duel.Gorm.State != GormState.Recovering; });

        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeRecoverTime), rest - 1);
        Assert.Equal(GormState.Walking, duel.Gorm.State);
    }
}
