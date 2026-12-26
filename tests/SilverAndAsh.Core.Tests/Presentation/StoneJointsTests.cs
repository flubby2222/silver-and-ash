using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Where the joints of a stone texture run (issue #1545): what moss and earth settle in.</summary>
public class StoneJointsTests
{
    private const int Size = 16;

    // Light stone with one dark row (a level joint) or one dark column (a steep one).
    private static int[] Numbers(int? row = null, int? column = null, byte dark = 60)
    {
        var rgba = new byte[Size * Size * 4];
        for (var i = 0; i < Size * Size; i++)
        {
            var joint = i / Size == row || i % Size == column;
            rgba.AsSpan(i * 4, 3).Fill(joint ? dark : (byte)100);
        }

        return [.. StoneJoints.Of(rgba, Size, Size).Select(number => (int)number)];
    }

    [Fact]
    public void A_dark_row_is_a_level_joint_and_a_dark_column_a_steep_one()
    {
        var level = Numbers(row: 4);
        var steep = Numbers(column: 4);

        Assert.Equal(StoneJoints.Level, level[(4 * Size) + 9] & (StoneJoints.Level | StoneJoints.Steep));
        Assert.Equal(StoneJoints.Steep, steep[(9 * Size) + 4] & (StoneJoints.Level | StoneJoints.Steep));
        Assert.Equal(Size, level.Count(number => (number & StoneJoints.Level) != 0));
        Assert.Equal(Size, steep.Count(number => (number & StoneJoints.Steep) != 0));
    }

    [Fact]
    public void Stone_that_is_only_a_little_darker_is_no_joint()
    {
        // 14 % darker than what lies above and below: 87 is not enough, 85 is.
        Assert.All(Numbers(row: 4, dark: 87), number => Assert.Equal(0, number));
        Assert.Contains(Numbers(row: 4, dark: 85), number => (number & StoneJoints.Level) != 0);
    }

    [Fact]
    public void Below_a_level_joint_stands_how_far_up_it_is()
    {
        var numbers = Numbers(row: 4);

        for (var below = 1; below <= StoneJoints.MostHang; below++)
        {
            Assert.Equal(below, numbers[((4 + below) * Size) + 3] / StoneJoints.HangUnit);
        }

        Assert.Equal(0, numbers[((5 + StoneJoints.MostHang) * Size) + 3] / StoneJoints.HangUnit);
        Assert.Equal(0, numbers[(3 * Size) + 3] / StoneJoints.HangUnit);
    }

    [Fact]
    public void The_highest_number_of_a_joint_stays_below_what_the_shader_takes_for_no_stone()
    {
        var highest = (StoneJoints.MostHang * StoneJoints.HangUnit) | StoneJoints.Level | StoneJoints.Steep | StoneJoints.Beside | StoneJoints.Clump;

        Assert.InRange(highest, 0, 127);
    }

    [Fact]
    public void Beside_and_within_a_clump_of_a_joint_is_marked()
    {
        var numbers = Numbers(row: 8);     // the joint runs on to its left and right, so it is beside itself
        int At(int row) => numbers[(row * Size) + 3];

        Assert.Equal([7, 8, 9], Enumerable.Range(0, Size).Where(row => (At(row) & StoneJoints.Beside) != 0));
        Assert.Equal([7, 8, 10], Enumerable.Range(0, Size).Where(row => (At(row) & StoneJoints.Clump) != 0));
    }

    [Fact]
    public void The_texture_repeats_so_a_joint_at_its_edge_reaches_round()
    {
        var numbers = Numbers(row: Size - 1);

        Assert.Equal(1, numbers[3] / StoneJoints.HangUnit);
        Assert.NotEqual(0, numbers[3] & StoneJoints.Beside);
    }

    [Fact]
    public void Every_number_is_below_the_mark_of_what_is_no_stone()
    {
        // The shader tells stone from everything else by an alpha below one half; the noise has every pattern in it.
        var rgba = new byte[64 * 64 * 4];
        for (var i = 0; i < rgba.Length; i++)
        {
            rgba[i] = (byte)(SurfaceNoise.Hash(i / 4 % 64, i / 256, 0, 5) * 256f);
        }

        var numbers = StoneJoints.Of(rgba, 64, 64);

        Assert.All(numbers, number => Assert.InRange(number, 0, 127));
        Assert.Contains(numbers, number => number / StoneJoints.HangUnit == StoneJoints.MostHang);
        Assert.Equal(255, StoneJoints.None);
    }

    [Fact]
    public void No_model_carries_an_alpha_the_shader_would_take_for_stone()
    {
        // Every picture without the map of joints must be solid: a clear texel of a figure or weapon would grow moss.
        var models = Directory.GetFiles(Path.GetDirectoryName(RepositoryFiles.Find("assets/models/models.sha256"))!, "*.glb");
        Assert.NotEmpty(models);
        foreach (var model in models)
        {
            var bytes = File.ReadAllBytes(model);
            for (var at = bytes.AsSpan().IndexOf(PngStart); at >= 0;)
            {
                if (bytes[at + ColourTypeAt] is 4 or 6)
                {
                    var rgba = TestPng.Read(OnePng(bytes, at)).Rgba;
                    Assert.True(Enumerable.Range(0, rgba.Length / 4).All(i => rgba[(i * 4) + 3] >= 128), $"{Path.GetFileName(model)} has clear texels.");
                }

                var next = bytes.AsSpan(at + 8).IndexOf(PngStart);
                at = next < 0 ? -1 : at + 8 + next;
            }
        }
    }

    private const int ColourTypeAt = 25;

    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // The picture that starts there, up to its end mark.
    private static byte[] OnePng(byte[] bytes, int start) => bytes[start..(start + bytes.AsSpan(start).IndexOf("IEND"u8) + 8)];

    [Fact]
    public void Bytes_that_are_no_such_picture_are_refused()
    {
        Assert.Throws<ArgumentException>(() => StoneJoints.Of(new byte[15], 2, 2));
        Assert.Throws<ArgumentException>(() => StoneJoints.Of([], 0, 4));
    }
}
