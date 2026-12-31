using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the picture remembers of the crypt wardens of a run: the hit reactions (issue #1398), one per warden, started by a
/// weapon hit and then fading with the time of each frame; and how long each dead warden has been dying (issue #1546),
/// with the loot that fell from his belt. A warden the picture holds on a melee hit (issue #1019) gets none of that time.
/// </summary>
public sealed partial class CryptWardenReactions
{
    private readonly Dictionary<int, HitReaction> _reactions = [];
    private readonly Dictionary<int, float> _sinceDeath = [];
    private readonly Dictionary<int, Vector3> _ways = [];
    private readonly Dictionary<int, (int Warden, Vector3 Belt)> _fallingLoot = [];
    private readonly Dictionary<int, (int Warden, Vector3 Belt)> _fallingPickups = [];
    private HitStop? _hold;

    /// <summary>Reads one event of the tick. Only a weapon hit makes a reaction, not burning (issue #771).</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case CryptWardenHit { Kind: DamageKind.Strike } hit:
                _reactions[hit.WardenId] = HitReaction.Struck(hit.Critical);
                BearingOf(hit.WardenId).Jerked();   // a new jerk, until the pose takes the blow
                break;
            case CryptWardenDied dead:
                _sinceDeath[dead.WardenId] = 0f;
                break;
            case CryptWardenLootFell fell:
                Remember(fell);
                break;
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

        foreach (var (id, ticks) in _sinceDeath.ToList())
        {
            _sinceDeath[id] = ticks + (hold.SecondsFor(id) / SimulationClock.SecondsPerTick);
        }

        PassCalls(hold);
        PassWounds(hold);
    }

    /// <summary>
    /// The ticks of the picture since warden <paramref name="wardenId"/> died; null while he has not - also while he
    /// <see cref="StillStands"/>, so that he is never drawn standing and falling at once.
    /// </summary>
    public float? SinceDeath(int wardenId) => !StillStands(wardenId) && _sinceDeath.TryGetValue(wardenId, out var ticks) ? ticks : null;

    /// <summary>
    /// The light (0..1) the circle of <paramref name="warden"/>'s announced ring has now: all of it while it announces -
    /// also dead, as long as it <see cref="StillStands"/> -, flickering out after its death; 0: no circle.
    /// </summary>
    public float RingLight(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        if (warden.IsAnnouncingRing)
        {
            return 1f;
        }

        // Still winding up without announcing: it died in its announcement.
        if (warden.State != CryptWardenState.WindingUpRing)
        {
            return 0f;
        }

        if (StillStands(warden.Id))
        {
            return 1f;
        }

        return SinceDeath(warden.Id) is { } ticks ? CryptWardenDeathLook.RingLight(ticks) : 0f;
    }

    /// <summary>The way out of the stone of the dead warden <paramref name="wardenId"/>: <paramref name="work"/> is asked once.</summary>
    public Vector3 WayOf(int wardenId, Func<Vector3> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (!_ways.TryGetValue(wardenId, out var way))
        {
            _ways[wardenId] = way = work();
        }

        return way;
    }

    /// <summary>Where the loot <paramref name="lootId"/> is drawn, which lies at <paramref name="at"/>: on its way down from a warden's belt.</summary>
    public Vector3 LootAt(int lootId, Vector3 at) => Falling(_fallingLoot, lootId, at);

    /// <summary>The same for the pickup <paramref name="pickupId"/>.</summary>
    public Vector3 PickupAt(int pickupId, Vector3 at) => Falling(_fallingPickups, pickupId, at);

    private void Remember(CryptWardenLootFell fell)
    {
        var belt = CryptWardenLootPlacement.ToWorld(CryptWardenDeathLook.Belt, fell.Position, fell.Facing);
        foreach (var id in fell.LootIds)
        {
            _fallingLoot[id] = (fell.WardenId, belt);
        }

        foreach (var id in fell.PickupIds)
        {
            _fallingPickups[id] = (fell.WardenId, belt);
        }
    }

    private Vector3 Falling(Dictionary<int, (int Warden, Vector3 Belt)> falling, int id, Vector3 at) =>
        falling.TryGetValue(id, out var fall) && SinceDeath(fall.Warden) is { } ticks
            ? CryptWardenDeathLook.Fall(ticks, fall.Belt, at)
            : at;

    /// <summary>True while warden <paramref name="wardenId"/> is dead but the blow that killed it has not arrived in the picture (<see cref="HitStop.Stand"/>).</summary>
    public bool StillStands(int wardenId) => _hold?.Stands(wardenId) == true;

    /// <summary>The size of the star in the eye of <paramref name="warden"/> (<see cref="CounterStar"/>), 0 for none - also dead, as long as it <see cref="StillStands"/>.</summary>
    public float StarOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return CounterStar.Size(warden.CounterWindow, warden.IsDead, StillStands(warden.Id));
    }

    /// <summary>The reaction of the warden <paramref name="wardenId"/> now; none (all 0) if it was never hit.</summary>
    public HitReaction Of(int wardenId) => _reactions.GetValueOrDefault(wardenId);
}
