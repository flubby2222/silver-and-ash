using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Gameplay;

// For the two classes in the middle of this file. Inside the namespace, so that Balance and LevelZero mean these fields
// and not the types of Core with the same names.
using static SilverAndAsh.Core.Tests.Gameplay.EnemyMinimumDistanceTests;

/// <summary>
/// Issue #987: no enemy comes out nearer than <see cref="DifficultyBalance.PlayerDistance"/> to ANY player. The earlier
/// tests (issue #445) put the player by hand on an enemy's start cell; here the player really walks in through a door
/// of every combat room, tick by tick, and the distance of every enemy is measured in the tick it is out (before, the
/// distance held only in the tick the room sealed: whoever kept running in was in front of it when it came out).
/// </summary>
public partial class EnemyMinimumDistanceTests(ITestOutputHelper output)
{
    private const int Seeds = 100;

    internal static readonly LevelZero LevelZero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    internal static readonly Balance Balance = Balance.Default;

    internal static (int X, int Z) Cell(Vector3 position) => Level.ToGrid(position.X, position.Z);

    internal static float FlatMetres(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>One way into a room: the cell in front of the door outside, and the direction in (a unit step).</summary>
    internal static IEnumerable<((int X, int Z) Outside, (int X, int Z) Step, LevelDoor Door)> Entrances(GeneratedLevel generated, PlacedRoom room)
    {
        var floor = room.FloorCells.ToHashSet();
        foreach (var door in generated.Doors.Where(door => (door.RoomA == room.Index || door.RoomB == room.Index) && door.Kind == DoorKind.Normal))
        {
            foreach (var step in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var inside = (door.X + step.Item1, door.Z + step.Item2);
                var outside = (door.X - step.Item1, door.Z - step.Item2);
                if (floor.Contains(inside) && !floor.Contains(outside) && !generated.Level[outside.Item1, outside.Item2].IsSolid)
                {
                    yield return (outside, step, door);
                }
            }
        }
    }

    internal static GameWorld WorldAt(GeneratedLevel generated, int seed, (int X, int Z) start, Balance balance)
    {
        var level = generated.Level;
        var cells = new Cell[level.Width, level.Depth];
        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                cells[x, z] = level[x, z];
            }
        }

