using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The bodies an enemy on the floor cannot walk through (issue #482: one list for every kind): the players, every other
/// target that can be hit (living enemies that are out, standing dummies), the standing chests and the well.
/// <para>
/// Every walker asks for them in every tick, so they come in one list that is written anew each time (issue #1733): it
/// belongs to its world and holds only until the next one asks. Nobody may keep it - whoever needs the bodies longer copies
/// them (<c>TickBuffersTests</c>).
/// </para>
/// </summary>
internal sealed class EnemyObstacles(
    IReadOnlyList<Player> players, IReadOnlyList<IReadOnlyList<ITarget>> targets, IReadOnlyList<Chest> chests, WellOfSirius? well)
{
    private readonly List<CylinderBody> _bodies = [];

    /// <summary>A chest is in the way once it stands or rises, not while it still waits under the floor (decision record 0008).</summary>
    public static bool Blocks(Chest chest) => chest.RiseFraction > 0f;

    /// <summary>All of them but <paramref name="self"/>. The list is overwritten by the next call.</summary>
    public IReadOnlyList<CylinderBody> For(ITarget self)
    {
        _bodies.Clear();

        // By index: foreach over the interface would make a new enumerator each time.
        for (var i = 0; i < players.Count; i++)
        {
            _bodies.Add(players[i].Body);
        }

        for (var kind = 0; kind < targets.Count; kind++)
        {
            AddOthers(targets[kind], self);
        }

        for (var i = 0; i < chests.Count; i++)
        {
            if (Blocks(chests[i]))
            {
                _bodies.Add(chests[i].RoundBody);
            }
        }

        if (well is not null)
        {
            _bodies.Add(well.Body);
        }

        return _bodies;
    }

    private void AddOthers(IReadOnlyList<ITarget> kind, ITarget self)
    {
        for (var i = 0; i < kind.Count; i++)
        {
            var target = kind[i];
            if (target.IsHittable && !ReferenceEquals(target, self))
            {
                _bodies.Add(target.Body);
            }
        }
    }
}
