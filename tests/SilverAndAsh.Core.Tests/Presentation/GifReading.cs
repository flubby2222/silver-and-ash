using System.Buffers.Binary;
using System.Text;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A small, strict GIF reader for the tests of the writer (issue #1039), written from the format itself and not from the
/// writer: whatever is not as expected throws.
/// </summary>
internal sealed class GifReading
{
    public sealed record Frame(int Left, int Top, int Width, int Height, int Delay, byte[] Indices, int ClearCodes);

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Red, green and blue of the global colour table.</summary>
    public byte[] Colours { get; private set; } = [];

    /// <summary>How often the animation repeats, 0 = for ever; null if the file does not say.</summary>
    public int? Repeats { get; private set; }

    public List<Frame> Frames { get; } = [];

    /// <summary>Red, green and blue of every pixel of a picture, one after the other.</summary>
    public byte[] Pixels(int frame)
    {
        var indices = Frames[frame].Indices;
        var pixels = new byte[indices.Length * 3];
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            Array.Copy(Colours, indices[pixel] * 3, pixels, pixel * 3, 3);
        }

        return pixels;
    }

    public static GifReading Read(byte[] file)
    {
        Require(file.Length > 13 && Encoding.ASCII.GetString(file, 0, 6) == "GIF89a", "not a GIF89a");
        var gif = new GifReading { Width = Number(file, 6), Height = Number(file, 8) };
        var packed = file[10];
        Require((packed & 0x80) != 0, "no global colour table");
        var colours = 2 << (packed & 7);
        gif.Colours = file[13..(13 + (colours * 3))];
        var at = 13 + (colours * 3);
        var delay = -1;
        while (true)
        {
            var kind = file[at++];
            if (kind == 0x3B)
            {
                Require(at == file.Length, "bytes after the trailer");
                return gif;
            }

            if (kind == 0x21)
            {
                var label = file[at++];
                var blocks = Blocks(file, ref at);
                if (label == 0xF9)
                {
                    Require(blocks.Count == 1 && blocks[0].Length == 4, "bad graphic control");
                    delay = Number(blocks[0], 1);
                }
                else
                {
                    Require(label == 0xFF && blocks.Count == 2, "unknown extension");
                    Require(Encoding.ASCII.GetString(blocks[0]) == "NETSCAPE2.0" && blocks[1][0] == 1, "unknown application");
                    gif.Repeats = Number(blocks[1], 1);
                }

                continue;
            }

            Require(kind == 0x2C && delay >= 0, "a picture was expected");
            var (left, top, width, height) = (Number(file, at), Number(file, at + 2), Number(file, at + 4), Number(file, at + 6));
            Require(file[at + 8] == 0, "no local table and no interlace expected");
            at += 9;
            var indices = Decompress(file, ref at, width * height, out var clears);
            gif.Frames.Add(new Frame(left, top, width, height, delay, indices, clears));
            delay = -1;
        }
    }

    /// <summary>
    /// The LZW image data at <paramref name="at"/>, which must give exactly <paramref name="count"/> pixels.
    /// <paramref name="codesAtClear"/> gets how many codes the table held at each clear code.
    /// </summary>
    public static byte[] Decompress(byte[] file, ref int at, int count, out int clearCodes, List<int>? codesAtClear = null)
    {
        int minimum = file[at++];
        Require(minimum is >= 2 and <= 8, "bad minimum code size");
        var data = Blocks(file, ref at).SelectMany(block => block).ToArray();

        var clear = 1 << minimum;
        var end = clear + 1;
        var table = new List<byte[]>();
        var output = new List<byte>(count);
        var width = 0;
        byte[]? before = null;
        var bit = 0;
        clearCodes = 0;
        while (true)
        {
            var size = width == 0 ? minimum + 1 : width;
            Require(bit + size <= data.Length * 8, "the data ends without an end code");
            var code = 0;
            for (var i = 0; i < size; i++, bit++)
            {
                code |= ((data[bit / 8] >> (bit % 8)) & 1) << i;
            }

            if (code == clear)
            {
                clearCodes++;
                codesAtClear?.Add(table.Count);
                table.Clear();
                for (var colour = 0; colour < clear; colour++)
                {
                    table.Add([(byte)colour]);
                }

                table.Add([]);
                table.Add([]);
                width = minimum + 1;
                before = null;
                continue;
            }

            Require(width != 0, "the data does not start with a clear code");
            if (code == end)
            {
                break;
            }

            Require(code < table.Count || (code == table.Count && before is not null && code < 4096), "a code that is not in the table");
            var entry = code < table.Count ? table[code] : [.. before!, before![0]];
            output.AddRange(entry);
            if (before is not null && table.Count < 4096)
            {
                table.Add([.. before, entry[0]]);
                if (table.Count == 1 << width && width < 12)
                {
                    width++;
                }
            }

            before = entry;
        }

        Require(output.Count == count, $"{output.Count} pixels instead of {count}");
        Require((bit + 7) / 8 == data.Length, "bytes after the end code");
        return [.. output];
    }

    private static List<byte[]> Blocks(byte[] file, ref int at)
    {
        var blocks = new List<byte[]>();
        while (file[at] != 0)
        {
            blocks.Add(file[(at + 1)..(at + 1 + file[at])]);
            at += 1 + file[at];
        }

        at++;
        return blocks;
    }

    private static int Number(byte[] bytes, int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at));

    private static void Require(bool condition, string complaint)
    {
        if (!condition)
        {
            throw new InvalidDataException(complaint);
        }
    }
}
