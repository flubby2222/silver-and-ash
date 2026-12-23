namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The 256 colours of a GIF (issue #1039), chosen from all pictures of a recording by the median cut. Colours are counted
/// in cells of four steps per channel; the group of cells that is widest and most used is halved until there are 256
/// groups, and each group gives one colour, the average of its pixels. A GIF holds no more colours than that: smooth
/// gradients come out in bands. There is no dithering, so a still wall stays still from picture to picture.
/// </summary>
internal sealed class GifPalette
{
    public const int Size = 256;

    private const int Bits = 6;
    private const int Dropped = 8 - Bits;
    private const int CellCount = 1 << (3 * Bits);
    private const int Highest = (1 << Bits) - 1;

    private readonly byte[] colours = new byte[Size * 3];
    private readonly byte[] indexOfCell = new byte[CellCount];

    private GifPalette()
    {
    }

    /// <summary>Red, green and blue of the <see cref="Size"/> colours, as the colour table of a GIF has them.</summary>
    public ReadOnlySpan<byte> Colours => colours;

    /// <summary>The colours of <paramref name="frames"/>, each a picture with four bytes per pixel; alpha is not read.</summary>
    public static GifPalette For(IReadOnlyList<byte[]> frames)
    {
        var histogram = new Histogram(frames);
        var groups = Cut(histogram);
        var palette = new GifPalette();
        for (var index = 0; index < groups.Count; index++)
        {
            histogram.Average(groups[index], palette.colours.AsSpan(index * 3, 3));
        }

        palette.MapCells(histogram, groups.Count);
        return palette;
    }

    /// <summary>The colour of every pixel of <paramref name="picture"/> (four bytes each) as its index in the table.</summary>
    public void Map(ReadOnlySpan<byte> picture, Span<byte> indices)
    {
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            var at = pixel * ClipFormat.BytesPerPixel;
            indices[pixel] = indexOfCell[CellOf(picture[at], picture[at + 1], picture[at + 2])];
        }
    }

    private static int CellOf(byte red, byte green, byte blue) =>
        ((red >> Dropped) << (2 * Bits)) | ((green >> Dropped) << Bits) | (blue >> Dropped);

    // Channel 0 is red, 1 green, 2 blue.
    private static int Level(int cell, int channel) => (cell >> ((2 - channel) * Bits)) & Highest;

    private static List<Group> Cut(Histogram histogram)
    {
        var cells = histogram.Used;
        var keys = new int[cells.Length];
        var groups = new List<Group> { Measure(histogram, 0, cells.Length) };
        while (groups.Count < Size)
        {
            var widest = 0;
            for (var index = 1; index < groups.Count; index++)
            {
                if (groups[index].Score > groups[widest].Score)
                {
                    widest = index;
                }
            }

            var group = groups[widest];
            if (group.Score <= 0d)
            {
                break;
            }

            for (var index = group.Start; index < group.Start + group.Length; index++)
            {
                keys[index] = Level(cells[index], group.Channel);
            }

            Array.Sort(keys, cells, group.Start, group.Length);
            var first = Half(histogram, group);
            groups[widest] = Measure(histogram, group.Start, first);
            groups.Add(Measure(histogram, group.Start + first, group.Length - first));
        }

        return groups;
    }

    // How many cells of a sorted group hold the first half of its pixels; both halves keep at least one cell.
    private static int Half(Histogram histogram, Group group)
    {
        long seen = 0;
        var length = 0;
        while (length < group.Length - 1 && seen * 2 < group.Pixels)
        {
            seen += histogram.Counts[histogram.Used[group.Start + length]];
            length++;
        }

        return Math.Max(1, length);
    }

    private static Group Measure(Histogram histogram, int start, int length)
    {
        long pixels = 0;
        Span<int> low = [Highest, Highest, Highest];
        Span<int> high = [0, 0, 0];
        for (var index = start; index < start + length; index++)
        {
            var cell = histogram.Used[index];
            pixels += histogram.Counts[cell];
            for (var channel = 0; channel < 3; channel++)
            {
                low[channel] = Math.Min(low[channel], Level(cell, channel));
                high[channel] = Math.Max(high[channel], Level(cell, channel));
            }
        }

        var widest = 0;
        for (var channel = 1; channel < 3; channel++)
        {
            if (high[channel] - low[channel] > high[widest] - low[widest])
            {
                widest = channel;
            }
        }

        // The root keeps the large dark areas from taking every colour: a small bright effect still gets its own.
        var score = length < 2 ? 0d : (high[widest] - low[widest]) * Math.Sqrt(pixels);
        return new Group(start, length, pixels, widest, score);
    }

    // Each cell that occurs goes to the nearest colour, which need not be the one of its own group.
    private void MapCells(Histogram histogram, int count)
    {
        Span<byte> average = stackalloc byte[3];
        foreach (var cell in histogram.Used)
        {
            histogram.Average(cell, average);
            var best = 0;
            var bestDistance = int.MaxValue;
            for (var index = 0; index < count; index++)
            {
                var red = average[0] - colours[index * 3];
                var green = average[1] - colours[(index * 3) + 1];
                var blue = average[2] - colours[(index * 3) + 2];
                var distance = (red * red) + (green * green) + (blue * blue);
                if (distance < bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            indexOfCell[cell] = (byte)best;
        }
    }

    // A run of cells in Histogram.Used.
    private readonly record struct Group(int Start, int Length, long Pixels, int Channel, double Score);

    // How often each cell occurs in the pictures, and the sum of the true colours in it.
    private sealed class Histogram
    {
        private readonly long[] red = new long[CellCount];
        private readonly long[] green = new long[CellCount];
        private readonly long[] blue = new long[CellCount];

        public Histogram(IReadOnlyList<byte[]> frames)
        {
            foreach (var frame in frames)
            {
                for (var at = 0; at < frame.Length; at += ClipFormat.BytesPerPixel)
                {
                    var cell = CellOf(frame[at], frame[at + 1], frame[at + 2]);
                    Counts[cell]++;
                    red[cell] += frame[at];
                    green[cell] += frame[at + 1];
                    blue[cell] += frame[at + 2];
                }
            }

            var used = new List<int>();
            for (var cell = 0; cell < CellCount; cell++)
            {
                if (Counts[cell] > 0)
                {
                    used.Add(cell);
                }
            }

            Used = [.. used];
        }

        public int[] Counts { get; } = new int[CellCount];

        /// <summary>The cells that occur; the median cut reorders them.</summary>
        public int[] Used { get; }

        public void Average(int cell, Span<byte> colour) => Average(red[cell], green[cell], blue[cell], Counts[cell], colour);

        public void Average(Group group, Span<byte> colour)
        {
            long reds = 0, greens = 0, blues = 0;
            for (var index = group.Start; index < group.Start + group.Length; index++)
            {
                var cell = Used[index];
                reds += red[cell];
                greens += green[cell];
                blues += blue[cell];
            }

            Average(reds, greens, blues, group.Pixels, colour);
        }

        private static void Average(long reds, long greens, long blues, long pixels, Span<byte> colour)
        {
            colour[0] = (byte)((reds + (pixels / 2)) / pixels);
            colour[1] = (byte)((greens + (pixels / 2)) / pixels);
            colour[2] = (byte)((blues + (pixels / 2)) / pixels);
        }
    }
}
