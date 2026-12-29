using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>A label and its value on the end screen; both edges in pixels from the middle of the window.</summary>
/// <param name="Left">Where the label starts.</param>
/// <param name="Right">Where the value ends.</param>
public sealed record EndScreenCell(string Label, string Value, int Left, int Right);

/// <summary>
/// The numbers of the end screen, row by row. The kinds of enemy stand two to a row (issue #1690), so the screen is no
/// higher than it was with ghouls and bats alone.
/// </summary>
public static class EndScreenRows
{
    /// <summary>The room between two numbers that share a row.</summary>
    public const int ColumnGap = 20;

    public static IReadOnlyList<IReadOnlyList<EndScreenCell>> For(RunSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var rows = new List<IReadOnlyList<EndScreenCell>> { Full("Time", summary.Time) };
        rows.AddRange(EnemyTally.All.Chunk(2).Select(pair => Kills(pair, summary)));
        rows.Add(Full("Damage dealt", Number(summary.DamageDealt)));
        rows.Add(Full("Damage taken", Number(summary.DamageTaken)));
        rows.Add(Full("Level reached", Number(summary.Level)));
        rows.Add(Full("Silver collected", Number(summary.Silver)));
        if (summary.ArenaRooms > 0)
        {
            rows.Add(Full("Rooms cleared", $"{Number(summary.RoomsCleared)}/{Number(summary.ArenaRooms)}"));
            rows.Add(Full("Gorm slain", summary.GormSlain ? "yes" : "no"));
            rows.Add(Full("Fight against Gorm", summary.GormFightTime));
        }

        rows.Add(Full("Seed", Number(summary.Seed)));
        return rows;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static EndScreenCell[] Full(string label, string value) =>
        [new(label, value, -EndScreenLayout.HalfColumns, EndScreenLayout.HalfColumns)];

    private static EndScreenCell[] Kills(EnemyTally[] pair, RunSummary summary) =>
    [
        .. pair.Select((kind, column) => new EndScreenCell(
            kind.Label,
            Number(kind.Killed(summary)),
            column == 0 ? -EndScreenLayout.HalfColumns : ColumnGap / 2,
            column == 0 ? -ColumnGap / 2 : EndScreenLayout.HalfColumns)),
    ];
}
