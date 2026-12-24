namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which death each ghoul of a run dies (issue #1264): by chance, but never the same one three times in a row. Ask once for each ghoul
/// that dies, in the order of the events, so every machine of a co-op game shows the same deaths (ADR 0003).
/// </summary>
/// <param name="seed">The seed of the run.</param>
public sealed class GhoulDeathChoice(int seed)
{
    private readonly Random _chance = SeedStreams.Start(SeedStream.DeathLooks, seed);
    private GhoulDeathStyle? _last;
    private GhoulDeathStyle? _beforeLast;

    /// <summary>The death of the next ghoul that dies.</summary>
    public GhoulDeathStyle Next()
    {
        var styles = Enum.GetValues<GhoulDeathStyle>().Where(style => style != _last || style != _beforeLast).ToArray();
        (_beforeLast, _last) = (_last, styles[_chance.Next(styles.Length)]);
        return _last.Value;
    }
}
