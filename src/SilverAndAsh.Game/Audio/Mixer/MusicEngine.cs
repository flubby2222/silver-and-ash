using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>The numbers the engine's follow rule works with (issue #1205); the defaults are the ones in docs/design/musik-architektur.md.</summary>
/// <param name="ToleranceFrames">How far the heard position may drift from Core's clock before the engine jumps (882 frames = 20 ms at 44.1 kHz).</param>
/// <param name="JumpFadeFrames">The cross-fade over a jump (220 frames = 5 ms at 44.1 kHz).</param>
internal sealed record EngineTuning(int ToleranceFrames = 882, int JumpFadeFrames = 220);

/// <summary>
/// The mixer without a sound device (issue #1205): turns a <see cref="MixPlan"/> into blocks of samples for one
/// stream, one block at a time, and holds its place in the music by Core's clock. It decides nothing about the
/// music - the plan says what plays when - and it knows no Raylib, so tests run it on plain buffers.
/// <para>
/// The content position (frames counted from Core tick 0) is <c>written + shift</c>. With a clock reading the
/// engine compares the position it is about to write, minus the frames still waiting in the stream's buffer, with
/// Core's position; beyond the tolerance it jumps - at the next beat or bar line of the section, with a short
/// cross-fade - so a stall of the game catches up without a click. Without a reading it runs free.
/// </para>
/// </summary>
internal sealed class MusicEngine
{
    private readonly int framesPerTick;
    private readonly EngineTuning tuning;
    private MixPlan plan = MixPlan.Empty;
    private CoreReading? reading;
    private long written;
    private long shift;
    private float[] scratch = [];

    /// <summary>An engine for a stream of <paramref name="sampleRate"/> frames per second (60 ticks per second).</summary>
    public MusicEngine(int sampleRate, EngineTuning? tuning = null)
    {
        framesPerTick = sampleRate / 60;
        this.tuning = tuning ?? new EngineTuning();
        Muffle = new MusicMuffle(sampleRate);
    }

    /// <summary>What quietens and dulls every block while the level-up window is open (issue #1269).</summary>
    public MusicMuffle Muffle { get; }

    /// <summary>The plan being played.</summary>
    public MixPlan CurrentPlan => plan;

    /// <summary>The volume of the combat layer (0 to 1) at the next frame to be written.</summary>
    public float LayerLevel => plan.Segments.Count == 0
        ? 0f
        : MixRenderer.LayerLevel(plan.Segments[MixRenderer.SegmentAt(plan, framesPerTick, ContentFrame)], framesPerTick, ContentFrame);

    /// <summary>The content position, in frames, of the next frame to be written.</summary>
    public long ContentFrame => written + shift;

    /// <summary>The tick the next frame to be written belongs to.</summary>
    public long ContentTick => ContentFrame / framesPerTick;

    /// <summary>How many jumps the engine made to catch up since <see cref="Begin"/>.</summary>
    public int Jumps { get; private set; }

    /// <summary>The content frame of the last jump (where the old position left off), or -1.</summary>
    public long LastJumpFrame { get; private set; } = -1;

    /// <summary>
    /// Starts over with <paramref name="newPlan"/>. With a <paramref name="clock"/> reading the engine begins where
    /// Core is; without one it begins at the start of the first segment.
    /// </summary>
    public void Begin(MixPlan newPlan, CoreReading? clock)
    {
        plan = newPlan;
        reading = clock;
        written = 0;
        Muffle.Reset();
        Jumps = 0;
        LastJumpFrame = -1;
        shift = clock is { } c
            ? CoreFrame(c)
            : (newPlan.Segments.Count > 0 ? newPlan.Segments[0].StartTick * framesPerTick : 0);
    }

