using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Discovery;

/// <summary>
/// The pieces (a weapon or an item per kind, not per tier) a player has found over all runs (issue #1312). It belongs to the
/// player on the machine, not to the game state (decision record 0003): <c>GameWorld</c> never reads it, so the same seed and
/// inputs give the same run with an empty or a full list. Pieces are kept under stable names (<c>Weapon.Rifle</c>), never
/// numbers, so reordering an enum changes nothing; a name this version does not know stays in the list and is written back.
/// </summary>
public sealed class DiscoveredPieces
{
    private readonly HashSet<string> _names;

    /// <summary>A list holding exactly <paramref name="names"/> (known or not).</summary>
    public DiscoveredPieces(IEnumerable<string>? names = null)
    {
        _names = new HashSet<string>(names ?? [], StringComparer.Ordinal);
    }

    /// <summary>A list that holds every piece of the game (for photo mode, where nothing may be new).</summary>
    public static DiscoveredPieces All() => new(Equipment.All.Select(NameOf));

    /// <summary>How many names the list holds, unknown ones included.</summary>
    public int Count => _names.Count;

    /// <summary>Every name in the list, in a fixed order (for writing).</summary>
    public IReadOnlyList<string> Names => _names.OrderBy(name => name, StringComparer.Ordinal).ToList();

    /// <summary>The stable name of <paramref name="piece"/>: <c>Weapon.Rifle</c> or <c>Item.SilverRing</c>.</summary>
    public static string NameOf(Equipment piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return piece.Weapon is { } weapon ? $"Weapon.{weapon}" : $"Item.{piece.Item}";
    }

    /// <summary>True if <paramref name="piece"/> has been found before.</summary>
    public bool Contains(Equipment piece) => _names.Contains(NameOf(piece));

    /// <summary>Adds <paramref name="piece"/>; true if it was not in the list before.</summary>
    public bool Add(Equipment piece) => _names.Add(NameOf(piece));
}
