using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// Which event of Core starts which roar (issue #1240). Only the roar into phase 2 has an effect: the later charges come
/// without a roar and without an announcement. Presentation only.
/// </summary>
internal static class RoarTriggers
{
    /// <summary>The roar this event starts, or null if it starts none.</summary>
    public static RoarProfile? ProfileFor(GameEvent gameEvent) => gameEvent is GormRoared ? RoarProfile.Phase2 : null;

    /// <summary>
    /// The seed of one roar's dust: a fixed calculation of the tick and Gorm's number, so the same run drops the same dust every
    /// time (<c>HashCode</c> would mix in a value drawn anew at each program start).
    /// </summary>
    public static int SeedFor(long tick, int gormId) => unchecked((int)((tick * 31L) + gormId));

    /// <summary>
    /// Photo mode builds its scene by hand and loses the event (the scene "gorm-phase2" stops in the middle of the roar), so
    /// the roar is also started from the state: Gorm in phase 2 that has only just begun to roar.
    /// </summary>
    public static bool JustBeganRoaring(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        return gorm.IsInPhase2 && gorm.State == GormState.Roaring && gorm.StateProgress < 0.15f;
    }
}
