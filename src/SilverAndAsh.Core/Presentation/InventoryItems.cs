using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One line of the item list on the equipment page (issue #976): an item a player carries, how many of it, and its name,
/// tier and effect.
/// </summary>
public readonly record struct InventoryItemRow(ItemKind Kind, int Count, string Name, ItemTier Tier, string Effect)
{
    /// <summary>The name as the list writes it: with the number behind it if there is more than one.</summary>
    public string Label => Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{Name} x{Count}") : Name;
}

/// <summary>
/// Which lines the item list shows (issue #976): one per kind of item a player carries, doubles counted instead of
/// listed twice, and - where not all fit - which of them are in view. Pure arithmetic; the Game project only draws.
/// </summary>
public static class InventoryItems
{
    /// <summary>
    /// The lines for the items of one player (<see cref="Player.Items"/>), in the order in which the first of each kind
    /// was taken. The numbers in the effect come from <paramref name="values"/> (the game's own balancing).
    /// </summary>
    public static IReadOnlyList<InventoryItemRow> Rows(IReadOnlyList<ItemKind> items, ItemsBalance? values = null)
    {
        ArgumentNullException.ThrowIfNull(items);

        // GroupBy keeps the order in which each key first appears.
        return items.GroupBy(kind => kind)
            .Select(group =>
            {
                var info = Items.Info(group.Key, values);
                return new InventoryItemRow(group.Key, group.Count(), info.Name, info.Tier, info.Effect);
            })
            .ToList();
    }

    /// <summary>
    /// <paramref name="rows"/> repeated until there are <paramref name="count"/> of them - for photos of a list longer than
    /// the kinds the game has today (issue #1632).
    /// </summary>
    public static IReadOnlyList<InventoryItemRow> Filled(IReadOnlyList<InventoryItemRow> rows, int count)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Count == 0 || count <= rows.Count
            ? rows
            : [.. rows, .. Enumerable.Range(rows.Count, count - rows.Count).Select(i => rows[i % rows.Count])];
    }

    /// <summary>
    /// The first line in view of a list of <paramref name="total"/> lines with room for <paramref name="capacity"/>, when
    /// <paramref name="first"/> is asked for: never before the first line, and never so far that room stays empty.
    /// </summary>
    public static int First(int first, int total, int capacity) => Math.Clamp(first, 0, Math.Max(0, total - capacity));

    /// <summary>
    /// The first line in view after the list was turned by <paramref name="steps"/> lines (positive: further down). It
    /// starts from what is in view, so a list that grew shorter meanwhile answers the first step, too.
    /// </summary>
    public static int Scroll(int first, int steps, int total, int capacity) =>
        First(First(first, total, capacity) + steps, total, capacity);
}
