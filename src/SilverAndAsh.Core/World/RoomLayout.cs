namespace SilverAndAsh.Core.World;

/// <summary>
/// How a room is laid out (issue #1011, docs/design/levelbaukasten.md). Its template names it by the small-letter name:
/// <c>layout: nodes</c>.
/// </summary>
public enum RoomLayout
{
    /// <summary>None: start, treasure and secret rooms, corridors - and templates that name none.</summary>
    None,

    /// <summary>A quiet middle line with a choice of left and right.</summary>
    Symmetric,

    /// <summary>An outer ring and an inner goal.</summary>
    Concentric,

    /// <summary>Small chambers joined by gaps.</summary>
    Nodes,

    /// <summary>One wide floor with obstacles set into it.</summary>
    Field,
}
