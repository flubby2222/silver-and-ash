using System.Buffers.Binary;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The dark ground of a weapon niche as it lies in the picture of the parts (issue #1712): the pointed shape the reload
/// veil is cut to (<see cref="HudLayout.ReloadVeil"/>), in pixels of that picture from the part's top left corner. It is
/// read from the picture, so it follows the niche whatever the atlas looks like: every pixel of the colour in the middle
/// of the niche's body that hangs together with it side by side.
/// </summary>
public sealed class HudNiche
{
    private const string NicheParts = "frame_weapon_";

    private HudNiche(IReadOnlyList<HudRect> ground)
    {
        Ground = ground;
        Left = ground.Min(run => run.X);
        Right = ground.Max(run => run.Right);
    }

    /// <summary>The ground as runs one pixel high, row by row from the top.</summary>
    public IReadOnlyList<HudRect> Ground { get; }

    /// <summary>The first column of the ground.</summary>
    public int Left { get; }

    /// <summary>The first column right of the ground.</summary>
    public int Right { get; }

    /// <summary>The runs of the ground where <paramref name="part"/> lies in the picture: in pixels of the whole picture.</summary>
    public IEnumerable<HudRect> InPicture(HudPart part) =>
        Ground.Select(run => run with { X = run.X + part.X, Y = run.Y + part.Y });

    /// <summary>
    /// The ground of <paramref name="part"/> in the picture <paramref name="rgba"/> (four bytes a pixel, row by row,
    /// <paramref name="imageWidth"/> pixels wide).
    /// </summary>
    public static HudNiche Read(ReadOnlySpan<byte> rgba, int imageWidth, HudPart part)
    {
        var inside = new bool[part.Width, part.Height];
        var start = (X: part.Body.X + (part.Body.Width / 2), Y: part.Body.Y + (part.Body.Height / 2));
        var ground = ColourAt(rgba, imageWidth, part, start.X, start.Y);
        var open = new Stack<(int X, int Y)>();
        open.Push(start);
        while (open.Count > 0)
        {
            var (x, y) = open.Pop();
            if (x < 0 || y < 0 || x >= part.Width || y >= part.Height || inside[x, y]
                || ColourAt(rgba, imageWidth, part, x, y) != ground)
            {
                continue;
            }

            inside[x, y] = true;
            open.Push((x - 1, y));
            open.Push((x + 1, y));
            open.Push((x, y - 1));
            open.Push((x, y + 1));
        }

        return new HudNiche(Runs(inside));
    }

    /// <summary>The grounds of all weapon niches of the table <paramref name="picture"/>, by the part's name.</summary>
    public static IReadOnlyDictionary<string, HudNiche> ReadAll(ReadOnlySpan<byte> rgba, int imageWidth, HudParts picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        var niches = new Dictionary<string, HudNiche>();
        foreach (var part in picture.All)
        {
            if (part.Name.StartsWith(NicheParts, StringComparison.Ordinal))
            {
                niches.Add(part.Name, Read(rgba, imageWidth, part));
            }
        }

        return niches;
    }

    private static uint ColourAt(ReadOnlySpan<byte> rgba, int imageWidth, HudPart part, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(rgba[(4 * (((part.Y + y) * imageWidth) + part.X + x))..]);

    // The pixels marked, row by row, neighbours in a row as one run.
    private static List<HudRect> Runs(bool[,] inside)
    {
        var runs = new List<HudRect>();
        for (var y = 0; y < inside.GetLength(1); y++)
        {
            var from = 0;
            for (var x = 0; x <= inside.GetLength(0); x++)
            {
                if (x < inside.GetLength(0) && inside[x, y])
                {
                    continue;
                }

                if (x > from)
                {
                    runs.Add(new HudRect(from, y, x - from, 1));
                }

                from = x + 1;
            }
        }

        return runs;
    }
}