        var moved = new Level(
            cells, start.X, start.Z, level.DummyPositions.Select(Cell), level.GhoulPositions.Select(Cell),
            level.BatPositions.Select(Cell), level.BossPositions.Select(Cell), level.WardenPositions.Select(Cell),
            level.SkeletonPositions.Select(Cell));
        return new GameWorld(moved, seed, balance, generated.Doors, generated.Rooms, generated.Chests);
    }

    // How far an enemy has come out (Gorm never hides: always 1).
    private static float Fraction(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.Emergence.Fraction,
        Bat bat => bat.Emergence.Fraction,
        CryptWarden warden => warden.Emergence.Fraction,
        CrossbowSkeleton skeleton => skeleton.Emergence.Fraction,
        _ => 1f,
    };

    // Where an enemy stands, seen from above.
    private static Vector2 Flat(IEnemy enemy) => new(enemy.Body.Position.X, enemy.Body.Position.Z);

    internal static IEnumerable<IEnemy> InRoom(GameWorld world, RoomState room) =>
        world.Enemies.Where(enemy => room.Cells.Contains(Cell(enemy.Body.Position)));

    /// <summary>
    /// Walks a player in through the entrance; returns the world in the tick the room sealed, or null. With
    /// <paramref name="jumpInBoots"/> the player wears Hunter's Boots and jumps once, behind the doorway.
    /// </summary>
    internal static GameWorld? WalkIn(
        GeneratedLevel generated, int seed, PlacedRoom plan, ((int X, int Z) Outside, (int X, int Z) Step, LevelDoor Door) way, Balance balance,
        bool jumpInBoots = false)
    {
        GameWorld world;
        try
        {
            world = WorldAt(generated, seed, way.Outside, balance);
        }
        catch (ArgumentException)
        {
            return null;
        }

        var yaw = MathF.Atan2(way.Step.X, way.Step.Z);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(-yaw / ControlSettings.MouseSensitivity, 0f) });
        var room = world.Rooms[plan.Index];
        if (jumpInBoots)
        {
            world.Player.Take(ItemKind.HuntersBoots);
        }

        world.Tick(PlayerInput.None with { Interact = true });
        var toJump = jumpInBoots;
        for (var tick = 0; tick < 600 && !room.IsSealed; tick++)
        {
            // The room seals a few ticks later, when the whole body is inside: the player is still low then and lands soon.
            var jump = toJump && Cell(world.Player.Position) == (way.Door.X + way.Step.X, way.Door.Z + way.Step.Z);
            toJump &= !jump;
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f), Jump = jump });
        }

        return room.IsSealed ? world : null;
    }

    private static readonly int EmergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);

    // Time enough to notice an enemy that starts coming out anew again and again.
    internal static readonly int Window = 10 * EmergeTicks;

    // Time by which every enemy must be out: one emerge time (nobody gives way while coming out, issue #1573).
    private static readonly int OutByTick = EmergeTicks;

    /// <summary>
    /// What a run into every combat room measured. Moved: enemies that changed place after the tick the room sealed and
    /// before they were out (issue #1573); PlacedElsewhere: enemies moved in that tick, still hidden; InSight: enemies a
    /// player can see once all are out, Far: those of them farther away than 12 m (the ghoul's sight before issue #1573),
    /// Idle: those of them that stand there and have noticed nobody.
    /// </summary>
    private sealed record Run(
        List<string> PlacedTooNear, List<string> OutTooNear, List<string> Late, List<string> Moved, List<string> Idle,
        int Entered, int Checked, int SeedsHit, int PlacedElsewhere, int InSight, int Far)
    {
        /// <summary>Rooms in which the player dashed exactly twice, both in the air, before all enemies were out.</summary>
        public int TwoAirDashes { get; init; }

        /// <summary>Rooms that sealed while the player was in the air.</summary>
        public int InTheAirWhenSealed { get; init; }

        /// <summary>The nearest any enemy came out to a player (m).</summary>
        public float Nearest { get; init; }

        /// <summary>
        /// Counted for the two fastest styles only, instead of in OutTooNear: enemies out nearer than the player distance in
        /// a room without a free cell out of reach (issue #1573, rules 4 and 5).
        /// </summary>
        public int NearWithoutCell { get; init; }
    }

    // In the tick the room sealed: is a cell left, clear of the doors, that this player cannot get near to in time?
    private static bool HasACellOutOfReach(GameWorld world, RoomState room, IReadOnlyList<IEnemy> enemies) =>
        CellsOutOfReach(world, room, enemies).Any();

    // The cells left in the tick the room sealed: free, clear of the doors, and out of this player's reach.
    internal static IEnumerable<(int X, int Z)> CellsOutOfReach(GameWorld world, RoomState room, IReadOnlyList<IEnemy> enemies)
    {
        var needed = Balance.Difficulty.PlayerDistance + EmergenceTests.ReachWhileEmerging(world.Player);
        var doors = room.DoorIds.SelectMany(id => world.Doors[id].Cells).ToList();
        var floor = room.Cells.ToHashSet();
        var occupied = enemies.Select(enemy => Cell(enemy.Body.Position)).ToHashSet();
        return room.Cells.Where(cell =>
            !occupied.Contains(cell)
            && FlatMetres(world.Level.CellCenter(cell.X, cell.Z), world.Player.Position) >= needed
            && doors.All(door => !World.DoorSides.Breaks(door, cell, floor, Balance.Difficulty)));
    }

    // It has not noticed anybody yet: it stands still, an easy target.
    private static bool IsIdle(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.State == GhoulState.Lurking,
        Bat bat => bat.State == BatState.Lurking,
        CryptWarden warden => warden.State == CryptWardenState.Lurking,
        _ => false,
    };

    // A player can see it: not beyond the end of the fog, and nothing between the player's eyes and its feet, its middle
    // or its top. Where the player looks does not count - he can turn round.
    private static bool IsInSight(GameWorld world, Player player, IEnemy enemy)
    {
        var body = enemy.Body;
        return Vector3.Distance(player.EyePosition, body.Position + new Vector3(0f, body.Height / 2f, 0f)) <= CameraFrame.FogEnd
            && new[] { 0.1f, 0.5f, 0.95f }.Any(part =>
                LineOfSight.IsClear(world.Level, player.EyePosition, body.Position + new Vector3(0f, body.Height * part, 0f)));
    }

    /// <summary>How the player moves after the room sealed.</summary>
    public enum Style
    {
        Walk,
        Chase,
        WalkAndDashOnce,
        ChaseAndDash,

        // Review of PR 1061, third round: jump, dash in the air, dodge after landing - every second tick a fresh press.
        WalkJumpAndDash,
        ChaseJumpAndDash,

        // The same with Hunter's Boots (ItemEffects.SpeedFactor), an item found in chests.
        ChaseJumpAndDashInBoots,

        // Review of PR 1609: the fastest way there is - jump, dash in the air, jump in the tick after the landing, dash again.
        // Dash is never pressed on the ground, so there is no slower dodge in between (as in the styles above).
        ChaseWithTwoAirDashes,

        // The same as fast as it gets: in Hunter's Boots worn before the room seals, and already in the air at that moment
        // (jumped right behind the doorway), so the first dash comes at once.
        JumpInWithTwoAirDashesInBoots,
    }

    // The 100-seed runs are measured once and shared by the tests (measured on 2026-12-14: the seven runs together take about 5.5 minutes in Debug, side by side; the longest, WalkAndDashOnce, sets that).
    // xUnit runs the cases of one class one after the other, so the first test that needs a run starts all of them side
    // by side on their own threads (issue #1161, SharedRuns); every test then waits only for the run it needs. Each run
    // builds its own worlds from the same immutable room templates.
    private static readonly SharedRuns<Style, Run> Runs = new(Enum.GetValues<Style>(), style => WalkIntoEveryRoom(Balance, style, Seeds));

    private static Run Measured(Style style) => Runs.Get(style);

    private static bool Chases(Style style) =>
        style is Style.Chase or Style.ChaseAndDash or Style.ChaseJumpAndDash or Style.ChaseJumpAndDashInBoots || DashesTwiceInTheAir(style);

    private static bool DashesTwiceInTheAir(Style style) => style is Style.ChaseWithTwoAirDashes or Style.JumpInWithTwoAirDashesInBoots;

    private static bool Jumps(Style style) => style is Style.WalkJumpAndDash or Style.ChaseJumpAndDash or Style.ChaseJumpAndDashInBoots;

    // The input of one tick: walking straight ahead or at the nearest enemy that is not out yet, and the dash button
    // pressed once (in the second tick) or every second tick (a fresh press each time; on the ground it is a dodge, in
    // the air a dash). Jumping styles press jump on the ground in the other ticks (right after a landing: a timed jump).
    private static PlayerInput InputFor(Style style, GameWorld world, IReadOnlyList<IEnemy> enemies, int tick)
    {
        var input = Chases(style) ? ChaseInput(world, enemies) : PlayerInput.None with { Move = new Vector2(0f, 1f) };
        if (DashesTwiceInTheAir(style))
        {
            // Jump whenever on the ground, dash in the tick after the jump (or at once, if already in the air).
            var inTheAir = !world.Player.IsGrounded;
            return input with { Jump = !inTheAir, Dash = inTheAir && (tick == 0 || world.Events.OfType<PlayerJumped>().Any()) };
        }

        var dash = style switch
        {
            Style.WalkAndDashOnce => tick == 1,
            Style.Walk or Style.Chase => false,
            _ => tick % 2 == 1,
        };
        var jump = Jumps(style) && world.Player.IsGrounded && tick % 2 == 0;
        return input with { Dash = dash, Jump = jump };
    }

    // One tick of the player: the look part goes in first (the game applies it once per frame, not in the tick), then the tick.
    private static void Step(Style style, GameWorld world, IReadOnlyList<IEnemy> enemies, int tick)
    {
        var input = InputFor(style, world, enemies, tick);
        world.Player.Look(input);
        world.Tick(input);
    }

    // Turns the player (in place) toward the nearest enemy of the room that is not out yet - the chase.
    private static PlayerInput ChaseInput(GameWorld world, IReadOnlyList<IEnemy> enemies)
    {
        var player = world.Player;
        var target = enemies.Where(enemy => !enemy.IsOut && !enemy.IsDead).MinBy(enemy => FlatMetres(enemy.Body.Position, player.Position));
        if (target is null)
        {
            return PlayerInput.None with { Move = new Vector2(0f, 1f) };
        }

        var wanted = MathF.Atan2(target.Body.Position.X - player.Position.X, target.Body.Position.Z - player.Position.Z);
        var turn = wanted - player.View.YawRadians;
        turn -= MathF.Tau * MathF.Round(turn / MathF.Tau);
        return PlayerInput.None with { Move = new Vector2(0f, 1f), Look = new Vector2(-turn / ControlSettings.MouseSensitivity, 0f) };
    }

    // Walks in at every combat room by its first way in and then keeps on walking straight ahead (or, with chase, runs at
    // the nearest enemy that is not out yet, turning every tick). Measures for every enemy of the room: how near the
    // nearest player is in each tick the enemy is placed (its position changes while it is not out - the last one counts
    // for issue #987), how near in the first tick it is out, and by which tick it is out.
    private static Run WalkIntoEveryRoom(Balance balance, Style style, int seeds)
    {
        var placedTooNear = new List<string>();
        var outTooNear = new List<string>();
        var late = new List<string>();
        var moved = new List<string>();
        var idle = new List<string>();
        var entered = 0;
        var checkedEnemies = 0;
        var placedElsewhere = 0;
        var inSight = 0;
        var far = 0;
        var twoAirDashes = 0;
        var inTheAirWhenSealed = 0;
        var nearest = float.MaxValue;
        var nearWithoutCell = 0;
        var least = balance.Difficulty.PlayerDistance;
        var hit = new HashSet<int>();
        for (var seed = 0; seed < seeds; seed++)
        {
            var generated = LevelZero.Build(seed, balance);
            var startCells = generated.Level.GhoulPositions.Concat(generated.Level.BatPositions).Concat(generated.Level.WardenPositions).Select(Cell).ToHashSet();
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, balance, jumpInBoots: style == Style.JumpInWithTwoAirDashesInBoots);
                    if (world is null)
                    {
                        continue;
                    }

                    var jumps = 0;
                    var dashes = 0;
                    var dodges = 0;
                    inTheAirWhenSealed += world.Player.IsGrounded ? 0 : 1;
                    if (style == Style.ChaseJumpAndDashInBoots)
                    {
                        world.Player.Take(ItemKind.HuntersBoots);
                    }

                    entered++;
                    var room = world.Rooms[plan.Index];
                    var enemies = InRoom(world, room).Where(enemy => !enemy.IsDead).ToList();
                    var before = enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);
                    placedElsewhere += enemies.Count(enemy => !startCells.Contains(Cell(enemy.Body.Position)));
                    var seen = new HashSet<int>();
                    var hasCellOutOfReach = HasACellOutOfReach(world, room, enemies);
                    for (var tick = 0; tick <= Window && seen.Count < enemies.Count; tick++)
                    {
                        foreach (var enemy in enemies.Where(enemy => !seen.Contains(enemy.Id)))
                        {
                            // From the tick the room seals to the tick it is out (an enemy that is out acts only from the next tick on).
                            if (enemy.Body.Position != before[enemy.Id])
                            {
                                moved.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} changed place in tick {tick} while it came out.");
                            }

                            var near = world.Players.Min(player => FlatMetres(enemy.Body.Position, player.Position));
                            if (enemy.IsOut)
                            {
                                seen.Add(enemy.Id);
                                checkedEnemies++;
                                nearest = MathF.Min(nearest, near);
                                if (near < least && DashesTwiceInTheAir(style) && !hasCellOutOfReach)
                                {
                                    nearWithoutCell++;
                                }
                                else if (near < least)
                                {
                                    hit.Add(seed);
                                    outTooNear.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} is out {near:F2} m from a player.");
                                }

                                if (tick > OutByTick)
                                {
                                    late.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} is out only in tick {tick}.");
                                }
                            }
                            else if (tick == 0 || enemy.Body.Position != before[enemy.Id])
                            {
                                // Placed (in the tick the room seals; any later placement is counted in `moved`, too).
                                if (near < least)
                                {
                                    placedTooNear.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} placed {near:F2} m from a player in tick {tick}.");
                                }
                            }

                            before[enemy.Id] = enemy.Body.Position;
                        }

                        Step(style, world, enemies, tick);
                        jumps += world.Events.OfType<PlayerJumped>().Count();
                        dashes += world.Events.OfType<PlayerDashed>().Count();
                        dodges += world.Events.OfType<PlayerDodged>().Count();
                    }

                    twoAirDashes += dashes == 2 && jumps >= 2 && dodges == 0 ? 1 : 0;

                    // An enemy that never comes out would hide a violation - and softlock the room.
                    late.AddRange(enemies.Where(enemy => !seen.Contains(enemy.Id))
                        .Select(enemy => $"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} never comes out."));

                    // Issue #1573: all are out and had one tick to look round (the last Step above). Whom a player can see
                    // has noticed a player.
                    foreach (var enemy in enemies.Where(enemy => world.Players.Any(player => IsInSight(world, player, enemy))))
                    {
                        inSight++;
                        var metres = world.Players.Min(player => FlatMetres(enemy.Body.Position, player.Position));
                        far += metres > 12f ? 1 : 0;
                        if (IsIdle(enemy))
                        {
                            idle.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} stands idle {metres:F1} m from a player who can see it.");
                        }
                    }
                }
            }
        }

        return new Run(placedTooNear, outTooNear, late, moved, idle, entered, checkedEnemies, hit.Count, placedElsewhere, inSight, far)
        {
            TwoAirDashes = twoAirDashes,
            InTheAirWhenSealed = inTheAirWhenSealed,
            Nearest = nearest,
            NearWithoutCell = nearWithoutCell,
        };
    }

    [Theory]
    [InlineData(Style.ChaseWithTwoAirDashes, false)]
    [InlineData(Style.JumpInWithTwoAirDashesInBoots, true)]
    public void The_fastest_player_really_dashes_twice_in_the_air_while_the_enemies_come_out(Style style, bool jumpsIn)
    {
        // Review of PR 1609: a dash pressed on the ground is a dodge, one without stamina nothing at all - then the test below
        // would say nothing about the fastest way. Counted from what Core tells: exactly two dashes, with at least two jumps
        // and no dodge, in every room.
        var run = Measured(style);

        Assert.True(run.Entered > 500, $"Only {run.Entered} rooms entered.");
        Assert.True(run.TwoAirDashes == run.Entered, $"{style}: two dashes in the air in only {run.TwoAirDashes} of {run.Entered} rooms.");
        Assert.Equal(jumpsIn ? run.Entered : 0, run.InTheAirWhenSealed);
    }

    [Fact]
    public void No_enemy_is_placed_nearer_than_the_player_distance_to_a_player_who_keeps_walking_in()
    {
        // The criterion of issue #987 holds for the moment an enemy is (last) placed - in the tick the room seals and
        // whenever it gives way. The walking player may still be nearer when it is out (see the measurement below).
        var run = Measured(Style.Walk);

        Assert.True(run.Entered > 500, $"Only {run.Entered} rooms entered.");
        Assert.True(run.Checked > 1000, $"Only {run.Checked} enemies measured.");
        Assert.True(run.PlacedTooNear.Count == 0, $"{run.PlacedTooNear.Count} placements: {string.Join(" | ", run.PlacedTooNear.Take(5))}");
        Assert.True(run.Late.Count == 0, $"{run.Late.Count} enemies late: {string.Join(" | ", run.Late.Take(5))}");
    }

    [Fact]
    public void An_enemy_is_out_by_a_fixed_tick_even_if_the_player_chases_it()
    {
        // Review of PR 1061: a player running at an enemy that comes out made it sink and start anew without end (it is
        // not hittable meanwhile, and the next wave waits). It comes out in one emerge time, whatever the player does.
        var run = Measured(Style.Chase);

        Assert.True(run.Entered > 500, $"Only {run.Entered} rooms entered.");
        Assert.True(run.Checked > 1000, $"Only {run.Checked} enemies measured.");
        Assert.True(run.PlacedTooNear.Count == 0, $"{run.PlacedTooNear.Count} placements: {string.Join(" | ", run.PlacedTooNear.Take(5))}");
        Assert.True(run.Late.Count == 0, $"{run.Late.Count} of {run.Checked} enemies not out by tick {OutByTick}: {string.Join(" | ", run.Late.Take(5))}");
    }

    [Theory]
    [InlineData(Style.Walk)]
    [InlineData(Style.Chase)]
    [InlineData(Style.WalkAndDashOnce)]
    [InlineData(Style.ChaseAndDash)]
    [InlineData(Style.WalkJumpAndDash)]
    [InlineData(Style.ChaseJumpAndDash)]
    [InlineData(Style.ChaseJumpAndDashInBoots)]
    [InlineData(Style.ChaseWithTwoAirDashes)]
    [InlineData(Style.JumpInWithTwoAirDashesInBoots)]
    public void No_enemy_is_out_nearer_than_the_player_distance_however_the_player_moves(Style style)
    {
        // Issue #987, criterion 1, in the tick each enemy is out - and issue #1573: it never changes place after the tick the
        // room seals, so nobody can see it vanish. Both hold only if the place is chosen far enough away at once
        // (GameWorld.ReachWhileEmerging), whatever the player does then - walking, chasing, dodging, jumping with air dashes
        // and timed jumps, in Hunter's Boots.
        var run = Measured(style);
        output.WriteLine(
            $"{style}: {run.Entered} rooms, {run.Checked} enemies; out too near {run.OutTooNear.Count} ({run.SeedsHit} seeds), late {run.Late.Count}, " +
            $"placed elsewhere while hidden {run.PlacedElsewhere}, moved while coming out {run.Moved.Count}, nearest {run.Nearest:F2} m, " +
            $"nearer than allowed in a room without a cell out of reach {run.NearWithoutCell}");

        // Rule 5: only in a room without a cell out of reach the fastest player may be nearer. That is rare (always 0 for the
        // other styles, which are held to the distance in every room).
        Assert.True(run.NearWithoutCell <= run.Checked / 500, $"{style}: {run.NearWithoutCell} of {run.Checked} out too near in rooms without a cell.");

        // The case really happens: enemies would have come out too near and were placed elsewhere, still hidden.
        Assert.True(run.PlacedElsewhere > 100, $"{style}: only {run.PlacedElsewhere} enemies were placed elsewhere.");
        Assert.True(run.Moved.Count == 0, $"{style}: {run.Moved.Count} of {run.Checked} moved: {string.Join(" | ", run.Moved.Take(3))}");

        Assert.True(run.OutTooNear.Count == 0, $"{style}: {run.OutTooNear.Count} of {run.Checked} out too near, in {run.SeedsHit} seeds: {string.Join(" | ", run.OutTooNear.Take(3))}");
        Assert.True(run.PlacedTooNear.Count == 0, $"{style}: {run.PlacedTooNear.Count} placements: {string.Join(" | ", run.PlacedTooNear.Take(3))}");
        Assert.True(run.Late.Count == 0, $"{style}: {run.Late.Count} enemies late: {string.Join(" | ", run.Late.Take(3))}");
    }

}

