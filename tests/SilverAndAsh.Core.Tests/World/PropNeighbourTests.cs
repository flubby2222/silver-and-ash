using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1443: what a level puts into its rooms besides the props keeps clear of them - the teleporters (issues #979,
/// #1575, #1611) and the wall pieces that stand out into the room (issue #1543).
/// </summary>
public class PropNeighbourTests
{
    private const int Seeds = 200;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly Lazy<GeneratedLevel[]> Levels = new(() => Build(Templates));

    private static GeneratedLevel[] Build(IReadOnlyList<RoomTemplate> templates)
    {
        var zero = new LevelZero(templates);
        return [.. Enumerable.Range(0, Seeds).Select(seed => zero.Build(seed, Balance.Default))];
    }

    [Fact]
    public void A_start_teleporter_whose_corner_holds_a_prop_moves_on_instead_of_standing_in_it()
    {
        // The start room of the game with a barrel in every corner; the game's own keeps its corners free.
        const string Text = "###+####\n#b....b#\n#......#\n+..P...+\n#......#\n#......#\n#b....b#\n###+####";
        var start = RoomTemplateParser.Parse(Text, RoomKind.Start, "start/full-corners.txt");
        var levels = Build([.. Templates.Where(template => template.Kind != RoomKind.Start), start]);

        Assert.All(levels, level =>
        {
            var teleporter = level.Teleporters!.Single(plan => plan.Site == TeleporterSite.Start);
            var room = level.Rooms[teleporter.Room];
            Assert.Equal(4, room.PropSlots!.Count);
            Assert.False(room.HasPropPlace((teleporter.X, teleporter.Z)), $"seed {level.Seed}: in a barrel");
        });
    }

    // A large prop on the teleporter's own place pushes it into a corner of a small room, where an enemy does not get at a
    // player behind its mirrors (the chair of the vault, seed 1070). Only the well, which keeps off the props, may move it.
    [Fact]
    public void No_prop_drives_the_midway_teleporter_from_the_place_it_has_in_a_bare_room()
    {
        var bare = Build([.. Templates.Select(WithoutProps)]);

        var same = Levels.Value.Zip(bare).Where(pair => pair.First.Well == pair.Second.Well).ToList();

        Assert.Contains(same, pair => MidwayRoom(pair.First).PropSlots!.Count > 0);
        Assert.All(same, pair => Assert.Equal(Midway(pair.Second), Midway(pair.First)));

        // Since issue #1809 the teleporter stands in a combat room on the way and in the small vault only when those are
        // full: so it is sent there, too.
        Assert.Contains(same, pair => InTheVault(pair.First) is not null);
        Assert.All(same, pair => Assert.Equal(InTheVault(pair.Second), InTheVault(pair.First)));
    }

    // Where the midway teleporter stands when the vault is the only room that can take it - null without such a place.
    private static TeleporterPlan? InTheVault(GeneratedLevel level)
    {
        var forced = level with
        {
            Rooms = level.Rooms.Select(room => room.TemplateName == "treasure/vault.txt" ? room : room with { ChestSlots = room.FloorCells }).ToList(),
            Teleporters = level.Teleporters!.Where(plan => plan.Site != TeleporterSite.Midway).ToList(),
        };
        return TeleporterPlacement.PlaceMidway(forced).Teleporters!.SingleOrDefault(plan => plan.Site == TeleporterSite.Midway);
    }

    [Fact]
    public void The_midway_teleporter_stands_beside_no_prop_where_another_cell_is_free()
    {
        Assert.All(Levels.Value, level =>
        {
            var teleporter = level.Teleporters!.Single(plan => plan.Site == TeleporterSite.Midway);
            var beside = level.Rooms[teleporter.Room].PropSlots!
                .Where(slot => Math.Abs(slot.X - teleporter.X) + Math.Abs(slot.Z - teleporter.Z) == 1);
            Assert.True(!beside.Any(), $"seed {level.Seed}: ({teleporter.X}, {teleporter.Z}) in {level.Rooms[teleporter.Room].TemplateName}");
        });

        // The rooms on the way (issue #1809) have their props far from the middle: the small vault shows the rule at work.
        Assert.All(Levels.Value, level =>
        {
            if (InTheVault(level) is { } teleporter)
            {
                var beside = level.Rooms[teleporter.Room].PropSlots!
                    .Where(slot => Math.Abs(slot.X - teleporter.X) + Math.Abs(slot.Z - teleporter.Z) == 1);
                Assert.True(!beside.Any(), $"seed {level.Seed}: ({teleporter.X}, {teleporter.Z}) in the vault");
            }
        });
    }

    [Fact]
    public void Behind_a_prop_the_wall_has_only_pieces_that_hang_above_it()
    {
        // Of the props that stand in a room: the pieces of the dungeon cell (issue #1475), up to 3.2 m high, are in the test
        // room only. As soon as a template has a place for one of them, it counts here by itself.
        var inRooms = Templates.SelectMany(template => template.PropSlots).Select(slot => slot.Symbol).ToHashSet();
        var tallest = PropLibrary.Sets.Where(set => inRooms.Contains(set.Symbol)).Max(set => set.Parts.Max(part => part.Up + part.Kind.Body.Height));
        var above = 0;
        foreach (var level in Levels.Value)
        {
            var places = level.Rooms.SelectMany(room => room.PropSlots ?? []).Select(slot => (slot.X, slot.Z)).ToHashSet();
            foreach (var tile in WallTilePlacement.Place(level).Where(tile => places.Contains((tile.X, tile.Z))))
            {
                Assert.True(tile.Shape.Bottom > tallest, $"seed {level.Seed}: {tile} reaches down to a prop");
                above++;
            }
        }

        Assert.True(above > 0, "no piece hangs above a prop: the walls behind them would all be plain");
    }

    private static RoomTemplate WithoutProps(RoomTemplate template)
    {
        // Only the rows: a setting above them ("ceiling: 4.5") is no place for props.
        var lines = File.ReadAllLines(RepositoryFiles.Find($"assets/rooms/{template.Name}"))
            .Select(line => line.Contains(':') ? line : PropLibrary.Sets.Aggregate(line, (row, set) => row.Replace(set.Symbol, '.')));
        return RoomTemplateParser.Parse(string.Join('\n', lines), template.Kind, template.Name);
    }

    private static TeleporterPlan Midway(GeneratedLevel level) => level.Teleporters!.Single(plan => plan.Site == TeleporterSite.Midway);

    private static PlacedRoom MidwayRoom(GeneratedLevel level) => level.Rooms[Midway(level).Room];
}
