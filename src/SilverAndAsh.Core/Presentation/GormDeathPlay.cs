using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One death of Gorm as it is played (issue #1530): from the pose he died in - standing, walking, in the middle of any
/// blow, crouched - over <see cref="BlendTicks"/> into his fall (<see cref="GormDeath"/>), so that nothing jumps. The
/// parts are blended against their parents, so no joint comes apart, and he is lifted where the blend would take him
/// through the floor. Frames in the figure's own space, one per body part in the order of <see cref="GormPose.Parts"/>.
/// </summary>
public sealed class GormDeathPlay
{
    /// <summary>
    /// Over so many ticks he comes out of the pose he died in - over before the club leaves his hand
    /// (<see cref="GormDeath.ReleaseTick"/>), so it flies as animated.
    /// </summary>
    public const int BlendTicks = 22;

    private readonly Matrix4x4[] _from = new Matrix4x4[GormPose.BodyPartCount];
    private readonly int[] _parents = new int[GormPose.BodyPartCount];
    private readonly float _fromLow;

    /// <param name="atDeath">The frames of his body parts as he was last drawn alive, in the figure's own space.</param>
    public GormDeathPlay(ReadOnlySpan<Matrix4x4> atDeath)
    {
        if (atDeath.Length != GormPose.BodyPartCount)
        {
            throw new ArgumentException($"Gorm's body has {GormPose.BodyPartCount} parts.", nameof(atDeath));
        }

        atDeath.CopyTo(_from);
        for (var part = 0; part < _parents.Length; part++)
        {
            var parent = GormPose.Parts[part].Parent;
            _parents[part] = parent is null ? -1 : GormPose.IndexOf(parent);
        }

        _fromLow = MathF.Min(0f, Lowest(_from));
    }

    /// <summary>The frames of his body parts <paramref name="ticks"/> ticks after death.</summary>
    public void FramesAt(int ticks, Span<Matrix4x4> frames)
    {
        GormDeath.Frames(ticks, frames);
        if (ticks >= BlendTicks)
        {
            return;
        }

        var u = Math.Max(0, ticks) / (float)BlendTicks;
        var amount = u * u * (3f - (2f * u));
        Span<Matrix4x4> falls = stackalloc Matrix4x4[GormPose.BodyPartCount];
        Span<Matrix4x4> first = stackalloc Matrix4x4[GormPose.BodyPartCount];
        frames.CopyTo(falls);
        GormDeath.Frames(BlendTicks, first);
        for (var part = 0; part < frames.Length; part++)
        {
            var parent = _parents[part];
            var local = GormAnimator.Between(
                Local(_from, part, parent), Local(first, part, parent), Local(falls, part, parent), amount);
            frames[part] = parent < 0 ? local : local * frames[parent];
        }

        // What was in the floor when he died (the stuck club) comes out of it with the blend; nothing else goes in.
        var rise = (_fromLow * (1f - amount)) - Lowest(frames);
        if (rise > 0f)
        {
            for (var part = 0; part < frames.Length; part++)
            {
                frames[part].M42 += rise;
            }
        }
    }

    // A part seen from its parent.
    private static Matrix4x4 Local(ReadOnlySpan<Matrix4x4> frames, int part, int parent)
    {
        if (parent < 0)
        {
            return frames[part];
        }

        Matrix4x4.Invert(frames[parent], out var back);
        return frames[part] * back;
    }

    private static float Lowest(ReadOnlySpan<Matrix4x4> frames)
    {
        var low = float.MaxValue;
        for (var part = 0; part < frames.Length; part++)
        {
            low = MathF.Min(low, GormDeath.Low(part, frames[part]));
        }

        return low;
    }
}
