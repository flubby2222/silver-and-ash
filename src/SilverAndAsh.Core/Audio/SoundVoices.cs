namespace SilverAndAsh.Core.Audio;

/// <summary>
/// How many times a sound may ring at once (issue #831). Most sounds have one voice: started again while it plays, a
/// sound begins anew. A sound that follows itself faster than it is long gets several voices - each new one takes the
/// next voice in turn, so the ones before it ring out. One entry per kind; the player of the sounds only asks.
/// </summary>
public static class SoundVoices
{
    // A throwing knife glances off stone up to twice and sticks in the third (0.5 s each, a few ticks apart), and the
    // next knife may follow before the last has rung out.
    private static readonly Dictionary<SoundKind, int> Several = new()
    {
        [SoundKind.KnifeStoneHit] = 4,

        // One for each crossbow skeleton that spans (issue #1559): each sound is the clock of its own shot and ends alone.
        [SoundKind.CrossbowSkeletonWindUp] = 4,

        // One for each crypt warden of a level that calls (issue #1567), and one for a call that still rings out or fades.
        [SoundKind.CryptWardenSummonWindUp] = 3,

        // One for each ghoul that announces a leap (issue #1581), likewise.
        [SoundKind.GhoulLeapAnnounced] = 3,
    };

    /// <summary>The voices of <paramref name="kind"/>: 1 unless the table says otherwise.</summary>
    public static int Of(SoundKind kind) => Several.GetValueOrDefault(kind, 1);

    /// <summary>
    /// The voice (0 to <paramref name="voices"/> - 1) the next sound plays on, after the one before it played on
    /// <paramref name="last"/>: the next in turn - the one that has rung longest. Before the first sound <paramref name="last"/> is -1.
    /// </summary>
    public static int Next(int last, int voices) => voices <= 1 ? 0 : (Math.Max(last, -1) + 1) % voices;
}
