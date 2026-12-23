namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The ring of the last pictures (issue #1038): as many places as <see cref="ClipFormat.FrameCount"/>, and the newest
/// picture takes the place of the oldest. A place gets its memory the first time it is written and keeps it, so a full
/// ring allocates nothing.
/// </summary>
public sealed class ClipBuffer
{
    private readonly byte[]?[] places;
    private int next;

    public ClipBuffer(ClipFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.BytesPerFrame);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(format.FrameCount);
        Format = format;
        places = new byte[format.FrameCount][];
    }

    public ClipFormat Format { get; }

    /// <summary>How many pictures are kept, at most <see cref="ClipFormat.FrameCount"/>.</summary>
    public int Count { get; private set; }

    /// <summary>The picture <paramref name="index"/>, 0 being the oldest.</summary>
    public ReadOnlySpan<byte> this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return places[PlaceOf(index)];
        }
    }

    /// <summary>
    /// The memory the next picture is written into; it counts once <see cref="Keep"/> is called. In a full ring this is
    /// the oldest picture's memory.
    /// </summary>
    public Span<byte> NextPlace() => places[next] ??= new byte[Format.BytesPerFrame];

    /// <summary>The picture written into <see cref="NextPlace"/> is now the newest one.</summary>
    public void Keep()
    {
        if (places[next] is null)
        {
            throw new InvalidOperationException("No picture was written.");
        }

        next = (next + 1) % places.Length;
        Count = Math.Min(Count + 1, places.Length);
    }

    /// <summary>Forgets the pictures; their memory stays and is used again.</summary>
    public void Clear()
    {
        next = 0;
        Count = 0;
    }

    /// <summary>
    /// Memory of pictures that were taken away and are no longer needed fills places that have none, so the ring does not
    /// allocate it anew (issue #1039). What finds no place, or does not have the size of a picture, is left alone.
    /// </summary>
    public void GiveBack(IReadOnlyList<byte[]> pictures)
    {
        ArgumentNullException.ThrowIfNull(pictures);
        var place = 0;
        foreach (var picture in pictures.Where(picture => picture.Length == Format.BytesPerFrame))
        {
            while (place < places.Length && places[place] is not null)
            {
                place++;
            }

            if (place == places.Length)
            {
                return;
            }

            places[place] = picture;
        }
    }

    /// <summary>
    /// Gives the kept pictures away, oldest first, without copying them, and starts empty. The ring gets new memory for
    /// those places, one per picture as it is written again, unless it is given back (<see cref="GiveBack"/>).
    /// </summary>
    public ClipSnapshot Take()
    {
        var frames = new byte[Count][];
        for (var index = 0; index < Count; index++)
        {
            var place = PlaceOf(index);
            frames[index] = places[place]!;
            places[place] = null;
        }

        Clear();
        return new ClipSnapshot(Format, frames);
    }

    private int PlaceOf(int index) => (next - Count + index + places.Length) % places.Length;
}
