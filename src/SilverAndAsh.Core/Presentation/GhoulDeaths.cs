using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The dying ghouls of one run as they are shown (issue #1480): which of the three deaths each one dies, and its fall from the pose
/// in which it was last seen alive. The death is drawn when the event comes, not when the body is first drawn: the events have the
/// same order on every machine. Only the picture: the ghoul's own place, the rules and the time the body lies do not change.
/// </summary>
/// <param name="table">The falls, or null when they could not be loaded: then no ghoul falls by them (<see cref="Pose"/> returns false).</param>
/// <param name="seed">The seed of the run.</param>
public sealed class GhoulDeaths(GhoulDeathTable? table, int seed)
{
    private readonly GhoulDeathChoice _choice = new(seed);
    private readonly Dictionary<int, GhoulDeathStyle> _styles = [];
    private readonly Dictionary<int, LastAlive> _lastAlive = [];
    private readonly Dictionary<int, Fall> _falls = [];

    /// <summary>Reads one event of the tick; a ghoul that died gets its death.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is GhoulDied died)
        {
            _styles[died.GhoulId] = _choice.Next();
        }
    }

    /// <summary>Remembers how <paramref name="ghoul"/> is drawn while it lives. Call once per frame.</summary>
    /// <param name="ghoul">The ghoul.</param>
    /// <param name="place">Size, facing and place it is drawn with, without flinch and lunge.</param>
    /// <param name="frames">The frames of its parts in the world, in the order of <see cref="GhoulPose.Parts"/>.</param>
    public void Alive(Ghoul ghoul, Matrix4x4 place, ReadOnlySpan<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        if (!_lastAlive.TryGetValue(ghoul.Id, out var last))
        {
            last = new LastAlive(new Matrix4x4[frames.Length]);
            _lastAlive[ghoul.Id] = last;
        }

        frames.CopyTo(last.Frames);
        (last.Place, last.Step) = (place, ghoul.Velocity * SimulationClock.SecondsPerTick);
    }

    /// <summary>
    /// Writes the frames of the dead <paramref name="ghoul"/> in the world, <paramref name="seconds"/> after the last call. False, and
    /// nothing written, when it has no fall: no table, no event of its death, or never drawn alive.
    /// </summary>
    /// <param name="ghoul">The ghoul.</param>
    /// <param name="strong">Whether it is drawn with the model of the stronger ghoul.</param>
    /// <param name="level">The level it lies in, closed doors as walls.</param>
    /// <param name="place">Size, facing and place it is drawn with.</param>
    /// <param name="seconds">The seconds of this frame that count for it (0 while a hit holds it, issue #1019).</param>
    /// <param name="frames">The frames of its parts, in the order of <see cref="GhoulPose.Parts"/>.</param>
    public bool Pose(Ghoul ghoul, bool strong, Level level, Matrix4x4 place, float seconds, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        if (!_falls.TryGetValue(ghoul.Id, out var fall))
        {
            if (table is null || !_styles.TryGetValue(ghoul.Id, out var style) || !_lastAlive.TryGetValue(ghoul.Id, out var last))
            {
                return false;
            }

            fall = Begin(table, style, strong, last, level, place with { Translation = ghoul.ShownPosition });
            _falls[ghoul.Id] = fall;
        }

        fall.Ticks += seconds * SimulationClock.TicksPerSecond;
        while (fall.Play.Ticks < GhoulDeathTable.Samples - 1 && fall.Play.Ticks < MathF.Round(fall.Ticks))
        {
            fall.Play.Step();
        }

        fall.Play.Frames(frames);
        var toWorld = place * Matrix4x4.CreateTranslation(fall.Way.At(fall.Play.Ticks));
        for (var i = 0; i < frames.Length; i++)
        {
            frames[i] *= toWorld;
        }

        return true;
    }

    /// <summary>Forgets the ghoul <paramref name="ghoulId"/>: its body is gone.</summary>
    public void Forget(int ghoulId)
    {
        _styles.Remove(ghoulId);
        _lastAlive.Remove(ghoulId);
        _falls.Remove(ghoulId);
    }

    /// <summary>The death this ghoul dies, or null while it lives.</summary>
    internal GhoulDeathStyle? StyleOf(int ghoulId) => _styles.TryGetValue(ghoulId, out var style) ? style : null;

    // The way out of the walls is worked out for the place where the body ends up: a hit may still hold it a little beside it.
    private static Fall Begin(GhoulDeathTable table, GhoulDeathStyle style, bool strong, LastAlive last, Level level, Matrix4x4 end)
    {
        var start = new Matrix4x4[last.Frames.Length];
        Matrix4x4.Invert(last.Place, out var back);
        for (var i = 0; i < start.Length; i++)
        {
            start[i] = last.Frames[i] * back;
        }

        var play = new GhoulDeathPlay(table, style, strong, start);
        return new Fall(play, new GhoulDeathWay(level, play, end, last.Step));
    }

    private sealed class LastAlive(Matrix4x4[] frames)
    {
        public Matrix4x4[] Frames { get; } = frames;

        public Matrix4x4 Place { get; set; }

        public Vector3 Step { get; set; }
    }

    private sealed class Fall(GhoulDeathPlay play, GhoulDeathWay way)
    {
        public GhoulDeathPlay Play { get; } = play;

        public GhoulDeathWay Way { get; } = way;

        public float Ticks { get; set; }
    }
}
