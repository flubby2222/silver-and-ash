using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A crossbow skeleton that really acts (issue #334), with its picture beside it: every tick goes through
/// <see cref="CrossbowSkeleton.Act"/> as in the game, and the postures of <see cref="CrossbowSkeletonMotion"/> are kept.
/// </summary>
internal sealed class CrossbowSkeletonFilm
{
    /// <summary>One tick: the state, where every part was and where it stood.</summary>
    internal sealed record Frame(
        CrossbowSkeletonState State, int StateTicks, float WindUp, float Recover, bool Pushed, BonePlacement[] Bones, Vector3 Position,
        (Vector3 Ankle, bool Stands)[] Feet, float Missing, IReadOnlyList<GameEvent> Events);

    private readonly Level _level;
    private readonly Player _player;

    public CrossbowSkeletonFilm(int width, int depth, Vector3 skeleton, Vector3 player, Vector3? facing = null)
    {
        _level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, depth).Select(z => new string(Enumerable.Range(0, width).Select(x => x == 0 && z == 0 ? 'P' : '.').ToArray()))));
        Skeleton = new CrossbowSkeleton(1, skeleton, facing ?? (player - skeleton));
        Motion = new CrossbowSkeletonMotion(Balance.Default.CrossbowSkeleton, Fall);
        _player = new Player(_level, new Random(1));
        _player.PlaceAt(player);
    }

    /// <summary>The table of its death as the game reads it.</summary>
    public static SkeletonFall Fall { get; } = SkeletonFall.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{SkeletonFall.FileName}")));

    /// <summary>The corners of every part, in the order of the look.</summary>
    public static Vector3[][] Corners { get; } = CornersOf(GlbVertices.Read(Model));

    /// <summary>The triangles of every part, three corners each.</summary>
    public static Vector3[][] Triangles { get; } = CornersOf(GlbVertices.TrianglesOfParts(Model));

    private static byte[] Model => File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{CrossbowSkeletonLook.FileName}"));

    public CrossbowSkeleton Skeleton { get; }

    public CrossbowSkeletonMotion Motion { get; }

    public List<Frame> Frames { get; } = [];

    /// <summary>Goes on for <paramref name="ticks"/>; the player walks at the skeleton (<paramref name="chase"/> metres a second) up to 0.9 m.</summary>
    public CrossbowSkeletonFilm Go(int ticks, float chase = 0f, Func<Frame, bool>? until = null)
    {
        for (var i = 0; i < ticks; i++)
        {
            var way = (Skeleton.Position - _player.Position) with { Y = 0f };
            var step = MathF.Min(chase / SimulationClock.TicksPerSecond, MathF.Max(0f, way.Length() - 0.9f));
            if (step > 0f)
            {
                _player.PlaceAt(_player.Position + (Vector3.Normalize(way) * step));
            }

            var events = new List<GameEvent>();
            Skeleton.Act(_level, [_player], [_player.Body], events);
            Skeleton.Tick(events);
            Take(events);
            if (until?.Invoke(Frames[^1]) == true)
            {
                break;
            }
        }

        return this;
    }

    /// <summary>The player steps to <paramref name="position"/> at once.</summary>
    public CrossbowSkeletonFilm PlayerTo(Vector3 position)
    {
        _player.PlaceAt(position);
        return this;
    }

    /// <summary>A hit with <paramref name="damage"/>, then goes on.</summary>
    public CrossbowSkeletonFilm Hit(int damage)
    {
        Skeleton.TakeDamage(damage, []);
        Motion.Struck(critical: false);
        return this;
    }

    private void Take(IReadOnlyList<GameEvent> events)
    {
        Motion.Tick(Skeleton);
        Frames.Add(new Frame(
            Skeleton.State, Skeleton.StateTicks, Skeleton.WindUpProgress, Skeleton.RecoverProgress, Skeleton.Knockback.IsActive, [.. Motion.Bones],
            Skeleton.Position, [.. Motion.Feet.InWorld], Motion.Missing, events));
    }

    private static Vector3[][] CornersOf(IReadOnlyDictionary<string, Vector3[]> parts) => [.. CrossbowSkeletonLook.Parts.Select(part => parts[part.Name])];
}
