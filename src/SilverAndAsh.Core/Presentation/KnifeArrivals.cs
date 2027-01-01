using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The last tick of a knife that hits a figure (issue #1875): in the rules it sticks at once, up to half a metre before
/// where it was drawn last. Here it flies that stretch out - from its last pose in flight to the pose it sticks in, which
/// it reaches with the end of the tick -, so it is seen to arrive however finely the time between two ticks is shown.
/// Kept by a view; no game state.
/// </summary>
public sealed class KnifeArrivals
{
    // Per knife: how it was drawn last in flight, when (in ticks), and from which tick on it sticks.
    private readonly Dictionary<int, (Matrix4x4 Pose, int Tick, float Alpha, int? StuckIn)> _last = [];
    private readonly List<int> _gone = [];
    private int _tick;

    /// <summary>The knife <paramref name="id"/> is drawn in flight, <paramref name="alpha"/> of the way from the last tick to the next.</summary>
    public void Flying(int id, Matrix4x4 pose, float alpha) => _last[id] = (pose, _tick, alpha, null);

    /// <summary>Where the knife <paramref name="id"/> is drawn, which sticks in <paramref name="pose"/>: on its way there, or there.</summary>
    public Matrix4x4 Stuck(int id, Matrix4x4 pose, float alpha)
    {
        if (!_last.TryGetValue(id, out var last))
        {
            return pose;
        }

        var end = (last.StuckIn ?? _tick) + 1 - last.Tick - last.Alpha;
        var now = _tick - last.Tick + alpha - last.Alpha;
        if (now >= end)
        {
            _last.Remove(id);
            return pose;
        }

        return Between(last.Pose, pose, MathF.Max(now / end, 0f));
    }

    /// <summary>Once per tick, after it: the knives in flight and those that stick now. The others are forgotten.</summary>
    public void Tick(IReadOnlyList<ThrownKnife> flying, IReadOnlyList<StuckKnife> stuck)
    {
        ArgumentNullException.ThrowIfNull(flying);
        ArgumentNullException.ThrowIfNull(stuck);
        _tick++;
        if (_last.Count == 0)
        {
            return;
        }

        _gone.Clear();
        _gone.AddRange(_last.Keys);
        for (var i = 0; i < flying.Count; i++)
        {
            _gone.Remove(flying[i].Id);
        }

        for (var i = 0; i < stuck.Count; i++)
        {
            if (stuck[i].TargetId is not null && _gone.Remove(stuck[i].Id) && _last[stuck[i].Id] is { StuckIn: null } last)
            {
                _last[stuck[i].Id] = last with { StuckIn = _tick };
            }
        }

        foreach (var id in _gone)
        {
            _last.Remove(id);
        }
    }

    // Both poses are the same knife at the same size: turned and moved.
    private static Matrix4x4 Between(Matrix4x4 from, Matrix4x4 to, float share)
    {
        if (!Matrix4x4.Decompose(from, out var size, out var turned, out var place) || !Matrix4x4.Decompose(to, out _, out var turnedTo, out var placeTo))
        {
            return to;
        }

        return Matrix4x4.CreateScale(size) *
            Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(turned, turnedTo, share)) *
            Matrix4x4.CreateTranslation(Vector3.Lerp(place, placeTo, share));
    }
}
