namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// One kind of enemy the end screen and the run log count (issue #1690): the event that tells of its death, the words for
/// both, and where the number lies in a <see cref="RunSummary"/>. A new kind of enemy is one row here and one number there.
/// Every ghoul counts as a ghoul, the strong one too; Gorm has lines of his own (<see cref="RunSummary.GormSlain"/>).
/// </summary>
/// <param name="Enemy">The class of the enemy.</param>
/// <param name="Death">The event its death raises.</param>
/// <param name="Label">The words on the end screen.</param>
/// <param name="LogName">The words in the run log.</param>
/// <param name="EndsLogLine">
/// True for a kind that came after the first lines of the run log were written: it stands at the end of the line and only
/// if one was killed. Ghouls and bats keep their fixed places.
/// </param>
/// <param name="Killed">How many of them a run killed.</param>
public sealed record EnemyTally(
    Type Enemy, Type Death, string Label, string LogName, bool EndsLogLine, Func<RunSummary, int> Killed)
{
    /// <summary>Every kind that is counted, in the order the end screen and the run log name them.</summary>
    public static IReadOnlyList<EnemyTally> All { get; } = Array.AsReadOnly<EnemyTally>(
    [
        new(typeof(Ghoul), typeof(GhoulDied), "Ghouls slain", "ghouls", false, run => run.GhoulsKilled),
        new(typeof(Bat), typeof(BatDied), "Bats slain", "bats", false, run => run.BatsKilled),
        new(typeof(CrossbowSkeleton), typeof(CrossbowSkeletonDied), "Skeletons slain", "skeletons", true, run => run.SkeletonsKilled),
        new(typeof(CryptWarden), typeof(CryptWardenDied), "Wardens slain", "wardens", true, run => run.WardensKilled),
    ]);
}
