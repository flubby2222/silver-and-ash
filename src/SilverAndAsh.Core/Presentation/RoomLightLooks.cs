using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How the flame of a light moves (<see cref="LightFlicker"/>).</summary>
public enum LightFlickerKind
{
    /// <summary>The flames of a candle stand: quiet, in the steps of their drawn poses.</summary>
    Candles,

    /// <summary>An open fire on the wall or in a bowl: restless, its middle wandering.</summary>
    Fire,
}

/// <summary>How a kind of light shines (issue #1409): its colour, strength, reach, flicker and how little a surface must face it.</summary>
/// <param name="Colour">The light's colour, each channel 0..1.</param>
/// <param name="Strength">The share of a surface's own colour the light adds right at the source.</param>
/// <param name="Reach">Metres at which the light has died away.</param>
/// <param name="Wrap">0..1: how much light a surface gets that does not face the source (0: none).</param>
/// <param name="Flicker">How it moves.</param>
public sealed record RoomLightLook(Vector3 Colour, float Strength, float Reach, float Wrap, LightFlickerKind Flicker);

/// <summary>The table of the lights of a room (issue #1409). Art Bible, "Feuer": brass and gold, soft fall, no rings.</summary>
public static class RoomLightLooks
{
    /// <summary>Messing 5 of the main palette (214, 170, 64), normalised to 1 - the colour of fire light.</summary>
    public static Vector3 FireColour { get; } = new(1f, 0.794f, 0.299f);

    /// <summary>The farthest any light of the table may reach: the shader steps through the cells on the way to it.</summary>
    public const float FarthestReach = 8f;

    // The candle stand is the accepted trial piece (issue #1419: 3.2 m, 0.8). Torch, brazier and fireplace are
    // provisional until their pieces are built in (issues #855, #1542); only their flicker is decided (art bible).
    private static readonly IReadOnlyDictionary<RoomLightKind, RoomLightLook> Looks = new Dictionary<RoomLightKind, RoomLightLook>
    {
        [RoomLightKind.Torch] = new(FireColour, 1.2f, 4.5f, 0.35f, LightFlickerKind.Fire),
        [RoomLightKind.Candelabrum] = new(FireColour, 0.8f, 3.2f, 0f, LightFlickerKind.Candles),
        [RoomLightKind.Brazier] = new(FireColour, 1.2f, 4.5f, 0.35f, LightFlickerKind.Fire),
        [RoomLightKind.Fireplace] = new(FireColour, 1.2f, 5.5f, 0.35f, LightFlickerKind.Fire),
    };

    /// <summary>The look of <paramref name="kind"/>.</summary>
    public static RoomLightLook Of(RoomLightKind kind) => Looks[kind];
}
