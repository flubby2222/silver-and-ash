using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1285: the boss room has six columns, not four - in the hall as the game builds it from
/// <c>assets/rooms/boss/great-hall.txt</c>, whichever way the room is turned. The ways between them stay free for Gorm
/// (his body, his charge) and for the players: measured from the real sizes, then walked tick by tick with
/// <see cref="Balance.Default"/>.
/// </summary>
public class BossRoomSixColumnsTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // As the game builds its levels (LevelZero.Build). Built once: generating is the slow part.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() => Enumerable.Range(0, 30)
        .Select(seed => new LevelZero(Templates).Build(seed, Balance.Default))
        .ToArray());

    private static readonly float GormWidth = 2f * BodySizes.Gorm.Radius;

    public static TheoryData<int> Seeds => new(Enumerable.Range(0, 6));

    private static PlacedRoom Boss(GeneratedLevel level) => level.Rooms.Single(room => room.Kind == RoomKind.Boss);

    private static Vector2 Middle(PlacedRoom room) => new(
        room.FloorCells.Average(cell => (cell.X + 0.5f) * Level.CellSize),
        room.FloorCells.Average(cell => (cell.Z + 0.5f) * Level.CellSize));

    /// <summary>The way from the door to Gorm's place: east-west if his place lies further from the middle in x than in z.</summary>
    private static bool WayRunsAlongX(GeneratedLevel level)
    {
        var gorm = level.Level.BossPositions.Single();
        var middle = Middle(Boss(level));
        return MathF.Abs(gorm.X - middle.X) > MathF.Abs(gorm.Z - middle.Y);
    }

    [Fact]
    public void Every_boss_room_has_six_columns()
    {
        Assert.All(Levels.Value, level => Assert.Equal(6, level.Level.Columns.Count));
    }

    [Fact]
    public void The_six_columns_stand_in_two_files_of_three_along_the_way_from_the_door_to_gorm()
    {
        foreach (var level in Levels.Value)
        {
            var alongX = WayRunsAlongX(level);
            var across = level.Level.Columns.Select(column => alongX ? column.Z : column.X).Distinct().Order().ToList();
            var along = level.Level.Columns.Select(column => alongX ? column.X : column.Z).Distinct().Order().ToList();

            Assert.Equal(2, across.Count);
            Assert.Equal(3, along.Count);
            Assert.All(level.Level.Columns.GroupBy(column => alongX ? column.Z : column.X), file => Assert.Equal(3, file.Count()));
        }
    }

    [Fact]
    public void The_columns_are_symmetric_about_the_way_and_about_the_rooms_middle()
    {
        foreach (var level in Levels.Value)
        {
            var middle = Middle(Boss(level));
            var alongX = WayRunsAlongX(level);
            foreach (var column in level.Level.Columns)
            {
                var turned = 2f * middle - column.Centre;
                var mirrored = alongX ? new Vector2(column.X, (2f * middle.Y) - column.Z) : new Vector2((2f * middle.X) - column.X, column.Z);
                Assert.Contains(level.Level.Columns, other => Vector2.Distance(other.Centre, turned) < 0.01f);
                Assert.Contains(level.Level.Columns, other => Vector2.Distance(other.Centre, mirrored) < 0.01f);
            }
        }
    }

    [Fact]
    public void Gorm_fits_between_any_two_columns_and_between_a_column_and_a_wall_with_a_body_to_spare()
    {
        // Gorm's width twice over: he and a player side by side - or he and the next blow's room to swing.
        var wanted = 2f * GormWidth;
        foreach (var level in Levels.Value)
        {
            var boss = Boss(level);
            var columns = level.Level.Columns;
            for (var first = 0; first < columns.Count; first++)
            {
                for (var second = first + 1; second < columns.Count; second++)
                {
                    var gap = Vector2.Distance(columns[first].Centre, columns[second].Centre) - (2f * Column.Radius);
                    Assert.True(gap >= wanted, $"Seed {level.Seed}: {gap} m between {columns[first]} and {columns[second]}.");
                }

                var walls = Enumerable.Range(boss.X, boss.Width)
                    .SelectMany(x => Enumerable.Range(boss.Z, boss.Depth).Select(z => (X: x, Z: z)))
                    .Where(cell => level.Level[cell.X, cell.Z].IsSolid)
                    .Select(cell => ColumnPlacement.GapToCell(columns[first], cell));
                Assert.True(walls.Min() >= wanted, $"Seed {level.Seed}: {walls.Min()} m between {columns[first]} and a wall.");
            }
        }
    }

    [Fact]
    public void The_way_from_the_door_to_gorm_and_the_stairs_cell_lie_free_of_columns()
    {
        var lane = GormWidth + (2f * Column.Radius) + 2f;
        foreach (var level in Levels.Value)
        {
            var boss = Boss(level);
            var gorm = level.Level.BossPositions.Single();
            var doorCells = level.Doors.SelectMany(door => door.Cells)
                .Where(door => boss.FloorCells.Any(cell => Math.Abs(cell.X - door.X) + Math.Abs(cell.Z - door.Z) == 1))
                .Select(door => level.Level.CellCenter(door.X, door.Z))
                .ToList();
            Assert.NotEmpty(doorCells);
            var doorway = new Vector3(doorCells.Average(c => c.X), 0f, doorCells.Average(c => c.Z));
            var way = (From: new Vector2(doorway.X, doorway.Z), To: new Vector2(gorm.X, gorm.Z));
            Assert.All(level.Level.Columns, column => Assert.True(
                DistanceToSegment(column.Centre, way.From, way.To) >= lane,
                $"Seed {level.Seed}: {column} comes within {lane} m of the way {way.From} - {way.To}."));

            // Where the fittings of the hall put the staircase (issue #1813): all cells it fills.
            var stairs = Stairs.PlaceIn(level.Level, boss.FloorCells);
            Assert.All(level.Level.Columns, column => Assert.All(Stairs.CellsAt(new Vector2(stairs.X, stairs.Z)), cell => Assert.True(
                ColumnPlacement.GapToCell(column, cell) >= GormWidth,
                $"Seed {level.Seed}: {column} crowds the stairs.")));
        }
    }

    [Fact]
    public void Every_open_place_of_the_boss_room_is_reachable_for_gorm_from_his_own()
    {
        // A flood over the room in half metres: no column closes off a pocket or a corner for his body.
        foreach (var level in Levels.Value.Take(8))
        {
            var boss = Boss(level);
            var open = new HashSet<(int X, int Z)>();
            for (var x = 0; x < (boss.Width * 4); x++)
            {
                for (var z = 0; z < (boss.Depth * 4); z++)
                {
                    if (!CharacterCollision.Overlaps(level.Level, PointAt(level.Level, boss, x, z), BodySizes.Gorm.Radius)
                        && boss.FloorCells.Contains(Level.ToGrid(boss.X * Level.CellSize + (x * 0.5f), boss.Z * Level.CellSize + (z * 0.5f))))
                    {
                        open.Add((x, z));
                    }
                }
            }

            var gorm = level.Level.BossPositions.Single();
            var start = ((int)((gorm.X - (boss.X * Level.CellSize)) / 0.5f), (int)((gorm.Z - (boss.Z * Level.CellSize)) / 0.5f));
            var reached = new HashSet<(int X, int Z)> { start };
            var queue = new Queue<(int X, int Z)>([start]);
            while (queue.TryDequeue(out var at))
            {
                foreach (var next in new[] { (at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1) })
                {
                    if (open.Contains(next) && reached.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            Assert.Contains(start, open);
            Assert.True(open.Count > 1000, "Hardly any open floor - the test would prove nothing.");
            Assert.Equal(open.Count, reached.Count);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Gorm_walks_up_to_a_player_standing_in_any_gap_between_two_neighbouring_columns(int seed)
    {
        var level = Levels.Value[seed];
        var noAttacks = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };
        var gaps = Gaps(level.Level.Columns);
        Assert.Equal(7, gaps.Count);

        foreach (var gap in gaps)
        {
            var world = new Duel(level, new Vector3(gap.X, 0f, gap.Y), noAttacks);
            var near = noAttacks.Gorm.StopDistance + 0.5f;

            for (var tick = 0; tick < 12 * Second && FlatDistance(world.Gorm.Position, world.Player.Position) > near; tick++)
            {
                world.Tick();
                Assert.False(CharacterCollision.Overlaps(world.Level, world.Gorm.Position, BodySizes.Gorm.Radius), $"Gorm inside a column at {world.Gorm.Position}.");
            }

            Assert.True(FlatDistance(world.Gorm.Position, world.Player.Position) <= near, $"Seed {seed}: Gorm stuck at {world.Gorm.Position}, the player in the gap at {gap}.");
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_charge_at_a_player_behind_any_of_the_six_columns_breaks_that_column(int seed)
    {
        var level = Levels.Value[seed];
        var middle = Middle(Boss(level));
        var alongX = WayRunsAlongX(level);
        var alongWay = alongX ? Vector2.UnitX : Vector2.UnitY;
        var charge = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };
        var distance = charge.Gorm.ChargeMinDistance + 0.5f;

        Assert.Equal(6, level.Level.Columns.Count);
        foreach (var column in level.Level.Columns)
        {
            // Across the way, from the file towards the middle: Gorm further in, the player two metres behind the column,
            // both a little to the side of it, so he sees the player past it and his body does not fit by it.
            var inwards = alongX ? new Vector2(0f, MathF.Sign(middle.Y - column.Z)) : new Vector2(MathF.Sign(middle.X - column.X), 0f);
            var aside = -0.7f * alongWay;
            var player = column.Centre - (2f * inwards) + aside;
            var gorm = column.Centre + ((distance - 2f) * inwards) + aside;
            var world = new Duel(level, new Vector3(player.X, 0f, player.Y), charge, new Vector3(gorm.X, 0f, gorm.Y));
            world.Gorm.TakeDamage(charge.Gorm.MaxHealth / 2, world.Events);
            world.Gorm.BeginPhase2(world.Events);

            for (var tick = 0; tick < 15 * Second && !world.Events.Any(e => e is ColumnBroke); tick++)
            {
                world.Tick();
            }

            var broke = Assert.Single(world.Events.OfType<ColumnBroke>());
            Assert.True(broke.Column == column, $"Seed {seed}: the charge broke {broke.Column}, not {column}.");
            Assert.Contains(world.Events, e => e is GormChargeStarted);
        }
    }

    // ---- Helpers ------------------------------------------------------------------------------------------------------

    /// <summary>The middles between each two neighbouring columns (in a file or in a row, none between them): seven.</summary>
    private static List<Vector2> Gaps(IReadOnlyList<Column> columns)
    {
        var gaps = new List<Vector2>();
        for (var first = 0; first < columns.Count; first++)
        {
            for (var second = first + 1; second < columns.Count; second++)
            {
                var (one, two) = (columns[first].Centre, columns[second].Centre);
                var sameLine = MathF.Abs(one.X - two.X) < 0.01f || MathF.Abs(one.Y - two.Y) < 0.01f;
                if (sameLine && !columns.Any(other => other.Centre != one && other.Centre != two && DistanceToSegment(other.Centre, one, two) < 0.01f))
                {
                    gaps.Add((one + two) / 2f);
                }
            }
        }

        return gaps;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        var line = to - from;
        var t = Math.Clamp(Vector2.Dot(point - from, line) / line.LengthSquared(), 0f, 1f);
        return Vector2.Distance(point, from + (t * line));
    }

    private static Vector3 PointAt(Level level, PlacedRoom boss, int x, int z)
    {
        var (worldX, worldZ) = ((boss.X * Level.CellSize) + (x * 0.5f), (boss.Z * Level.CellSize) + (z * 0.5f));
        var (cellX, cellZ) = Level.ToGrid(worldX, worldZ);
        return new Vector3(worldX, level[cellX, cellZ].FloorHeight, worldZ);
    }

    /// <summary>Gorm (at his own place unless told) and one still player in the real level, ticked together.</summary>
    private sealed class Duel
    {
        private readonly ColumnWear _wear;

        public Duel(GeneratedLevel generated, Vector3 player, Balance balance, Vector3? gorm = null)
        {
            var level = generated.Level;
            var (cellX, cellZ) = Level.ToGrid(player.X, player.Z);
            var cells = new Cell[level.Width, level.Depth];
            for (var x = 0; x < level.Width; x++)
            {
                for (var z = 0; z < level.Depth; z++)
                {
                    cells[x, z] = level[x, z];
                }
            }

            Level = new Level(cells, cellX, cellZ).WithColumns(level.Columns);
            var floor = Level[cellX, cellZ].FloorHeight;
            Player = new Player(Level, new Random(0), balance: balance);
            Player.PlaceAt(new Vector3(player.X, floor, player.Z));
            var at = gorm is { } given ? new Vector3(given.X, floor, given.Z) : level.BossPositions.Single();
            var facing = Vector3.Normalize((Player.Position - at) with { Y = 0f });
            Gorm = new Gorm(9, at, new Random(1), facing, balance);
            _wear = new ColumnWear(balance.Columns.HitsToBreak);
        }

        public Level Level { get; }

        public Player Player { get; }

        public Gorm Gorm { get; }

        public List<GameEvent> Events { get; } = [];

        public void Tick()
        {
            Player.Tick(PlayerInput.None);
            Events.AddRange(Player.Events);
            var events = new List<GameEvent>();
            Gorm.Act(Level, [Player], [Player.Body], events, columns: _wear);
            Events.AddRange(events);
        }
    }
}
