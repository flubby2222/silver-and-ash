using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Courses of play for the hands in the first-person view (issues #859, #881): what a player does at each tick of a real
/// world - standing, walking and turning left, a dash with turning right, a jump and landing looking up and down, jump, dash and turning at once,
/// and a jerk of the mouse in the jump and the dash, in sixteen directions, so fast that the hands trail as far as they can
/// (<see cref="SilverAndAsh.Core.Presentation.HandsMotion.MaxTurnSway"/>; the finding of the review of PR 883).
/// The view turns as in the game, once a frame, outside the tick (<see cref="Player.Look"/>) - here once per tick,
/// the most the hands have to follow.
/// </summary>
internal static class RealCourses
{
    /// <summary>How many ticks a course runs, unless it says otherwise (<see cref="Course.Length"/>).</summary>
    public const int Ticks = 150;

    /// <summary>The ticks of a jerk course: the jerk is over at tick 32, by tick 60 the hands have glided back to a few millimetres.</summary>
    public const int JerkTicks = 60;

    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

    // The jerk: 0.15 radians per tick (60 mouse pixels per frame at 60 frames per second) for six ticks, 52 degrees in all.
    // The hands reach their cap in the fourth tick of it and stay there to its end.
    private const float JerkRadiansPerTick = 0.15f;
    private const int JerkFrom = 26;
    private const int JerkTo = 32;

    /// <summary>
    /// A course: its name, for a world the input of each tick (turning the view on the way), how many ticks it runs, and
    /// whether its turning is fast enough that the hands must reach the cap of their trailing.
    /// </summary>
    public sealed record Course(string Name, Func<GameWorld, Func<int, PlayerInput>> Input, int Length = Ticks, bool ReachesCap = false);

    /// <summary>All courses.</summary>
    public static IEnumerable<Course> All()
    {
        yield return new("rest", _ => _ => PlayerInput.None);
        yield return new("dash and turn", world => tick =>
        {
            Turn(world, tick, from: 10, to: 50, pitch: 0f);
            return PlayerInput.None with { Move = tick is >= 10 and < 50 ? Vector2.UnitX : Vector2.Zero, Dash = tick == 10 };
        });
        foreach (var up in (bool[])[true, false])
        {
            var looking = up ? "up" : "down";
            var pitch = up ? -1.2f : 1.2f;
            yield return new($"jump and landing, looking {looking}", world => tick =>
            {
                Turn(world, tick, from: 0, to: 30, pitch);
                return PlayerInput.None with { Jump = tick == 5 };
            });
            foreach (var (direction, label) in new[] { (Vector2.UnitY, "forwards"), (Vector2.UnitX, "sideways") })
            {
                yield return new($"jump, dash {label} and turn, looking {looking}", world => tick =>
                {
                    Turn(world, tick, from: 0, to: 50, pitch);
                    return PlayerInput.None with
                    {
                        Jump = tick == 5,
                        Dash = tick == 15,
                        Move = tick is >= 5 and < 60 ? direction : Vector2.Zero,
                    };
                });
                // Turning the other way, to the left: the hands trail to the other side.
                yield return new($"walk {label} and turn left, looking {looking}", world => tick =>
                {
                    Turn(world, tick, from: 10, to: 70, pitch, side: -1f);
                    return PlayerInput.None with { Move = tick < 90 ? direction : Vector2.Zero };
                });
            }
        }

        // The jerk: looking 0.6 radians down, walking forwards, a jump and a dash, then the mouse jerked in one of sixteen
        // directions (0 degrees = right, 90 = up, 180 = left, 270 = down).
        for (var step = 0; step < 16; step++)
        {
            var degrees = step * 22.5f;
            var angle = degrees * MathF.PI / 180f;
            var jerk = new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * (JerkRadiansPerTick / ControlSettings.MouseSensitivity);
            yield return new(string.Create(CultureInfo.InvariantCulture, $"jump, dash and jerk at {degrees:0.#} degrees, looking down"), world => tick =>
            {
                Turn(world, tick, from: 0, to: 10, pitch: 0.6f, side: 0f);
                if (tick is >= JerkFrom and < JerkTo)
                {
                    world.Player.Look(PlayerInput.None with { Look = jerk });
                }

                return PlayerInput.None with { Jump = tick == 5, Dash = tick == 15, Move = tick >= 5 ? Vector2.UnitY : Vector2.Zero };
            }, JerkTicks, ReachesCap: true);
        }
    }

    // Turns the view a quarter to the side (right, or left with side -1, not at all with 0) and by pitch (radians) up or
    // down, evenly over the ticks from..to.
    private static void Turn(GameWorld world, int tick, int from, int to, float pitch, float side = 1f)
    {
        if (tick >= from && tick < to)
        {
            var steps = to - from;
            world.Player.Look(PlayerInput.None with { Look = new Vector2(side * QuarterTurnPixels / steps, pitch / steps / ControlSettings.MouseSensitivity) });
        }
    }
}
