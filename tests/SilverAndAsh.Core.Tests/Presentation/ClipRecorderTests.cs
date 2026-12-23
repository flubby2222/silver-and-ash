using System.Buffers.Binary;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>When the recording of the last seconds takes a picture and what it keeps (issue #1038).</summary>
public class ClipRecorderTests
{
    private const float At60 = 1f / 60f;

    private static readonly ClipFormat Format = new(4, 2, 15);

    // Stands in for the graphics card: the picture ordered in frame n carries n.
    private sealed class Camera : IClipCamera
    {
        public int Frame { get; set; }

        public List<(int Width, int Height, int Frame)> Ordered { get; } = [];

        public void Shoot(int width, int height) => Ordered.Add((width, height, Frame));

        public void Fetch(Span<byte> target) => BinaryPrimitives.WriteInt32LittleEndian(target, Ordered[^1].Frame);
    }

    private readonly Camera camera = new();
    private readonly object run = new();

    private void Draw(ClipRecorder recorder, int frames, float frameSeconds, ClipFormat? format = null, object? playing = null)
    {
        for (var i = 0; i < frames; i++)
        {
            camera.Frame++;
            recorder.Frame(playing ?? run, format ?? Format, frameSeconds);
        }
    }

    private static int[] Numbers(ClipSnapshot clip) =>
        [.. clip.Frames.Select(frame => BinaryPrimitives.ReadInt32LittleEndian(frame))];

    [Fact]
    public void At_60_frames_a_second_every_fourth_frame_is_a_picture()
    {
        var recorder = new ClipRecorder(camera);

        Draw(recorder, 41, At60);

        Assert.Equal([1, 5, 9, 13, 17, 21, 25, 29, 33, 37, 41], camera.Ordered.Select(order => order.Frame));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(75)]
    public void Ten_seconds_give_150_pictures_at_any_frame_rate(int framesPerSecond)
    {
        var recorder = new ClipRecorder(camera);

        Draw(recorder, 10 * framesPerSecond, 1f / framesPerSecond);

        Assert.InRange(camera.Ordered.Count, 149, 151);
    }

    [Fact]
    public void A_game_slower_than_the_recording_takes_every_frame_and_no_more()
    {
        var recorder = new ClipRecorder(camera);

        Draw(recorder, 20, 0.1f);

        Assert.Equal(20, camera.Ordered.Count);
    }

    [Fact]
    public void After_a_long_stall_there_is_no_catching_up()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 1, At60);
        Draw(recorder, 1, 2f);

        Draw(recorder, 3, At60);

        Assert.Equal([1, 2], camera.Ordered.Select(order => order.Frame));
    }

    [Fact]
    public void A_picture_is_fetched_only_at_the_next_one_so_the_frame_need_not_wait()
    {
        var recorder = new ClipRecorder(camera);

        Draw(recorder, 4, At60);
        Assert.Equal(0, recorder.Count);

        Draw(recorder, 1, At60);
        Assert.Equal(1, recorder.Count);
    }

    [Fact]
    public void The_hand_over_holds_the_last_five_seconds_oldest_first_with_the_newest_picture()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 601, At60);

        var clip = recorder.Take();

        Assert.NotNull(clip);
        Assert.Equal(Format, clip.Format);

        // Ten seconds drawn, the last five kept: 75 pictures, four frames apart, up to the one just ordered.
        Assert.Equal(Enumerable.Range(0, 75).Select(i => 305 + (4 * i)), Numbers(clip));
    }

    [Fact]
    public void A_recording_that_is_not_full_hands_over_what_there_is()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 9, At60);

        Assert.Equal([1, 5, 9], Numbers(recorder.Take()!));
    }

    [Fact]
    public void After_the_hand_over_it_starts_afresh()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 9, At60);
        recorder.Take();

        Assert.Null(recorder.Take());
        Draw(recorder, 8, At60);
        Assert.Equal([13, 17], Numbers(recorder.Take()!));
    }

    [Fact]
    public void Nothing_drawn_means_nothing_to_hand_over()
    {
        Assert.Null(new ClipRecorder(camera).Take());
    }

    [Fact]
    public void A_new_window_shape_starts_the_recording_afresh_in_the_new_size()
    {
        var recorder = new ClipRecorder(camera);
        var wide = new ClipFormat(8, 2, 15);
        Draw(recorder, 41, At60);

        // The picture ordered in the old size is never fetched into the new one.
        Draw(recorder, 5, At60, wide);
        var clip = recorder.Take()!;

        Assert.Equal(wide, clip.Format);
        Assert.Equal([42, 46], Numbers(clip));
        Assert.All(clip.Frames, frame => Assert.Equal(wide.BytesPerFrame, frame.Length));
        Assert.Equal((8, 2, 46), camera.Ordered[^1]);
    }

    [Fact]
    public void A_new_run_starts_the_recording_afresh()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 41, At60);

        Draw(recorder, 5, At60, playing: new object());

        Assert.Equal([42, 46], Numbers(recorder.Take()!));
    }

    [Fact]
    public void Switching_it_off_lets_the_recording_go()
    {
        var recorder = new ClipRecorder(camera);
        Draw(recorder, 41, At60);

        recorder.Stop();

        Assert.Equal(0, recorder.Count);
        Assert.Null(recorder.Format);
        Assert.Null(recorder.Take());
    }

    // Stands in for a graphics driver without one of the OpenGL functions.
    private sealed class UnsupportedCamera : IClipCamera
    {
        public int Asked { get; private set; }

        public void Shoot(int width, int height)
        {
            Asked++;
            throw new NotSupportedException("OpenGL has no glBlitFramebuffer.");
        }

        public void Fetch(Span<byte> target) => throw new InvalidOperationException("Nothing was ordered.");
    }

    [Fact]
    public void A_driver_that_cannot_take_pictures_costs_the_recording_only_and_it_is_said_once()
    {
        using var folder = new TemporaryDirectory();
        var unsupported = new UnsupportedCamera();
        string file;
        using (var log = FileLog.Start(folder.Path))
        {
            var recorder = new ClipRecorder(unsupported, log);
            for (var i = 0; i < 40; i++)
            {
                recorder.Frame(run, Format, At60);
            }

            // Neither a new run nor a new window shape tries again.
            recorder.Frame(new object(), new ClipFormat(8, 2, 15), At60);

            Assert.Equal(1, unsupported.Asked);
            Assert.Equal(0, recorder.Count);
            Assert.Null(recorder.Format);
            Assert.Null(recorder.Take());
            file = log.FilePath;
        }

        var lines = File.ReadAllLines(file);
        Assert.Single(lines, line => line.Contains("[ERROR] Clip: the recording is off"));
        Assert.Contains(lines, line => line.Contains("OpenGL has no glBlitFramebuffer."));
    }
}
