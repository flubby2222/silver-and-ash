using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The copies a level makes of itself (issue #1733): each changes the one thing it is asked for and keeps the rest, and only
/// one with other cells has a grid of its own - a door that opens makes several copies within one tick.
/// </summary>
public class LevelCopyTests
{
    private const int Side = 200;

    // 12 bytes for each cell: two heights and whether it is solid.
    private const int Grid = Side * Side * 12;

    private static readonly WallCutout Hole = new(0, 5, RoomSide.West, 0.5f, 1.5f, 0.5f, 1.5f);
    private static readonly Column Pillar = new(21f, 21f);
    private static readonly BossPortal Portal = new(41f, 41f, 0f, PassesAlongZ: true);
    private static readonly StairsBody Steps = new(61f, 61f);
    private static readonly Prop Barrel = new(PropLibrary.Barrel, 81f, 81f);
    private static readonly RoomLight Lamp = new(new Vector3(101f, 1.5f, 101f), RoomLightKind.Torch);
    private static readonly SurfaceLayer Moss = SurfaceLayer.Round(SurfaceLayerKind.Moss, new Vector3(111f, 0f, 111f), 1f, 1f);
    private static readonly Vector2 Place = new(62f, 62f);

    private static readonly Level Full = MakeFull();

    private static Level MakeFull()
    {
        var cells = new Cell[Side, Side];
        for (var x = 0; x < Side; x++)
        {
            for (var z = 0; z < Side; z++)
            {
                cells[x, z] = Cell.Floor;
            }
        }

        return new Level(cells, 1, 2, [(2, 2)], [(3, 2)], [(4, 2)], [(5, 2)], [(6, 2)], [(7, 2)])
            .WithWallCutouts([Hole]).WithColumns([Pillar]).WithPortals([Portal]).WithStairs([Steps]).WithProps([Barrel])
            .WithLights([Lamp]).WithLayers([Moss]).WithStairsPlace(Place);
    }

    // Each copy, and what of the level it changes.
    private static readonly Dictionary<string, (Func<Level, Level> Copy, string Changes)> Copies = new()
    {
        ["cells"] = (level => level.WithCells([(9, 9, Cell.Wall)]), "cells"),
        ["cutouts"] = (level => level.WithWallCutouts([]), "cutouts"),
        ["solids"] = (level => level.WithSolids([]), "solids"),
        ["columns"] = (level => level.WithColumns([]), "solids"),
        ["portals"] = (level => level.WithPortals([]), "solids"),
        ["stairs"] = (level => level.WithStairs([]), "solids"),
        ["props"] = (level => level.WithProps([]), "solids"),
        ["lights"] = (level => level.WithLights([]), "lights"),
        ["layers"] = (level => level.WithLayers([]), "layers"),
        ["place of the stairs"] = (level => level.WithStairsPlace(null), "place"),
        ["enemies"] = (level => level.WithEnemies([], []), "enemies"),
    };

    public static TheoryData<string> Names => [.. Copies.Keys];

    // All there is to a level, as text, by name.
    private static Dictionary<string, string> Look(Level level) => new()
    {
        ["size and start"] = $"{level.Width} {level.Depth} {level.PlayerStartX} {level.PlayerStartZ}",
        ["cells"] = string.Concat(Enumerable.Range(0, Side * Side).Select(i => level[i / Side, i % Side].IsSolid ? '#' : '.')),
        ["dummies"] = string.Join(' ', level.DummyPositions) + string.Join(' ', level.DummyCells),
        ["enemies"] = string.Join('|', ((IReadOnlyList<Vector3>[])
            [level.GhoulPositions, level.BatPositions, level.BossPositions, level.WardenPositions, level.SkeletonPositions]).Select(kind => string.Join(' ', kind))),
        ["cutouts"] = string.Join(' ', level.WallCutouts),
        ["solids"] = string.Join(' ', ((IEnumerable<object>)
            [
                .. level.Solids, .. level.Columns, .. level.Portals, .. level.Stairs, .. level.Props,
                .. level.StraightWayCircles.Select(circle => (object)circle),
                .. level.SolidsInCell(10, 10), .. level.SolidsInCell(20, 20), .. level.SolidsInCell(30, 30), .. level.SolidsInCell(40, 40),
            ])),
        ["lights"] = string.Join(' ', level.Lights()),
        ["layers"] = string.Join(' ', level.Layers()),
        ["place"] = $"{level.StairsPlace}",
    };

    // Otherwise the copies below could lose something without anybody noticing.
    [Fact]
    public void The_level_they_are_made_of_has_one_of_everything()
    {
        Assert.Equal([Pillar, Steps, Barrel, Portal], Full.Solids);
        Assert.Equal([Pillar, Steps, Portal], Full.SolidsInCell(30, 30));   // columns and portals name no extent: in every cell
        Assert.Equal([Pillar, Barrel, Portal], Full.SolidsInCell(40, 40));
        Assert.Equal([Pillar], Full.Columns);
        Assert.Equal([Portal], Full.Portals);
        Assert.Equal([Steps], Full.Stairs);
        Assert.Equal([Barrel], Full.Props);
        Assert.NotEmpty(Full.StraightWayCircles);
        Assert.Equal([Hole], Full.WallCutouts);
        Assert.Equal([Lamp], Full.Lights());
        Assert.Equal([Moss], Full.Layers());
        Assert.Equal(Place, Full.StairsPlace);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_copy_changes_what_it_is_asked_for_and_keeps_the_rest(string name)
    {
        var (copy, changes) = Copies[name];
        var before = Look(Full);

        var after = Look(copy(Full));

        Assert.Equal([changes], before.Keys.Where(part => before[part] != after[part]));
        Assert.Equal(before, Look(Full));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Only_a_copy_with_other_cells_makes_a_grid_and_just_one(string name)
    {
        var copy = Copies[name].Copy;
        copy(Full);

        var before = GC.GetAllocatedBytesForCurrentThread();
        copy(Full);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        var grids = name == "cells" ? 1 : 0;
        Assert.InRange(bytes, grids * Grid, (grids * Grid) + 20_000);
    }

    // The grid of a copy is its own: neither level sees what a later copy changes.
    [Fact]
    public void Copies_of_copies_do_not_touch_each_other()
    {
        var first = Full.WithCells([(9, 9, Cell.Wall)]);
        var second = first.WithLights([]).WithCells([(10, 9, Cell.Wall)]);
        var third = second.WithCells([(9, 9, Cell.Floor)]);

        Assert.Equal((false, false), (Full[9, 9].IsSolid, Full[10, 9].IsSolid));
        Assert.Equal((true, false), (first[9, 9].IsSolid, first[10, 9].IsSolid));
        Assert.Equal((true, true), (second[9, 9].IsSolid, second[10, 9].IsSolid));
        Assert.Equal((false, true), (third[9, 9].IsSolid, third[10, 9].IsSolid));
    }

    // Only copies share: the grid somebody hands in stays theirs.
    [Fact]
    public void A_new_level_does_not_see_what_happens_to_the_cells_it_was_made_from()
    {
        var cells = new Cell[2, 1] { { Cell.Floor }, { Cell.Floor } };
        var level = new Level(cells, 0, 0);

        cells[1, 0] = Cell.Wall;

        Assert.False(level[1, 0].IsSolid);
    }

    [Fact]
    public void A_new_level_has_nothing_but_its_cells()
    {
        var level = new Level(new Cell[1, 1] { { Cell.Floor } }, 0, 0);

        Assert.Empty(level.Solids);
        Assert.Empty(level.SolidsInCell(0, 0));
        Assert.Empty(level.Columns);
        Assert.Empty(level.Portals);
        Assert.Empty(level.Stairs);
        Assert.Empty(level.Props);
        Assert.Empty(level.StraightWayCircles);
        Assert.Empty(level.WallCutouts);
        Assert.Empty(level.Lights());
        Assert.Empty(level.Layers());
        Assert.Null(level.StairsPlace);
    }

    [Fact]
    public void A_copy_is_checked_like_a_new_level()
    {
        Assert.Throws<ArgumentException>(() => Full.WithCells([(1, 2, Cell.Wall)]));
        Assert.Throws<ArgumentException>(() => Full.WithCells([(3, 2, Cell.Wall)]));
        Assert.Throws<ArgumentException>(() => Full.WithCells([(9, 9, default)]));
        Assert.Throws<ArgumentException>(() => Full.WithCells([(Side, 0, Cell.Wall)]));
        Assert.Throws<ArgumentException>(() => Full.WithEnemies([(-1, 0)], []));
        Assert.Throws<ArgumentException>(() => Full.WithEnemies([], [], wardenCells: [(0, Side)]));
        Assert.Throws<ArgumentNullException>(() => Full.WithCells(null!));
        Assert.Throws<ArgumentNullException>(() => new Level(null!, 0, 0));
    }
}
