namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Every target one swing or one shot struck, once each and in the order it was first struck, with the damage of every
/// single hit on it (issue #887: a weapon's effect rolls once per hit - per pellet of a blunderbuss shot - not once per
/// target; issue #510: what Leech takes its share of is the damage of that one hit).
/// </summary>
internal sealed class StruckTargets
{
    private static readonly IReadOnlyList<int> NoHits = [];

    private readonly List<ITarget> _targets = [];
    private readonly Dictionary<ITarget, List<int>> _hits = new(ReferenceEqualityComparer.Instance);

    /// <summary>The targets, in the order they were first struck.</summary>
    public IReadOnlyList<ITarget> Targets => _targets;

    /// <summary>One hit of this swing or shot did <paramref name="damage"/> to <paramref name="target"/>.</summary>
    public void Add(ITarget target, int damage)
    {
        if (!_hits.TryGetValue(target, out var hits))
        {
            _targets.Add(target);
            hits = [];
            _hits[target] = hits;
        }

        hits.Add(damage);
    }

    /// <summary>The damage of every hit on <paramref name="target"/>, in order (empty if it was not struck).</summary>
    public IReadOnlyList<int> HitsOn(ITarget target) => _hits.TryGetValue(target, out var hits) ? hits : NoHits;
}
