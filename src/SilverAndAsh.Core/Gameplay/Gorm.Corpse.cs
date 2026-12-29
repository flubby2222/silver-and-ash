using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

public sealed partial class Gorm
{
    private bool _laidDown;

    /// <summary>
    /// How far his dead body lies from where he stood (<see cref="GormCorpse.Slide"/>), in metres - zero while he lives.
    /// Fixed once, in the tick he dies (<see cref="LayDown"/>): his loot keeps clear of him there and his views draw him
    /// there. Worked out again later it could differ, for the door of his room opens in the same tick (issue #1530).
    /// </summary>
    public Vector3 CorpseSlide { get; private set; }

    /// <summary>
    /// Fixes where his dead body comes to lie in <paramref name="level"/> as it is now (<see cref="CorpseSlide"/>):
    /// nothing while he lives, and nothing the second time. <paramref name="bossCells"/>: the cells of his room, where
    /// the staircase will rise.
    /// </summary>
    public void LayDown(Level level, IReadOnlySet<(int X, int Z)>? bossCells)
    {
        if (!IsDead || _laidDown)
        {
            return;
        }

        _laidDown = true;
        CorpseSlide = GormCorpse.Slide(level, bossCells, Position, Facing);
    }
}
