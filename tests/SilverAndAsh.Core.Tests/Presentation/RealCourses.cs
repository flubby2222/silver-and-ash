using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Courses of play for the hands in the first-person view (issues #859, #881): what a player does at each tick of a real
/// world - standing, walking and turning left, a dash with turning right, a jump and landing looking up and down, jump, dash and turning at once,
/// and a jerk of the mouse in the jump and the dash, in sixteen directions, so fast that the hands trail as far as they can
/// (<see cref="SilverAndAsh.Core.Presentation.HandsMotion.MaxTurnSway"/>; the findings of the reviews of PR 883).
/// The view turns as in the game, outside the tick (<see cref="Player.Look"/>): <see cref="Course.Look"/> says how far in
/// each tick, and a course is played with that turning in one frame per tick (<see cref="Course.Played"/>) or spread over
/// several frames of the tick, as a faster screen shows it.
/// </summary>
internal static class RealCourses
{
    /// <summary>How many ticks a course runs, unless it says otherwise (<see cref="Course.Length"/>).</summary>
    public const int Ticks = 150;

    /// <summary>The ticks of a jerk course: the jerk is over at tick 32, by tick 60 the hands have glided back to a few millimetres.</summary>
    public const int JerkTicks = 60;

    /// <summary>How many ticks a jerk lasts.</summary>
    public const int JerkLength = 6;

    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

    // The jerk: 0.15 radians per tick (60 mouse pixels per frame at 60 frames per second) for six ticks, 52 degrees in all.
    // The hands reach their cap in the third tick of it and stay there to its end.
    private const float JerkRadiansPerTick = 0.15f;
    private const int JerkFrom = 26;

    // The ticks of the jump and the dash in the jerk courses; the view is lowered in the ticks before LookedUntil.
    private const int JumpAt = 5;
    private const int DashAt = 15;
    private const int LookedUntil = 10;

    /// <summary>
    /// A course: its name, how far the view turns in each tick (mouse pixels), the input of each tick, how many ticks it
    /// runs, and whether its turning is fast enough that the hands must reach the cap of their trailing.
    /// </summary>
    public sealed record Course(string Name, Func<int, Vector2> Look, Func<int, PlayerInput> Input, int Length = Ticks, bool ReachesCap = false)
    {
        /// <summary>The course in <paramref name="world"/> with one frame per tick: the view turns, then the tick's input.</summary>
        public Func<int, PlayerInput> Played(GameWorld world) => tick =>
        {
            var look = Look(tick);
            if (look != Vector2.Zero)
            {
                world.Player.Look(PlayerInput.None with { Look = look });
            }

            return Input(tick);
        };
    }

    /// <summary>All courses.</summary>
    public static IEnumerable<Course> All()
    {
        yield return new("rest", _ => Vector2.Zero, _ => PlayerInput.None);
        yield return new(
            "dash and turn",
            tick => Turn(tick, from: 10, to: 50, pitch: 0f),
            tick => PlayerInput.None with { Move = tick is >= 10 and < 50 ? Vector2.UnitX : Vector2.Zero, Dash = tick == 10 });
        foreach (var up in (bool[])[true, false])
        {
            var looking = up ? "up" : "down";
            var pitch = up ? -1.2f : 1.2f;
            yield return new(
                $"jump and landing, looking {looking}",
                tick => Turn(tick, from: 0, to: 30, pitch),
                tick => PlayerInput.None with { Jump = tick == 5 });
            foreach (var (direction, label) in new[] { (Vector2.UnitY, "forwards"), (Vector2.UnitX, "sideways") })
            {
                yield return new(
                    $"jump, dash {label} and turn, looking {looking}",
                    tick => Turn(tick, from: 0, to: 50, pitch),
                    tick => PlayerInput.None with
                    {
                        Jump = tick == 5,
                        Dash = tick == 15,
                        Move = tick is >= 5 and < 60 ? direction : Vector2.Zero,
                    });
                // Turning the other way, to the left: the hands trail to the other side.
                yield return new(
                    $"walk {label} and turn left, looking {looking}",
                    tick => Turn(tick, from: 10, to: 70, pitch, side: -1f),
                    tick => PlayerInput.None with { Move = tick < 90 ? direction : Vector2.Zero });
            }
        }

        // The jerk: looking 0.6 radians down, walking forwards, a jump and a dash, then the mouse jerked in one of sixteen
        // directions (0 degrees = right, 90 = up, 180 = left, 270 = down).
        foreach (var course in Jerks(pitch: 0.6f, from: JerkFrom))
        {
            yield return course;
        }
    }

    /// <summary>
    /// The jerk courses of one kind: looking <paramref name="pitch"/> radians down over the first ticks, walking forwards, a
    /// jump at tick 5 and a dash at tick 15, then from tick <paramref name="from"/> the mouse jerked in one of sixteen
    /// directions for <see cref="JerkLength"/> ticks; each runs until 34 ticks after the jerk's start (at least
    /// <see cref="JerkTicks"/>).
    /// </summary>
    public static IEnumerable<Course> Jerks(float pitch, int from)
    {
        for (var step = 0; step < 16; step++)
        {
            var degrees = step * 22.5f;
            var angle = degrees * MathF.PI / 180f;
            var jerk = new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * (JerkRadiansPerTick / ControlSettings.MouseSensitivity);
            var name = string.Create(CultureInfo.InvariantCulture, $"jump, dash and jerk at {degrees:0.#} degrees from tick {from}, looking {pitch:0.0#} down");
            yield return new(
                name,
                tick => Turn(tick, from: 0, to: LookedUntil, pitch, side: 0f) + (tick >= from && tick < from + JerkLength ? jerk : Vector2.Zero),
                tick => PlayerInput.None with { Jump = tick == JumpAt, Dash = tick == DashAt, Move = tick >= JumpAt ? Vector2.UnitY : Vector2.Zero },
                Math.Max(JerkTicks, from + 34),
                ReachesCap: true);
        }
    }

    // How far the view turns in this tick (mouse pixels): a quarter to the side (right, or left with side -1, not at all with
    // 0) and pitch (radians) up or down, evenly over the ticks from..to.
    private static Vector2 Turn(int tick, int from, int to, float pitch, float side = 1f)
    {
        if (tick < from || tick >= to)
        {
            return Vector2.Zero;
        }

        var steps = to - from;
        return new Vector2(side * QuarterTurnPixels / steps, pitch / steps / ControlSettings.MouseSensitivity);
    }
}
