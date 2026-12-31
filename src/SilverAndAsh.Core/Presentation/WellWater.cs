namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which moment of its flow the water of Sirius' Relief shows (issue #438). It flows with the time of the pictures until
/// the spouts of a used-up well break off; from then on it stands still. The pictures' time goes on in the pause menu
/// while the throw does not, so the moment the water stopped at is remembered, not worked out anew each picture.
/// </summary>
public sealed class WellWater
{
    private object? _well;
    private float _stood;

    /// <summary>
    /// The time to take the water's picture for (<see cref="WellOfSiriusLook.Frame"/>).
    /// </summary>
    /// <param name="well">The well drawn; another one stops on a moment of its own.</param>
    /// <param name="broken">True once its spouts broke off.</param>
    /// <param name="seconds">The time of the pictures now.</param>
    /// <param name="sinceBreak">Seconds of the throw since the spouts broke off; only read when <paramref name="broken"/>.</param>
    public float Seconds(object well, bool broken, float seconds, float sinceBreak)
    {
        ArgumentNullException.ThrowIfNull(well);
        if (!broken)
        {
            return seconds;
        }

        if (!ReferenceEquals(_well, well))
        {
            (_well, _stood) = (well, seconds - sinceBreak);
        }

        return _stood;
    }
}
