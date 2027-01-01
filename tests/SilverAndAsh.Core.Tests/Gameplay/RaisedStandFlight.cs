using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// One jump from the floor onto or over a prop while an attack comes (issue #1780): played tick by tick with real inputs.
/// </summary>
/// <param name="Hit">The attack hit the player.</param>
/// <param name="Grazed">On the way up the feet met the edge of the prop and were lifted onto it, still flying upwards.</param>
/// <param name="Stood">The player came to stand - on the prop or behind it on the floor - before the hit or the end.</param>
public sealed record RaisedStandFlight(bool Hit, bool Grazed, bool Stood)
{
    /// <summary>
    /// The player takes off <paramref name="lead"/> ticks before the attack lands on somebody standing still, walks forward
    /// (+Z) from <paramref name="runUp"/> ticks before that, and either goes on <paramref name="over"/> the prop or stops above it.
    /// </summary>
    public static RaisedStandFlight Play(
        GameWorld world, Prop prop, int landsAt, int lead, int runUp, bool over, Func<GameWorld, bool> hits, int after = 10)
    {
        var (player, takeOff) = (world.Player, landsAt - lead);
        var (grazed, stood) = (false, false);
        for (var tick = 0; tick <= landsAt + after; tick++)
        {
            var forward = tick >= takeOff - runUp && (over || player.Position.Z < prop.Centre.Y);
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, forward ? 1f : 0f), Jump = tick == takeOff });
            grazed |= tick >= takeOff && player.IsGrounded && player.Velocity.Y > 0f;
            stood |= tick > takeOff && player.IsGrounded && player.Velocity.Y <= 0f;
            if (hits(world))
            {
                return new(true, grazed, stood);
            }
        }

        return new(false, grazed, stood);
    }
}
