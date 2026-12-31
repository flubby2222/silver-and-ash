using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The last throw into Sirius' Relief (issue #438), as the tick of the throw decided it: the rules read when the piece can be
/// taken and the well is dry from it (<see cref="WellThrowTiming"/>), the picture draws the coins and the way of the piece.
/// </summary>
/// <param name="Tick">The world tick of the throw.</param>
/// <param name="Hit">True if the throw gave a piece.</param>
/// <param name="Tier">The tier of that piece; <see cref="ItemTier.Common"/> for a miss.</param>
/// <param name="Angle">The diagonal of the well where the coins fall and the piece comes up (<see cref="WellThrowTiming.EmergeAngle"/>).</param>
/// <param name="Eye">The eye of the thrower, the coins leave their hand below it.</param>
/// <param name="Aim">Where the thrower looked.</param>
public sealed record WellThrow(long Tick, bool Hit, ItemTier Tier, float Angle, Vector3 Eye, Vector3 Aim)
{
    /// <summary>The equipment drop the piece is; null for a miss.</summary>
    public int? DropId { get; init; }
}