// The two long tests that need none of the shared runs, each in a class of its own: xUnit runs the tests of one class one
// after the other, so there they waited for the runs of the class above, the longest of the suite (issue #1161). Siblings
// and not nested classes: tools/test-aenderungen.ps1 only sees the methods of classes on the outermost level.
public class EnemyMinimumDistanceOutOfReachTests(ITestOutputHelper output)
{
    [Fact]
    public void An_enemy_placed_out_of_reach_comes_out_on_the_nearest_cell_that_fits()
    {
        // Issue #1573: an enemy that gives way stays as near to its start cell as it can, so the room keeps the places the
        // level gave it. The player walks in through the door; in the tick the room seals no cell may be left that is out of
        // reach, clear of the doors and difficulty.spacing from the others, but nearer to the start cell than the chosen one.
        // (A cell that fits now was free when the enemy was placed, too: places are only ever taken in that tick.)
        var placed = 0;
        var couldBeFarther = 0;
        var passedOver = new List<string>();
        for (var seed = 0; seed < 20; seed++)
        {
            var generated = LevelZero.Build(seed, Balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, Balance);
                    if (world is null)
                    {
                        continue;
                    }

                    var starts = WorldAt(generated, seed, way.Outside, Balance).Enemies.ToDictionary(enemy => enemy.Id, enemy => Cell(enemy.Body.Position));
                    var room = world.Rooms[plan.Index];
                    var enemies = InRoom(world, room).Where(enemy => !enemy.IsDead).ToList();
                    var left = CellsOutOfReach(world, room, enemies).ToList();
                    var needed = Balance.Difficulty.PlayerDistance + EmergenceTests.ReachWhileEmerging(world.Player);
                    foreach (var enemy in enemies.Where(enemy =>
                        Cell(enemy.Body.Position) != starts[enemy.Id] && FlatMetres(enemy.Body.Position, world.Player.Position) >= needed))
                    {
                        float ToStart((int X, int Z) cell) =>
                            Vector2.Distance(new Vector2(cell.X, cell.Z), new Vector2(starts[enemy.Id].X, starts[enemy.Id].Z)) * Level.CellSize;

                        var chosen = ToStart(Cell(enemy.Body.Position));
                        var fitting = left.Where(cell => enemies.All(other => other == enemy
                            || FlatMetres(world.Level.CellCenter(cell.X, cell.Z), other.Body.Position) >= Balance.Difficulty.Spacing)).ToList();
                        placed++;
                        couldBeFarther += fitting.Any(cell => ToStart(cell) > chosen + 0.01f) ? 1 : 0;
                        if (fitting.Any(cell => ToStart(cell) < chosen - 0.01f))
                        {
                            passedOver.Add($"seed {seed}, room {plan.Index}: {enemy.GetType().Name} {enemy.Id} comes out {chosen:F1} m from its start cell, "
                                + $"a cell {fitting.Min(ToStart):F1} m from it fits, too");
                        }
                    }
                }
            }
        }

        output.WriteLine($"placed {placed}, with a farther cell that fits {couldBeFarther}, nearer cell passed over {passedOver.Count}");
        Assert.True(passedOver.Count == 0, $"{passedOver.Count} of {placed}: {string.Join(" | ", passedOver.Take(3))}");

        // The case really happens: there was a choice between a nearer and a farther cell.
        Assert.True(couldBeFarther > 100, $"Only {couldBeFarther} of {placed} enemies had a choice.");
    }
}

