using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The ranged side of this world: the projectiles of the enemies, the thrown knives of the players and the shots of
/// their ranged weapons (pellets, spread, piercing). Moved out of GameWorld.cs unchanged (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>The projectiles in flight (gone ones are removed after each tick).</summary>
    public IReadOnlyList<Projectile> Projectiles => _projectiles;

    /// <summary>
    /// Fires a blood bolt (speed, damage, size and lifetime from this world's <see cref="Balance"/>) from
    /// <paramref name="origin"/> in <paramref name="direction"/>. It hits only players, never other enemies or dummies.
    /// </summary>
    public Projectile Fire(Vector3 origin, Vector3 direction)
    {
        var bolt = Balance.BloodBolt;
        return Fire(origin, direction, bolt.Speed, bolt.Damage, bolt.Radius, bolt.LifeTime, bolt.WorldRadius);
    }

    /// <summary>
    /// Fires a projectile from <paramref name="origin"/> in <paramref name="direction"/> - for enemies (and tests).
    /// It hits only players, never other enemies or dummies: within <paramref name="radius"/>, while stone stops it within
    /// <paramref name="worldRadius"/> (issue #1028).
    /// </summary>
    public Projectile Fire(
        Vector3 origin, Vector3 direction, float speed, int damage, float radius, float lifeSeconds, float worldRadius = 0f)
    {
        var projectile = new Projectile(_nextProjectileId++, origin, Vector3.Normalize(direction) * speed, damage, radius, lifeSeconds)
        {
            WorldRadius = worldRadius,
        };
        _projectiles.Add(projectile);
        _events.Add(new ProjectileFired(projectile.Id, origin));
        return projectile;
    }

    /// <summary>
    /// Moves every projectile one tick, in small steps so it cannot jump through a thin target: the first living
    /// player it touches takes its damage; a wall, the floor or the ceiling stops it; its lifetime runs out.
    /// </summary>
    private void MoveProjectiles()
    {
        const float SubStep = 0.05f;
        foreach (var projectile in _projectiles)
        {
            projectile.PreviousPosition = projectile.Position;
            var travel = projectile.Velocity * SimulationClock.SecondsPerTick;
            var direction = Vector3.Normalize(projectile.Velocity);
            var steps = Math.Max(1, (int)MathF.Ceiling(travel.Length() / SubStep));
            var lastFree = projectile.Position;

            for (var step = 1; step <= steps && !projectile.IsGone; step++)
            {
                var point = projectile.PreviousPosition + travel * ((float)step / steps);

                var victim = Players.FirstOrDefault(player => !player.IsDead && Touches(Level, lastFree, point, projectile.Radius, player.Body));
                if (victim is not null)
                {
                    victim.TakeDamage(projectile.Damage, _events);
                    _events.Add(new ProjectileHitPlayer(projectile.Id, victim.Id, point) { Kind = projectile.Kind });
                    projectile.Position = point;
                    projectile.IsGone = true;
                }
                else if (WideShot.IsInStone(Level, point, direction, projectile.WorldRadius))
                {
                    _events.Add(new ProjectileImpact(projectile.Id, lastFree));
                    projectile.Position = lastFree;
                    projectile.IsGone = true;
                }
                else
                {
                    projectile.Position = point;
                    lastFree = point;
                }
            }

            if (!projectile.IsGone && --projectile.TicksLeft <= 0)
            {
                projectile.IsGone = true;
            }
        }

        _projectiles.RemoveAll(projectile => projectile.IsGone);
    }

    /// <summary>The knives a player threw that are still in flight (issue #204).</summary>
    public IReadOnlyList<ThrownKnife> FlyingKnives => _knives.Flying;

    /// <summary>The knives that stick in walls and in targets, oldest first (issue #204).</summary>
    public IReadOnlyList<StuckKnife> StuckKnives => _knives.Stuck;

    /// <summary>
    /// A shot of a weapon that throws (<see cref="Balance.Thrown"/>) hits nothing yet: each of its knives starts to fly,
    /// from the eyes along the view like a bullet. They move from this tick on (<see cref="MoveKnives"/>).
    /// </summary>
    private void Throw(ShotFired shot, Player thrower, RangedBalance values, ThrownBalance flight)
    {
        var forward = Vector3.Normalize(shot.Direction);
        var kills = new AttackKills();   // one throw is one attack, however far apart its knives land (issue #1015)
        for (var knife = 0; knife < values.Pellets; knife++)
        {
            _knives.Throw(thrower, shot.Weapon, shot.Origin, Spread(forward, values.Spread), flight, values.Range, kills, Balance.ShotWidths.Of(shot.Weapon));
        }
    }

    /// <summary>Moves every knife in flight one tick, after the enemies moved: a knife meets them where they are now.</summary>
    private void MoveKnives() => _knives.Move(Level, Targets.ToList(), StrikeWithKnife, _events, StrikePropWithKnife);

    /// <summary>
    /// A knife in flight ended in <paramref name="stone"/>: if that is a prop that breaks, it takes the hit and the knife
    /// is spent in it (issue #1443). Returns false for anything else: there the knife glances off or sticks as ever - a prop
    /// that never breaks only reports the hit (issue #1535).
    /// </summary>
    private bool StrikePropWithKnife(ThrownKnife knife, RayHit stone)
    {
        if (PropStruckAt(stone.Point, knife.Direction) is { } piece)
        {
            StrikeProp(piece, stone.Point, knife.Direction, knife.Weapon, knife.Thrower);
            return true;
        }

        if (LastingPropAt(stone.Point, knife.Direction) is { } lasting)
        {
            StrikeProp(lasting, stone.Point, knife.Direction, knife.Weapon, knife.Thrower);
        }

        return false;
    }

    /// <summary>
    /// A knife in flight met <paramref name="target"/> in <paramref name="zone"/>: the damage of its weapon, for its
    /// thrower, and the weapon's effect as after any other shot. Returns whether the hit counted - if not, the knife
    /// flies on (the showroom's exhibits).
    /// </summary>
    private bool StrikeWithKnife(ThrownKnife knife, ITarget target, HitZone zone)
    {
        var hit = new Hit(Weapons.ForDamage(knife.Weapon), zone, Balance.Ranged(knife.Weapon).Damage);
        if (!Damage(target, hit, knife.Thrower, knife.Kills, out var dealt))
        {
            return false;
        }

        var point = knife.Position + (knife.Direction * (NearestShotBody(knife.Position, knife.Direction, target) ?? 0f));
        SayGuarded(target, knife.Thrower, knife.Weapon, point, knife.Direction);
        var struck = new StruckTargets();
        struck.Add(target, dealt);
        SetOffWeaponEffect(struck, knife.Weapon, knife.Thrower);
        ReportKillBonus(knife.Kills, knife.Thrower);
        return true;
    }

    /// <summary>
    /// Does a ball at <paramref name="centre"/> touch the upright cylinder <paramref name="body"/>? Not through stone: whoever
    /// stands behind a grille or round a corner is not reached by its rim (issue #1028). Seen from <paramref name="free"/>, where
    /// its middle was last outside the stone: one that goes into the floor at someone's feet still touches them.
    /// </summary>
    private static bool Touches(Level level, Vector3 free, Vector3 centre, float radius, CylinderBody body)
    {
        var flat = new Vector2(centre.X - body.Position.X, centre.Z - body.Position.Z).Length();
        return flat <= body.Radius + radius
            && centre.Y + radius >= body.Position.Y
            && centre.Y - radius <= body.Position.Y + body.Height
            && WideShot.IsOpenClose(level, free, WideShot.NearestPoint(body, centre));
    }

    /// <summary>
    /// A shot hits the first thing on its ray within the weapon's range: a target (damage) or a wall, floor or
    /// ceiling (an impact). A piercing weapon (the rifle, the stake crossbow) goes on through as many more targets as
    /// its <see cref="RangedBalance.Pierce"/> says, each of them once and with the full damage - walls and columns always
    /// stop it. Instant - no flying bullet ("hitscan") - unless the weapon throws: then its knives start to fly instead.
    /// </summary>
    private void FireShot(ShotFired shot, Player attacker)
    {
        var values = Balance.Ranged(shot.Weapon);
        if (Balance.Thrown(shot.Weapon) is { } flight)
        {
            Throw(shot, attacker, values, flight);
            return;
        }

        var forward = Vector3.Normalize(shot.Direction);

        // Every target the shot struck with the damage of each pellet that hit it (issue #887: the effect rolls per pellet).
        var struck = new StruckTargets();
        // Every prop the shot ended in, once however many pellets met it (issue #1443: a shot is one hit).
        var props = new List<(PropPiece Piece, Vector3 Spot, Vector3 Direction)>();
        var kills = new AttackKills();
        for (var pellet = 0; pellet < values.Pellets; pellet++)
        {
            FirePellet(shot.Origin, Spread(forward, values.Spread), values, shot.Weapon, attacker, struck, props, kills);
        }

        // The upper ones first: a crate the shot met is broken too, not sent falling by the one below it.
        foreach (var (piece, spot, direction) in props.DistinctBy(hit => hit.Piece.Id).OrderByDescending(hit => hit.Piece.Prop.Foot).ToList())
        {
            StrikeProp(piece, spot, direction, shot.Weapon, attacker);
        }

        SetOffWeaponEffect(struck, shot.Weapon, attacker);
        ReportKillBonus(kills, attacker);
    }

    /// <summary>
    /// A direction in the cone <paramref name="degrees"/> wide around <paramref name="forward"/>, evenly spread over
    /// the cone's cross-section. The roll comes from the seed (coop rule: the same seed gives the same spread).
    /// </summary>
    private Vector3 Spread(Vector3 forward, float degrees)
    {
        if (degrees <= 0f)
        {
            return forward;
        }

        var halfAngle = degrees / 2f * MathF.PI / 180f;
        var tilt = halfAngle * MathF.Sqrt((float)_shotRandom.NextDouble());
        var around = 2f * MathF.PI * (float)_shotRandom.NextDouble();

        // Two directions across the shot: sideways and (roughly) up.
        var helper = MathF.Abs(forward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        var side = Vector3.Normalize(Vector3.Cross(helper, forward));
        var up = Vector3.Cross(forward, side);
        var across = side * MathF.Cos(around) + up * MathF.Sin(around);
        return Vector3.Normalize(forward * MathF.Cos(tilt) + across * MathF.Sin(tilt));
    }

    /// <summary>How far along the ray it meets the nearest of the target's shot bodies, or null if it misses them all.</summary>
    private static float? NearestShotBody(Vector3 origin, Vector3 direction, ITarget target) =>
        target.ShotBodies
            .Select(body => Raycast.AgainstCylinder(origin, direction, body))
            .Min(); // Min of float? skips the nulls, and is null if all are null.

    /// <summary>
    /// One bullet (or pellet) along <paramref name="direction"/>: hits up to 1 + pierce targets before the first wall.
    /// Places left over go to targets it only just misses (<see cref="StrikeGrazed"/>).
    /// Every target it really struck goes into <paramref name="struck"/>, with the damage it dealt, a prop it ends in into
    /// <paramref name="props"/>.
    /// </summary>
    private void FirePellet(
        Vector3 origin, Vector3 direction, RangedBalance values, WeaponKind kind, Player attacker, StruckTargets struck,
        List<(PropPiece Piece, Vector3 Spot, Vector3 Direction)> props, AttackKills kills)
    {
        var weapon = Weapons.ForDamage(kind);
        var width = Balance.ShotWidths.Of(kind);
        var wall = WideShot.AgainstLevel(Level, origin, direction, values.Range, width.World);
        var reach = wall?.Distance ?? values.Range;

        // Every target on the ray before the wall, nearest first; the shot takes the first one and pierces on. Only a hit
        // that counts uses up a place (issue #793: a target that ignores the hit - the showroom's exhibits - does not
        // stop a stake that would pierce on).
        var places = 1 + values.Pierce;
        var counted = 0;
        var met = Targets.Where(candidate => candidate.IsHittable)
            .Select(candidate => (Target: candidate, Distance: NearestShotBody(origin, direction, candidate)))
            .Where(hit => hit.Distance is { } distance && distance <= reach)
            .OrderBy(hit => hit.Distance)
            .ToList();
        foreach (var (target, distance) in met)
        {
            if (target.Deflects)   // it stops the shot: no piercing, no mark in the wall (issue #1584)
            {
                Deflect(target, attacker.Id, kind, origin + (direction * distance!.Value), direction);
                counted = places;
                break;
            }

            var zone = target.ZoneAlong(origin + direction * distance!.Value, direction, reach - distance.Value);
            if (Damage(target, new Hit(weapon, zone, values.Damage), attacker, kills, out var dealt))
            {
                SayGuarded(target, attacker, kind, origin + (direction * distance.Value), direction);
                struck.Add(target, dealt);
                if (++counted == places)
                {
                    break;
                }
            }
        }

        if (counted < places && width.Enemies > 0f)
        {
            counted += StrikeGrazed(
                origin, direction, reach, width.Enemies, places - counted, met.Select(hit => hit.Target).ToHashSet(), values, kind, attacker, struck, kills);
        }

        // Not stopped by enough targets: the bullet ends in the wall.
        if (counted < places && wall is { } impact)
        {
            // Issue #1443: a prop that breaks answers for itself; the impact says so, so no mark is left hanging in the air.
            var piece = PropStruckAt(impact.Point, direction);
            if ((piece ?? LastingPropAt(impact.Point, direction)) is { } struckProp)
            {
                props.Add((struckProp, impact.Point, direction));
            }

            _events.Add(new BulletImpact(impact.Point, impact.Normal, kind) { Direction = direction, Flown = impact.Distance, PropId = piece?.Id });
        }
    }

    /// <summary>
    /// The targets a bullet passes within <paramref name="radius"/> metres without meeting them (issue #1028), nearest first
    /// and <paramref name="places"/> at most; returns how many it struck. Only after everything on its line (<paramref name="met"/>):
    /// an exact shot hits what it always did. Always a hit in the body, never in the head or a weak spot, and only where an
    /// exact shot could have hit: not what stands behind a wall or column. One that deflects is not touched.
    /// </summary>
    private int StrikeGrazed(
        Vector3 origin, Vector3 direction, float reach, float radius, int places, HashSet<ITarget> met, RangedBalance values, WeaponKind kind,
        Player attacker, StruckTargets struck, AttackKills kills)
    {
        var weapon = Weapons.ForDamage(kind);
        var counted = 0;
        foreach (var (target, graze) in Targets.Where(candidate => candidate.IsHittable && !candidate.Deflects && !met.Contains(candidate))
            .Select(candidate => (Target: candidate, Graze: ThrownKnives.Passing(Level, candidate, origin, origin, direction, reach, radius)))
            .Where(hit => hit.Graze is { Distance: > 0f })   // at 0 it is beside or behind the eyes
            .OrderBy(hit => hit.Graze!.Value.Distance)
            .ToList())
        {
            if (!Damage(target, new Hit(weapon, HitZone.Body, values.Damage), attacker, kills, out var dealt))
            {
                continue;
            }

            SayGuarded(target, attacker, kind, graze!.Value.Point, direction);
            struck.Add(target, dealt);
            if (++counted == places)
            {
                break;
            }
        }

        return counted;
    }
}
