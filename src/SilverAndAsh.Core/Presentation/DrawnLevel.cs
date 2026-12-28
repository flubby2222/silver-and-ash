using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the picture of a level's floors, ceilings and walls is made of (issue #1730): the level with the holes of its wall
/// pieces and niches, and the look of its stones. The world gets a new <see cref="Level"/> for everything that changes in
/// it, also when a prop breaks, falls or lands. This tells whether the finished meshes still show the new one: making them
/// takes a moment, and that in the middle of a fight.
/// </summary>
/// <param name="Level">The level as it is drawn, with all its holes.</param>
/// <param name="Surfaces">Which texture variant each surface shows.</param>
public sealed record DrawnLevel(Level Level, SurfaceVariants Surfaces)
{
    /// <summary>
    /// True if <see cref="LevelGeometry"/> gives the same faces with the same looks for <paramref name="other"/>: the same
    /// cells, holes and surfaces. Props, columns and everything else that stands in a level are drawn apart from it.
    /// </summary>
    public bool LooksLike(DrawnLevel other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReferenceEquals(Surfaces, other.Surfaces)
            && Level.WallCutouts.SequenceEqual(other.Level.WallCutouts)
            && !Level.CellsThatDiffer(other.Level).Any();
    }
}