public class EnemyMinimumDistanceInTheWayTests
{
    [Fact]
    public void No_enemy_in_the_way_of_a_walking_player_changes_place_while_it_comes_out()
    {
        // Issue #1573: "Kein Gegner verschwindet oder wechselt den Platz im Blickfeld eines Spielers" - until then enemies
        // sank back and came out on another cell, in front of the player's eyes (counted as: an enemy stands elsewhere when
        // it is out than in the tick the room seals).
        var moved = 0;
        var all = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var generated = LevelZero.Build(seed, Balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, Balance);
                    if (world is null)
                    {
                        continue;
                    }

                    var enemies = InRoom(world, world.Rooms[plan.Index]).Where(enemy => !enemy.IsDead).ToList();
                    var starts = enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);
                    var seen = new HashSet<int>();
                    for (var tick = 0; tick <= Window && seen.Count < enemies.Count; tick++)
                    {
                        // Where each one is in the first tick it is out (after that a ghoul walks).
                        moved += enemies.Count(enemy => enemy.IsOut && seen.Add(enemy.Id) && enemy.Body.Position != starts[enemy.Id]);
                        world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
                    }

                    all += seen.Count;
                }
            }
        }

        Assert.True(all > 500, $"Only {all} enemies came out.");
        Assert.True(moved == 0, $"{moved} of {all} enemies changed place while they came out.");
    }
}

