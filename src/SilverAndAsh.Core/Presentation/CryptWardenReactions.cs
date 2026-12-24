using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hit reactions of the crypt wardens of a run (issue #1398), one per warden: started by a weapon hit, then fading
/// with the time of each frame. A warden the picture holds on a melee hit (issue #1019) gets none of that time.
/// </summary>
public sealed class CryptWardenReactions
{
    private readonly Dictionary<int, HitReaction> _reactions = [];
    private HitStop? _hold;

    /// <summary>Reads one event of the tick. Only a weapon hit counts, not burning (issue #771).</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is CryptWardenHit { Kind: DamageKind.Strike } hit)
        {
            _reactions[hit.WardenId] = HitReaction.Struck(hit.Critical);
        }
    }

    /// <summary>Lets the time of the last frame pass; call once per frame, after <see cref="HitStop.Step"/>.</summary>
    public void Update(HitStop hold)
    {
        ArgumentNullException.ThrowIfNull(hold);
        _hold = hold;
        foreach (var (id, reaction) in _reactions.ToList())
        {
            _reactions[id] = reaction.After(hold.SecondsFor(id));
        }
    }

    /// <summary>True while warden <paramref name="wardenId"/> is dead but the blow that killed it has not arrived in the picture (<see cref="HitStop.Stand"/>).</summary>
    public bool StillStands(int wardenId) => _hold?.Stands(wardenId) == true;

    /// <summary>True while the eye of <paramref name="warden"/> is red: it draws back for its blow - also dead, as long as it <see cref="StillStands"/>.</summary>
    public bool HasRedEye(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return warden.IsAnnouncingBlow || (warden.State == CryptWardenState.WindingUp && StillStands(warden.Id));
    }

    /// <summary>The reaction of the warden <paramref name="wardenId"/> now; none (all 0) if it was never hit.</summary>
    public HitReaction Of(int wardenId) => _reactions.GetValueOrDefault(wardenId);
}
