namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which death a ghoul dies: chance, but never the same one three times in a row. It belongs into the game's state and draws once
/// for each ghoul that dies, in the order they die in the tick - so every machine of a co-op game shows the same deaths (ADR 0003).
/// The seed is one of its own (a new entry in <see cref="SeedStream"/>), so no other roll of the run moves.
/// </summary>
/// <param name="seed">The seed of the run.</param>
public sealed class GhoulDeathChoice(int seed)
{
    // For the probe the derivation stands here; built in, it becomes SeedStream.DeathLooks.
    private readonly Random _chance = new(unchecked((seed * 7351) ^ 0x0DEA_D126));
    private GhoulDeathStyle? _last;
    private GhoulDeathStyle? _beforeLast;

    /// <summary>The death of the next ghoul that dies.</summary>
    public GhoulDeathStyle Next()
    {
        var styles = Enum.GetValues<GhoulDeathStyle>().Where(s => s != _last || s != _beforeLast).ToArray();
        (_beforeLast, _last) = (_last, styles[_chance.Next(styles.Length)]);
        return _last.Value;
    }
}
