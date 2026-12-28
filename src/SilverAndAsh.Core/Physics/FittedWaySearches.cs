using System.Numerics;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// The searches for ways that fit a body (<see cref="FittedWay"/>) of all enemies of one world. When a player
/// moves on, many enemies want a new way in the same tick: with 16 ghouls up to 13 searches, which made that tick the longest
/// of all. So there are only <paramref name="mostPerTick"/> in one tick, for whoever asks first - the enemies act in a fixed
/// order, so it is the same in every run - and the others walk on as they did and ask again in the next (issue #1510).
/// The last in that order get their turn as long as not many more than 20 search: a walking player crosses a cell about every
/// 20 ticks, and then everyone asks anew. A room has 12 ghouls at most. All of them write in the same memory. Without a world,
/// as many as asked for.
/// </summary>
internal sealed class FittedWaySearches(int mostPerTick = int.MaxValue)
{
    private FittedWay.Memory? _memory;

    /// <summary>How many ran in this tick.</summary>
    public int ThisTick { get; private set; }

    /// <summary>True if one more search may run in this tick.</summary>
    public bool IsOneLeft => ThisTick < mostPerTick;

    /// <summary>A new tick begins: it has all its searches still.</summary>
    public void BeginTick() => ThisTick = 0;

    /// <summary><see cref="FittedWay.Find"/>, counted for this tick.</summary>
    public List<Vector3>? Find(in FittedWay.Ground ground, Vector3 from, Vector3 to, float near)
    {
        ThisTick++;
        return FittedWay.Find(ground, from, to, near, _memory ??= new FittedWay.Memory());
    }
}
