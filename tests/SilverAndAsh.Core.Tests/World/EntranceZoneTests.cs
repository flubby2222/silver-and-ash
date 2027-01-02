using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Tests.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1012: the quiet zone behind every door slot, and how far the points of a room lie from it. A point a player can
/// get near to before the enemy is out moves when the grates fall (issue #987); a room with such a point says so.
/// </summary>
public class EntranceZoneTests
{
    private static readonly Balance Balance = Balance.Default;

    private static readonly int EmergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);

    public static TheoryData<string> RoomNames => new(Directory
        .GetFiles(RepositoryFiles.Find("assets/rooms"), "*.txt", SearchOption.AllDirectories)
        .Select(file => $"{Path.GetFileName(Path.GetDirectoryName(file))}/{Path.GetFileName(file)}").Order(StringComparer.Ordinal));

    [Theory]
    [InlineData(RoomSide.North, 4, 0, 3, 5, 1, 2)]
    [InlineData(RoomSide.South, 4, 9, 3, 5, 7, 8)]
    [InlineData(RoomSide.West, 0, 4, 1, 2, 3, 5)]
    [InlineData(RoomSide.East, 9, 4, 7, 8, 3, 5)]
    public void The_zone_is_6_m_wide_and_4_m_deep_behind_the_door(RoomSide side, int x, int z, int left, int right, int top, int bottom)
    {
        var expected = Enumerable.Range(left, right - left + 1)
            .SelectMany(column => Enumerable.Range(top, bottom - top + 1).Select(row => (column, row)));

        Assert.Equal(expected.Order(), EntranceZone.Behind(new DoorSlot(x, z, side)).Order());
    }

    [Theory]
    [InlineData(4, 1, 0f)] // in the zone
    [InlineData(5, 2, 0f)] // in its corner
    [InlineData(4, 3, 1f)] // the cell behind it: half a cell from its edge
    [InlineData(4, 8, 11f)]
    [InlineData(7, 1, 3f)] // beside it
    [InlineData(1, 2, 3f)]
    [InlineData(7, 4, 4.2426f)] // both at once: 3 m and 3 m
    public void The_distance_is_measured_from_the_edge_of_the_zone(int x, int z, float metres)
    {
        Assert.Equal(metres, EntranceZone.MetresTo((x, z), new DoorSlot(4, 0, RoomSide.North)), 0.001f);
    }

    /// <summary>
    /// The one test over all templates: every enemy point lies farther from every entrance zone than the fastest player gets
    /// while an enemy comes out, plus the distance nobody comes out nearer than - or the file says <c>entrance: short</c>.
    /// Both ways round, so a room that has grown does not keep the note.
    /// </summary>
    [Theory]
    [MemberData(nameof(RoomNames))]
    public void A_room_says_if_a_player_can_reach_its_points_while_the_enemies_come_out(string name)
    {
        var room = RoomPreview.Load(RepositoryFiles.Find($"assets/rooms/{name}"));

        Assert.Equal(IsTooShort(room), room.HasShortEntrance);
    }

    [Theory]
    [InlineData(8, true)] // 15 m from the edge of the zone; 15.1 m are needed
    [InlineData(9, false)] // 17 m
    public void Only_a_point_out_of_reach_of_every_door_frees_a_room_from_the_note(int cellsBehindTheZone, bool tooShort)
    {
        // A hall with a door in the north and one point straight ahead of it.
        var rows = Enumerable.Repeat("#.....#", EntranceZone.Depth + cellsBehindTheZone - 1)
            .Prepend("###+###").Append("#..G..#").Append("#######");

        Assert.Equal(tooShort, IsTooShort(RoomTemplateParser.Parse(string.Join('\n', rows), RoomKind.Combat, "r")));
    }

    [Fact]
    public void The_note_is_kept_when_a_room_is_turned_or_mirrored_and_is_off_without_its_line()
    {
        const string Rows = "##+##\n#...#\n#####";
        var room = RoomTemplateParser.Parse("entrance: short\n" + Rows, RoomKind.Combat, "r");

        Assert.True(room.HasShortEntrance);
        Assert.True(room.Rotated(1).HasShortEntrance);
        Assert.True(room.Mirrored().HasShortEntrance);
        Assert.False(RoomTemplateParser.Parse(Rows, RoomKind.Combat, "r").HasShortEntrance);
    }

    [Theory]
    [InlineData("long")]
    [InlineData("Short")]
    [InlineData("")]
    public void Any_other_entrance_is_refused_with_its_line(string value)
    {
        var error = Assert.Throws<LevelFormatException>(
            () => RoomTemplateParser.Parse($"ceiling: 5\nentrance: {value}\n##+##\n#...#\n#####", RoomKind.Combat, "r"));

        Assert.Contains("line 2", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("entrance: short", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The reach the note is worked out with holds for a player who really moves, tick by tick: jump, dash in the air and
    /// dodge after the landing, and two dashes in the air - without and with the boots that make him faster, from every
    /// moment of the movement on.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void No_movement_gets_a_player_farther_than_the_reach_while_an_enemy_comes_out(bool boots, bool dodges)
    {
        const int Length = 60;
        var player = Runner(boots, Length);
        var track = new List<Vector2>();
        var dashes = 0;
        var dodged = 0;
        for (var tick = 0; tick < 180; tick++)
        {
            // Two thirds of a second to get up to speed; then jump on the ground and dash in the air - or dodge as soon as it lands.
            var running = tick >= 40;
            var inTheAir = !player.Player.IsGrounded;
            var dash = running && tick % 2 == 1 && (inTheAir || (dodges && dashes > 0));
            var jump = running && !inTheAir && !dash;
            player.Tick(PlayerInput.None with { Move = new(0f, 1f), Jump = jump, Dash = dash });
            dashes += player.Events.OfType<PlayerDashed>().Count();
            dodged += player.Events.OfType<PlayerDodged>().Count();
            track.Add(new(player.Player.Position.X, player.Player.Position.Z));
        }

        var farthest = Enumerable.Range(0, track.Count - EmergeTicks).Max(from => Vector2.Distance(track[from], track[from + EmergeTicks]));
        var reach = EmergenceTests.ReachWhileEmerging(player.Player);

        Assert.True(dodges ? dashes >= 1 && dodged >= 1 : dashes >= 2 && dodged == 0, $"{dashes} dashes in the air, {dodged} dodges.");
        Assert.InRange(farthest, reach * 0.7f, reach);
    }

    private static bool IsTooShort(RoomTemplate room)
    {
        var needed = EmergenceTests.ReachWhileEmerging(Runner(boots: true, 3).Player) + Balance.Difficulty.PlayerDistance;
        return RoomPoint.ForEnemies(room).Any(point => room.DoorSlots.Any(door => EntranceZone.MetresTo((point.X, point.Z), door) < needed));
    }

    // A player at the near end of an empty hall, looking along it.
    private static GameWorld Runner(bool boots, int length)
    {
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', Enumerable.Repeat("...", length - 1).Prepend(".P."))), 1);
        if (boots)
        {
            world.Player.Take(ItemKind.HuntersBoots);
        }

        return world;
    }
}
