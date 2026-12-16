using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>The buffer model of the music stream (issue #1205): what waits unplayed, by the clock of the device.</summary>
public class QueueModelTests
{
    private const int Rate = 44100;

    [Fact]
    public void The_queue_shrinks_with_the_clock_and_grows_with_every_block()
    {
        var model = new QueueModel(Rate);
        model.Start(10.0);
        model.Wrote(4096);
        model.Wrote(4096);

        Assert.Equal(8192, model.Queued(10.0));
        Assert.InRange(model.Queued(10.1), 8192 - (Rate / 10) - 2, 8192 - (Rate / 10) + 2);
    }

    [Fact]
    public void A_buffer_that_ran_dry_counts_the_dry_time_as_not_played()
    {
        var model = new QueueModel(Rate);
        model.Start(0.0);
        model.Wrote(4096);

        // 1 s later the 4096 frames are long played; a new block then waits whole, not already half "played".
        Assert.Equal(0, model.Queued(1.0));
        model.Wrote(4096);
        Assert.InRange(model.Queued(1.0), 4094, 4098);
    }

    [Fact]
    public void A_pause_stops_the_clock_of_the_queue()
    {
        var model = new QueueModel(Rate);
        model.Start(0.0);
        model.Wrote(8192);
        model.Pause(0.05);
        model.Resume(5.05);

        Assert.InRange(model.Queued(5.05), 8192 - (int)(0.05 * Rate) - 2, 8192 - (int)(0.05 * Rate) + 2);
    }
}
