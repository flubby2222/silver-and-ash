using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The call of the ghouls in the picture (issue #1567): which tick of its film a warden stands at, and how it gives way when
/// the call breaks off. The picture alone - when the ghouls rise and what breaks the call off is Core's.
/// </summary>
public sealed partial class CryptWardenReactions
{
    /// <summary>A broken-off call gives way within so many ticks: the arms sink into what he does next.</summary>
    public const float CallBreakTicks = 22f;

    // A warden whose call shows: the tick of its film, and how long it has been broken off (below 0: it runs).
    private readonly record struct Calling(float Tick, float Broken);

    private readonly Dictionary<int, Calling> _calls = [];

    /// <summary>
    /// What <paramref name="warden"/> is drawn with in this frame. Call once per frame for every warden that is out, drawn or
    /// not, after <see cref="Update"/>. A dead warden keeps what he showed when he died.
    /// </summary>
    public WardenFilm FilmOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        var id = warden.Id;
        var swing = CryptWardenSwing.TickOf(warden);
        var known = _calls.TryGetValue(id, out var call);
        if (warden.State == CryptWardenState.WindingUpSummon)
        {
            call = new Calling(CryptWardenSwing.CallTicks * warden.SummonProgress, -1f);
        }
        else if (!known)
        {
            return new WardenFilm(swing);
        }
        else if (call.Broken < 0f && warden.State == CryptWardenState.Recovering)
        {
            // He called: the recovery after it is the call's own.
            call = call with { Tick = CryptWardenSwing.CallTicks + (CryptWardenSwing.RecoverTicks * warden.RecoverProgress) };
        }
        else if (call.Broken < 0f)
        {
            // Out of the call's film before its end: it broke off (a stun, a counter, no one left to go after). Done with it,
            // it is over.
            if (call.Tick >= CryptWardenSwing.CallEndTick - 3f)
            {
                _calls.Remove(id);
                return new WardenFilm(swing);
            }

            call = call with { Broken = 0f };
        }

        if (call.Broken >= CallBreakTicks)
        {
            _calls.Remove(id);
            return new WardenFilm(swing);
        }

        _calls[id] = call;
        var share = call.Broken <= 0f ? 0f : call.Broken / CallBreakTicks;
        return new WardenFilm(swing, call.Tick, 1f - HitRecoilProfile.Smooth(share));
    }

    /// <summary>
    /// True while the circle of <paramref name="warden"/>'s announced call is drawn: while it announces - also dead, as long
    /// as it <see cref="StillStands"/>, so that circle, pose and sound end together with the blow that is seen to kill it.
    /// </summary>
    public bool ShowsCallCircle(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return warden.IsAnnouncingSummon || (warden.State == CryptWardenState.WindingUpSummon && StillStands(warden.Id));
    }

    // The broken calls give way with the time of each frame; what a dead warden showed stays.
    private void PassCalls(HitStop hold)
    {
        foreach (var (id, call) in _calls.ToList())
        {
            if (call.Broken >= 0f && !_sinceDeath.ContainsKey(id))
            {
                _calls[id] = call with { Broken = call.Broken + (hold.SecondsFor(id) / SimulationClock.SecondsPerTick) };
            }
        }
    }
}
