using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Writing a recording as pictures, and what the log says about it (issue #1038).</summary>
public sealed class ClipPictureFilesTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    // Stands in for the PNG encoder: the "file" is the pixels themselves.
    private static byte[] AsItIs(byte[] pixels, int width, int height) => [.. pixels];

    // Two pixels a picture, see-through as the screen may leave them; the first byte tells the pictures apart.
    private static ClipSnapshot Clip(int pictures) => new(
        new ClipFormat(2, 1, 15),
        [.. Enumerable.Range(0, pictures).Select(number => new byte[] { (byte)number, 2, 3, 0, 5, 6, 7, 8 })]);

    private string Write(ClipSnapshot clip, string target, Func<byte[], int, int, byte[]?> encodePng)
    {
        string file;
        using (var log = FileLog.Start(Path.Combine(folder.Path, "logs")))
        {
            ClipPictureFiles.Write(clip, target, encodePng, log);
            file = log.FilePath;
        }

        return File.ReadAllText(file);
    }

    [Fact]
    public void The_pictures_are_numbered_from_the_oldest_and_opaque()
    {
        var target = Path.Combine(folder.Path, "clip");
        var sizes = new List<(int Width, int Height)>();

        var said = Write(Clip(3), target, (pixels, width, height) =>
        {
            sizes.Add((width, height));
            return AsItIs(pixels, width, height);
        });

        Assert.Equal(
            ["frame-000.png", "frame-001.png", "frame-002.png"],
            Directory.GetFiles(target).Select(Path.GetFileName).Order());
        Assert.Equal(new byte[] { 2, 2, 3, 255, 5, 6, 7, 255 }, File.ReadAllBytes(Path.Combine(target, "frame-002.png")));
        Assert.Equal([(2, 1), (2, 1), (2, 1)], sizes);
        Assert.Contains("[INFO ] Clip: 3 pictures of 2 x 1, 15 per second", said);
    }

    [Fact]
    public void A_path_with_characters_beyond_the_code_page_is_written()
    {
        var target = Path.Combine(folder.Path, "Łukasz 山田", "clip");

        var said = Write(Clip(2), target, AsItIs);

        Assert.Equal(2, Directory.GetFiles(target).Length);
        Assert.Contains("[INFO ] Clip: 2 pictures", said);
    }

    [Fact]
    public void A_picture_that_cannot_be_encoded_is_an_error_and_no_success()
    {
        var target = Path.Combine(folder.Path, "clip");

        var said = Write(Clip(2), target, (_, _, _) => null);

        Assert.Empty(Directory.GetFiles(target));
        Assert.Contains("[ERROR] Clip: could not write the pictures", said);
        Assert.Contains("0 of 2 written", said);
        Assert.DoesNotContain("[INFO ]", said);
    }

    [Fact]
    public void A_write_that_fails_half_way_is_an_error_that_says_how_far_it_came()
    {
        var target = Path.Combine(folder.Path, "clip");

        // A folder where the second picture should go: the file cannot be written.
        Directory.CreateDirectory(Path.Combine(target, "frame-001.png"));

        var said = Write(Clip(3), target, AsItIs);

        Assert.Contains("[ERROR] Clip: could not write the pictures", said);
        Assert.Contains("1 of 3 written", said);
        Assert.DoesNotContain("[INFO ]", said);
    }

    [Fact]
    public void A_folder_that_cannot_be_made_costs_the_recording_only()
    {
        var target = Path.Combine(folder.Path, "taken");
        File.WriteAllText(target, "a file, not a folder");

        var said = Write(Clip(1), target, AsItIs);

        Assert.Contains("[ERROR] Clip: could not write the pictures", said);
        Assert.Contains("0 of 1 written", said);
    }
}
