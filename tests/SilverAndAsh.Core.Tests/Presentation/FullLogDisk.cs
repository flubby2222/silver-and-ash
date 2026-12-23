namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A log on a full disk: handed to the log as its clock, it makes every line fail from <see cref="Full"/> on.
/// <see cref="Asked"/> is called when such a line is about to be written.
/// </summary>
internal sealed class FullLogDisk : TimeProvider
{
    public bool Full { get; set; }

    public Action? Asked { get; set; }

    public override DateTimeOffset GetUtcNow()
    {
        if (!Full)
        {
            return base.GetUtcNow();
        }

        Asked?.Invoke();
        throw new IOException("There is not enough space on the disk.");
    }
}
