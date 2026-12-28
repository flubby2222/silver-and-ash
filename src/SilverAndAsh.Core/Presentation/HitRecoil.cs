namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The clock of one enemy's hit reaction (issue #1022). Two channels: the body (thrown anew only after
/// <see cref="HitRecoilProfile.RestartAfterTicks"/>) and a short kick with every further hit, so quick hits stay visible without
/// holding the figure still.
/// </summary>
internal sealed class HitRecoil(HitRecoilProfile profile)
{
    private float _body = -1f;
    private float _kick = -1f;
    private float _lead;
    private float _strength = 1f;

    /// <summary>How many hits have counted; the kick's side alternates with it.</summary>
    public int Hits { get; private set; }

    /// <summary>+1 or -1: the side of the last kick.</summary>
    public float Side => (Hits & 1) == 0 ? -1f : 1f;

    /// <summary>True while the pose or the kick is not back at rest.</summary>
    public bool Active => BodyRuns || (_kick >= 0f && _kick < profile.KickTicks);

    /// <summary>How far the pose of the body is (<see cref="HitRecoilProfile.Envelope"/>), 0 at rest.</summary>
    public float Body => _body < 0f ? 0f : _strength * profile.Envelope(_body);

    /// <summary>The same for the head, which follows <see cref="HitRecoilProfile.HeadLagTicks"/> later.</summary>
    public float Head => _body < 0f ? 0f : _strength * profile.Envelope(MathF.Max(0f, _body - profile.HeadLagTicks));

    /// <summary>The kick of the last further hit, 1 falling to 0.</summary>
    public float Kick => _kick < 0f || _kick >= profile.KickTicks ? 0f : (1f - (_kick / profile.KickTicks)) * (1f - (_kick / profile.KickTicks));

    private bool BodyRuns => _body >= 0f && _body < profile.EndTicks;

    /// <summary>
    /// A hit counts: the pose is there at once. <paramref name="leadTicks"/> is how long until the swing of a melee weapon reaches
    /// the target - the pose holds until then and comes back from there.
    /// </summary>
    public void Hit(float leadTicks)
    {
        Hits++;
        var running = BodyRuns;
        // The kick only for further hits: a first hit is the pose alone.
        _kick = running ? 0f : -1f;
        if (!running || _body >= profile.RestartAfterTicks)
        {
            _strength = running ? profile.FollowUpStrength : 1f;
            _body = 0f;
            _lead = MathF.Max(0f, leadTicks);
        }
    }

    public void Step(float ticks)
    {
        if (_kick >= 0f)
        {
            _kick += ticks;
        }

        if (_body >= 0f)
        {
            var wait = MathF.Min(_lead, ticks);
            _lead -= wait;
            _body += ticks - wait;
        }
    }

    public void Cancel() => (_body, _kick, _lead) = (-1f, -1f, 0f);
}
