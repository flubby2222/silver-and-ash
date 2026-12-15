using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1162 (part 3): the <see cref="Level"/> constructor is split into named check steps. This pins down what it
/// did before: odd but valid inputs, the exact message and parameter name of every error, and which error comes first
/// when an input has two. Only levels built here, no files from assets.
/// </summary>
public class LevelConstructorCharacterizationTests
{
    private const string NoCells = "A level needs at least one cell.";
    private const string NoCeiling = "Every walkable cell needs a ceiling above its floor.";
    private const string BadStart = "The player must start on a walkable cell inside the level.";
    private const string BadDummy = "Training dummies must stand on walkable cells inside the level.";
    private const string BadGhoul = "Ghouls must start on walkable cells inside the level.";
    private const string BadBat = "Bats must start above walkable cells inside the level.";
    private const string BadWarden = "Crypt wardens must start on walkable cells inside the level.";
    private const string BadBoss = "A boss must start on a walkable cell inside the level.";

    // 3x1 strip: walkable, wall, walkable.
    private static Cell[,] Strip()
    {
        var cells = new Cell[3, 1];
        cells[0, 0] = Cell.Floor;
        cells[1, 0] = Cell.Wall;
        cells[2, 0] = Cell.Floor;
        return cells;
    }

    private static readonly (int X, int Z)[] OnWall = [(1, 0)];
    private static readonly (int X, int Z)[] Outside = [(3, 0)];
    private static readonly (int X, int Z)[] Fine = [(2, 0)];