public partial class EnemyMinimumDistanceTests
{

    [Theory]
    [InlineData(Style.Walk)]
    [InlineData(Style.Chase)]
    [InlineData(Style.WalkAndDashOnce)]
    [InlineData(Style.ChaseAndDash)]
    [InlineData(Style.WalkJumpAndDash)]
    [InlineData(Style.ChaseJumpAndDash)]
    [InlineData(Style.ChaseJumpAndDashInBoots)]
    [InlineData(Style.ChaseWithTwoAirDashes)]
    [InlineData(Style.JumpInWithTwoAirDashesInBoots)]
    public void No_enemy_a_player_can_see_stands_idle_once_it_is_out(Style style)
    {
        // Issue #1573: an enemy far away that a player sees but that has not noticed him is an easy target. It looks from its
        // eyes, a player sees its whole body: one that stands behind a pillar and only sticks out at the side may still be
        // idle - those few are the reason for the 1 %.
        var run = Measured(style);
        output.WriteLine($"{style}: in sight {run.InSight} of {run.Checked}, farther than 12 m {run.Far}, idle {run.Idle.Count}: {string.Join(" | ", run.Idle.Take(3))}");

        Assert.True(run.Far > 100, $"{style}: only {run.Far} enemies in sight farther than 12 m - the case is missing.");
        Assert.True(run.Idle.Count <= run.InSight / 100, $"{style}: {run.Idle.Count} of {run.InSight} stand idle: {string.Join(" | ", run.Idle.Take(3))}");
    }

