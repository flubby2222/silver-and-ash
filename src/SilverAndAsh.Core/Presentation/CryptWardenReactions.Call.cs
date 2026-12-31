using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The call of the ghouls in the picture (issue #1567): which tick of its film a warden stands at, and how it gives way when
/// the call breaks off. The picture alone - when the ghouls rise and what breaks the call off is Core's.
/// </summary>
public sealed partial class CryptWardenReactions
{
    /// <inheritdoc cref="WardenBearing.CallBreakTicks"/>
    public const float CallBreakTicks = WardenBearing.CallBreakTicks;

    /// <summary>
    /// What <paramref name="warden"/> is drawn with in this frame. Call once per frame for every warden that is out, drawn or
    /// not, after <see cref="Update"/>. A dead warden keeps what he showed when he died.
    /// </summary>
    public WardenFilm FilmOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return BearingOf(warden.Id).FilmOf(warden);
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
        foreach (var (id, bearing) in _bearings)
        {
            if (!_sinceDeath.ContainsKey(id))
            {
                bearing.Pass(hold.SecondsFor(id));
            }
        }
    }
}