    private static void Rejects(Action build, string message, string? paramName)
    {
        var error = Assert.Throws<ArgumentException>(build);
        Assert.Equal(paramName, error.ParamName);
        Assert.StartsWith(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Level_without_cells_in_either_direction_is_rejected()
    {
        Rejects(() => new Level(new Cell[0, 2], 0, 0), NoCells, "cells");
        Rejects(() => new Level(new Cell[2, 0], 0, 0), NoCells, "cells");
    }

    [Fact]
    public void Null_cells_throw_ArgumentNullException_with_the_parameter_name()
    {
        var error = Assert.Throws<ArgumentNullException>(() => new Level(null!, 0, 0));
        Assert.Equal("cells", error.ParamName);
    }

    [Fact]
    public void Walkable_cell_with_ceiling_at_or_below_the_floor_is_rejected()
    {
        foreach (var cell in new[] { new Cell(false, 1f, 1f), new Cell(false, 1f, 0.5f), default })
        {
            var cells = Strip();
            cells[2, 0] = cell;
            Rejects(() => new Level(cells, 0, 0), NoCeiling, "cells");
        }
    }

    [Fact]
    public void Solid_cell_with_a_bad_ceiling_is_fine()
    {
        var cells = Strip();
        cells[1, 0] = new Cell(true, 2f, 1f);
        var level = new Level(cells, 0, 0);
        Assert.True(level[1, 0].IsSolid);
    }

    [Fact]
    public void Player_start_outside_or_on_a_wall_is_rejected_without_parameter_name()
    {
        Rejects(() => new Level(Strip(), 1, 0), BadStart, null);
        Rejects(() => new Level(Strip(), 3, 0), BadStart, null);
        Rejects(() => new Level(Strip(), -1, 0), BadStart, null);
        Rejects(() => new Level(Strip(), 0, 1), BadStart, null);
    }

    public static TheoryData<string, string, string> FigureErrors() => new()
    {
        { "dummy", BadDummy, "dummyCells" },
        { "ghoul", BadGhoul, "ghoulCells" },
        { "bat", BadBat, "batCells" },
        { "warden", BadWarden, "wardenCells" },
        { "boss", BadBoss, "bossCells" },
    };

    private static Level Build(string kind, IEnumerable<(int X, int Z)> cells, int startX = 0) => kind switch
    {
        "dummy" => new Level(Strip(), startX, 0, dummyCells: cells),
        "ghoul" => new Level(Strip(), startX, 0, ghoulCells: cells),
        "bat" => new Level(Strip(), startX, 0, batCells: cells),
        "warden" => new Level(Strip(), startX, 0, wardenCells: cells),
        "boss" => new Level(Strip(), startX, 0, bossCells: cells),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    [Theory]
    [MemberData(nameof(FigureErrors))]
    public void Each_figure_list_rejects_wall_and_outside_cells_with_its_own_message_and_parameter(string kind, string message, string parameter)
    {
        Rejects(() => Build(kind, OnWall), message, parameter);
        Rejects(() => Build(kind, Outside), message, parameter);
        Rejects(() => Build(kind, [(0, 0), (-1, 0)]), message, parameter);
        Rejects(() => Build(kind, [(0, 0), (2, 1)]), message, parameter);
    }

    [Theory]
    [MemberData(nameof(FigureErrors))]
    public void Each_figure_list_accepts_walkable_cells_including_duplicates_and_the_start_cell(string kind, string message, string parameter)
    {
        _ = message;
        _ = parameter;
        var level = Build(kind, [(0, 0), (2, 0), (2, 0)]);
        var positions = kind switch
        {
            "dummy" => level.DummyPositions,
            "ghoul" => level.GhoulPositions,
            "bat" => level.BatPositions,
            "warden" => level.WardenPositions,
            _ => level.BossPositions,
        };
        Assert.Equal(3, positions.Count);
        Assert.Equal(level.PlayerStartPosition, positions[0]);
        Assert.Equal(positions[1], positions[2]);
    }

    [Fact]
    public void Lists_are_copied_and_enumerated_once()
    {
        var calls = 0;
        IEnumerable<(int X, int Z)> Counting()
        {
            calls++;
            yield return (2, 0);
        }

        var level = new Level(Strip(), 0, 0, ghoulCells: Counting());
        Assert.Equal(1, calls);
        Assert.Single(level.GhoulPositions);
    }

    [Fact]
    public void Cells_are_copied_so_later_changes_to_the_array_do_not_show()
    {
        var cells = Strip();
        var level = new Level(cells, 0, 0);
        cells[0, 0] = Cell.Wall;
        Assert.False(level[0, 0].IsSolid);
        Assert.Equal(3, level.Width);
        Assert.Equal(1, level.Depth);
    }

    [Fact]
    public void Missing_lists_mean_no_figures()
    {
        var level = new Level(Strip(), 2, 0);
        Assert.Empty(level.DummyPositions);
        Assert.Empty(level.GhoulPositions);
        Assert.Empty(level.BatPositions);
        Assert.Empty(level.WardenPositions);
        Assert.Empty(level.BossPositions);
        Assert.Equal(2, level.PlayerStartX);
        Assert.Equal(0, level.PlayerStartZ);
    }

    [Fact]
    public void Non_walkable_first_cell_in_the_list_is_what_counts_not_the_later_ones()
    {
        // Two bad cells in one list: still the one message of that list.
        Rejects(() => new Level(Strip(), 0, 0, dummyCells: [(1, 0), (3, 0)]), BadDummy, "dummyCells");
    }

    // --- Order of the checks -----------------------------------------------------------------------------------

    [Fact]
    public void Null_cells_come_before_everything_else()
    {
        Assert.Throws<ArgumentNullException>(() => new Level(null!, 1, 0, dummyCells: OnWall));
    }

    [Fact]
    public void Empty_level_is_reported_before_a_bad_start()
    {
        Rejects(() => new Level(new Cell[0, 0], 5, 5), NoCells, "cells");
    }

    [Fact]
    public void Bad_ceiling_is_reported_before_a_bad_start()
    {
        var cells = Strip();
        cells[2, 0] = default;
        Rejects(() => new Level(cells, 1, 0), NoCeiling, "cells");
    }

    [Fact]
    public void Bad_start_is_reported_before_bad_figures()
    {
        Rejects(() => new Level(Strip(), 1, 0, dummyCells: OnWall, bossCells: OnWall), BadStart, null);
    }

    [Fact]
    public void Figure_lists_are_checked_in_the_order_dummies_ghouls_bats_wardens_bosses()
    {
        var order = new[]
        {
            (BadDummy, "dummyCells"), (BadGhoul, "ghoulCells"), (BadBat, "batCells"), (BadWarden, "wardenCells"), (BadBoss, "bossCells"),
        };

        // Every list bad except those before position i: the first bad list in that order is reported.
        for (var first = 0; first < order.Length; first++)
        {
            var dummies = first <= 0 ? OnWall : Fine;
            var ghouls = first <= 1 ? OnWall : Fine;
            var bats = first <= 2 ? OnWall : Fine;
            var wardens = first <= 3 ? OnWall : Fine;
            var bosses = first <= 4 ? OnWall : Fine;
            Rejects(
                () => new Level(Strip(), 0, 0, dummies, ghouls, bats, bosses, wardens),
                order[first].Item1,
                order[first].Item2);
        }
    }

    [Fact]
    public void Wardens_come_before_bosses_and_after_bats_in_pairs()
    {
        Rejects(() => new Level(Strip(), 0, 0, batCells: OnWall, wardenCells: OnWall), BadBat, "batCells");
        Rejects(() => new Level(Strip(), 0, 0, wardenCells: OnWall, bossCells: OnWall), BadWarden, "wardenCells");
        Rejects(() => new Level(Strip(), 0, 0, dummyCells: OnWall, ghoulCells: OnWall), BadDummy, "dummyCells");
        Rejects(() => new Level(Strip(), 0, 0, ghoulCells: OnWall, batCells: OnWall), BadGhoul, "ghoulCells");
    }
}
