namespace SilverAndAsh.Core.World;

/// <summary>
/// Which way the front of a chest looks - the side with the lock; the lid opens towards the back (issue #209). A chest is
/// wider than deep, so one that looks along X (issue #990) has its solid body turned with it.
/// </summary>
public enum ChestFront
{
    /// <summary>The front looks towards +Z (south).</summary>
    PlusZ,

    /// <summary>The front looks towards -Z (north).</summary>
    MinusZ,

    /// <summary>The front looks towards +X (east).</summary>
    PlusX,

    /// <summary>The front looks towards -X (west).</summary>
    MinusX,
}
