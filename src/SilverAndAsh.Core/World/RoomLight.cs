using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// What stands there and shines (issue #1409). Colour, strength, reach and flicker of each kind are picture data
/// (<c>Presentation.RoomLightLooks</c>): a new kind is one more value here and one more line there.
/// </summary>
public enum RoomLightKind
{
    /// <summary>A torch on the wall.</summary>
    Torch,

    /// <summary>A stand with candles.</summary>
    Candelabrum,

    /// <summary>A brazier: embers and flames in a bowl.</summary>
    Brazier,

    /// <summary>A fireplace.</summary>
    Fireplace,
}

/// <summary>
/// A fixed light of a level (issue #1409): where it is and what it is. Part of the level like the columns
/// (<see cref="Level.WithLights"/>, <see cref="Level.Lights"/>); walls stop its light, so it lights only what it can see.
/// </summary>
/// <param name="Position">Where the light comes from, in metres: the flame, not the foot of the stand.</param>
/// <param name="Kind">What shines.</param>
/// <param name="Phase">Shifts the flicker of this light against another one at the same place; 0 is fine.</param>
public readonly record struct RoomLight(Vector3 Position, RoomLightKind Kind, int Phase = 0)
{
    /// <summary>Metres a light keeps from the walls at least, so its wandering flame never goes into one.</summary>
    public const float Clearance = 0.05f;

    /// <summary>The most lights one level holds (the picture stores the number of a light in one byte).</summary>
    public const int MostPerLevel = 254;
}
