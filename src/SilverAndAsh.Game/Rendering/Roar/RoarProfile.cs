namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// How one roar looks (issue #1240): the rings of shaken air from the mouth, the dust and chips from the ceiling, the dust
/// wave at the feet and the trembling of the camera. All times in seconds from the start of the roar, all sizes in metres or
/// whole picture pixels. The values are the variant B of the trial piece (design/proben/effekte/gorm-bruellen-1230/) and
/// provisional until the play test: thickness of the rings and strength of the shake are the knobs. Only the roar of the phase change
/// has an effect (issue #1240); later charges come without a roar.
/// Presentation only: nothing here reaches the rules.
/// </summary>
internal sealed record RoarProfile
{
    /// <summary>The roar into phase 2: five rings every quarter second, broad, with dust, chips, a dust wave and a strong shake.</summary>
    public static RoarProfile Phase2 { get; } = new();

    /// <summary>When each ring leaves the mouth (seconds after the roar began).</summary>
    public IReadOnlyList<float> RingStarts { get; init; } = [0.30f, 0.55f, 0.80f, 1.05f, 1.30f];

    /// <summary>How long a ring lives; it shrinks and loses its push in whole steps until it is gone.</summary>
    public float RingSeconds { get; init; } = 1.1f;

    /// <summary>How fast a ring runs outwards at first (metres per second); it slows by a third over its life.</summary>
    public float RingSpeed { get; init; } = 7f;

    /// <summary>Thickness of a ring at the start, in metres of the world at the mouth's distance (first knob).</summary>
    public float RingThickness { get; init; } = 0.95f;

    /// <summary>How far the picture inside a new ring is pushed outwards, in picture pixels; falls to 0 over the ring's life.</summary>
    public int Displacement { get; init; } = 8;

    /// <summary>Width of the bright outer edge of a ring, in picture pixels.</summary>
    public int EdgePixels { get; init; } = 4;

    /// <summary>Width of the veil (every second pixel bright) inside the edge, as a share of the ring's thickness.</summary>
    public float HazeShare { get; init; } = 0.45f;

    /// <summary>Width of the dark inner edge, in picture pixels; 0 = none.</summary>
    public int EchoPixels { get; init; } = 3;

    /// <summary>When Gorm stops roaring, rings smaller than this (metres) vanish at once so nothing covers him as he charges.</summary>
    public float ClearOfGormRadius { get; init; } = 4f;

    /// <summary>Pieces of dust that fall from the ceiling.</summary>
    public int Dust { get; init; } = 80;

    /// <summary>Chips of stone that fall, bounce and lie for a moment.</summary>
    public int Chips { get; init; } = 16;

    /// <summary>The falling starts at random times between these two moments.</summary>
    public float DebrisFrom { get; init; } = 14f / 60f;

    /// <summary>See <see cref="DebrisFrom"/>.</summary>
    public float DebrisTo { get; init; } = 100f / 60f;

    /// <summary>When the dust waves leave Gorm's feet; each is 30 pieces running outwards.</summary>
    public IReadOnlyList<float> FloorWaves { get; init; } = [0.30f, 0.80f];

    /// <summary>The camera starts to tremble this long after the roar began (with the first ring).</summary>
    public float ShakeStart { get; init; } = 0.30f;

    /// <summary>How long the camera trembles; the strength falls with the root of the time left (like the quake of a stone).</summary>
    public float ShakeSeconds { get; init; } = 2.2f;

    /// <summary>The strongest turn of the camera in radians, at full shake strength (second knob; a hit's jolt is 0.035).</summary>
    public float ShakeRadians { get; init; } = 0.030f;

    /// <summary>The mouth while he stands: height above his feet and how far in front of them (<c>BodyParts</c> of the placeholder).</summary>
    public (float Height, float Forward) MouthRest { get; init; } = (2.8f, 0.7f);

    /// <summary>The mouth when he has risen and tipped his head back.</summary>
    public (float Height, float Forward) MouthUp { get; init; } = (3.3f, 0.5f);

    /// <summary>How long he takes to rise from <see cref="MouthRest"/> to <see cref="MouthUp"/>.</summary>
    public float RiseSeconds { get; init; } = 0.5f;

    /// <summary>The seconds after which nothing of this roar is left: the last ring, the last debris, the end of the shake.</summary>
    public float TotalSeconds
    {
        get
        {
            var rings = RingStarts.Count == 0 ? 0f : RingStarts.Max() + RingSeconds;
            var debris = DebrisTo + (RoarEffect.LongestDebrisTicks / 60f);
            var waves = FloorWaves.Count == 0 ? 0f : FloorWaves.Max() + (40f / 60f);
            return MathF.Max(MathF.Max(rings, debris), MathF.Max(waves, ShakeStart + ShakeSeconds));
        }
    }
}