    [Fact]
    public void Every_enemy_that_waits_sees_farther_than_a_player_sees_through_the_fog()
    {
        // The rule behind the test above, for the values themselves: whoever raises the fog or lowers a sight range has to
        // keep them together. The far edge of a body must be in the fog before the enemy stops noticing (issue #1573).
        Assert.True(Balance.Ghoul.SightRange > CameraFrame.FogEnd + BodySizes.Ghoul.Radius, "Ghoul");
        Assert.True(Balance.Bat.SightRange > CameraFrame.FogEnd + BodySizes.Bat.Radius, "Bat");
        Assert.True(Balance.CryptWarden.SightRange > CameraFrame.FogEnd + BodySizes.CryptWarden.Radius, "CryptWarden");
    }

    // A hand-built combat room (as in FightStuckTests.WorldOf): 12 m long (a cell is 2 m), the player at one end, a ghoul 6 m from him. The
    // player would be nearer than playerDistance before the ghoul is out (0.8 s, he covers 4.8 m), and no cell of the room
    // is as far as playerDistance plus reach from him - so the ghoul comes out on the farthest cell.
    private const string ShortRoom = "########\n#P..G..#\n#......#\n#......#\n########";

    private static GameWorld HandBuiltRoom()
    {
        var rows = ShortRoom.Split('\n');
        var left = rows[0].Length;
        var level = LevelParser.Parse(string.Join('\n', rows.Select((row, z) => row + (z is >= 1 and <= 3 ? "#...#" : "#####"))));
        var open = Enumerable.Range(0, level.Width).SelectMany(x => Enumerable.Range(0, level.Depth).Select(z => (x, z)))
            .Where(cell => !level[cell.x, cell.z].IsSolid)
            .ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "s", 0, 0, 0, 0, 0, [], [], []),
            new(1, RoomKind.Combat, "t", 0, 0, left, level.Depth, 1, open.Where(cell => cell.x < left).ToList(), [], []),
            new(2, RoomKind.Boss, "boss", left, 0, 5, level.Depth, 2, open.Where(cell => cell.x >= left).ToList(), [], []),
        ];
        return new GameWorld(level, 1, Balance, [], rooms);
    }

    [Fact]
    public void In_a_room_without_a_safe_cell_a_chased_enemy_comes_out_on_the_farthest_cell_and_stays_there()
    {
        // No cell is out of the player's reach, so the ghoul comes out as far away as the room allows, chosen in the tick the
        // room seals (the first one here) - and it stays there, however near the player runs (issue #1573).
        var world = HandBuiltRoom();
        var enemies = world.Enemies.ToList();
        Assert.NotEmpty(enemies);

        var start = enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);
        Step(Style.Chase, world, enemies, 0);
        Assert.True(world.Rooms[1].IsSealed, "The room is not sealed in the first tick.");
        var placed = enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);
        Assert.All(enemies, enemy => Assert.True(placed[enemy.Id] != start[enemy.Id], "The ghoul stayed on its start cell - the room does not test the rule."));

        var outAt = -1;
        for (var tick = 1; tick <= 4 * EmergeTicks && outAt < 0; tick++)
        {
            Step(Style.Chase, world, enemies, tick);
            Assert.All(enemies, enemy => Assert.Equal(placed[enemy.Id], enemy.Body.Position));
            outAt = enemies.All(enemy => enemy.IsOut) ? tick : -1;
        }

        Assert.True(outAt >= 0 && outAt <= OutByTick, $"The ghoul is out in tick {outAt} (-1: never); the limit is {OutByTick}.");

        // And the player who ran after it is not in front of it then.
        var near = enemies.Min(enemy => FlatMetres(enemy.Body.Position, world.Player.Position));
        Assert.True(near >= Balance.Difficulty.PlayerDistance, $"The ghoul is out {near:F2} m from the chasing player.");
    }

    [Fact]
    public void Whenever_the_player_starts_to_chase_the_enemy_keeps_its_place_and_the_distance()
    {
        // The place chosen in the tick the room seals has to hold up to the very tick the enemy comes out, whenever the
        // player starts running at it: he stands and starts chasing in tick `wait` - one run for every wait. Every run is
        // driven tick by tick as the game does. (Until issue #1573 a last look moved the enemy in the tick it came out.)
        var least = Balance.Difficulty.PlayerDistance;
        var wouldBeTooNear = 0;
        for (var wait = 0; wait <= EmergeTicks; wait++)
        {
            var world = HandBuiltRoom();
            var enemies = world.Enemies.ToList();
            var start = enemies[0].Body.Position;
            var placed = Vector3.Zero;
            for (var tick = 0; tick <= 4 * EmergeTicks && !enemies.All(enemy => enemy.IsOut); tick++)
            {
                var input = tick >= wait ? ChaseInput(world, enemies) : PlayerInput.None;
                world.Player.Look(input);
                world.Tick(input);
                placed = tick == 0 ? enemies[0].Body.Position : placed;
                Assert.True(enemies[0].Body.Position == placed, $"Wait {wait}: the ghoul changed place in tick {tick}.");
            }

            Assert.True(enemies.All(enemy => enemy.IsOut), $"Wait {wait}: the ghoul never comes out.");
            var near = FlatMetres(enemies[0].Body.Position, world.Player.Position);
            Assert.True(near >= least, $"Wait {wait}: the ghoul is out {near:F2} m from the chasing player.");

            // The case this test is for: on its start cell the ghoul would have come out in front of him.
            wouldBeTooNear += FlatMetres(start, world.Player.Position) < least ? 1 : 0;
        }

        Assert.True(wouldBeTooNear > 0, "In no run would the start cell have been too near - the test checks nothing.");
    }

    [Fact]
    public void Where_no_cell_keeps_the_distance_the_enemies_still_come_out_and_the_room_clears()
    {
        // The error branch: a player distance no room can keep. An enemy that cannot give way stays where it is - it must
        // not sink back again and again (then it would never come out and the sealed room never clear).
        var balance = Balance with { Difficulty = Balance.Difficulty with { PlayerDistance = 1000f } };
        var rooms = 0;
        for (var seed = 0; seed < 15; seed++)
        {
            var generated = LevelZero.Build(seed, balance);
            foreach (var plan in generated.Rooms.Where(room => room.Kind == RoomKind.Combat))
            {
                foreach (var way in Entrances(generated, plan).Take(1))
                {
                    var world = WalkIn(generated, seed, plan, way, balance);
                    if (world is null)
                    {
                        continue;
                    }

                    rooms++;
                    var room = world.Rooms[plan.Index];
                    var enemies = InRoom(world, room).Where(enemy => !enemy.IsDead).ToList();
                    var shown = enemies.ToDictionary(enemy => enemy.Id, Fraction);
                    var stands = enemies.ToDictionary(enemy => enemy.Id, Flat);
                    for (var tick = 0; tick <= EmergeTicks + 1; tick++)
                    {
                        world.Tick(PlayerInput.None);

                        // It stays where it is: it never sinks back and starts coming out anew, and it is not moved to
                        // another cell - not when it would give way, not in the tick it comes out (review of PR 1061,
                        // round 3). Half a cell leaves room for the first step of an enemy that is out.
                        foreach (var enemy in enemies)
                        {
                            Assert.True(Fraction(enemy) >= shown[enemy.Id], $"Seed {seed}, room {plan.Index}: enemy {enemy.Id} sank back in tick {tick}.");
                            var moved = Vector2.Distance(Flat(enemy), stands[enemy.Id]);
                            Assert.True(moved < Level.CellSize / 2f, $"Seed {seed}, room {plan.Index}: enemy {enemy.Id} moved {moved:F2} m in tick {tick}.");
                            shown[enemy.Id] = Fraction(enemy);
                            stands[enemy.Id] = Flat(enemy);
                        }
                    }

                    Assert.All(enemies, enemy => Assert.True(enemy.IsOut, $"Seed {seed}, room {plan.Index}: enemy {enemy.Id} never comes out."));
                    foreach (var enemy in enemies)
                    {
                        ((ITarget)enemy).TakeDamage(1_000_000, []);
                    }

                    world.Tick(PlayerInput.None);
                    Assert.True(room.IsCleared, $"Seed {seed}, room {plan.Index}: never cleared.");
                }
            }
        }

        Assert.True(rooms > 50, $"Only {rooms} rooms entered.");
    }
}
