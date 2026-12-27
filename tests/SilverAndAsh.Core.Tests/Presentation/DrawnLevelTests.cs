using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1730: when the finished meshes of the floors and walls still show the level - after a prop went, but not after
/// anything they are made of has changed. The game draws what <see cref="Drawn"/> puts together here.
/// </summary>
public class DrawnLevelTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // As WorldPainter does it: the level as built with the holes of its wall pieces.
    private static DrawnLevel Drawn(GameWorld world) => new(WallTileLook.WithHoles(world.LevelAsBuilt, world.WallTiles), world.Surfaces);

    private static IEnumerable<Face> Faces(DrawnLevel drawn) => LevelGeometry.Build(drawn.Level);

    [Fact]
    public void A_prop_that_breaks_falls_and_lands_changes_nothing_that_is_drawn_with_the_walls()
    {
        // Two crates on one another, 1.6 m before the player: a shot takes the lower one, the upper one falls.
        var lower = new Prop(PropLibrary.LargeCrate, 9f, 10.6f);
        var upper = new Prop(PropLibrary.SmallCrate, 9f, 10.6f, lower.Top);
        var room = string.Join('\n', ["#########", .. Enumerable.Range(0, 7).Select(z => z == 3 ? "#...P...#" : "#.......#"), "#########"]);
        var world = new GameWorld(LevelParser.Parse(room).WithProps([lower, upper]));
        PhotoStudio.Face(world.Player, new Vector3(9f, lower.Top / 2f, 10.6f));
        var before = Drawn(world);
        var (levels, last) = (0, world.LevelAsBuilt);

        var events = new List<GameEvent>();
        for (var tick = 0; tick < 3 * Second; tick++)
        {
            world.Tick(tick < Second && !events.OfType<PropFalling>().Any() ? Shoot : PlayerInput.None);
            events.AddRange(world.Events);
            levels += ReferenceEquals(last, world.LevelAsBuilt) ? 0 : 1;
            last = world.LevelAsBuilt;
            Assert.True(before.LooksLike(Drawn(world)), $"Tick {tick}: the meshes are made anew.");
        }

        // Counter-check: all three did happen, and each time there was a new level.
        Assert.Single(events.OfType<PropBroken>());
        Assert.Single(events.OfType<PropFalling>());
        Assert.Single(events.OfType<PropLanded>());
        Assert.Equal(2, levels);
        Assert.Equal(Faces(before), Faces(Drawn(world)));
    }

    [Fact]
    public void No_prop_or_column_of_a_whole_level_has_its_part_in_the_walls()
    {
        var world = new LevelZero(Templates).NewRun(1, Balance.Default);
        var before = Drawn(world);
        var props = world.LevelAsBuilt.Props;

        Assert.All(props, prop =>
        {
            Assert.True(world.RemoveProp(prop));
            Assert.True(before.LooksLike(Drawn(world)), $"{prop} goes, and the meshes are made anew.");
        });
        var bare = before with { Level = Drawn(world).Level.WithColumns([]) };

        Assert.True(props.Count > 50 && before.Level.Columns.Count > 0 && before.Level.WallCutouts.Count > 0);
        Assert.True(before.LooksLike(bare));
        Assert.Equal(Faces(before), Faces(bare));
    }

    [Fact]
    public void A_broken_wall_and_the_restart_after_it_make_the_meshes_anew()
    {
        // The player before the cracked wall in the cell (2, 1), a secret room behind it.
        static List<(int X, int Z)> Row(int z) => [(1, z), (2, z), (3, z)];
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Row(0), [], []),
            new(1, RoomKind.Secret, "nook", 0, 2, 5, 2, 1, [.. Row(2), .. Row(3)], [], []),
        ];
        var world = new GameWorld(
            LevelParser.Parse("#.P.#\n##.##\n#...#\n#...#"), 1, Balance.Default, [new(2, 1, 0, 1, RoomSide.South, DoorKind.Cracked)], rooms);
        var whole = Drawn(world);

        Run(world, PlayerInput.None with { Melee = true }, SimulationClock.SecondsToTicks(Balance.Default.Blade.ChargeTime) + 5);
        Run(world, PlayerInput.None, Second);
        var broken = Drawn(world);
        var again = Drawn(world.Restarted());

        Assert.True(world.Doors[0].IsOpen);
        Assert.False(whole.LooksLike(broken));
        Assert.False(broken.LooksLike(again));
        Assert.True(whole.LooksLike(again));
        Assert.Equal(Faces(whole), Faces(again));
    }

    [Fact]
    public void Another_level_other_surfaces_and_other_holes_make_the_meshes_anew()
    {
        var zero = new LevelZero(Templates);
        var first = Drawn(zero.NewRun(1, Balance.Default));
        var holes = first.Level.WallCutouts;

        Assert.True(first.LooksLike(first with { Level = first.Level.WithWallCutouts(holes) }));
        Assert.False(first.LooksLike(Drawn(zero.NewRun(2, Balance.Default))));
        Assert.False(first.LooksLike(first with { Surfaces = SurfaceVariants.For(zero.Build(2, Balance.Default)) }));
        Assert.False(first.LooksLike(first with { Level = first.Level.WithWallCutouts(holes.Skip(1)) }));
        Assert.False(first.LooksLike(first with { Level = first.Level.WithWallCutouts([holes[0] with { Bottom = holes[0].Bottom + 0.1f }, .. holes.Skip(1)]) }));
    }

    [Fact]
    public void Whichever_cell_changes_the_meshes_are_made_anew_if_a_face_does()
    {
        var level = LevelParser.Parse("######\n#P..##\n#....#\n######");
        var drawn = new DrawnLevel(level, SurfaceVariants.Plain);
        Cell[] kinds = [Cell.Wall, Cell.Floor, Cell.Floor with { FloorHeight = 0.3f }, Cell.Floor with { CeilingHeight = Cell.Floor.CeilingHeight - 0.2f }];
        var changed = 0;
        foreach (var (x, z) in from z in Enumerable.Range(0, level.Depth) from x in Enumerable.Range(0, level.Width) select (x, z))
        {
            foreach (var kind in kinds.Where(kind => !kind.IsSolid || (x, z) != (level.PlayerStartX, level.PlayerStartZ)))
            {
                var next = drawn with { Level = level.WithCells([(x, z, kind)]) };
                var same = Faces(drawn).SequenceEqual(Faces(next));
                Assert.Equal(same, drawn.LooksLike(next));
                changed += same ? 0 : 1;
            }
        }

        Assert.True(changed > 50, $"Only {changed} changes.");
    }
}
