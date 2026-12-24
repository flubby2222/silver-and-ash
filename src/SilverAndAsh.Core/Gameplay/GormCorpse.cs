using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Gorm's dead body (issues #833, #1530): he drops to his knees, pitches forward onto his face and stays there for the
/// rest of the level, his club flung out to his left. How he falls is what his views draw
/// (<c>Presentation.GormDeath</c>); the floor he covers then is what his loot has to keep clear of
/// (<see cref="BossLootPlacement"/>). Pure geometry - no state, no random numbers.
/// </summary>
public static class GormCorpse
{
    /// <summary>How far the placeholder (no model) tips forward, in radians - not quite flat.</summary>
    public const float FallAngle = 1.45f;

    /// <summary>How far the placeholder's feet end rises while it tips, in metres - so the body lies on the floor, not in it.</summary>
    public const float Lift = 0.45f;

    /// <summary>How long he takes to fall, in seconds: the length of the animation of his death.</summary>
    public const float FallSeconds = 1.7f;

    // So far apart (metres) the floor under him is looked at for stone.
    private const float SampleStep = 0.25f;

    // Where pushing does not free him (walls or columns on both sides): a free place is looked for this far off at most,
    // in steps of SampleStep, in this many directions.
    private const float FarthestSlide = 8f;
    private const int SlideDirections = 32;

    /// <summary>
    /// The floor he covers lying, as rectangles seen from above in metres from where he stood: X towards his left hand
    /// (the club's side), Z ahead of him. Measured from the last pose of his death and the way there once he has slid
    /// out of the stone (<see cref="Slide"/>), rounded outwards: knees and legs, trunk and head, the two arms, the club.
    /// </summary>
    public static IReadOnlyList<(Vector2 Min, Vector2 Max)> Floor { get; } =
    [
        (new(-0.9f, 0.1f), new(0.9f, 1.45f)),
        (new(-0.9f, 0.55f), new(0.9f, 3.15f)),
        (new(-2.5f, 0.8f), new(2.3f, 2.55f)),
        (new(2.4f, 1.35f), new(3.25f, 2.95f)),
    ];

    /// <summary>How far the floor he covers reaches ahead of where he stood, in metres.</summary>
    public static float Length => Floor.Max(part => part.Max.Y);

    /// <summary>How far he has fallen (0 standing .. 1 lying) after the share <paramref name="time"/> of <see cref="FallSeconds"/>: fast at first, then settling.</summary>
    public static float Eased(float time) => 1f - ((1f - time) * (1f - time));

    /// <summary>
    /// True if a piece at <paramref name="place"/> that reaches <paramref name="reach"/> metres from its middle (a round
    /// one its radius, a square one as far as its corners) lies on the floor his body covers (<see cref="Floor"/>, from
    /// where he lies: <paramref name="position"/>, looking along <paramref name="facing"/>). Touching the edge is not covered.
    /// </summary>
    public static bool Covers(Vector3 position, Vector3 facing, Vector3 place, float reach)
    {
        if (Ahead(facing) is not { } forward)
        {
            return false;
        }

        var offset = new Vector2(place.X - position.X, place.Z - position.Z);
        var at = new Vector2((offset.X * forward.Y) - (offset.Y * forward.X), Vector2.Dot(offset, forward));
        foreach (var (min, max) in Floor)
        {
            if (Vector2.Distance(Vector2.Clamp(at, min, max), at) < reach - 1e-4f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// How far his body slides from where he stood so that it lies in no wall, column or staircase
    /// (<see cref="StoneWayOut"/>, the rule of the dying ghouls): flat, in metres. His views draw him dead this far off
    /// and his loot keeps clear of him there. Where the push leaves part of him in the stone, he takes the nearest free
    /// place instead. <paramref name="bossCells"/>: the staircase that rises in their middle counts already; null: only
    /// what stands in the level.
    /// </summary>
    public static Vector3 Slide(Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 position, Vector3 facing)
    {
        if (Ahead(facing) is not { } forward)
        {
            return Vector3.Zero;
        }

        var left = new Vector2(forward.Y, -forward.X);
        var points = new List<Vector3>();
        foreach (var (min, max) in Floor)
        {
            var across = (int)MathF.Ceiling((max.X - min.X) / SampleStep);
            var along = (int)MathF.Ceiling((max.Y - min.Y) / SampleStep);
            for (var i = 0; i <= across; i++)
            {
                for (var j = 0; j <= along; j++)
                {
                    var flat = (left * float.Lerp(min.X, max.X, (float)i / across))
                        + (forward * float.Lerp(min.Y, max.Y, (float)j / along));
                    points.Add(position + new Vector3(flat.X, 0f, flat.Y));
                }
            }
        }

        var stairs = Staircases(level, bossCells, position);
        var feet = new Vector2(position.X, position.Z);
        var way = StoneWayOut.Pushed(level, stairs, feet, points);
        if (!StoneWayOut.IsFree(level, stairs, points, way))
        {
            // Nowhere free (a room too narrow for him): what the push gave, unless it takes him through a wall.
            way = NearestFree(level, stairs, feet, points) ?? (OpenBetween(level, feet, feet + way) ? way : Vector2.Zero);
        }

        return new(way.X, 0f, way.Y);
    }

    // The shortest way that frees all points and takes his feet through no wall, or null if there is none near.
    private static Vector2? NearestFree(Level level, IReadOnlyList<StairsBody> stairs, Vector2 feet, IReadOnlyList<Vector3> points)
    {
        for (var ring = 1; ring * SampleStep <= FarthestSlide; ring++)
        {
            for (var step = 0; step < SlideDirections; step++)
            {
                var angle = step * MathF.Tau / SlideDirections;
                var way = new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * (ring * SampleStep);
                if (OpenBetween(level, feet, feet + way) && StoneWayOut.IsFree(level, stairs, points, way))
                {
                    return way;
                }
            }
        }

        return null;
    }

    private static bool OpenBetween(Level level, Vector2 from, Vector2 to)
    {
        var steps = (int)MathF.Ceiling(Vector2.Distance(from, to) / SampleStep);
        for (var i = 1; i <= steps; i++)
        {
            var at = Vector2.Lerp(from, to, (float)i / steps);
            var (x, z) = Level.ToGrid(at.X, at.Y);
            if (level[x, z].IsSolid)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The staircases his body keeps clear of: those of <paramref name="level"/>, or the one that will rise in the boss
    /// room. Where he dies on the spot where it rises, it is left out - he cannot slide out of it, it rises through him.
    /// </summary>
    public static IReadOnlyList<StairsBody> Staircases(Level level, IReadOnlySet<(int X, int Z)>? bossCells, Vector3 feet)
    {
        ArgumentNullException.ThrowIfNull(level);
        IReadOnlyList<StairsBody> stairs = level.Stairs;
        if (stairs.Count == 0 && bossCells is not null)
        {
            var (x, z) = Stairs.CellIn(bossCells);
            var middle = level.CellCenter(x, z);
            stairs = [new StairsBody(middle.X, middle.Z)];
        }

        var at = new Vector2(feet.X, feet.Z);
        return [.. stairs.Where(body => Vector2.Distance(body.Centre, at) >= StairsBody.Radius)];
    }

    private static Vector2? Ahead(Vector3 facing)
    {
        var forward = new Vector2(facing.X, facing.Z);
        return forward.LengthSquared() < 1e-6f ? null : Vector2.Normalize(forward);
    }
}
