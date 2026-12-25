using System.Numerics;
using SilverAndAsh.Core;

namespace SilverAndAsh.BotRun;

/// <summary>How the bot gets out of the way of a danger: walking costs nothing, a jump one stamina segment, a dodge two.</summary>
internal enum EvadeKind
{
    Walk,
    Jump,
    Dodge,
}

/// <summary>What a player can do with its body, from the balancing: the speeds and heights the bot reckons with (issue #1514).</summary>
internal sealed record FightMover(
    float WalkSpeed, float AirSpeed, float DodgeSpeed, float DodgeSeconds, float JumpSpeed, float Gravity, float Acceleration)
{
    /// <summary>
    /// The time lost getting from the flat <paramref name="velocity"/> it has to a walk along
    /// <paramref name="direction"/> (seconds): half the time the change takes.
    /// </summary>
    public float LagTo(Vector2 direction, Vector2 velocity) =>
        Vector2.Distance(direction * WalkSpeed, velocity) / Acceleration / 2f;

    public static FightMover From(PlayerBalance player)
    {
        // Height and duration of a jump give gravity and take-off speed (as in Player).
        var half = player.JumpDuration / 2f;
        var gravity = 2f * player.JumpHeight / (half * half);
        return new FightMover(
            player.MaxSpeed, player.MaxSpeed * player.AirSpeedMultiplier, player.DodgeSpeed, player.DodgeDuration, gravity * half, gravity,
            player.Acceleration);
    }
}

/// <summary>Where a body is at one moment: its flat position, the height of its feet and of its top above the floor.</summary>
internal readonly record struct Stance(Vector2 Position, float Feet, float Top);

/// <summary>
/// One way the bot could move from now on: stand (no direction) or walk, jump or dodge along <paramref name="Direction"/>,
/// at most <paramref name="Free"/> metres (the ground ends there). <paramref name="Feet"/> and
/// <paramref name="Rising"/> are the height and vertical speed it has now (0 on the ground), <paramref name="Lag"/> the
/// time it needs to get going that way (from a standstill by default).
/// </summary>
internal readonly record struct FightMotion(
    FightMover Mover, Vector2 From, Vector2 Direction, float Free, EvadeKind Kind, float Feet = 0f, float Rising = 0f,
    float Lag = 0.05f)
{
    public Stance At(float seconds)
    {
        var feet = FeetAt(seconds);
        var ducked = Kind == EvadeKind.Dodge && seconds < Mover.DodgeSeconds;
        var height = ducked ? BodySizes.Player.DodgeHeight : BodySizes.Player.Height;
        var distance = MathF.Min(Free, Distance(seconds));
        return new Stance(From + (Direction * distance), feet, feet + height);
    }

    // How far along the direction it has come.
    private float Distance(float seconds)
    {
        if (Direction == Vector2.Zero)
        {
            return 0f;
        }

        var walked = Math.Max(0f, seconds - Lag);
        return Kind switch
        {
            EvadeKind.Dodge => (Mover.DodgeSpeed * MathF.Min(seconds, Mover.DodgeSeconds)) + (Mover.WalkSpeed * Math.Max(0f, seconds - Mover.DodgeSeconds)),
            EvadeKind.Jump => Mover.AirSpeed * walked,
            _ => Mover.WalkSpeed * walked,
        };
    }

    // A jump takes off now; a body already in the air falls on from where it is.
    private float FeetAt(float seconds)
    {
        var rising = Kind == EvadeKind.Jump && Feet <= 0f ? Mover.JumpSpeed : Rising;
        return MathF.Max(0f, Feet + (rising * seconds) - (Mover.Gravity * seconds * seconds / 2f));
    }
}
