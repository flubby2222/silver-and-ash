using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Whether a floor too high to climb keeps a walker from where a player has his footing (issue #1871), as between two podiums.
/// Only then: behind a closed door, a grille or a chest there is no way either, but that is not a matter of height, and it waits
/// there as ever. The answer depends on nothing but the level and the two cells, so it is kept until one of them changes: it
/// never comes from another player or from where he was before.
/// </summary>
/// <param name="stepHeight">The highest step it climbs, in metres.</param>
internal sealed class CutOff(float stepHeight)
{
    private (Level Level, (int X, int Z) From, (int X, int Z) To)? _asked;
    private bool _isSo;

    /// <summary>True if no way leads from <paramref name="from"/> to <paramref name="to"/>, but one would if it could climb any step.</summary>
    public bool IsSo(Level level, Vector3 from, Vector3 to)
    {
        var (start, goal) = (Level.ToGrid(from.X, from.Z), Level.ToGrid(to.X, to.Z));
        if (_asked != (level, start, goal))
        {
            _asked = (level, start, goal);
            _isSo = Pathfinder.FindPath(level, start, goal, stepHeight) is null
                && Pathfinder.FindPath(level, start, goal, float.PositiveInfinity) is not null;
        }

        return _isSo;
    }
}
