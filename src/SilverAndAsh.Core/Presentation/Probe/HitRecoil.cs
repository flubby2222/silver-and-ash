using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>PROBE (issue #1022, not for main): which hit reaction the picture shows.</summary>
public enum RecoilVariant
{
    /// <summary>Today: the flinch of <see cref="HitReaction"/> (the bat only flashes).</summary>
    Today,

    /// <summary>Ghoul ducks under the blow / bat's wings flip like an umbrella.</summary>
    A,

    /// <summary>Ghoul's head whips back / bat half rolls with one wing folded.</summary>
    B,
}

/// <summary>
/// PROBE (issue #1022, not for main): the clock of one enemy's hit reaction. Ticks at 60 per second. Two channels: the
/// body (restarts only after <see cref="RestartAfter"/> ticks) and a short kick (restarts with every hit, alternating
/// side), so quick follow-up hits stay visible without holding the figure still.
/// </summary>
public sealed class HitRecoil
{
    public const float RestartAfter = 6f;
    public const float KickTicks = 7f;
    public const float FollowUpStrength = 0.75f;

    // Where the body channel ends, per variant.
    private const float EndA = 16f;
    private const float EndB = 15f;

    private float _body = -1f;
    private float _kick = -1f;
    private float _lead;
    private float _strength = 1f;

    /// <summary>How many hits have restarted the kick; its sign alternates.</summary>
    public int Hits { get; private set; }

    /// <summary>World direction away from the attacker, flat and normalised.</summary>
    public Vector3 Away { get; private set; }

    public float Side => (Hits & 1) == 0 ? -1f : 1f;

    public bool Active(RecoilVariant variant) => (_body >= 0f && _body < (variant == RecoilVariant.B ? EndB : EndA)) || (_kick >= 0f && _kick < KickTicks);

    /// <summary>A hit: <paramref name="leadTicks"/> is how long until the swing reaches the target (melee); the pose holds till then.</summary>
    public void Hit(Vector3 away, float leadTicks, RecoilVariant variant)
    {
        Hits++;
        Away = away;
        var running = _body >= 0f && _body < (variant == RecoilVariant.B ? EndB : EndA);
        // The kick only for follow-ups: a first hit is the pose alone.
        _kick = running ? 0f : -1f;
        if (!running || _body >= RestartAfter)
        {
            _strength = running ? FollowUpStrength : 1f;
            _body = 0f;
            _lead = leadTicks;
        }
    }

    public void Step(float ticks)
    {
        if (_kick >= 0f)
        {
            _kick += ticks;
        }

        if (_body < 0f)
        {
            return;
        }

        var wait = MathF.Min(_lead, ticks);
        _lead -= wait;
        _body += ticks - wait;
    }

    public void Cancel() => (_body, _kick, _lead) = (-1f, -1f, 0f);

    /// <summary>The body envelope, 1 in the tick of the hit; dips a little below 0 on the way back (rebound).</summary>
    public float Body(RecoilVariant variant) => _body < 0f ? 0f : _strength * Envelope(variant, _body);

    /// <summary>The head's envelope: variant B lets it follow three ticks later.</summary>
    public float Head(RecoilVariant variant) => _body < 0f ? 0f : _strength * Envelope(variant, variant == RecoilVariant.B ? MathF.Max(0f, _body - 3f) : _body);

    /// <summary>The kick of the last hit, 1 falling to 0.</summary>
    public float Kick => _kick < 0f || _kick >= KickTicks ? 0f : Square(1f - (_kick / KickTicks));

    public static float Envelope(RecoilVariant variant, float t)
    {
        if (t < 0f)
        {
            return 0f;
        }

        if (variant == RecoilVariant.B)
        {
            var value = t <= 2f ? 1f : t < 9f ? Square(1f - ((t - 2f) / 7f)) : 0f;
            return t is > 8f and < 12f ? value - (0.22f * MathF.Sin(MathF.PI * (t - 8f) / 4f)) : value;
        }

        var held = t <= 3f ? 1f : t < 14f ? 1f - Smooth((t - 3f) / 11f) : 0f;
        return t is > 10f and < 16f ? held - (0.12f * MathF.Sin(MathF.PI * (t - 10f) / 6f)) : held;
    }

    public static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    private static float Square(float x) => x * x;
}

/// <summary>
/// PROBE (issue #1022, not for main): the shown yaw of one enemy. After a hit it holds the old facing for
/// <see cref="Start"/> ticks, wheels round to the attacker, then lets go back to what the world says.
/// </summary>
public sealed class RecoilTurn
{
    public const float StartTick = 3f;
    public const float ReleaseTicks = 8f;

    private float _from;
    private float _to;
    private float _t = -1f;
    private float _ticks;

    public float Shown { get; private set; }

    public bool Seen { get; private set; }

    /// <summary>0..1..0 while it wheels round (the little hop).</summary>
    public float Hop { get; private set; }

    public bool Turning => _t >= 0f;

    public void Start(float from, float to)
    {
        var delta = Math.Abs(Wrap(to - from));
        if (delta < 30f * MathF.PI / 180f)
        {
            return;
        }

        (_from, _to, _t) = (from, to, 0f);
        _ticks = 6f + (delta / MathF.PI * 6f);
    }

    public void Cancel() => _t = -1f;

    public float Show(float world, float ticks)
    {
        Hop = 0f;
        if (_t < 0f)
        {
            Shown = world;
        }
        else
        {
            _t += ticks;
            var u = HitRecoil.Smooth((_t - StartTick) / _ticks);
            var done = StartTick + _ticks;
            if (_t <= done)
            {
                Shown = _from + (Wrap(_to - _from) * u);
                Hop = MathF.Sin(MathF.PI * u);
            }
            else
            {
                var release = HitRecoil.Smooth((_t - done) / ReleaseTicks);
                Shown = _to + (Wrap(world - _to) * release);
                if (release >= 1f)
                {
                    _t = -1f;
                }
            }
        }

        Seen = true;
        return Shown;
    }

    public static float Wrap(float radians) => MathF.IEEERemainder(radians, MathF.Tau);
}
