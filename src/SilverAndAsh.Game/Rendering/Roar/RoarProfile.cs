namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// How one roar looks (issue #1240): the rings of the pressure wave, thin hoops in the room that run from the mouth, the dust and chips from the ceiling, the dust
/// wave at the feet and the trembling of the camera. All times in seconds from the start of the roar, all sizes in metres. The values are the variant B of the trial piece (design/proben/effekte/gorm-bruellen-1230/) and
/// provisional until the play test: thickness of the rings and strength of the shake are the knobs. Only the roar of the phase change
/// has an effect (issue #1240); later charges come without a roar.
/// Presentation only: nothing here reaches the rules.
/// </summary>
internal sealed record RoarProfile
{
    /// <summary>The roar into phase 2: eight rings of two thin walls every seventh of a second, thin, with dust, chips, a dust wave and a strong shake.</summary>
    public static RoarProfile Phase2 { get; } = new();

    /// <summary>The roar time the default values are cut for (seconds, <c>gorm.roarTime</c> of the balance at the time of the first build).</summary>
    public const float DefaultRoarSeconds = 1.5f;

    /// <summary>How many rings leave the mouth in one roar.</summary>
    public const int RingCount = 8;

    /// <summary>The jaw is wide open from this share of the roar's progress (about 27 %, from the roar animation of issue #1241): the first ring leaves then, not before.</summary>
    public float RingsFromShare { get; init; } = 0.27f;

    /// <summary>The roar itself ends at this share of the progress (about 86.5 %); the last ring leaves then, none during the way back to rest.</summary>
    public float RingsToShare { get; init; } = 0.865f;

    /// <summary>How long the roar lasts (<c>gorm.roarTime</c>); a roar that stops before it is cut short, one that stops at its end runs out in full.</summary>
    public float RoarSeconds { get; init; } = DefaultRoarSeconds;

    /// <summary>When each ring leaves the mouth (seconds after the roar began): eight rings evenly between the two shares of <see cref="DefaultRoarSeconds"/>; <see cref="ForRoarSeconds"/> sets them for the real roar time.</summary>
    public IReadOnlyList<float> RingStarts { get; init; } = StartsFor(DefaultRoarSeconds, 0.27f, 0.865f);

    /// <summary>
    /// The same roar cut for a roar of <paramref name="roarSeconds"/> (<c>gorm.roarTime</c>): the rings, the shake, the dust and the waves at the feet
    /// keep their place in the progress of the roar, so the effect goes along when the roar gets longer or shorter. Presentation only.
    /// </summary>
    public RoarProfile ForRoarSeconds(float roarSeconds)
    {
        var seconds = MathF.Max(0.1f, roarSeconds);
        var scale = seconds / DefaultRoarSeconds;
        var starts = StartsFor(seconds, RingsFromShare, RingsToShare);
        return this with
        {
            RoarSeconds = seconds,
            RingStarts = starts,
            ShakeStart = starts[0],
            RiseSeconds = RiseSeconds * scale,
            DebrisFrom = DebrisFrom * scale,
            DebrisTo = DebrisTo * scale,
            FloorWaves = [.. FloorWaves.Select(start => start * scale)],
        };
    }

    private static float[] StartsFor(float roarSeconds, float fromShare, float toShare)
    {
        var starts = new float[RingCount];
        for (var i = 0; i < RingCount; i++)
        {
            starts[i] = roarSeconds * (fromShare + ((toShare - fromShare) * i / (RingCount - 1)));
        }

        return starts;
    }

    /// <summary>How long a ring lives; it thins and darkens step by step until it is gone.</summary>
    public float RingSeconds { get; init; } = 1.1f;

    /// <summary>How fast a ring travels from the mouth along his looking direction at first (metres per second); it slows by 30 % over its life; 16 m/s carries it about 12 m in its 1.1 s, like variant B of the trial piece.</summary>
    public float RingSpeed { get; init; } = 16f;

    /// <summary>Radius of a ring at the mouth, in metres.</summary>
    public float RingStartRadius { get; init; } = 0.6f;

    /// <summary>How much the radius grows per metre the ring has travelled (0.6 = a cone of about 31 degrees): the wave widens like a shell.</summary>
    public float RingSpread { get; init; } = 0.6f;

    /// <summary>Depth of a ring along its way, in metres at the start (first knob); it thins to 40 % over its life.</summary>
    public float RingThickness { get; init; } = 0.9f;

    /// <summary>Width of the band of a ring (how far it reaches inwards from its radius), in metres: after the verdict "more subtle" thinner than the 4 pixels of variant B.</summary>
    public float RingWidth { get; init; } = 0.15f;

    /// <summary>Distance from the eye in metres from which a ring has its full width; closer, the band gets narrower.</summary>
    public float RingNearMetres { get; init; } = 8f;

    /// <summary>The smallest share of its width a ring keeps right in front of the eye.</summary>
    public float RingNearShare { get; init; } = 0.5f;

    /// <summary>How much of its width a ring loses over its life (0.5: half as wide at the end).</summary>
    public float RingThinning { get; init; } = 0.5f;

    /// <summary>How many corners one ring has.</summary>
    public int RingSegments { get; init; } = 28;

    /// <summary>When Gorm stops roaring, rings that have travelled less than this far (metres) vanish at once so nothing covers him as he charges.</summary>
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
    public IReadOnlyList<float> FloorWaves { get; init; } = [0.405f, 0.80f];

    /// <summary>The camera starts to tremble this long after the roar began (with the first ring: 0.405 s at the default roar time, as the first of <see cref="RingStarts"/>).</summary>
    public float ShakeStart { get; init; } = 0.405f;

    /// <summary>How long the camera trembles; the strength falls with the root of the time left (like the quake of a stone).</summary>
    public float ShakeSeconds { get; init; } = 2.2f;

    /// <summary>The strongest turn of the camera in radians, at full shake strength (second knob; a hit's jolt is 0.035).</summary>
    public float ShakeRadians { get; init; } = 0.030f;

    /// <summary>The mouth when the jaw has just come wide open (issue #1245): height above his feet and how far in front of them, measured at the jaw tip of the roar pose of <c>GormRoar</c> (a test holds the two together).</summary>
    public (float Height, float Forward) MouthRest { get; init; } = (2.64f, -0.12f);

    /// <summary>The mouth while he holds the roar: a little further forward, as the head settles back (the same measurement).</summary>
    public (float Height, float Forward) MouthUp { get; init; } = (2.66f, -0.03f);

    /// <summary>How long the mouth takes to go from <see cref="MouthRest"/> to <see cref="MouthUp"/>.</summary>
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
