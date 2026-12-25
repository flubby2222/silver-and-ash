using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Something on the screen that will hurt a body in the next moments (issue #1514): it says when a way of moving would
/// be hit by it. Plain flat numbers, so a decision can be tested without a world. Heights are measured from the floor
/// the bot stands on.
/// </summary>
internal abstract record Danger
{
    /// <summary>One simulation step, seconds.</summary>
    protected const float Step = SimulationClock.SecondsPerTick;

    /// <summary>The bot does not look further ahead than this (seconds).</summary>
    public const float Horizon = 2f;

    /// <summary>The time (seconds from now) at which <paramref name="motion"/> would be hit, or null if it is not.</summary>
    public abstract float? HitAt(FightMotion motion);

    /// <summary>How far (metres, capped) a way keeps from where it would be hit: of two ways alike, the wider one is better.</summary>
    public virtual float Clear(FightMotion motion) => 0f;

    /// <summary>True when being off the ground can help: a jump is only worth its stamina then.</summary>
    public virtual bool IsJumpable => false;

    /// <summary>True while a jump or a dodge paid for now would be wasted: the bot goes on walking and pays later.</summary>
    public virtual bool TooEarlyToPay => false;
}

/// <summary>
/// A blow that lands at one moment on a piece of ground: an enemy's swing, the crypt warden's ring, a falling stone.
/// A body whose feet are above <paramref name="ClearAbove"/> then is not hit.
/// </summary>
internal sealed record BlowDanger(StrikeZone Zone, float In, float ClearAbove = float.PositiveInfinity) : Danger
{
    public override float? HitAt(FightMotion motion)
    {
        var at = MathF.Max(0f, In);
        var stance = motion.At(at);

        // Inside, or just outside the zone: the margin in length and in angle.
        var wide = Zone with { Reach = Zone.Reach + FightRetreat.Margin, CosHalfAngle = Zone.CosHalfAngle - 0.1f };
        return wide.Contains(stance.Position) && stance.Feet < ClearAbove ? at : null;
    }

    // Away from the middle of the blow, up to a metre past its reach.
    public override float Clear(FightMotion motion) =>
        MathF.Min(Vector2.Distance(motion.At(MathF.Max(0f, In)).Position, Zone.Centre), Zone.Reach + 1f);

    public override bool IsJumpable => !float.IsPositiveInfinity(ClearAbove);
}

/// <summary>
/// A wave running out along the floor (Gorm's hammer and crash): it reaches every spot once; only feet higher than
/// <paramref name="Height"/> then are safe.
/// </summary>
internal sealed record WaveDanger(Vector2 Origin, float Radius, float Speed, float MaxRadius, float Height) : Danger
{
    // Walking out past the end of the wave only counts this far beyond it: a body does not stop on the spot.
    private const float EndMargin = 0.6f;

    public override bool IsJumpable => true;

    public override float? HitAt(FightMotion motion)
    {
        if (Vector2.Distance(motion.From, Origin) <= Radius && Radius > 0f)
        {
            return null; // It has passed already.
        }

        for (var t = Step; t <= Horizon; t += Step)
        {
            var radius = Radius + (Speed * t);
            var stance = motion.At(t);
            if (Vector2.Distance(stance.Position, Origin) <= MathF.Min(radius, MaxRadius + EndMargin))
            {
                return stance.Feet < Height + 0.1f ? t : null;
            }

            if (radius >= MaxRadius + EndMargin)
            {
                return null;
            }
        }

        return null;
    }
}

/// <summary>
/// The chain sweeping round in front of Gorm at chest height, from his left to his right. Angles are measured from
/// <paramref name="Facing"/> towards <paramref name="Right"/>. It starts to move <paramref name="In"/> seconds from now.
/// A ducked body passes below it.
/// </summary>
internal sealed record SweepDanger(
    Vector2 Centre, Vector2 Facing, Vector2 Right, float Angle, float HalfArc, float AngularSpeed, float In, float Reach, float Low, float High) : Danger
{
    public override float? HitAt(FightMotion motion)
    {
        // Already behind the chain: it does not come back.
        if (Bearing(motion.From) < Angle - 0.1f)
        {
            return null;
        }

        for (var t = Step; t <= Horizon; t += Step)
        {
            var chain = Angle + (AngularSpeed * MathF.Max(0f, t - In));
            var stance = motion.At(t);
            var bearing = Bearing(stance.Position);
            // A little past both ends of the arc: a body does not stop on the spot.
            if (t > In && bearing <= MathF.Min(chain, HalfArc + 0.1f) && bearing >= -HalfArc - 0.1f)
            {
                var hit = Vector2.Distance(stance.Position, Centre) <= Reach + FightRetreat.Margin
                    && stance.Top > Low && stance.Feet < High + 0.2f;
                return hit ? t : null;
            }

            if (chain >= HalfArc + 0.1f)
            {
                return null;
            }
        }

        return null;
    }

    private float Bearing(Vector2 point)
    {
        var offset = point - Centre;
        return MathF.Atan2(Vector2.Dot(offset, Right), Vector2.Dot(offset, Facing));
    }
}

/// <summary>
/// Something flying at a height: a bolt, Gorm's hook, a diving bat. It flies from <paramref name="Position"/> (flat) at
/// <paramref name="Height"/> with <paramref name="Velocity"/> and <paramref name="Climb"/>, starting in
/// <paramref name="In"/> seconds, for <paramref name="For"/> seconds.
/// </summary>
internal sealed record FlyerDanger(
    Vector2 Position, float Height, Vector2 Velocity, float Climb, float Radius, float In, float For) : Danger
{
    /// <summary>How much room the bot leaves beside a flying thing, metres.</summary>
    private const float Room = 0.1f;

    public override float? HitAt(FightMotion motion)
    {
        var reach = Radius + BodySizes.Player.Radius + Room;
        var end = MathF.Min(Horizon, In + For);
        for (var t = In + Step; t <= end + (Step / 2f); t += Step)
        {
            var flown = t - In;
            var stance = motion.At(t);
            var height = Height + (Climb * flown);
            if (Vector2.Distance(Position + (Velocity * flown), stance.Position) <= reach
                && height + Radius > stance.Feet && height - Radius < stance.Top)
            {
                return t;
            }
        }

        return null;
    }

    // Away from the line it flies along.
    public override float Clear(FightMotion motion)
    {
        var line = Velocity.LengthSquared() > 0.01f ? Vector2.Normalize(Velocity) : Vector2.UnitY;
        var offset = motion.At(FightEvasion.Look).Position - Position;
        return MathF.Min(MathF.Abs((offset.X * line.Y) - (offset.Y * line.X)), 1.5f);
    }
}

/// <summary>
/// Gorm's charge from <paramref name="Position"/>. It starts in <paramref name="In"/> seconds: until then he turns with
/// the body, so he sets off towards where it is then. A run already going (<paramref name="In"/> 0) heads along
/// <paramref name="Facing"/>. While he runs he turns after the body by at most <paramref name="TurnRate"/> (radians per
/// second). His body hits, and ahead of his shoulders on his left side his club arm (<paramref name="ClubReach"/> beside
/// his line).
/// </summary>
internal sealed record ChargeDanger(
    Vector2 Position, Vector2 Facing, float Speed, float TurnRate, float ClubReach, float In, float For) : Danger
{
    private const float ContactMargin = 0.1f;

    /// <summary>
    /// How long before he sets off the bot may dodge at the earliest (seconds). He turns with the body until then, so of
    /// a dodge started earlier only what is left after that takes it out of his way.
    /// </summary>
    public const float StepWindow = 0.15f;

    public override bool TooEarlyToPay => In > StepWindow;

    public override float? HitAt(FightMotion motion)
    {
        var position = Position;
        var aim = In > 0f ? motion.At(In).Position - Position : Vector2.Zero;
        var facing = aim.LengthSquared() > 1e-4f ? Vector2.Normalize(aim) : Facing;
        var end = MathF.Min(Horizon, In + For);
        for (var t = In + Step; t <= end; t += Step)
        {
            var stance = motion.At(t);
            facing = Turned(facing, stance.Position - position, TurnRate * Step);
            position += facing * (Speed * Step);
            if (Touches(stance.Position - position, facing))
            {
                return t;
            }
        }

        return null;
    }

    // His body ahead of him, or the strip his club arm sweeps ahead of the shoulders (his right is (-z, x)).
    private bool Touches(Vector2 offset, Vector2 facing)
    {
        var ahead = Vector2.Dot(offset, facing);
        if (ahead <= 0f)
        {
            return false;
        }

        var body = BodySizes.Gorm.Radius + BodySizes.Player.Radius + ContactMargin + FightRetreat.Margin;
        var side = Vector2.Dot(offset, new Vector2(-facing.Y, facing.X));
        return offset.Length() <= body
            || (ahead <= BodySizes.Player.Radius + ContactMargin + FightRetreat.Margin
                && side < 0f && -side <= ClubReach + BodySizes.Player.Radius + FightRetreat.Margin);
    }

    // Turns `facing` towards `wanted` by at most `angle` radians.
    private static Vector2 Turned(Vector2 facing, Vector2 wanted, float angle)
    {
        var turn = MathF.Atan2((facing.X * wanted.Y) - (facing.Y * wanted.X), Vector2.Dot(facing, wanted));
        var (sin, cos) = MathF.SinCos(Math.Clamp(turn, -angle, angle));
        return new Vector2((facing.X * cos) - (facing.Y * sin), (facing.X * sin) + (facing.Y * cos));
    }
}
