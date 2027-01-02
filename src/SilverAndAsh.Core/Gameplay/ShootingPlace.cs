using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where the crossbow skeleton goes when it sees a player but something would stop its bolt (issue #334): the nearest place
/// from which the bolt gets to him. It never leads it so near to a player that it would have to run away again.
/// </summary>
/// <param name="Point">The place, on the floor.</param>
/// <param name="IsStraight">True if it can go straight there; else it follows the search for ways.</param>
internal readonly record struct ShootingPlace(Vector3 Point, bool IsStraight)
{
    /// <summary>The bolt gets through from this much beside the place too (metres): it need not stop exactly there.</summary>
    public const float Spare = 0.2f;

    /// <summary>It stays this much farther away from every player than where it would run away, in metres.</summary>
    public const float Distance = 0.3f;

    // A few steps to the side come first: so far (metres), and turned so far from the look at the player (degrees).
    private static readonly float[] Steps = [0.4f, 0.8f, 1.2f, 1.8f, 2.4f, 3.2f];
    private static readonly float[] Turns = [90f, -90f, 115f, -115f, 65f, -65f, 140f, -140f, 40f, -40f, 165f, -165f, 15f, -15f];

    // Then the middles of the cells around: so many cells far, and so many of them it looks for a way to.
    private const int Cells = 6;
    private const int MostWays = 8;
    private const float SampleStep = 0.1f;

    /// <summary>What a search has to go by.</summary>
    /// <param name="Level">The level it stands and shoots in.</param>
    /// <param name="Ways">The level its ways are searched in (a chest is wall there).</param>
    /// <param name="Players">Every player: it keeps away from the living ones.</param>
    /// <param name="Target">The one it wants to shoot at.</param>
    /// <param name="Bodies">The bodies it cannot walk through.</param>
    /// <param name="Values">Its balancing: how near is too near, how far too far, how thick the bolt is.</param>
    internal sealed record Search(
        Level Level, Level Ways, IReadOnlyList<Player> Players, Player Target, IReadOnlyList<CylinderBody> Bodies, CrossbowSkeletonBalance Values)
    {
        /// <summary>So far from the target the place may be, in metres: from farther away it would walk up to him.</summary>
        public float Range { get; init; } = Values.ApproachRange;
    }

    /// <summary>The place to go to from <paramref name="position"/>, or null if there is none.</summary>
    public static ShootingPlace? Find(Search search, Vector3 position)
    {
        ArgumentNullException.ThrowIfNull(search);
        return Beside(search, position) ?? Around(search, position);
    }

    /// <summary>True if the target is seen and hit from <paramref name="point"/>, also from <paramref name="spare"/> metres beside it.</summary>
    public static bool IsGood(Level level, Vector3 point, Player target, float boltRadius, float spare = 0f) =>
        LineOfSight.IsClear(level, point + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f), target.EyePosition)
        && CrossbowBoltLine.IsFree(level, point, target, boltRadius, spare);

    private static ShootingPlace? Beside(Search search, Vector3 position)
    {
        var look = Vector3.Normalize((search.Target.Position - position) with { Y = 0f });
        foreach (var step in Steps)
        {
            foreach (var degrees in Turns)
            {
                var point = position + (Vector3.Transform(look, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f)) * step);
                if (KeepsAway(search, position, position, point) && PassesTheBodies(search, position, point) && IsWalkable(search, position, point) && IsFit(search, point))
                {
                    return new ShootingPlace(point with { Y = search.Level.CellAt(point).FloorHeight }, true);
                }
            }
        }

        return null;
    }

    private static ShootingPlace? Around(Search search, Vector3 position)
    {
        var start = Level.ToGrid(position.X, position.Z);
        var near = from dx in Enumerable.Range(-Cells, (2 * Cells) + 1)
                   from dz in Enumerable.Range(-Cells, (2 * Cells) + 1)
                   let cell = (X: start.X + dx, Z: start.Z + dz)
                   where !search.Ways[cell.X, cell.Z].IsSolid
                   orderby (dx * dx) + (dz * dz)
                   select search.Level.CellCenter(cell.X, cell.Z);
        foreach (var point in near.Where(point => IsFit(search, point)).Take(MostWays))
        {
            if (HasWay(search, position, point))
            {
                return new ShootingPlace(point, false);
            }
        }

        return null;
    }

    private static bool IsFit(Search search, Vector3 point) =>
        EnemySteering.FlatDistance(point, search.Target.Position) <= search.Range
        && !CharacterCollision.Overlaps(search.Level, point, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height)
        && !search.Bodies.Any(body => EnemySteering.FlatDistance(point, body.Position) < body.Radius + BodySizes.CrossbowSkeleton.Radius)
        && IsGood(search.Level, point, search.Target, search.Values.BoltRadius, Spare);

    private static bool HasWay(Search search, Vector3 position, Vector3 point)
    {
        var path = Pathfinder.FindPath(
            search.Ways, Level.ToGrid(position.X, position.Z), Level.ToGrid(point.X, point.Z), BodySizes.Player.StepHeight);
        if (path is null)
        {
            return false;
        }

        var from = position;
        foreach (var next in Pathfinder.Smooth(search.Ways, path, BodySizes.CrossbowSkeleton.Radius, BodySizes.Player.StepHeight))
        {
            if (!KeepsAway(search, position, from, next) || !PassesTheBodies(search, from, next))
            {
                return false;
            }

            from = next;
        }

        return true;
    }

    // Nowhere on the way a living player is as near as where it runs away - or, if one already is nearly that near, nearer than he is now.
    private static bool KeepsAway(Search search, Vector3 position, Vector3 from, Vector3 to) =>
        search.Players.Where(player => !player.IsDead).All(player =>
            EscapeRoute.DistanceToWay(player.Position, from, to)
                >= MathF.Min(search.Values.EvadeRange + Distance, EnemySteering.FlatDistance(position, player.Position) - 0.01f));

    // Past every enemy that stands there: it would slide past a single one, but two side by side hold it up.
    private static bool PassesTheBodies(Search search, Vector3 from, Vector3 to) =>
        !search.Bodies.Any(body => EscapeRoute.Blocks(body, from, to, BodySizes.CrossbowSkeleton.Radius));

    // The straight way for its round body: past walls and solids, over no chest, up and down no more than a step.
    private static bool IsWalkable(Search search, Vector3 from, Vector3 to)
    {
        var floor = search.Level.CellAt(from).FloorHeight;
        var samples = (int)MathF.Ceiling(EnemySteering.FlatDistance(from, to) / SampleStep);
        for (var i = 1; i <= samples; i++)
        {
            var point = Vector3.Lerp(from, to, (float)i / samples);
            var next = search.Level.CellAt(point).FloorHeight;
            if (MathF.Abs(next - floor) > BodySizes.Player.StepHeight || search.Ways.CellAt(point).IsSolid
                || CharacterCollision.Overlaps(search.Level, point with { Y = next }, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height))
            {
                return false;
            }

            floor = next;
        }

        return true;
    }
}
