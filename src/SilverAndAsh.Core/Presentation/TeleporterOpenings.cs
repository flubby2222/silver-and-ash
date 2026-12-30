using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How far the mirrors of each teleporter show what its state asks for (issue #1808). The state of the world changes from
/// one tick to the next; the picture follows it over some ticks: blind silver clears (<see cref="WakeTicks"/>), then the
/// way opens in the glass (<see cref="OpenTicks"/>), and back the same way. A change in the middle starts from what is
/// shown. Pure presentation: which state a teleporter is in decides <see cref="GameWorld.StateOf"/>.
/// <para>
/// The picture is named by its "stage", in ticks: 0 is <see cref="TeleporterState.Dormant"/>, <see cref="Clear"/> is
/// <see cref="TeleporterState.Active"/>, <see cref="Open"/> is <see cref="TeleporterState.InUse"/>.
/// </para>
/// </summary>
public sealed class TeleporterOpenings
{
    /// <summary>Ticks in which blind silver clears (0.15 s).</summary>
    public const int WakeTicks = 9;

    /// <summary>Ticks in which the way opens in the glass, and closes again (0.45 s).</summary>
    public const int OpenTicks = 27;

    /// <summary>The stage of a found teleporter nobody stands on.</summary>
    public const int Clear = WakeTicks;

    /// <summary>The stage of a teleporter in use.</summary>
    public const int Open = WakeTicks + OpenTicks;

    private readonly Dictionary<int, Course> _courses = [];

    /// <summary>The stage a teleporter in <paramref name="state"/> ends at.</summary>
    public static int StageFor(TeleporterState state) => state switch
    {
        TeleporterState.Dormant => 0,
        TeleporterState.Active => Clear,
        TeleporterState.InUse => Open,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    /// <summary>
    /// Notes that teleporter <paramref name="id"/> is in <paramref name="state"/> at <paramref name="ticks"/> of the world.
    /// The first look at a teleporter shows its state at once; a later change starts from the stage shown then.
    /// </summary>
    public void Observe(int id, TeleporterState state, long ticks)
    {
        var target = StageFor(state);
        if (!_courses.TryGetValue(id, out var course))
        {
            _courses[id] = new Course(target, ticks, target);
        }
        else if (course.To != target)
        {
            _courses[id] = new Course(course.At(ticks), ticks, target);
        }
    }

    /// <summary>The stage teleporter <paramref name="id"/> shows at <paramref name="ticks"/>; it must have been observed.</summary>
    public int StageOf(int id, long ticks) => _courses[id].At(ticks);

    // From one stage towards another, one stage a tick.
    private readonly record struct Course(int From, long Since, int To)
    {
        public int At(long ticks)
        {
            var gone = (int)Math.Clamp(ticks - Since, 0L, Math.Abs(To - From));
            return From + (Math.Sign(To - From) * gone);
        }
    }
}
