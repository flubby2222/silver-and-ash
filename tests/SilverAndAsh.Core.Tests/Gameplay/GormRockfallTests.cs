using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1804: once every column of Gorm's hall has broken, stones keep falling until he dies. Each test runs the real
/// flow tick by tick: the player's input, then Gorm's act with the wear of the columns, as in a world.
/// </summary>
public class GormRockfallTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly GormBalance Values = Balance.Default.Gorm;
    private static readonly int Interval = SimulationClock.SecondsToTicks(Values.RockfallInterval);
    private static readonly int Warning = SimulationClock.SecondsToTicks(Values.StoneWarning);

    /// <summary>He walks, but never attacks: no player is ever within a range of 0. So every stone is one of the rockfall.</summary>
    private static readonly Balance NoAttacks = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f } };

    /// <summary>An open hall, 15 cells wide and 25 deep; the player in column 7, the row given.</summary>
    private static Level Hall(int row = 3, params Column[] columns)
    {
        var rows = Enumerable.Range(0, 25).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, row) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows)).WithColumns(columns);
    }

    /// <summary>A long hall with room for a whole charge: the player in row 40 of 70.</summary>
    private static Level LongHall(params Column[] columns)
    {
        var rows = Enumerable.Range(0, 70).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, 40) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows)).WithColumns(columns);
    }

    /// <summary>Two columns well away from the line between the player and Gorm, neither behind the other.</summary>
    private static readonly Column Near = Column.AtCell(9, 5);
    private static readonly Column Far = Column.AtCell(4, 9);

    /// <summary>Gorm and his players, ticked together; the columns wear as in a world.</summary>
    private sealed class Fight
    {
        public Fight(Level level, float distance = 6f, Balance? balance = null, int seed = 1, int rockfallSeed = 2,
            IReadOnlySet<(int X, int Z)>? arena = null, params Level[] furtherPlayers)
        {
            Level = level;
            Balance = balance ?? Tough;
            Wear = new ColumnWear(Balance.Columns.HitsToBreak);
            Players = [new Player(Level, new Random(0), balance: Balance)];
            Players.AddRange(furtherPlayers.Select((start, index) => new Player(start, new Random(0), balance: Balance) { Id = index + 1 }));
            Gorm = new Gorm(9, Players[0].Position + new Vector3(0f, 0f, distance), new Random(seed), -Vector3.UnitZ, Balance, arena, new Random(rockfallSeed));
        }

        public Level Level { get; }

        public Balance Balance { get; }

        public ColumnWear Wear { get; }

        public List<Player> Players { get; }

        public Player Player => Players[0];

        public Gorm Gorm { get; }

        public int Ticks { get; private set; }

        /// <summary>Every event with the tick it came in (the first tick is 1).</summary>
        public List<(int Tick, GameEvent Event)> Events { get; } = [];

        public void Tick(PlayerInput? input = null)
        {
            Ticks++;
            var events = new List<GameEvent>();
            foreach (var player in Players)
            {
                player.Tick(input ?? PlayerInput.None);
                events.AddRange(player.Events);
            }

            Gorm.Act(Level, Players, [.. Players.Select(player => player.Body)], events, columns: Wear);
            Events.AddRange(events.Select(e => (Ticks, e)));
        }

        public void Run(int ticks, Func<bool>? until = null)
        {
            for (var tick = 0; tick < ticks && until?.Invoke() != true; tick++)
            {
                Tick();
            }
        }

        public void Shatter(params Column[] columns)
        {
            foreach (var column in columns)
            {
                Wear.Shatter(column, 1f, []);
            }
        }

        /// <summary>The ticks in which stones came loose, with how many each time.</summary>
        public List<(int Tick, int Count)> Falls() => [.. Events.Where(each => each.Event is StoneFalling)
            .GroupBy(each => each.Tick).Select(group => (group.Key, group.Count()))];

        public List<Vector3> Spots() => [.. Events.Select(each => each.Event).OfType<StoneFalling>().Select(stone => stone.At)];

        public int TickOfBreak(Column column) => Events.Single(each => each.Event is ColumnBroke broke && broke.Column == column).Tick;
    }

    // ---- It begins with the last column -----------------------------------------------------------------------------

    [Fact]
    public void The_rockfall_begins_in_the_tick_his_hammer_breaks_the_last_column()
    {
        // Each column has one blow left. The first seed whose opening attack is the hammer: its wave reaches the near
        // column first and the far one later.
        var fight = Enumerable.Range(1, 40).Select(OpeningHammer).First(each => each is not null)!;

        fight.Run(2 * Second, () => fight.Wear.Broken.Count == 2);

        var first = fight.TickOfBreak(Near);
        var last = fight.TickOfBreak(Far);
        Assert.True(first < last, $"the near column broke in tick {first}, the far one in tick {last}");
        Assert.Equal([(last, Values.RockfallStones)], fight.Falls());

        static Fight? OpeningHammer(int seed)
        {
            var fight = new Fight(Hall(3, Near, Far), seed: seed);
            foreach (var column in new[] { Near, Far })
            {
                for (var blow = 1; blow < fight.Balance.Columns.HitsToBreak; blow++)
                {
                    fight.Wear.Strike(column, 1f, []);
                }
            }

            fight.Run(60 * Second, () => fight.Gorm.State == GormState.WindingUp);
            return fight.Gorm.Attack == GormAttack.Hammer ? fight : null;
        }
    }

    [Fact]
    public void The_rockfall_begins_in_the_tick_his_charge_breaks_the_last_column()
    {
        // Two columns a little beside the line of his run, which leave his sight of the player free: his body breaks the
        // one near him first, then the one near the player.
        var distance = Values.ChargeMinDistance + 6f;
        var player = new Player(LongHall(), new Random(0)).Position;
        var first = new Column(player.X + 1.2f, player.Z + distance - 4f);
        var second = new Column(player.X - 1.2f, player.Z + 4f);
        var fight = new Fight(LongHall(first, second), distance);
        var events = new List<GameEvent>();
        fight.Gorm.BeginPhase2(events);

        fight.Run(10 * Second, () => fight.Wear.Broken.Count == 2);

        var firstBroke = fight.TickOfBreak(first);
        var lastBroke = fight.TickOfBreak(second);
        Assert.True(firstBroke < lastBroke, $"the columns broke in ticks {firstBroke} and {lastBroke}");
        Assert.Equal(GormState.Charging, fight.Gorm.State);
        Assert.Equal([(lastBroke, Values.RockfallStones)], fight.Falls());
    }

    // ---- The clock --------------------------------------------------------------------------------------------------

    [Fact]
    public void The_stones_come_in_the_set_rhythm_whatever_he_does()
    {
        var fight = new Fight(Hall(3, Near));
        fight.Shatter(Near);
        var states = new HashSet<GormState>();
        for (var tick = 0; tick < 40 * Second; tick++)
        {
            fight.Tick();
            states.Add(fight.Gorm.State);
        }

        Assert.Equal(Expected(fight.Ticks), fight.Falls());
        Assert.Contains(GormState.Slamming, states);
        Assert.Contains(GormState.Swinging, states);
        Assert.Contains(GormState.Recovering, states);
    }

    [Fact]
    public void The_stones_do_not_pause_while_he_roars()
    {
        var fight = new Fight(Hall(3, Near), balance: NoAttacks);
        fight.Shatter(Near);
        // He starts to roar in the tick before the next stones are due, so they fall into the roar at any rhythm.
        fight.Run(Interval);
        fight.Gorm.BeginPhase2([]);
        var roaring = new List<int>();
        for (var tick = 0; tick < 4 * Second; tick++)
        {
            fight.Tick();
            if (fight.Gorm.State == GormState.Roaring)
            {
                roaring.Add(fight.Ticks);
            }
        }

        Assert.Equal(Expected(fight.Ticks), fight.Falls());
        Assert.Contains(fight.Falls(), fall => roaring.Contains(fall.Tick));
    }

    [Fact]
    public void An_interval_of_0_brings_no_rockfall()
    {
        var fight = new Fight(Hall(3, Near), balance: NoAttacks with { Gorm = NoAttacks.Gorm with { RockfallInterval = 0f } });
        fight.Shatter(Near);

        fight.Run(10 * Second);

        Assert.Empty(fight.Falls());
    }

    // The first stones in the first tick of the bare hall, then every interval.
    private static List<(int Tick, int Count)> Expected(int ticks) =>
        [.. Enumerable.Range(0, ((ticks - 1) / Interval) + 1).Select(fall => (1 + (fall * Interval), Values.RockfallStones))];

    // ---- The stones are those of phase 2 ----------------------------------------------------------------------------

    [Fact]
    public void Its_stones_warn_and_hit_like_the_stones_of_phase_2()
    {
        var balance = NoAttacks with { Gorm = NoAttacks.Gorm with { StoneSpread = 0.01f } };
        var fight = new Fight(Hall(3, Near), distance: 8f, balance: balance);
        fight.Shatter(Near);

        // Where the rhythm is shorter than the warning, the next stones already hang above the first ones.
        fight.Run(Warning);
        Assert.DoesNotContain(fight.Events, each => each.Event is StoneLanded);
        Assert.Equal(Expected(fight.Ticks).Sum(fall => fall.Count), fight.Gorm.Stones.Count());

        // Only the first ones land now.
        fight.Run(1);
        Assert.Equal(Values.RockfallStones, fight.Events.Count(each => each.Event is StoneLanded));
        Assert.Equal(Values.RockfallStones, fight.Events.Count(each => each.Event is StoneHit));
        Assert.Equal(balance.Player.MaxHealth - (Values.RockfallStones * Values.StoneDamage), fight.Player.Health);
    }

    [Fact]
    public void Its_stones_fall_near_the_player()
    {
        var fight = new Fight(Hall(3, Near), distance: 8f, balance: NoAttacks);
        fight.Shatter(Near);

        fight.Run(10 * Interval);

        var spots = fight.Spots();
        Assert.Equal(10 * Values.RockfallStones, spots.Count);
        Assert.All(spots, spot => Assert.InRange(FlatDistance(spot, fight.Player.Position), 0f, Values.StoneSpread));
    }

    [Fact]
    public void With_two_players_the_stones_do_not_always_fall_near_the_same_one()
    {
        // The second player 16 m from the first - farther than twice the spread, so every stone tells whom it was for.
        var fight = new Fight(Hall(3, Near), distance: 8f, balance: NoAttacks, furtherPlayers: Hall(11));
        fight.Shatter(Near);

        fight.Run(20 * Interval);

        var near = fight.Events.Where(each => each.Event is StoneFalling)
            .GroupBy(each => each.Tick)
            .Select(group => group.Select(each => Whom(((StoneFalling)each.Event).At)).Distinct().Single())
            .ToList();
        Assert.Contains(0, near);
        Assert.Contains(1, near);

        int Whom(Vector3 spot) => fight.Players.FindIndex(player => FlatDistance(spot, player.Position) <= Values.StoneSpread);
    }

    [Fact]
    public void No_stones_come_loose_for_a_dead_player()
    {
        var fight = new Fight(Hall(3, Near), distance: 8f, balance: NoAttacks, furtherPlayers: Hall(11));
        fight.Shatter(Near);
        fight.Players[1].TakeDamage(NoAttacks.Player.MaxHealth, []);
        Assert.True(fight.Players[1].IsDead);

        fight.Run(10 * Interval);

        Assert.NotEmpty(fight.Spots());
        Assert.All(fight.Spots(), spot => Assert.InRange(FlatDistance(spot, fight.Player.Position), 0f, Values.StoneSpread));
    }

    // His room in the tests that have one: the front half of the hall.
    private static readonly HashSet<(int X, int Z)> FrontHalf =
        [.. Enumerable.Range(0, 12).SelectMany(z => Enumerable.Range(0, 15).Select(x => (x, z)))];

    [Fact]
    public void In_co_op_no_stones_come_for_a_player_outside_his_hall()
    {
        // The second player stands just behind his room: near enough for stones around them to land in it.
        var fight = new Fight(Hall(3, Near), distance: 8f, balance: NoAttacks, arena: FrontHalf, furtherPlayers: Hall(12));
        fight.Shatter(Near);

        fight.Run(20 * Interval);

        Assert.Equal(Expected(fight.Ticks), fight.Falls());
        Assert.All(fight.Spots(), spot => Assert.InRange(FlatDistance(spot, fight.Player.Position), 0f, Values.StoneSpread));
    }

    [Fact]
    public void With_no_player_in_his_hall_nothing_falls()
    {
        var fight = new Fight(Hall(12, Near), balance: NoAttacks, arena: FrontHalf);
        fight.Shatter(Near);

        fight.Run(10 * Interval);

        Assert.Empty(fight.Falls());
    }

    [Fact]
    public void The_same_seed_brings_the_rockfall_down_on_the_same_spots()
    {
        static List<Vector3> Spots(int rockfallSeed)
        {
            var fight = new Fight(Hall(3, Near), rockfallSeed: rockfallSeed);
            fight.Shatter(Near);
            fight.Run(10 * Interval);
            return fight.Spots();
        }

        Assert.Equal(Spots(3), Spots(3));
        Assert.NotEqual(Spots(3), Spots(4));
    }

    // ---- When nothing falls -----------------------------------------------------------------------------------------

    [Fact]
    public void A_hall_without_columns_brings_no_rockfall()
    {
        var fight = new Fight(Hall(), balance: NoAttacks);

        fight.Run(10 * Second);

        Assert.Empty(fight.Falls());
    }

    [Fact]
    public void While_one_column_stands_nothing_falls()
    {
        var fight = new Fight(Hall(3, Near, Far), balance: NoAttacks);
        fight.Shatter(Near);

        fight.Run(10 * Second);

        Assert.Empty(fight.Falls());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_the_columns_of_his_hall_count(bool theOneInHisHallBroke)
    {
        // His room is the front half of the hall: one column in it, one behind it.
        var inside = Column.AtCell(9, 5);
        var outside = Column.AtCell(9, 20);
        var fight = new Fight(Hall(3, inside, outside), balance: NoAttacks, arena: FrontHalf);
        fight.Shatter(theOneInHisHallBroke ? inside : outside);

        fight.Run(10 * Second);

        Assert.Equal(theOneInHisHallBroke, fight.Falls().Count > 0);
    }

    [Fact]
    public void When_he_dies_the_rockfall_ends_and_the_stones_in_the_air_vanish()
    {
        var fight = new Fight(Hall(3, Near));
        fight.Shatter(Near);
        fight.Run(Interval + 1);
        Assert.NotEmpty(fight.Gorm.Stones);
        var fallen = fight.Falls().Count;
        var landed = fight.Events.Count(each => each.Event is StoneLanded);

        fight.Gorm.TakeDamage(Values.MaxHealth, []);
        fight.Run(10 * Second);

        Assert.Empty(fight.Gorm.Stones);
        Assert.Equal(fallen, fight.Falls().Count);
        Assert.Equal(landed, fight.Events.Count(each => each.Event is StoneLanded));
    }

    // ---- Room to get away -------------------------------------------------------------------------------------------

    /// <summary>
    /// The rockfall on top of a hammer's stones: never more rings at once than one hammer blow's and those of the falls
    /// of the rockfall that warn at the same time (one, unless its rhythm is shorter than the warning). Circles of radius r cannot cover a circle whose area is more than theirs together, so wherever a player
    /// stands there is a spot outside every ring within r * sqrt(rings) - and that is less than half of what they run
    /// while the rings warn (measured with the real spots: issue #1804).
    /// </summary>
    [Fact]
    public void There_is_always_room_to_get_out_of_every_ring()
    {
        var most = 0;
        foreach (var seed in Enumerable.Range(1, 5))
        {
            var fight = new Fight(Hall(3, Near), seed: seed, rockfallSeed: seed);
            fight.Shatter(Near);
            fight.Gorm.BeginPhase2([]);
            for (var tick = 0; tick < 60 * Second; tick++)
            {
                fight.Tick();
                most = Math.Max(most, fight.Gorm.Stones.Count());
            }
        }

        var fallsAtOnce = (Warning + Interval - 1) / Interval;
        Assert.Equal(Values.StoneCount + (fallsAtOnce * Values.RockfallStones), most);
        var wayOut = Values.StoneRadius * MathF.Sqrt(most);
        var inTime = Balance.Default.Player.MaxSpeed * (Values.StoneWarning - Balance.Default.Player.AccelerationTime);
        Assert.True(2f * wayOut < inTime, $"up to {wayOut:0.0} m out of the rings, {inTime:0.0} m run while they warn");
    }

    // ---- In the game world ------------------------------------------------------------------------------------------

    /// <summary>
    /// The rockfall draws from a stream of its own: in the same run with and without it, the hammer's stones fall on the
    /// same spots.
    /// </summary>
    [Fact]
    public void In_the_game_world_the_rockfall_moves_no_other_chance()
    {
        var (withSlams, withFalls) = Fought(Values.RockfallStones);
        var (withoutSlams, withoutFalls) = Fought(0);

        Assert.Equal(0, withoutFalls);
        Assert.True(withFalls > 0, "no stone of the rockfall fell - the test would prove nothing");
        Assert.Equal(withoutSlams, withSlams);

        // The spots of the first three hammer blows of phase 2, and how many stones came on top of those of the hammer.
        static (List<Vector3> Slams, int Falls) Fought(int rockfallStones)
        {
            var balance = Tough with
            {
                Columns = Tough.Columns with { HitsToBreak = 1 },
                Gorm = Tough.Gorm with { ChargeRange = 0f, RockfallStones = rockfallStones },
            };
            var world = GormHallWorld(LevelParser.Parse(GormHallMap).WithColumns([Column.AtCell(2, 6)]), balance: balance);
            EnterGormHall(world);
            world.Gorm!.TakeDamage(balance.Gorm.MaxHealth / 2, []);
            var slams = new List<Vector3>();
            var blows = 0;
            var all = 0;
            for (var tick = 0; tick < 120 * Second && blows < 3; tick++)
            {
                world.Tick(PlayerInput.None);
                var stones = world.Events.OfType<StoneFalling>().Select(stone => stone.At).ToList();
                all += stones.Count;

                // The hammer's stones come first in their tick.
                if (world.Events.Any(e => e is GormSlammed) && world.Gorm.IsInPhase2)
                {
                    blows++;
                    slams.AddRange(stones.Take(balance.Gorm.StoneCount));
                }
            }

            Assert.Equal(3, blows);
            Assert.Empty(world.Level.Columns);
            return (slams, all - (blows * balance.Gorm.StoneCount));
        }
    }
}
