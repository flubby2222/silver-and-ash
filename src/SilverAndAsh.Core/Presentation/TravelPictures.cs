namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which of two kept pictures of the world the mirror pane of a travel (<see cref="TravelPane"/>) shows (issue #1808).
/// The world of every frame is taken into one of them, under the pane as well; the first frame of a new travel turns the
/// picture taken last into that of the place left and takes its own into the other one. So a second travel while the pane
/// still passes leaves from the place just reached, not from the one before.
/// </summary>
public sealed class TravelPictures
{
    private long? _travel;
    private int? _latest;

    /// <summary>The slot (0 or 1) with the last picture of the place left by the latest travel; null without one.</summary>
    public int? Left { get; private set; }

    /// <summary>
    /// Once every frame, with the <see cref="TravelPane.Start"/> of that frame: the slot the world of this frame is taken
    /// into. Never the one of <see cref="Left"/>.
    /// </summary>
    public int Next(long? travel)
    {
        if (travel != _travel)
        {
            _travel = travel;
            Left = _latest;
            _latest = null;
        }

        var slot = _latest ?? (Left == 0 ? 1 : 0);
        _latest = slot;
        return slot;
    }

    /// <summary>The pictures are gone (made anew in another size).</summary>
    public void Forget() => (Left, _latest) = (null, null);
}
