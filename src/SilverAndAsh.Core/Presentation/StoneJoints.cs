namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the joints of a stone texture run, one number per texel (issue #1545). Moss grows in them and earth settles
/// there. Looking for them in the shader would cost dozens of texture reads per pixel; so it is done once when a stone
/// texture is loaded, and the number travels in the texture's alpha, which nothing else uses. That number also says
/// "this is stone": a texture without it has an alpha of 255 (<see cref="None"/>), and no layer lies on it - figures,
/// weapons, doors, props.
/// </summary>
public static class StoneJoints
{
    /// <summary>A joint running across: darker than the stone above or below. On a wall the water stands in it.</summary>
    public const int Level = 1;

    /// <summary>A joint running up and down: darker than the stone left or right.</summary>
    public const int Steep = 2;

    /// <summary>Right beside a joint (a texel of a joint mostly has it too).</summary>
    public const int Beside = 4;

    /// <summary>Within the reach of a thick clump round a joint: one texel above it, two below, two to a side.</summary>
    public const int Clump = 8;

    /// <summary>The number divided by this: how many texels above the next level joint is, 1..<see cref="MostHang"/>; 0: farther.</summary>
    public const int HangUnit = 16;

    /// <summary>The longest strand of moss hanging from a joint, in texels.</summary>
    public const int MostHang = 5;

    /// <summary>The alpha of everything that is no stone. No number of a joint comes near it (all are below 128).</summary>
    public const byte None = 255;

    /// <summary>Texels from the middle of a joint to the stone it is compared with.</summary>
    public const int Compare = 3;

    /// <summary>A joint is darker than that stone by more than this share of its brightness.</summary>
    public const float Darker = 0.14f;

    /// <summary>
    /// The numbers of a texture of <paramref name="width"/> x <paramref name="height"/> texels, row by row from the top.
    /// The texture repeats: beyond the edge comes the other side.
    /// </summary>
    /// <param name="rgba">Four bytes per texel; the alpha is not read.</param>
    public static byte[] Of(ReadOnlySpan<byte> rgba, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgba.Length != width * height * 4)
        {
            throw new ArgumentException($"{rgba.Length} bytes are no picture of {width} x {height} texels.", nameof(rgba));
        }

        var bright = new float[width * height];
        for (var i = 0; i < bright.Length; i++)
        {
            bright[i] = (0.299f * rgba[i * 4]) + (0.587f * rgba[(i * 4) + 1]) + (0.114f * rgba[(i * 4) + 2]);
        }

        var joints = new byte[bright.Length];
        ForEach(width, height, (x, y, i) => joints[i] = (byte)(
            (DarkAgainst(bright[i], bright[At(x, y - Compare)], bright[At(x, y + Compare)]) ? Level : 0)
            | (DarkAgainst(bright[i], bright[At(x - Compare, y)], bright[At(x + Compare, y)]) ? Steep : 0)));

        var numbers = new byte[bright.Length];
        ForEach(width, height, (x, y, i) =>
        {
            bool Joint(int dx, int dy) => joints[At(x + dx, y + dy)] != 0;
            var number = joints[i]
                | (Joint(1, 0) || Joint(-1, 0) || Joint(0, 1) || Joint(0, -1) ? Beside : 0)
                | (Joint(0, -2) || Joint(0, 1) || Joint(2, 0) || Joint(-2, 0) ? Clump : 0);
            for (var up = 1; up <= MostHang; up++)
            {
                if ((joints[At(x, y - up)] & Level) != 0)
                {
                    number |= up * HangUnit;
                    break;
                }
            }

            numbers[i] = (byte)number;
        });
        return numbers;

        int At(int x, int y) => ((y + height) % height * width) + ((x + width) % width);
    }

    private static bool DarkAgainst(float own, float one, float other)
    {
        var around = MathF.Max(one, other);
        return around - own > Darker * around;
    }

    private static void ForEach(int width, int height, Action<int, int, int> texel)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                texel(x, y, (y * width) + x);
            }
        }
    }
}
