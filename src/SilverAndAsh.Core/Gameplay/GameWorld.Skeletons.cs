namespace SilverAndAsh.Core.Gameplay;

/// <summary>The crossbow skeletons of the world (issue #334): their tick, their bolts and what they leave behind.</summary>
public sealed partial class GameWorld
{
    private readonly List<CrossbowSkeleton> _skeletons;

    /// <summary>All crossbow skeletons, also dead ones.</summary>
    public IReadOnlyList<CrossbowSkeleton> CrossbowSkeletons => _skeletons;

    /// <summary>
    /// Every crossbow skeleton that is awake and out acts (not in the showroom); all of them tick. Every shot of this tick
    /// becomes a bolt, which flies its first piece in this same tick (<see cref="MoveMissiles"/> comes after this).
    /// </summary>
    private void TickCrossbowSkeletons()
    {
        var from = _events.Count;
        foreach (var skeleton in _skeletons)
        {
            if (!_asleep.Contains(skeleton.Id) && ((IEnemy)skeleton).IsOut && !IsShowroom)
            {
                skeleton.Act(_enemyLevel, Players, ObstaclesFor(skeleton), _events, EnemyPaths());
            }

            skeleton.Tick(_events);
        }

        var bolt = Balance.CrossbowSkeleton;
        foreach (var shot in _events.Skip(from).OfType<CrossbowSkeletonShot>().ToList())
        {
            Fire(shot.Origin, shot.Direction, bolt.BoltSpeed, bolt.BoltDamage, bolt.BoltRadius, bolt.BoltLifeTime, bolt.BoltWorldRadius).Kind = ProjectileKind.CrossbowBolt;
        }
    }

    // Consumables and, as from the other elites, sometimes a key - no silver (issue #334).
    private void DropFromTheSkeletons()
    {
        foreach (var skeleton in _skeletons.Where(skeleton => skeleton.IsDead && _dropsRolled.Add(skeleton.Id)))
        {
            MaybeDrop(Balance.Drops.CrossbowSkeletonChance, skeleton.Position);
            MaybeDropKey(Balance.Keys.CrossbowSkeletonChance, skeleton.Position);
        }
    }
}
