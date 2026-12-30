using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hit reaction one crossbow skeleton shows (issue #1686), tick for tick: <see cref="SkeletonRecoilPose"/> with the strength
/// of its blow. A further blow may come from elsewhere or be weaker: the pose swings over to it instead of jumping.
/// </summary>
internal sealed class SkeletonRecoil
{
    /// <summary>So long the pose swings over from one blow's to the next one's.</summary>
    public const float SwingOverTicks = 10f;

    // With less of the pose left than this, a new blow throws it its own way at once, as from rest.
    private const float NearlyRest = 0.25f;

    // The least of the new pose the tick of the hit shows, and the most.
    private const float FirstStepAtLeast = 1f / SwingOverTicks;
    private const float FirstStepAtMost = 0.5f;

    // Giving way for what it announces, so much of the old pose goes with every tick.
    private const float GivingWay = 0.25f;

    private float _strength = 1f;
    private float _reach;
    private SkeletonPosture _from;
    private float _old;     // how much of _from the pose shown still holds, 0..1
    private float _step;    // by how much that falls in a tick
    private SkeletonPosture _shown;
    private SkeletonPosture _kick;

    /// <summary>One tick on: <paramref name="heavy"/> counts in the tick a blow is taken.</summary>
    public void Show(in RecoilFrame frame, bool heavy, bool announces)
    {
        if (!frame.Active)
        {
            (_shown, _kick, _reach, _old) = (default, default, 0f, 0f);
            return;
        }

        var fromRest = _reach < NearlyRest;
        if (frame.Took)
        {
            _strength = heavy ? SkeletonRecoilPose.HeavyStrength : 1f;
        }

        var reach = _strength * MathF.Max(MathF.Abs(frame.Body), MathF.Abs(frame.Head));
        if (frame.Took)
        {
            // It is there in its tick the more, the harder it is than what shows.
            var first = fromRest ? 1f : Math.Clamp(1f - (_reach / MathF.Max(reach, 0.01f)), FirstStepAtLeast, FirstStepAtMost);
            (_from, _old, _step) = (_shown, 1f - first, (1f - first) / SwingOverTicks);
        }
        else
        {
            _old = MathF.Max(0f, _old - (announces ? GivingWay : _step));
        }

        _shown = SkeletonPosture.Mix(SkeletonRecoilPose.Change(frame, _strength), _from, _old);
        _kick = SkeletonRecoilPose.Kick(frame, _strength);
        _reach = reach;
    }

    /// <summary><paramref name="pose"/> with the reaction on it.</summary>
    public SkeletonPosture On(SkeletonPosture pose)
    {
        if (_shown == default && _kick == default)
        {
            return pose;
        }

        var sum = pose + _shown + _kick;
        return sum with { StockWithChest = Math.Clamp(sum.StockWithChest, 0f, 1f) };
    }
}
