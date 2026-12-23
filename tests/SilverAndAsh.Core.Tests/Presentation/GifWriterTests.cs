using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The GIF the recording becomes (issue #1039), read back with the tests' own reader.</summary>
public class GifWriterTests
{
    // A recording whose pixels come from the function: (picture, x, y) to red, green, blue. Alpha is left see-through.
    private static ClipSnapshot Clip(
        int width, int height, int pictures, Func<int, int, int, (int Red, int Green, int Blue)> colour, int framesPerSecond = 15)
    {
        var format = new ClipFormat(width, height, framesPerSecond);
        var frames = new List<byte[]>();
        for (var picture = 0; picture < pictures; picture++)
        {
            var frame = new byte[format.BytesPerFrame];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var (red, green, blue) = colour(picture, x, y);
                    var at = ((y * width) + x) * ClipFormat.BytesPerPixel;
                    frame[at] = (byte)red;
                    frame[at + 1] = (byte)green;
                    frame[at + 2] = (byte)blue;
                }
            }

            frames.Add(frame);
        }

        return new ClipSnapshot(format, frames);
    }

    private static byte[] Bytes(ClipSnapshot clip)
    {
        using var file = new MemoryStream();
        GifWriter.Write(clip, file);
        return file.ToArray();
    }

    // Red, green and blue of a picture of the recording, as the reader gives them.
    private static byte[] Rgb(ClipSnapshot clip, int picture) =>
        [.. clip.Frames[picture].Where((_, index) => index % ClipFormat.BytesPerPixel < 3)];

    [Fact]
    public void The_file_says_it_is_a_GIF_of_this_size_that_repeats_for_ever()
    {
        var bytes = Bytes(Clip(300, 2, 1, (_, x, _) => (x % 256, 0, 0)));

        Assert.Equal("GIF89a"u8.ToArray(), bytes[..6]);
        Assert.Equal(new byte[] { 0x2C, 0x01, 0x02, 0x00, 0xF7, 0x00, 0x00 }, bytes[6..13]);
        Assert.Equal(0x3B, bytes[^1]);
        var gif = GifReading.Read(bytes);
        Assert.Equal((300, 2), (gif.Width, gif.Height));
        Assert.Equal(256 * 3, gif.Colours.Length);
        Assert.Equal(0, gif.Repeats);
    }

    [Fact]
    public void Every_picture_of_the_recording_is_in_it_whole_and_in_order()
    {
        // Red tells the pictures apart.
        var clip = Clip(5, 3, 7, (picture, x, y) => (picture * 32, x * 48, y * 80));

        var gif = GifReading.Read(Bytes(clip));

        Assert.Equal(7, gif.Frames.Count);
        for (var picture = 0; picture < 7; picture++)
        {
            var frame = gif.Frames[picture];
            Assert.Equal((0, 0, 5, 3), (frame.Left, frame.Top, frame.Width, frame.Height));
            Assert.Equal(Rgb(clip, picture), gif.Pixels(picture));
        }
    }

    // At 15 pictures a second a hundredth does not divide: 7, 6, 7 keep the 5 seconds.
    [Theory]
    [InlineData(5, 25, new[] { 20, 20, 20 })]
    [InlineData(15, 75, new[] { 7, 6, 7 })]
    [InlineData(30, 150, new[] { 3, 4, 3 })]
    public void The_GIF_runs_as_long_as_the_recording(int framesPerSecond, int pictures, int[] first)
    {
        var gif = GifReading.Read(Bytes(Clip(1, 1, pictures, (_, _, _) => (0, 0, 0), framesPerSecond)));

        Assert.Equal(first, gif.Frames.Take(3).Select(frame => frame.Delay));
        Assert.Equal(500, gif.Frames.Sum(frame => frame.Delay));
    }

    // Exactly as long as the colours differ by four steps or more in a channel.
    [Fact]
    public void Up_to_256_colours_come_out_exactly()
    {
        var clip = Clip(16, 16, 1, (_, x, y) => (x % 8 * 36, y % 8 * 36, ((y / 8 * 2) + (x / 8)) * 80));

        var gif = GifReading.Read(Bytes(clip));

        Assert.Equal(Rgb(clip, 0), gif.Pixels(0));
    }

    [Fact]
    public void More_colours_than_a_GIF_holds_stay_close()
    {
        var clip = Clip(64, 64, 2, (picture, x, y) => (x * 4, y * 4, picture * 200));

        var gif = GifReading.Read(Bytes(clip));

        for (var picture = 0; picture < 2; picture++)
        {
            var errors = Rgb(clip, picture).Zip(gif.Pixels(picture), (was, now) => Math.Abs(was - now)).ToList();
            Assert.True(errors.Max() <= 24, $"worst {errors.Max()}");
            Assert.True(errors.Average() <= 6, $"mean {errors.Average()}");
        }
    }

    [Fact]
    public void A_few_bright_pixels_in_a_dark_picture_keep_their_colour()
    {
        var random = new Random(3);
        var dark = Enumerable.Range(0, 100 * 100).Select(_ => (random.Next(64), random.Next(64), random.Next(64))).ToArray();
        var clip = Clip(100, 100, 1, (_, x, y) => x < 2 && y < 2 ? (255, 0, 0) : dark[(y * 100) + x]);

        var pixels = GifReading.Read(Bytes(clip)).Pixels(0);

        Assert.Equal(new byte[] { 255, 0, 0 }, pixels[..3]);
    }

    // Around the places where the codes get wider and where the table is full (after about 3 800 pixels of noise).
    [Theory]
    [InlineData(1, 3)]
    [InlineData(250, 270)]
    [InlineData(765, 800)]
    [InlineData(1790, 1830)]
    [InlineData(3700, 4200)]
    public void Noise_of_any_length_comes_back(int from, int to)
    {
        var random = new Random(1);
        var noise = new byte[to];
        random.NextBytes(noise);
        var compression = new GifLzw();
        for (var length = from; length <= to; length++)
        {
            using var file = new MemoryStream();
            compression.Write(noise.AsSpan(0, length), file);

            var bytes = file.ToArray();
            var at = 0;
            var back = GifReading.Decompress(bytes, ref at, length, out _);

            Assert.True(noise.AsSpan(0, length).SequenceEqual(back), $"length {length}");
            Assert.Equal(bytes.Length, at);
        }
    }

    [Fact]
    public void A_table_that_runs_full_starts_again_as_often_as_needed()
    {
        var random = new Random(2);
        var noise = new byte[100_000];
        random.NextBytes(noise);
        using var file = new MemoryStream();

        new GifLzw().Write(noise, file);

        var at = 0;
        var back = GifReading.Decompress(file.ToArray(), ref at, noise.Length, out var clearCodes);
        Assert.Equal(noise, back);
        Assert.True(clearCodes > 20, $"{clearCodes} clear codes");
    }

    // 4 095 codes, not 4 096: some decoders cannot take a completely full table.
    [Fact]
    public void The_table_starts_again_before_it_is_completely_full()
    {
        var noise = new byte[20_000];
        new Random(5).NextBytes(noise);
        using var file = new MemoryStream();

        new GifLzw().Write(noise, file);

        var at = 0;
        var codesAtClear = new List<int>();
        GifReading.Decompress(file.ToArray(), ref at, noise.Length, out _, codesAtClear);
        Assert.True(codesAtClear.Count > 2, $"{codesAtClear.Count} clear codes");
        Assert.All(codesAtClear.Skip(1), codes => Assert.Equal(4095, codes));
    }

    [Fact]
    public void Long_runs_of_one_colour_come_back_and_shrink()
    {
        var flat = new byte[200_000];
        Array.Fill(flat, (byte)7, 0, 150_000);
        using var file = new MemoryStream();

        new GifLzw().Write(flat, file);

        var at = 0;
        Assert.Equal(flat, GifReading.Decompress(file.ToArray(), ref at, flat.Length, out _));
        Assert.True(file.Length < 3_000, $"{file.Length} bytes");
    }

    [Fact]
    public void Pictures_that_fill_the_table_follow_each_other_in_one_file()
    {
        var random = new Random(4);
        var clip = Clip(100, 80, 3, (_, _, _) => (random.Next(8) * 36, random.Next(8) * 36, random.Next(4) * 80));

        var gif = GifReading.Read(Bytes(clip));

        for (var picture = 0; picture < 3; picture++)
        {
            Assert.True(gif.Frames[picture].ClearCodes > 1, "the table should have run full");
            Assert.Equal(Rgb(clip, picture), gif.Pixels(picture));
        }
    }

    [Fact]
    public void A_recording_without_pictures_or_with_a_wrong_one_is_refused()
    {
        var format = new ClipFormat(2, 2, 15);

        Assert.Throws<ArgumentException>(() => Bytes(new ClipSnapshot(format, [])));
        Assert.Throws<ArgumentException>(() => Bytes(new ClipSnapshot(format, [new byte[15]])));
    }
}
