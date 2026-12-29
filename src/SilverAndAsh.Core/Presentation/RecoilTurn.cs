namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The shown yaw of one enemy that a hit turns to the attacker (issue #1022): it holds the old facing for a moment, wheels round,
/// then lets go back to what the world says. Angles in radians.
/// </summary>
internal sealed class RecoilTurn(HitRecoilProfile profile)
{
    private float _from;
    private float _to;
    private float _passed = -1f;
    private float _ticks;
    private float? _back;
    private float _shown;
    private float _left;

    /// <summary>0..1..0 while it wheels round (the little hop).</summary>
    public float Hop { get; private set; }

    public bool Turning => _passed >= 0f;

    /// <summary>Turns from <paramref name="from"/> to <paramref name="to"/>, unless the two are close.</summary>
    public void Start(float from, float to)
    {
        var delta = MathF.Abs(Wrap(to - from));
        if (delta < profile.TurnFromDegrees * MathF.PI / 180f)
        {
            return;
        }

        (_from, _to, _passed, _back, _shown, _left) = (from, to, 0f, null, from, 0f);
        _ticks = profile.TurnTicks + (delta / MathF.PI * profile.TurnTicksPerHalfTurn);
    }

    public void Cancel() => (_passed, Hop) = (-1f, 0f);

    /// <summary>
    /// Gives a wheel up: from where it is now back to the world's facing, over the ticks of a turn back (nothing changes once it is
    /// already on its way back). The hop it was in stays, for the caller to fade out.
    /// </summary>
    public void LetGo()
    {
        var done = profile.TurnStartTicks + _ticks;
        if (_passed >= 0f && _passed < done)
        {
            (_to, _passed, _back, _left) = (_shown, done, null, Hop);
        }
    }

    /// <summary>The yaw to show <paramref name="ticks"/> later, the world's own being <paramref name="world"/>.</summary>
    public float Show(float world, float ticks)
    {
        Hop = 0f;
        if (_passed < 0f)
        {
            return world;
        }

        _passed += ticks;
        var done = profile.TurnStartTicks + _ticks;
        if (_passed < done)
        {
            var way = HitRecoilProfile.Smooth((_passed - profile.TurnStartTicks) / _ticks);
            Hop = MathF.Sin(MathF.PI * way);
            return _shown = _from + (Wrap(_to - _from) * way);
        }

        var release = HitRecoilProfile.Smooth((_passed - done) / profile.TurnBackTicks);
        if (release >= 1f)
        {
            _passed = -1f;
            return world;
        }

        // The way back is followed from frame to frame: at about half a turn it does not flip its side.
        _back = _back is { } back ? back + Wrap(world - _to - back) : Wrap(world - _to);
        Hop = _left;
        return _shown = _to + (_back.Value * release);
    }

    /// <summary>The same angle between -pi and pi.</summary>
    public static float Wrap(float radians) => MathF.IEEERemainder(radians, MathF.Tau);
}
