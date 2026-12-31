using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>The weak spot of the crypt warden (issue #1802): the open wound on his back.</summary>
public sealed partial class CryptWarden
{
    private readonly WardenWound _wound = new();

    /// <summary>The middle of the wound on his back in world coordinates, where it is drawn: it goes along with his poses.</summary>
    public Vector3 WoundMiddle => Vector3.Transform(WardenWound.Middle, _wound.TorsoOf(this));

    /// <summary>The way his chest looks as he is drawn (length 1): the wound can be hit only by what flies this way.</summary>
    public Vector3 ChestFacing => Vector3.TransformNormal(Vector3.UnitZ, _wound.TorsoOf(this));

    internal WardenWound Wound => _wound;

    /// <summary>A shot or knife that goes on into the wound hits it; everywhere else his armour leaves no weak spot, the head neither.</summary>
    public HitZone ZoneAlong(Vector3 point, Vector3 direction, float clear) =>
        _wound.TakesShot(this, point, direction, clear) ? HitZone.Wound : HitZone.Body;

    /// <summary>A blow of a player who looks at the wound hits it (<see cref="CryptWardenBalance.WoundBlowMargin"/>).</summary>
    public HitZone ZoneOfBlow(Vector3 eye, Vector3 direction) =>
        _wound.TakesBlow(this, eye, direction, _values.WoundBlowMargin) ? HitZone.Wound : HitZone.Body;
}