    /// <summary>
    /// A new world began under the same piece (the player died and the level starts over): Core's ticks start from 0
    /// again, but the music goes on where it is. <paramref name="planFor"/> builds the plan for the piece as if it had
    /// begun at the tick it is given; the engine picks that tick so the position in the piece stays the same, then
    /// follows the new clock. <paramref name="oldStartTick"/> is the start tick the running plan was built with.
    /// </summary>
    public void Rebase(Func<long, MixPlan> planFor, CoreReading clock, long oldStartTick, int queuedFrames)
    {
        var position = ContentFrame - (oldStartTick * framesPerTick);
        var wanted = CoreFrame(clock) + queuedFrames - position;
        var newStart = (wanted - (((wanted % framesPerTick) + framesPerTick) % framesPerTick)) / framesPerTick;
        plan = planFor(newStart);
        reading = clock;
        shift = (newStart * framesPerTick) + position - written;
    }

    /// <summary>Replaces the plan; the position stays. Segments in the past are simply not heard again.</summary>
    public void Plan(MixPlan newPlan) => plan = newPlan;

    /// <summary>Tells the engine where Core's clock is now (null: run free).</summary>
    public void Follow(CoreReading? clock) => reading = clock;

    /// <summary>
    /// Fills <paramref name="block"/> (interleaved stereo, <paramref name="frames"/> frames) with the next music.
    /// <paramref name="queuedFrames"/> are the frames still waiting in the stream's buffer, not yet heard.
    /// </summary>
    public void Fill(float[] block, int frames, int queuedFrames)
    {
        Array.Clear(block, 0, frames * 2);
        var start = ContentFrame;
        var jumpAt = -1;
        var deviation = 0L;
        if (reading is { } c)
        {
            deviation = start - (CoreFrame(c) + queuedFrames);
            if (Math.Abs(deviation) > tuning.ToleranceFrames)
            {
                jumpAt = JumpPoint(start, frames);
            }
        }

        if (jumpAt < 0)
        {
            MixRenderer.Add(plan, framesPerTick, start, frames, block, 0, 1f, 1f);
        }
        else
        {
            Jump(block, frames, start, jumpAt, deviation);
        }

        Muffle.Process(block.AsSpan(0, frames * 2));
        written += frames;
    }

    private long CoreFrame(CoreReading c) => (long)((c.Tick + (double)c.Alpha) * framesPerTick);

    private void Jump(float[] block, int frames, long start, int at, long deviation)
    {
        Jumps++;
        LastJumpFrame = start + at;
        MixRenderer.Add(plan, framesPerTick, start, at, block, 0, 1f, 1f);
        var fade = Math.Min(tuning.JumpFadeFrames, frames - at);
        var newStart = start + at - deviation;
        if (fade > 0)
        {
            if (scratch.Length < fade * 2)
            {
                scratch = new float[fade * 2];
            }

            Array.Clear(scratch, 0, fade * 2);
            MixRenderer.Add(plan, framesPerTick, start + at, fade, block, at, 1f, 0f);
            MixRenderer.Add(plan, framesPerTick, newStart, fade, scratch, 0, 0f, 1f);
            for (var i = 0; i < fade * 2; i++)
            {
                block[(at * 2) + i] += scratch[i];
            }
        }

        MixRenderer.Add(plan, framesPerTick, newStart + fade, frames - at - fade, block, at + fade, 1f, 1f);
        shift -= deviation;
    }

    /// <summary>The first frame of the block that lies on a beat or bar line of the section (0 when it has no grid).</summary>
    private int JumpPoint(long start, int frames)
    {
        var index = MixRenderer.SegmentAt(plan, framesPerTick, start);
        if (index < 0 || plan.Segments[index].GridTicks <= 0)
        {
            return 0;
        }

        var segment = plan.Segments[index];
        var grid = (long)segment.GridTicks * framesPerTick;
        var origin = segment.GridOrigin * framesPerTick;
        var next = origin + (((start - origin + grid - 1) / grid) * grid);
        var at = next - start;
        return at < frames ? (int)at : -1;
    }
}
