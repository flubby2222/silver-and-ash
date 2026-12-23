using System.Buffers.Binary;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The recording with and without the HUD (issue #1040): what is on the screen when its picture is taken.</summary>
public class ClipWithoutHudTests
{
    private const float At60 = 1f / 60f;

    private static readonly ClipFormat Format = new(4, 2, 15);

    // Stands in for the screen and the graphics card: a picture carries what was drawn when it was ordered.
    private sealed class Screen : IClipCamera
    {
        private const int Picture = 1;
        private const int Hud = 2;
        private int drawn;
        private int ordered;

        public List<string> Steps { get; } = [];

        public void DrawPicture()
        {
            drawn = Picture;
            Steps.Add("picture");
        }

        public void DrawHud()
        {
            drawn |= Hud;
            Steps.Add("hud");
        }

        public void Shoot(int width, int height)
        {
            ordered = drawn;
            Steps.Add("shot");
        }

        public void Fetch(Span<byte> target) => BinaryPrimitives.WriteInt32LittleEndian(target, ordered);

        public static bool ShowsPicture(byte[] frame) => (BinaryPrimitives.ReadInt32LittleEndian(frame) & Picture) != 0;

        public static bool ShowsHud(byte[] frame) => (BinaryPrimitives.ReadInt32LittleEndian(frame) & Hud) != 0;
    }

    private readonly Screen screen = new();
    private readonly ClipRecorder recorder;
    private readonly object run = new();

    public ClipWithoutHudTests() => recorder = new ClipRecorder(screen);

    // The frames of the game loop: the recorder follows the setting at the moment the frame order gives.
    private void Play(int frames, bool withoutHud, bool paused = false)
    {
        for (var i = 0; i < frames; i++)
        {
            ClipFrameOrder.Draw(withoutHud, screen.DrawPicture, screen.DrawHud, () =>
            {
                recorder.LeaveOutHud(withoutHud);
                if (!paused)
                {
                    recorder.Frame(run, Format, At60);
                }
            });
        }
    }

    private IReadOnlyList<byte[]> Kept() => recorder.Take()!.Frames;

    [Theory]
    [InlineData(false, "picture hud shot")]
    [InlineData(true, "picture shot hud")]
    public void Each_part_is_drawn_once_and_the_picture_is_taken_in_its_place(bool withoutHud, string steps)
    {
        Play(1, withoutHud);

        Assert.Equal(steps, string.Join(' ', screen.Steps));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_recording_shows_the_hud_only_if_it_is_not_left_out(bool withoutHud)
    {
        Play(60, withoutHud);

        var kept = Kept();
        Assert.Equal(15, kept.Count);
        Assert.All(kept, frame => Assert.True(Screen.ShowsPicture(frame)));
        Assert.All(kept, frame => Assert.Equal(!withoutHud, Screen.ShowsHud(frame)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_a_change_no_picture_of_the_other_kind_is_left(bool before)
    {
        // Five frames after the last picture one is still ordered and not fetched.
        Play(61, before);
        Play(12, !before);

        var kept = Kept();
        Assert.Equal(3, kept.Count);
        Assert.All(kept, frame => Assert.Equal(before, Screen.ShowsHud(frame)));
    }

    // Changed in the pause menu and F9 pressed before playing on: the old pictures are gone already.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_change_while_paused_empties_the_recording_at_once(bool before)
    {
        Play(60, before);
        Play(1, !before, paused: true);

        Assert.Equal(0, recorder.Count);
        Assert.Null(recorder.Take());
    }

    [Fact]
    public void A_pause_without_a_change_keeps_the_recording()
    {
        Play(60, withoutHud: true);
        Play(30, withoutHud: true, paused: true);

        Assert.Equal(15, Kept().Count);
    }
}
