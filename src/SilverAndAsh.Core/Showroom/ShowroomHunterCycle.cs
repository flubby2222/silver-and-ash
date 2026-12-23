using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Showroom;

/// <summary>Where the showroom's hunter stands and which way it looks: <paramref name="Yaw"/> in radians, 0 = +z (issue #1135).</summary>
public readonly record struct HunterPose(Vector3 Position, float Yaw)
{
    /// <summary>The way the hunter looks.</summary>
    public Vector3 Facing => new(MathF.Sin(Yaw), 0f, MathF.Cos(Yaw));
}

/// <summary>
/// The showroom's hunter in a loop, so its coat can be seen standing, walking and turning (issue #1135): it stands at its
/// place looking ahead, turns a quarter to its right, walks off like a player (top speed and acceleration of the player's
/// values), stops, turns round, walks back, stops and turns ahead again. Pure presentation - the hunter is only a picture
/// there, its legs do not walk yet (it glides).
/// </summary>
public static class ShowroomHunterCycle
{
    /// <summary>Ticks the hunter stands looking ahead at the start of the loop (2 s; the showroom's photos stay in it).</summary>
    public const int StandTicks = 120;

    /// <summary>Ticks of a turn (a quarter or a half), eased in and out.</summary>
    public const int TurnTicks = 15;

    /// <summary>Ticks it stands at the end of a walk before it turns.</summary>
    public const int PauseTicks = 45;

    /// <summary>Metres it walks off to its right and back.</summary>
    public const float WalkMetres = 1.8f;

    /// <summary>Ticks of one whole loop.</summary>
    public static int Length(PlayerBalance player) =>
        (int)Math.Ceiling(StandTicks + (3 * TurnTicks) + (2 * PauseTicks) + (2 * Walk.Of(player).Ticks));

    /// <summary>The pose of <paramref name="hunter"/> after <paramref name="worldTicks"/> ticks of the world.</summary>
    public static HunterPose Pose(long worldTicks, ExhibitHunter hunter, PlayerBalance player)
    {
        var length = Length(player);
        double t = ((worldTicks % length) + length) % length;
        var walk = Walk.Of(player);
        var yaw0 = MathF.Atan2(hunter.Facing.X, hunter.Facing.Z);
        var right = new Vector3(MathF.Cos(yaw0), 0f, -MathF.Sin(yaw0));
        (double Ticks, double Turn, double From, double To)[] steps =
        [
            (StandTicks, 0, 0, 0),
            (TurnTicks, 0.25, 0, 0),
            (walk.Ticks, 0, 0, 1),
            (PauseTicks, 0, 1, 1),
            (TurnTicks, 0.5, 1, 1),
            (walk.Ticks, 0, 1, 0),
            (PauseTicks, 0, 0, 0),
            (TurnTicks, 0.25, 0, 0),
        ];
        var turned = 0.0;
        foreach (var step in steps)
        {
            if (t < step.Ticks)
            {
                var share = step.From == step.To ? step.From : step.From + ((step.To - step.From) * walk.Share(t));
                turned += step.Turn * Ease(t / step.Ticks);
                return At(hunter, right, share, yaw0, turned);
            }

            t -= step.Ticks;
            turned += step.Turn;
        }

        return At(hunter, right, 0, yaw0, turned);
    }

    private static HunterPose At(ExhibitHunter hunter, Vector3 right, double share, float yaw0, double turns) =>
        new(hunter.Position + (right * (float)(share * WalkMetres)), yaw0 + (float)(turns * 2 * Math.PI % (2 * Math.PI)));

    private static double Ease(double x)
    {
        x = Math.Clamp(x, 0.0, 1.0);
        return x * x * (3 - (2 * x));
    }

    // A walk of WalkMetres at the player's top speed, speeding up and slowing down in the player's acceleration time.
    private readonly record struct Walk(double Speed, double Ramp)
    {
        public double Ticks => (WalkMetres / Speed) + Ramp;

        public static Walk Of(PlayerBalance player)
        {
            var speed = player.MaxSpeed / 60.0;
            return new Walk(speed, Math.Min(player.AccelerationTime * 60.0, WalkMetres / speed));
        }

        // Share of the way covered after t ticks of the walk.
        public double Share(double t)
        {
            var metres = t < Ramp ? 0.5 * Speed * t * t / Ramp
                : t < Ticks - Ramp ? Speed * (t - (Ramp / 2))
                : WalkMetres - (0.5 * Speed * (Ticks - t) * (Ticks - t) / Ramp);
            return Math.Clamp(metres / WalkMetres, 0.0, 1.0);
        }
    }
}
