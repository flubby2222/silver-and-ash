using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The ring of the last pictures and their shape (issue #1038).</summary>
public class ClipBufferTests
{
    // Five pictures (1 per second) of 2 x 1 pixels: small enough to tell them apart by their first byte.
    private static readonly ClipFormat Small = new(2, 1, 1);

    private static void Put(ClipBuffer buffer, byte picture)
    {
        buffer.NextPlace().Fill(picture);
        buffer.Keep();
    }

    private static int[] FirstBytes(ClipBuffer buffer) =>
        [.. Enumerable.Range(0, buffer.Count).Select(index => (int)buffer[index][0])];

    [Fact]
    public void Five_seconds_at_15_pictures_of_640_by_360_are_75_pictures_and_69_megabytes()
    {
        var format = new ClipFormat(640, 360, 15);

        Assert.Equal(75, format.FrameCount);
        Assert.Equal(921_600, format.BytesPerFrame);
        Assert.Equal(69_120_000L, format.TotalBytes);
    }

    [Fact]
    public void A_new_ring_is_empty()
    {
        var buffer = new ClipBuffer(Small);

        Assert.Equal(0, buffer.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer[0].Length);
    }

    [Fact]
    public void A_ring_that_is_not_full_keeps_the_pictures_oldest_first()
    {
        var buffer = new ClipBuffer(Small);

        Put(buffer, 1);
        Put(buffer, 2);
        Put(buffer, 3);

        Assert.Equal([1, 2, 3], FirstBytes(buffer));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer[3].Length);
    }

    [Theory]
    [InlineData(5, new[] { 1, 2, 3, 4, 5 })]
    [InlineData(6, new[] { 2, 3, 4, 5, 6 })]
    [InlineData(13, new[] { 9, 10, 11, 12, 13 })]
    public void A_full_ring_overwrites_the_oldest_picture(int written, int[] kept)
    {
        var buffer = new ClipBuffer(Small);

        for (var picture = 1; picture <= written; picture++)
        {
            Put(buffer, (byte)picture);
        }

        Assert.Equal(kept, FirstBytes(buffer));
    }

    [Fact]
    public void A_full_ring_uses_the_memory_it_has()
    {
        var buffer = new ClipBuffer(Small);
        for (var picture = 1; picture <= 5; picture++)
        {
            Put(buffer, (byte)picture);
        }

        var oldest = buffer[0];
        var next = buffer.NextPlace();

        Assert.True(next == oldest, "the next picture gets new memory");
    }

    [Fact]
    public void A_picture_that_was_not_written_is_not_kept()
    {
        var buffer = new ClipBuffer(Small);

        Assert.Throws<InvalidOperationException>(buffer.Keep);
    }

    [Fact]
    public void Clearing_forgets_the_pictures_and_starts_at_the_front()
    {
        var buffer = new ClipBuffer(Small);
        for (var picture = 1; picture <= 7; picture++)
        {
            Put(buffer, (byte)picture);
        }

        buffer.Clear();
        Put(buffer, 8);
        Put(buffer, 9);

        Assert.Equal([8, 9], FirstBytes(buffer));
    }

    [Fact]
    public void Taking_hands_over_the_pictures_oldest_first_and_empties_the_ring()
    {
        var buffer = new ClipBuffer(Small);
        for (var picture = 1; picture <= 7; picture++)
        {
            Put(buffer, (byte)picture);
        }

        var clip = buffer.Take();

        Assert.Equal(Small, clip.Format);
        Assert.Equal([3, 4, 5, 6, 7], clip.Frames.Select(frame => (int)frame[0]));
        Assert.All(clip.Frames, frame => Assert.Equal(Small.BytesPerFrame, frame.Length));
        Assert.Equal(0, buffer.Count);
    }

    [Fact]
    public void The_pictures_taken_away_are_not_written_over_again()
    {
        var buffer = new ClipBuffer(Small);
        for (var picture = 1; picture <= 5; picture++)
        {
            Put(buffer, (byte)picture);
        }

        var clip = buffer.Take();
        for (var picture = 10; picture <= 20; picture++)
        {
            Put(buffer, (byte)picture);
        }

        Assert.Equal([1, 2, 3, 4, 5], clip.Frames.Select(frame => (int)frame[0]));
        Assert.Equal([16, 17, 18, 19, 20], FirstBytes(buffer));
    }

    [Theory]
    [InlineData(854, 480, 360, 640, 360)]
    [InlineData(1920, 1080, 360, 640, 360)]
    [InlineData(1280, 800, 360, 576, 360)]
    [InlineData(2560, 1080, 360, 854, 360)]
    [InlineData(1280, 720, 270, 480, 270)]
    [InlineData(400, 300, 360, 400, 300)]
    public void The_pictures_follow_the_shape_of_the_window_and_are_never_larger_than_it(
        int screenWidth, int screenHeight, int wantedHeight, int width, int height)
    {
        Assert.Equal(new ClipFormat(width, height, 15), ClipFormat.For(screenWidth, screenHeight, wantedHeight, 15));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1280, 0)]
    [InlineData(0, 720)]
    public void A_minimised_window_has_no_pictures(int screenWidth, int screenHeight)
    {
        Assert.Null(ClipFormat.For(screenWidth, screenHeight, 360, 15));
    }

    // Issue #1039: pictures that were written serve the ring again instead of new memory.
    [Fact]
    public void Pictures_given_back_fill_the_free_places()
    {
        var buffer = new ClipBuffer(Small);
        for (byte picture = 1; picture <= 5; picture++)
        {
            Put(buffer, picture);
        }

        var taken = buffer.Take().Frames;
        Put(buffer, 6);   // one place already has new memory

        buffer.GiveBack([new byte[3], .. taken]);

        for (byte picture = 7; picture <= 10; picture++)
        {
            Put(buffer, picture);
        }

        // The four free places were filled by the first four pictures given back; the one of the wrong size was not used.
        Assert.Equal([7, 8, 9, 10, 5], taken.Select(picture => (int)picture[0]));
        Assert.Equal([6, 7, 8, 9, 10], FirstBytes(buffer));
    }
}
