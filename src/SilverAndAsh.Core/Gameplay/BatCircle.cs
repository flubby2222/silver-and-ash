using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The circle a <see cref="Bat"/> flies round its target: which way it goes from any place. What stands in its way is up to
/// <see cref="BatBoxes"/>.
/// </summary>
/// <param name="Middle">Where its target stands.</param>
/// <param name="Radius">How far from it the bat flies (m).</param>
/// <param name="Direction">Which way round: +1 or -1.</param>
/// <param name="Speed">How fast it goes along the circle (m/s).</param>
internal readonly record struct BatCircle(Vector3 Middle, float Radius, float Direction, float Speed)
{
    /// <summary>The velocity at <paramref name="place"/> along the circle, plus a pull back onto it when too close or too far.</summary>
    public Vector3 VelocityAt(Vector3 place)
    {
        var offset = (place - Middle) with { Y = 0f };
        var distance = offset.Length();
        var outward = distance > 0.01f ? offset / distance : Vector3.UnitX;
        var along = new Vector3(-outward.Z, 0f, outward.X) * Direction;
        return along * Speed + outward * ((Radius - distance) * 2f);
    }
}
