namespace SilverAndAsh.Core.Photos;

/// <summary>
/// Nothing can be written into a folder the start needs (issue #231). Its own kind, so the start reports it in its own
/// words and not as a level that could not be loaded (<see cref="StartFailure"/>).
/// </summary>
public sealed class PhotoFolderNotWritableException : ArgumentException
{
    /// <summary>A refused folder, with the message that names it and why.</summary>
    public PhotoFolderNotWritableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>For the usual constructors of an exception.</summary>
    public PhotoFolderNotWritableException()
    {
    }

    /// <summary>For the usual constructors of an exception.</summary>
    public PhotoFolderNotWritableException(string message)
        : base(message)
    {
    }
}
