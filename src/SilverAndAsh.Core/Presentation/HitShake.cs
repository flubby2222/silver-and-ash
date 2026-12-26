using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The shake of one player's camera by a hit (issue #1021): a short turn of the view that dies down, as strong as the
/// class of the hit says (<see cref="HitShakeBalance"/>). A hit this player lands shakes more than one this player takes.
/// Pure picture: the turn is added to the looking direction only when the 3D picture is drawn; aim, hit tests and the
/// whole simulation never see it (online co-op, pillar 5 of <c>docs/design/kampf-pfeiler.md</c>). Only events of
/// <paramref name="playerId"/> count. No randomness: the shake is a fixed wave of the age of the hit.
/// </summary>
public sealed class HitShake(int playerId, HitShakeBalance balance)
{
    // The shake of a counter (issue #1087): provisional, one of three candidates; it moves to the balancing if it is chosen.
    private static readonly HitShakeStep Countered = new() { Radians = 0.05f, Seconds = 0.34f };

    private float _radians;
    private float _seconds;
    private float _lead;
    private float _age;

    /// <summary>True: a counter of this player shakes the camera when it lands (<see cref="CounterCamera.Shake"/>).</summary>
    public bool ShakesOnCounters { get; init; }

    /// <summary>True while a shake runs or waits for the impact of the swing.</summary>
    public bool IsActive => _radians > 0f && _seconds > 0f && _age < _seconds;

    /// <summary>
    /// Reads one event of the tick. A hit of this player (<see cref="TargetHitBy"/>) or on this player (<see cref="PlayerHit"/>)
    /// starts a shake, unless one that is still stronger runs. The shake of a landed melee hit begins
    /// <paramref name="secondsToImpact"/> later, when the swing reaches its target, like the hit-stop (<see cref="HitStop.SecondsToImpact"/>).
    /// </summary>
    public void OnEvent(GameEvent gameEvent, float secondsToImpact = 0f)
    {
        switch (gameEvent)
        {
            case TargetHitBy hit when hit.PlayerId == playerId:
                var classes = balance.Dealt;
                Start(HitStopSettings.IsHeavy(hit.Weapon, hit.Charge) ? classes.Heavy : classes.Light, HitStopSettings.IsMelee(hit.Weapon) ? secondsToImpact : 0f);
                break;
            case CounterLanded landed when ShakesOnCounters && landed.PlayerId == playerId:
                Start(Countered, 0f);
                break;
            case PlayerHit hurt when hurt.PlayerId == playerId && hurt.Damage > 0:
                Start(hurt.Damage >= balance.HeavyDamage ? balance.Taken.Heavy : balance.Taken.Light, 0f);
                break;
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events.</summary>
    public void Step(float frameSeconds)
    {
        var wait = MathF.Min(_lead, frameSeconds);
        _lead -= wait;
        _age += frameSeconds - wait;
        if (_age >= _seconds)
        {
            _radians = 0f;
        }
    }

    /// <summary>
    /// The turn of the camera as (right, up) in radians - add it to the looking direction. <paramref name="strength"/> is the
    /// setting of the player, 0 to 1: exactly zero at 0 (off). The turn dies down with the square of the time left.
    /// </summary>
    public Vector2 Offset(float strength)
    {
        strength = Math.Clamp(strength, 0f, 1f);
        if (strength <= 0f || !IsActive || _lead > 0f)
        {
            return Vector2.Zero;
        }

        return new Vector2(MathF.Sin(_age * 62f), MathF.Cos(_age * 47f) * 0.6f) * (Remaining * strength);
    }

    /// <summary>The strength still left in radians: dies down with the square of the time left.</summary>
    private float Remaining => _radians * (1f - (_age / _seconds)) * (1f - (_age / _seconds));

    private void Start(HitShakeStep step, float lead)
    {
        if (step.Radians <= 0f || step.Seconds <= 0f)
        {
            return;
        }

        // A shake that is still stronger than the new one goes on (a volley of pellets must not add up).
        var running = IsActive ? Remaining : 0f;
        if (step.Radians < running)
        {
            return;
        }

        _radians = step.Radians;
        _seconds = step.Seconds;
        _lead = MathF.Max(0f, lead);
        _age = 0f;
    }
}
