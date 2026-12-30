namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>
/// Adds the music of a <see cref="MixPlan"/> to a block, frame by frame (issue #1205) - pure arithmetic on sample
/// buffers, no sound device. A frame of content is a frame counted from tick 0 of Core's clock
/// (tick x frames per tick); everything here is exact integer arithmetic, so layers share every sample position and
/// sections join without a gap.
/// </summary>
internal static class MixRenderer
{
    private const float ShortScale = 1f / 32768f;

    /// <summary>
    /// Adds <paramref name="count"/> frames of content from content frame <paramref name="contentFrame"/> to
    /// <paramref name="block"/> from frame <paramref name="blockFrame"/>, at a volume that moves in a straight line
    /// from <paramref name="gainFrom"/> to <paramref name="gainTo"/> over them.
    /// </summary>
    public static void Add(MixPlan plan, int framesPerTick, long contentFrame, int count, float[] block, int blockFrame, float gainFrom, float gainTo)
    {
        var segments = plan.Segments;
        if (segments.Count == 0)
        {
            return;
        }

        var index = SegmentAt(plan, framesPerTick, contentFrame);
        for (var k = 0; k < count; k++)
        {
            var frame = contentFrame + k;
            while (index + 1 < segments.Count && frame >= segments[index + 1].StartTick * framesPerTick)
            {
                index++;
            }

            var gain = gainFrom + ((gainTo - gainFrom) * k / count);
            AddFrame(segments, index, framesPerTick, frame, gain, block, (blockFrame + k) * 2);
        }
    }

    /// <summary>The index of the segment that plays at <paramref name="contentFrame"/> (0 before the first one), or -1 for no segment.</summary>
    public static int SegmentAt(MixPlan plan, int framesPerTick, long contentFrame)
    {
        var index = plan.Segments.Count - 1;
        while (index > 0 && contentFrame < plan.Segments[index].StartTick * framesPerTick)
        {
            index--;
        }

        return index;
    }

    private static void AddFrame(IReadOnlyList<MixSegment> segments, int index, int framesPerTick, long frame, float gain, float[] block, int at)
    {
        var segment = segments[index];
        var fade = 1f;
        if (index > 0 && segment.LetsEnd)
        {
            fade = FadeIn(segment, segment.CrossFadeTicks, framesPerTick, frame);
            AddTheEnd(segments, index, framesPerTick, frame, gain, block, at);
        }
        else if (index > 0 && segment.CrossFadeTicks > 0)
        {
            // A piece that was planned for only a few ticks (the player turned back inside the lead) is not faded for longer
            // than it plays (counted from the start of the piece before, not of its last section): the fade ends where the next piece starts, so the third piece never cuts a fade in half.
            // With FullFade it keeps its length: the piece before may itself still be fading in (a fight that begins as the
            // level music comes back, issue #1208), so it goes on below with its own fade and what lies under it.
            var fadeTicks = segment.FullFade
                ? segment.CrossFadeTicks
                : Math.Min(segment.CrossFadeTicks, segment.StartTick - (segments[index - 1].PieceStart ?? segments[index - 1].StartTick));
            fade = FadeIn(segment, fadeTicks, framesPerTick, frame);
            if (fade < 1f)
            {
                AddFrame(segments, index - 1, framesPerTick, frame, gain * (1f - fade), block, at);
            }
        }

        AddVoice(segment, framesPerTick, frame, gain * fade, block, at);
    }

    /// <summary>How far <paramref name="segment"/> has faded in over <paramref name="ticks"/> at <paramref name="frame"/> (0 to 1).</summary>
    private static float FadeIn(MixSegment segment, long ticks, int framesPerTick, long frame)
    {
        var length = ticks * framesPerTick;
        var into = frame - (segment.StartTick * framesPerTick);
        return into < length ? (float)into / length : 1f;
    }

    /// <summary>The segment before <paramref name="index"/> at its full volume, for as long as it has frames left.</summary>
    private static void AddTheEnd(IReadOnlyList<MixSegment> segments, int index, int framesPerTick, long frame, float gain, float[] block, int at)
    {
        var before = segments[index - 1];
        if (!before.Loops && frame < (before.StartTick * framesPerTick) + before.Frames)
        {
            AddFrame(segments, index - 1, framesPerTick, frame, gain, block, at);
        }
    }

    private static void AddVoice(MixSegment segment, int framesPerTick, long frame, float gain, float[] block, int at)
    {
        gain *= segment.Gain;
        var offset = frame - (segment.StartTick * framesPerTick);
        if (gain <= 0f || offset < 0 || segment.Frames <= 0)
        {
            return;
        }

        offset += segment.Elapsed * framesPerTick;
        if (segment.Loops)
        {
            offset %= segment.Frames;
        }
        else if (offset >= segment.Frames)
        {
            return;
        }

        var position = segment.FirstFrame + offset;
        if (segment.Base is { } basis && position < basis.Frames)
        {
            var from = (int)position * 2;
            block[at] += basis.Samples[from] * ShortScale * gain;
            block[at + 1] += basis.Samples[from + 1] * ShortScale * gain;
        }

        if (segment.Layer is { } layer && position < layer.Frames)
        {
            var level = LayerLevel(segment, framesPerTick, frame);
            if (level > 0f)
            {
                var from = (int)position * 2;
                block[at] += layer.Samples[from] * ShortScale * gain * level;
                block[at + 1] += layer.Samples[from + 1] * ShortScale * gain * level;
            }
        }
    }

    /// <summary>The volume of the combat layer of <paramref name="segment"/> at <paramref name="frame"/> (0 to 1).</summary>
    public static float LayerLevel(MixSegment segment, int framesPerTick, long frame)
    {
        var level = segment.LayerStart;
        if (segment.Ramps is not { } ramps)
        {
            return level;
        }

        foreach (var ramp in ramps)
        {
            var start = ramp.Tick * framesPerTick;
            if (start > frame)
            {
                break;
            }

            var length = (long)ramp.Ticks * framesPerTick;
            if (length > 0 && frame < start + length)
            {
                return level + ((ramp.Level - level) * (frame - start) / length);
            }

            level = ramp.Level;
        }

        return level;
    }
}
