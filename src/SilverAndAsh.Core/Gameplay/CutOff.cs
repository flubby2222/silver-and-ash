using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Whether a floor too high to climb keeps a walker from its target (issue #1871), as between two podiums. Only then: behind a
/// closed door, a grille or a chest there is no way either, but that is not a matter of height, and it waits there as ever.
/// The answer holds for a while, and as long as the target is in the air: in a jump from one podium to the next there is a way
/// to the floor below it, but it does not go there.
/// </summary>
/// <param name="stepHeight">The highest step it climbs, in metres.</param>
/// <param name="holdTicks">So long an answer holds, in ticks.</param>
internal sealed class CutOff(float stepHeight, int holdTicks)
{
    private Player? _target;
    private int _ticksLeft;

    /// <summary>The last answer: true if its target is out of reach for its height alone.</summary>
    public bool IsSo { get; private set; }

    /// <summary>True if <paramref name="target"/> was out of reach and need not be asked about again yet. To be called once a tick.</summary>
    public bool StillHolds(Player target) =>
        IsSo && ReferenceEquals(target, _target) && (--_ticksLeft > 0 || !target.IsGrounded);

    /// <summary>There is a way to its target.</summary>
    public void Forget() => IsSo = false;

    /// <summary>
    /// Asks anew: no way leads from <paramref name="from"/> to <paramref name="to"/>, where <paramref name="target"/> has its
    /// footing, but one would if it could climb any step.
    /// </summary>
    public void Ask(Level level, Vector3 from, Player target, Vector3 to)
    {
        var (start, goal) = (Level.ToGrid(from.X, from.Z), Level.ToGrid(to.X, to.Z));
        IsSo = Pathfinder.FindPath(level, start, goal, stepHeight) is null
            && Pathfinder.FindPath(level, start, goal, float.PositiveInfinity) is not null;
        (_target, _ticksLeft) = (target, holdTicks);
    }
}
