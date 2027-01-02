using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1883, the rule of the rooms: every floor a player gets to, an enemy on the floor gets to as well, and comes back
/// from. Else one would be safe from the ghoul up there, and far enough from the edge from the crypt warden, too. Checked for
/// every room template with the way-finding of the game (<see cref="Pathfinder"/>). The rule is about floor cells: props and
/// fixed fittings one can climb are not part of it.
/// </summary>
public class PodiumWayTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly string RoomFolder = RepositoryFiles.Find("assets/rooms");

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RoomFolder);

    // A podium of 3 (0.75 m) in a corner, too high to step onto; then the same room with the steps 2 and 1 in front of it.
    private const string PodiumWithoutAWay = "#########\n#33.....#\n#33.....#\n#.......#\n#.......#\n####+####";

    private const string PodiumWithSteps = "#########\n#3321...#\n#33.....#\n#.......#\n#.......#\n####+####";

    // Three cells each way: from the cell in the corner the edge is 5 m away.
    private const string WidePodiumWithoutAWay = "#########\n#333....#\n#333....#\n#333....#\n#.......#\n####+####";

    // The same the other way round: one jumps down into the pit and only a player gets out again.
    private const string PitWithoutAWay = "#########\n#__.....#\n#__.....#\n#.......#\n#.......#\n####+####";

    // How high a ledge a player gets onto, under the ceiling it was asked for: worked out once for each.
    private static readonly Dictionary<float, float> Ledges = [];

    public static TheoryData<string> RoomNames
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var room in Templates)
            {
                data.Add(room.Name);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(RoomNames))]
    public void Every_floor_a_player_gets_to_a_walker_gets_to_and_back_from(string name)
    {
        var findings = Findings(Templates.Single(room => room.Name == name));

        Assert.True(findings.Count == 0, string.Join('\n', findings));
    }

    [Fact]
    public void Every_room_file_is_checked() =>
        Assert.Equal(Directory.GetFiles(RoomFolder, "*.txt", SearchOption.AllDirectories).Length, RoomNames.Count);

    [Fact]
    public void A_podium_without_a_way_is_found_with_its_room_and_places()
    {
        var findings = Findings(TestRoom(PodiumWithoutAWay));

        Assert.Equal(4, findings.Count);
        Assert.Contains(findings, finding =>
            finding.StartsWith("test/podium.txt, column 1, row 1 (floor 0.75 m)", StringComparison.Ordinal)
            && finding.EndsWith("no walker finds a way there", StringComparison.Ordinal));
    }

    [Fact]
    public void The_same_podium_with_steps_is_fine() => Assert.Empty(Findings(TestRoom(PodiumWithSteps)));

    [Fact]
    public void A_pit_a_walker_does_not_get_out_of_is_found()
    {
        var findings = Findings(TestRoom(PitWithoutAWay));

        Assert.Equal(4, findings.Count);
        Assert.All(findings, finding => Assert.EndsWith("a walker gets there and finds no way back", finding, StringComparison.Ordinal));
    }

    // What the rule is there for, in the ticks of the game: up there without a way no ghoul strikes a player. The warden waits
    // at the foot of the podium (issue #535), and from there its ring of light reaches a low floor (issue #1780), but no
    // farther: on the wide podium a player 5 m from the edge is safe from it, too.
    [Theory]
    [InlineData("ghoul", PodiumWithoutAWay, false)]
    [InlineData("ghoul", PodiumWithSteps, true)]
    [InlineData("strong ghoul", PodiumWithoutAWay, false)]
    [InlineData("strong ghoul", PodiumWithSteps, true)]
    [InlineData("warden", PodiumWithoutAWay, true)]
    [InlineData("warden", PodiumWithSteps, true)]
    [InlineData("warden", WidePodiumWithoutAWay, false)]
    public void A_player_on_the_podium_is_struck_only_by_a_way_up_or_by_the_ring_from_below(string enemy, string map, bool struck)
    {
        var generated = new RoomPreview(TestRoom(map), withEnemies: false).Build(1, Balance.Default);
        var ring = RoomPreview.Ring;
        (int X, int Z)[] start = [(6 + ring, 4 + ring)];
        var isWarden = enemy == "warden";
        var level = generated.Level.WithEnemies(isWarden ? [] : start, [], [], isWarden ? start : []);
        var always = Tough.Variants.Ghoul with { Chance = 1f, MaxChance = 1f, MinDistance = 0 };
        var world = new GameWorld(level, balance: enemy == "strong ghoul" ? Tough with { Variants = Tough.Variants with { Ghoul = always } } : Tough);
        var walker = Assert.Single(world.Enemies);
        walker.TakeDamage(1, []);
        var podium = level.CellCenter(1 + ring, 1 + ring);
        world.Player.PlaceAt(podium);
        var health = world.Player.Health;

        var wasStruck = RunUntil(world, PlayerInput.None, 30 * Second, w => w.Player.Health < health);

        Assert.Equal(podium.Y, world.Player.Position.Y);
        Assert.True(wasStruck == struck, $"The {enemy} at {walker.ShownPosition}, the player at {podium}, struck: {wasStruck}.");
    }

    // The test would prove nothing with a player who gets onto nothing: a jump alone takes them up as high as it lifts
    // their feet and then a step, and the dash upwards higher still.
    [Fact]
    public void The_ledges_are_measured_with_a_jump_and_a_dash()
    {
        var jump = Balance.Default.Player.JumpHeight;

        Assert.True(HighestLedge(RoomTemplate.RoomCeilingHeight) > jump + BodySizes.Player.StepHeight);
        Assert.False(GetsOnto(jump + BodySizes.Player.StepHeight + 0.5f, RoomTemplate.RoomCeilingHeight, dashes: false));
        Assert.True(GetsOnto(jump, RoomTemplate.RoomCeilingHeight, dashes: false));
    }

    private static RoomTemplate TestRoom(string map) => RoomTemplateParser.Parse(map, RoomKind.Combat, "test/podium.txt");

    // One line for each floor cell of the room that breaks the rule, with its place in the room file (from 0).
    private static List<string> Findings(RoomTemplate room)
    {
        var preview = new RoomPreview(room, withEnemies: false);
        var generated = preview.Build(1, Balance.Default);
        var level = generated.Level;

        // Chests are walls to the walkers, as in the map the game searches their ways in. Props are not: the game closes
        // their cells only where that cuts off no way (PropWays).
        var chests = (generated.Chests ?? []).Select(chest => (chest.X, chest.Z)).ToHashSet();
        var ways = chests.Count == 0 ? level : level.WithEnemies([], []).WithCells(chests.Select(cell => (cell.X, cell.Z, Cell.Wall)));

        var door = preview.Entrance;
        var findings = new List<string>();
        foreach (var cell in PlayerCells(level, door, HighestLedge(room.CeilingHeight))
            .Where(cell => !chests.Contains(cell))
            .OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
        {
            var place = $"{room.Name}, column {cell.X - RoomPreview.Ring}, row {cell.Z - RoomPreview.Ring} "
                + FormattableString.Invariant($"(floor {level[cell.X, cell.Z].FloorHeight} m): ");
            if (Pathfinder.FindPath(ways, door, cell) is null)
            {
                findings.Add(place + "a player gets there, no walker finds a way there");
            }
            else if (Pathfinder.FindPath(ways, cell, door) is null)
            {
                findings.Add(place + "a walker gets there and finds no way back");
            }
        }

        return findings;
    }

    // The cells a player gets to from the door: from cell to neighbour, up by no more than the highest ledge they get onto,
    // down any way, and only where there is room to stand. Straight neighbours only: whoever gets diagonally somewhere gets
    // there over one of the two between, and between two walls no player squeezes through.
    private static HashSet<(int X, int Z)> PlayerCells(Level level, (int X, int Z) door, float ledge)
    {
        var reached = new HashSet<(int X, int Z)> { door };
        var next = new Queue<(int X, int Z)>([door]);
        while (next.TryDequeue(out var from))
        {
            foreach (var (x, z) in ((int, int)[])[(from.X + 1, from.Z), (from.X - 1, from.Z), (from.X, from.Z + 1), (from.X, from.Z - 1)])
            {
                var cell = level[x, z];
                if (!cell.IsSolid && cell.FloorHeight - level[from.X, from.Z].FloorHeight <= ledge
                    && cell.CeilingHeight - cell.FloorHeight >= BodySizes.Player.Height && reached.Add((x, z)))
                {
                    next.Enqueue((x, z));
                }
            }
        }

        return reached;
    }

    // The highest ledge the player of the game gets onto under this ceiling, to 5 cm: by halving between a step, which
    // one walks up, and what leaves no room to stand.
    private static float HighestLedge(float ceiling)
    {
        lock (Ledges)
        {
            if (!Ledges.TryGetValue(ceiling, out var ledge))
            {
                var (low, high) = (BodySizes.Player.StepHeight, ceiling - BodySizes.Player.Height);
                while (high - low > 0.05f)
                {
                    var middle = (low + high) / 2f;
                    (low, high) = GetsOnto(middle, ceiling, dashes: true) ? (middle, high) : (low, middle);
                }

                Ledges[ceiling] = ledge = low;
            }

            return ledge;
        }
    }

    // Tries a real player at a ledge: they start before it, hold forward, jump and - if asked for - dash once, looking up.
    private static bool GetsOnto(float height, float ceiling, bool dashes)
    {
        const int Length = 8;
        const int LedgeFrom = 4;
        var cells = new Cell[1, Length];
        for (var z = 0; z < Length; z++)
        {
            cells[0, z] = new Cell(false, z < LedgeFrom ? 0f : height, ceiling);
        }

        var level = new Level(cells, 0, 0);
        var jumpTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.JumpDuration);
        var face = LedgeFrom * Level.CellSize;
        foreach (var runUp in (float[])[0f, 0.5f, 1.5f, 3f])
        {
            foreach (var pitch in (float[])[30f, 60f, 85f])
            {
                for (var dashAt = 1; dashAt <= (dashes ? jumpTicks : 1); dashAt++)
                {
                    var player = new Player(level, new Random(0), balance: Balance.Default);
                    var start = new Vector3(Level.CellSize / 2f, 0f, face - BodySizes.Player.Radius - runUp);
                    player.PlaceAt(start);
                    var (sin, cos) = MathF.SinCos(pitch * MathF.PI / 180f);
                    PhotoStudio.Face(player, player.EyePosition + new Vector3(0f, sin, cos));
                    player.Tick(PlayerInput.None);
                    for (var tick = 0; tick < 3 * jumpTicks; tick++)
                    {
                        player.Tick(new PlayerInput(new Vector2(0f, 1f), Vector2.Zero, Jump: tick == 0, Dash: dashes && tick == dashAt));
                        if (player.IsGrounded && player.Position.Z > face && player.Position.Y >= height - 0.001f)
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }
}
