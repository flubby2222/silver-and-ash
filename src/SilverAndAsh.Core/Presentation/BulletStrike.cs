using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The colour step of a part of a bullet strike; <see cref="BulletStrike.Colour"/> says which palette colour it is.</summary>
public enum StrikeShade
{
    /// <summary>A fresh spark, the brightest warm step (Messing/Gold 7).</summary>
    SparkWhite,

    /// <summary>A spark a little older (Messing/Gold 6).</summary>
    SparkLight,

    /// <summary>A cooling spark (Messing/Gold 5).</summary>
    SparkGold,

    /// <summary>The last of a spark before it goes out (Messing/Gold 3).</summary>
    SparkEmber,

    /// <summary>Dust just thrown up (Stein 13).</summary>
    DustLight,

    /// <summary>Dust settling (Stein 11).</summary>
    DustMiddle,

    /// <summary>Dust that is thinning (Stein 8).</summary>
    DustDark,

    /// <summary>A splinter of stone, young (Stein 14).</summary>
    ChipLight,

    /// <summary>A splinter of stone, older (Stein 11).</summary>
    ChipDark,

    /// <summary>The wide flash on the surface (Messing/Gold 6).</summary>
    FlashOuter,

    /// <summary>The flash's bright core (Messing/Gold 7).</summary>
    FlashInner,

    /// <summary>The darkest middle of the hole (Stein 0).</summary>
    HoleCore,

    /// <summary>The dark crack around the middle (Stein 1).</summary>
    HoleCrack,

    /// <summary>The broken edge of the hole (Stein 4).</summary>
    HoleEdge,

    /// <summary>A chipped fleck of stone around the hole, lighter than the wall (Stein 11).</summary>
    HoleFleck,
}

/// <summary>One hard square of a strike in the world: its centre in world metres, its side in metres and its colour step.</summary>
public readonly record struct StrikeSquare(Vector3 Centre, float Size, StrikeShade Shade);

/// <summary>
/// The spark strike of a bullet in stone (issue #858, probe C "Funkenschlag" of issue #852 in design/proben/effekte/kugeleinschlag/):
/// a flat flash on the surface for two ticks, a fan of sparks running along the surface, a little dust, two splinters, a
/// short warm light on the surroundings - and a hole that stays for a while. All of it a calculation in ticks and metres
/// without any drawing; the game draws the squares. The strike is set into the world once, at the place and the normal of the
/// hit, and stays there whatever the player does afterwards. Time is the real time of the frames, as for the muzzle blast.
/// The random numbers come from a seed (no static state); the same seed gives the same strike.
/// </summary>
public sealed class BulletStrike
{
    /// <summary>How many ticks the flash shows (33 ms).</summary>
    public const int FlashTicks = 2;

    /// <summary>The sparks of the fan (the probe has nine).</summary>
    public const int SparkCount = 9;

    /// <summary>The squares of dust (the probe has four).</summary>
    public const int DustCount = 4;

    /// <summary>The splinters of stone (the probe has two).</summary>
    public const int ChipCount = 2;

    /// <summary>All the moving squares of one strike: sparks, dust, splinters.</summary>
    public const int ParticleCount = SparkCount + DustCount + ChipCount;

    /// <summary>The last tick that can still show a moving square: the longest spark lives 30 ticks (0.5 s), as in the probe.</summary>
    public const int EffectLastTick = 29;

    /// <summary>The squares of the hole (see <see cref="HoleSquares"/>).</summary>
    public const int HoleSquareCount = 13;

    /// <summary>
    /// The first tick the hole shows (the probe's, after the flash has begun). The hole stays until <see cref="HoleLastTick"/>.
    /// </summary>
    public const int HoleFirstTick = 1;

    /// <summary>
    /// The last tick of the hole: 720 ticks = 12 s. A hole that vanished after the 6 s of the plain mark before felt like a
    /// blink, a hole that stays for good would fill a hall; at most <see cref="BulletStrikes.MaxStrikes"/> stand at once anyway.
    /// </summary>
    public const int HoleLastTick = 719;

    /// <summary>
    /// How far in front of the hit the light of the strike stands, in metres, so that the surface itself is lit most strongly
    /// at the place of the hit but not at an infinite point.
    /// </summary>
    public const float LightLift = 0.1f;

    /// <summary>
    /// The world distance, in metres, at which the light of the strike has died away: the probe's radius 1.5 m (the muzzle's
    /// light, 2.5 m, is the bigger one: it is the shot, this is only a spark on a wall).
    /// </summary>
    public const float LightReach = 1.5f;

    /// <summary>The steps the light falls in (eighths, as for the muzzle blast and for the shader).</summary>
    public const float LightSteps = 8f;

    // How strongly the surroundings light up in ticks 0 to 3: the share of their own colour added in the middle (probe C).
    private static readonly float[] LightByTick = [0.75f, 0.45f, 0.20f, 0.07f];

    // The flash, per tick: layers of (half width along the surface, half height across it, shade). Rhombus, wide and flat.
    private static readonly (float Width, float Height, StrikeShade Shade)[][] Flash =
    [
        [(0.22f, 0.06f, StrikeShade.FlashOuter), (0.13f, 0.035f, StrikeShade.FlashInner)],
        [(0.11f, 0.03f, StrikeShade.FlashOuter)],
    ];

    // The colour steps of the moving squares by age, young to old.
    private static readonly StrikeShade[] SparkRamp = [StrikeShade.SparkWhite, StrikeShade.SparkLight, StrikeShade.SparkGold, StrikeShade.SparkEmber];
    private static readonly StrikeShade[] DustRamp = [StrikeShade.DustLight, StrikeShade.DustMiddle, StrikeShade.DustDark];
    private static readonly StrikeShade[] ChipRamp = [StrikeShade.ChipLight, StrikeShade.ChipDark];

    // The hole: (across, up, side, lift, shade) in metres on the surface, at a quarter turn the seed chooses. A dark middle in a
    // plus of cracks, broken edges at the corners and lighter flecks around: no single square (the plain mark before was one, 61
    // pixels wide at a shot from 0.35 m). The lifts differ a little so that the later squares stand over the earlier ones.
    private static readonly (float Across, float Up, float Size, float Lift, StrikeShade Shade)[] Hole =
    [
        (0f, 0f, 0.030f, 0.0130f, StrikeShade.HoleCore),
        (0.030f, 0f, 0.030f, 0.0110f, StrikeShade.HoleCrack),
        (-0.030f, 0.004f, 0.030f, 0.0110f, StrikeShade.HoleCrack),
        (0.004f, 0.030f, 0.030f, 0.0110f, StrikeShade.HoleCrack),
        (-0.004f, -0.030f, 0.030f, 0.0110f, StrikeShade.HoleCrack),
        (0.046f, -0.034f, 0.020f, 0.0090f, StrikeShade.HoleEdge),
        (-0.048f, 0.034f, 0.022f, 0.0090f, StrikeShade.HoleEdge),
        (0.034f, 0.050f, 0.020f, 0.0090f, StrikeShade.HoleEdge),
        (-0.034f, -0.050f, 0.020f, 0.0090f, StrikeShade.HoleEdge),
        (0.066f, 0.018f, 0.014f, 0.0080f, StrikeShade.HoleFleck),
        (-0.064f, -0.020f, 0.014f, 0.0080f, StrikeShade.HoleFleck),
        (0.020f, -0.066f, 0.014f, 0.0080f, StrikeShade.HoleFleck),
        (-0.022f, 0.064f, 0.014f, 0.0080f, StrikeShade.HoleFleck),
    ];

    /// <summary>
    /// The colours of the strike: name, ramp of the main palette, colour, in the order of <see cref="StrikeShade"/>. Every one is
    /// a step of its ramp (checked by a test against assets/palette/hauptpalette.json).
    /// </summary>
    public static IReadOnlyList<(string Name, string Ramp, (byte R, byte G, byte B) Colour)> Colours { get; } =
    [
        ("strike spark white", EffectColours.Brass, (238, 228, 160)),
        ("strike spark light", EffectColours.Brass, (227, 202, 111)),
        ("strike spark gold", EffectColours.Brass, (214, 170, 64)),
        ("strike spark ember", EffectColours.Brass, (149, 100, 39)),
        ("strike dust light", EffectColours.Stone, (140, 120, 129)),
        ("strike dust middle", EffectColours.Stone, (123, 105, 113)),
        ("strike dust dark", EffectColours.Stone, (95, 81, 88)),
        ("strike chip light", EffectColours.Stone, (151, 127, 137)),
        ("strike chip dark", EffectColours.Stone, (123, 105, 113)),
        ("strike flash outer", EffectColours.Brass, (227, 202, 111)),
        ("strike flash inner", EffectColours.Brass, (238, 228, 160)),
        ("strike hole core", EffectColours.Stone, (16, 11, 20)),
        ("strike hole crack", EffectColours.Stone, (38, 34, 40)),
        ("strike hole edge", EffectColours.Stone, (61, 52, 56)),
        ("strike hole fleck", EffectColours.Stone, (123, 105, 113)),
    ];

    private readonly Particle[] _particles = new Particle[ParticleCount];
    private readonly int _holeShown = (1 << HoleSquareCount) - 1;
    private float _seconds;
    private bool _fresh = true;

    /// <summary>
    /// Makes a strike at <paramref name="point"/> on a surface facing <paramref name="normal"/>, with its random numbers from
    /// <paramref name="seed"/>. <paramref name="sparksOnly"/>: an attack bouncing off a body (issue #1584) - flash, sparks
    /// and light, but no stone dust, splinters or hole.
    /// </summary>
    public BulletStrike(Vector3 point, Vector3 normal, uint seed, bool sparksOnly = false)
    {
        SparksOnly = sparksOnly;
        Point = point;
        Normal = normal.LengthSquared() > 1e-8f ? Vector3.Normalize(normal) : Vector3.UnitY;
        Seed = seed;

        // The axes on the surface: "up" is straight up on a wall, and towards +z on a floor or a ceiling (which have no up).
        var reference = MathF.Abs(Normal.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
        Up = Vector3.Normalize(reference - (Normal * Vector3.Dot(reference, Normal)));
        Across = Vector3.Cross(Up, Normal);

        var dice = new Dice(seed);
        MakeParticles(ref dice);
        HoleTurn = (int)(dice.Next() * 4f) & 3;
    }

    /// <summary>A strike where <paramref name="place"/> puts it: only the squares of the hole that lie on surface there.</summary>
    public BulletStrike(MarkPlace place, uint seed)
        : this((place ?? throw new ArgumentNullException(nameof(place))).Point, place.Normal, seed)
    {
        Place = place;
        Span<StrikeSquare> squares = stackalloc StrikeSquare[HoleSquareCount];
        FillHole(squares);
        for (var index = 0; index < HoleSquareCount; index++)
        {
            var onSurface = squares[index].Centre - (Normal * Hole[index].Lift);
            if (!place.Supports(onSurface))
            {
                _holeShown &= ~(1 << index);
            }
        }
    }

    /// <summary>Where the picture put the strike; null for one made from a point and a normal.</summary>
    public MarkPlace? Place { get; }

    /// <summary>Whether this strike is only flash and sparks (no dust, splinters or hole).</summary>
    public bool SparksOnly { get; }

    /// <summary>The place of the hit in the world, in metres.</summary>
    public Vector3 Point { get; }

    /// <summary>The surface's normal, a unit vector pointing out of the stone.</summary>
    public Vector3 Normal { get; }

    /// <summary>Straight up on the surface (on a floor or a ceiling: towards +z), a unit vector in the surface.</summary>
    public Vector3 Up { get; }

    /// <summary>Along the surface, across <see cref="Up"/> (a quarter turn from it around the normal), a unit vector.</summary>
    public Vector3 Across { get; }

    /// <summary>The seed the random numbers of this strike come from.</summary>
    public uint Seed { get; }

    /// <summary>How many quarter turns the hole is turned (0 to 3), from the seed.</summary>
    public int HoleTurn { get; }

    /// <summary>The tick of the strike (0 is the hit's own tick).</summary>
    public int Tick { get; private set; }

    /// <summary>Whether sparks, dust or the flash are still to be shown.</summary>
    public bool IsActive => Tick <= EffectLastTick;

    /// <summary>Whether the hole is still there (the strike is removed when it is not).</summary>
    public bool HasHole => !SparksOnly && Tick >= HoleFirstTick && Tick <= HoleLastTick;

    /// <summary>Whether there is anything left to show of this strike, the hole included.</summary>
    public bool IsAlive => Tick <= (SparksOnly ? EffectLastTick : HoleLastTick) && (Place?.IsStillThere ?? true);

    /// <summary>The palette colour of <paramref name="shade"/>.</summary>
    public static (byte R, byte G, byte B) Colour(StrikeShade shade) => Colours[(int)shade].Colour;

    /// <summary>How strongly the surroundings light up in <paramref name="tick"/> (0 to 3): 0.75, 0.45, 0.20, 0.07, then 0.</summary>
    public static float LightStrengthAt(int tick) => tick >= 0 && tick < LightByTick.Length ? LightByTick[tick] : 0f;

    /// <summary>
    /// How much of the light's strength a place <paramref name="distance"/> metres from the light's centre gets (0 to 1): the
    /// square of the way left to <see cref="LightReach"/>, rounded to eighths. The shader has the same formula (<c>strikeGlow</c>
    /// in assets/shaders/level.fs).
    /// </summary>
    public static float LightFall(float distance)
    {
        var fall = MathF.Pow(Math.Clamp(1f - (distance / LightReach), 0f, 1f), 2f);
        return MathF.Floor((fall * LightSteps) + 0.5f) / LightSteps;
    }

    /// <summary>How strongly this strike lights up the surroundings now (0 once it has died away).</summary>
    public float LightStrength => LightStrengthAt(Tick);

    /// <summary>Where the light of this strike stands: a little in front of the hit.</summary>
    public Vector3 LightPosition => Point + (Normal * LightLift);

    /// <summary>Lets <paramref name="frameSeconds"/> pass. The frame in which the strike is made is its tick 0, so its first step does not count.</summary>
    public void Step(float frameSeconds)
    {
        if (_fresh)
        {
            _fresh = false;
            return;
        }

        _seconds += frameSeconds;
        Tick = (int)MathF.Floor((_seconds / SimulationClock.SecondsPerTick) + 0.001f);
    }

    /// <summary>
    /// Fills <paramref name="corners"/> (at least four) with the flat flash of <paramref name="layer"/> (0: wide, 1: core) in this
    /// tick, a rhombus lying on the surface, and returns its shade; null when this tick shows no such layer.
    /// </summary>
    public StrikeShade? FlashLayer(int layer, Vector3 eye, Span<Vector3> corners)
    {
        if (Tick < 0 || Tick >= Flash.Length || layer < 0 || layer >= Flash[Tick].Length)
        {
            return null;
        }

        var (width, height, shade) = Flash[Tick][layer];
        var reduction = FlashReduction(Vector3.Distance(eye, Point), width);
        width *= reduction;
        height *= reduction;
        var centre = Point + (Normal * FlashLift);
        corners[0] = centre - (Across * width);
        corners[1] = centre + (Up * height);
        corners[2] = centre + (Across * width);
        corners[3] = centre - (Up * height);
        return shade;
    }

    /// <summary>
    /// How much of its size the flash keeps when the eye is <paramref name="distance"/> metres from it (0 to 1): from close by
    /// it is no wider than <see cref="MaxFlashShare"/> of that distance, so that a shot with the nose at the wall shows no
    /// light-yellow area as big as the picture (at 0.35 m the plain flash was 670 pixels wide).
    /// </summary>
    public static float FlashReduction(float distance, float halfWidth) => halfWidth <= 0f ? 1f : MathF.Min(1f, distance * MaxFlashShare / halfWidth);

    /// <summary>The widest half width of the flash as a share of the eye's distance (0.11: 38 pixels at 480 lines, as the probe's flash seen from 4 m has at most 19).</summary>
    public const float MaxFlashShare = 0.11f;

    /// <summary>
    /// The side of a moving square seen from <paramref name="distance"/> metres: no bigger than <see cref="MaxSquareShare"/> of
    /// that distance (12 pixels at 480 lines), so that the dust and the sparks of a shot from 0.35 m do not become blocks.
    /// </summary>
    public static float SquareSide(float size, float distance) => MathF.Min(size, distance * MaxSquareShare);

    /// <summary>The biggest side of a moving square as a share of the eye's distance (0.035: about 12 pixels at 480 lines and a field of view of 70 degrees).</summary>
    public const float MaxSquareShare = 0.035f;

    /// <summary>How far above the surface the flash lies, in metres (it must not sink into the stone).</summary>
    public const float FlashLift = 0.016f;

    /// <summary>
    /// Fills <paramref name="squares"/> (at least <see cref="ParticleCount"/> long) with the moving squares of this tick in the
    /// order they are painted, the later over the earlier: dust, splinters, sparks. Returns how many there are.
    /// </summary>
    public int Squares(Vector3 eye, Span<StrikeSquare> squares)
    {
        if (!IsActive)
        {
            return 0;
        }

        var count = 0;
        foreach (var kind in PaintOrder)
        {
            foreach (var particle in _particles)
            {
                if (particle.Kind == kind && (!SparksOnly || kind == StrikeKind.Spark) && particle.SquareAt(this, Tick) is { } square)
                {
                    squares[count++] = square with { Size = SquareSide(square.Size, Vector3.Distance(eye, square.Centre)) };
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Fills <paramref name="squares"/> (at least <see cref="HoleSquareCount"/> long) with the squares of the hole, flat on the
    /// surface, the later over the earlier; returns how many there are (0 when there is no hole yet or any more).
    /// </summary>
    public int HoleSquares(Span<StrikeSquare> squares)
    {
        if (!HasHole)
        {
            return 0;
        }

        Span<StrikeSquare> all = stackalloc StrikeSquare[HoleSquareCount];
        FillHole(all);
        var count = 0;
        for (var index = 0; index < all.Length; index++)
        {
            if ((_holeShown & (1 << index)) != 0)
            {
                squares[count++] = all[index];
            }
        }

        return count;
    }

    private void FillHole(Span<StrikeSquare> squares)
    {
        for (var index = 0; index < Hole.Length; index++)
        {
            var (across, up, size, lift, shade) = Hole[index];
            for (var turn = 0; turn < HoleTurn; turn++)
            {
                (across, up) = (-up, across);
            }

            squares[index] = new StrikeSquare(Point + (Across * across) + (Up * up) + (Normal * lift), size, shade);
        }
    }

    private static readonly StrikeKind[] PaintOrder = [StrikeKind.Dust, StrikeKind.Chip, StrikeKind.Spark];

    private void MakeParticles(ref Dice dice)
    {
        var index = 0;

        // The fan of sparks (probe C): to the left and the right along the surface, a flat spread, a little away from it.
        for (var spark = 0; spark < SparkCount; spark++)
        {
            var angle = (dice.Between(-25f, 25f) + (spark % 2 == 1 ? 0f : 180f)) * MathF.PI / 180f;
            var speed = dice.Between(1.6f, 3.6f);
            var life = 18 + (int)(dice.Next() * 13f);
            var velocity = new Vector3(
                MathF.Cos(angle) * speed,
                (MathF.Sin(angle) * speed * 0.45f) + dice.Between(0f, 0.6f),
                dice.Between(0.3f, 0.9f));
            var size = dice.Next() < 0.5f ? 0.04f : 0.05f;
            _particles[index++] = new Particle(StrikeKind.Spark, 0, life, velocity, size, 4.5f, 0f, 1f, SparkRamp);
        }

        // Dust: starts in tick 0 or 1, drifts away from the surface and rises a little, grows to twice its size.
        for (var dust = 0; dust < DustCount; dust++)
        {
            var start = (int)(dice.Next() * 2f);
            var velocity = new Vector3(dice.Between(-0.3f, 0.3f), dice.Between(0f, 0.3f), dice.Between(0.3f, 0.6f));
            _particles[index++] = new Particle(StrikeKind.Dust, start, 22, velocity, 0.08f, -0.1f, 0.04f, 2f, DustRamp);
        }

        // Splinters of stone: two, thrown away from the surface, falling.
        for (var chip = 0; chip < ChipCount; chip++)
        {
            var velocity = new Vector3(dice.Between(-1f, 1f), dice.Between(0f, 1f), dice.Between(0.8f, 1.6f));
            _particles[index++] = new Particle(StrikeKind.Chip, 0, 24, velocity, 0.055f, 6.5f, 0f, 1f, ChipRamp);
        }
    }

    private enum StrikeKind
    {
        Spark,
        Dust,
        Chip,
    }

    // One moving square: when it starts, how long it lives, its start speed along the surface (x across, y up) and away from it
    // (z), its side, the pull of gravity (negative: it rises), the drag per tick, how much it grows and its colour steps by age.
    private sealed record Particle(
        StrikeKind Kind, int Start, int Life, Vector3 Velocity, float Size, float Gravity, float Drag, float Grow, StrikeShade[] Ramp)
    {
        // The square in <paramref name="tick"/>, or null when it is not there. The way is counted tick by tick from the start in
        // the same order as the probe (record the place, then move), and the surface is not passed: what would sink into it
        // stands on it (a little above) and bounces off with a fifth of the speed.
        public StrikeSquare? SquareAt(BulletStrike strike, int tick)
        {
            var age = tick - Start;
            if (age < 0 || age >= Life)
            {
                return null;
            }

            var position = strike.Point + (strike.Normal * SurfaceGap);
            var velocity = (strike.Across * Velocity.X) + (strike.Up * Velocity.Y) + (strike.Normal * Velocity.Z);
            for (var step = 0; step < age; step++)
            {
                velocity = (velocity * (1f - Drag)) + (new Vector3(0f, -Gravity, 0f) / SimulationClock.TicksPerSecond);
                position += velocity / SimulationClock.TicksPerSecond;
                var height = Vector3.Dot(position - strike.Point, strike.Normal);
                if (height < SurfaceGap)
                {
                    position += strike.Normal * (SurfaceGap - height);
                    var away = Vector3.Dot(velocity, strike.Normal);
                    velocity += strike.Normal * (MathF.Abs(away) * 0.2f - away);
                }
            }

            var share = age / (float)Life;
            var shade = Ramp[Math.Min((int)(share * Ramp.Length), Ramp.Length - 1)];
            var size = Size * (1f + ((Grow - 1f) * Math.Min(1f, age / MathF.Max(1f, Life * 0.5f))));
            return new StrikeSquare(position, size, shade);
        }
    }

    /// <summary>How far above the surface a moving square starts and stays at least, in metres.</summary>
    public const float SurfaceGap = 0.012f;

    // A small deterministic stream of random numbers (SplitMix32), so that the same seed always gives the same strike.
    private struct Dice(uint seed)
    {
        private uint _state = seed;

        public float Next()
        {
            _state += 0x9E3779B9u;
            var z = _state;
            z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
            z = (z ^ (z >> 13)) * 0xC2B2AE35u;
            z ^= z >> 16;
            return (z >> 8) / 16777216f;
        }

        public float Between(float low, float high) => low + ((high - low) * Next());
    }
}

/// <summary>
/// All the bullet strikes standing in the world (issue #858). A bullet that ends in a wall, a column, the floor or the ceiling
/// (<see cref="BulletImpact"/>) makes one, unless it is a stake or a knife (they have marks of their own). At most
/// <see cref="MaxStrikes"/> stand at once (each with its hole); a further one takes the place of the oldest. Pure calculation
/// without drawing, no static state.
/// </summary>
public sealed class BulletStrikes
{
    /// <summary>
    /// The most strikes that stand at once. The pistol fires about three times a second at most, so 24 holes are the last eight
    /// seconds of shooting at the same wall; the blunderbuss has nine pellets and so makes nine strikes with one shot, the cap
    /// is reached after under three shots. Each strike has 13 squares, so at most 312 flat squares for the holes.
    /// </summary>
    public const int MaxStrikes = 24;

    private readonly List<BulletStrike> _strikes = [];
    private uint _made;

    /// <summary>The strikes still standing, the oldest first.</summary>
    public IReadOnlyList<BulletStrike> Strikes => _strikes;

    /// <summary>Whether a bullet of <paramref name="weapon"/> that ends in stone makes this strike (a stake and a knife do not: they stick).</summary>
    public static bool Makes(WeaponKind weapon) => weapon is not (WeaponKind.StakeCrossbow or WeaponKind.ThrowingKnives);

    /// <summary>The seed of the <paramref name="made"/>-th strike at <paramref name="point"/>: the place and the count, mixed, the same every run.</summary>
    public static uint SeedFor(Vector3 point, uint made)
    {
        unchecked
        {
            var seed = (uint)BitConverter.SingleToInt32Bits(point.X) * 73856093u;
            seed ^= (uint)BitConverter.SingleToInt32Bits(point.Y) * 19349663u;
            seed ^= (uint)BitConverter.SingleToInt32Bits(point.Z) * 83492791u;
            return seed ^ (made * 2654435761u);
        }
    }

    /// <summary>
    /// A game event where no door is around: see the overload with the doors.
    /// </summary>
    public void OnEvent(GameEvent gameEvent) => OnEvent(gameEvent, [], static _ => new DrawnSurface());

    /// <summary>A game event where only doors are drawn otherwise than Core's stone.</summary>
    public MarkPlace? OnEvent(GameEvent gameEvent, IReadOnlyList<Door> doors, Func<Door, DrawnSurface> drawnOf) =>
        OnEvent(gameEvent, new DrawnWorld(doors, drawnOf));

    /// <summary>
    /// The one way a game event becomes a strike. A bullet impact of a weapon that makes one puts it where
    /// <see cref="ShotMarks.Place"/> says (issues #1569, #1629: at a door or a wall piece on what is drawn there, or
    /// nowhere); an attack bouncing off a body (issue #1584) or landing on a guarded front (issue #1802) throws flash and sparks where it struck; everything else is
    /// ignored - also a hit on a prop that breaks (issue #1443): a hole would hang in the air where it stood. Returns where
    /// the mark of a bullet impact goes - of a stake or a knife too, which have marks of their own -, null when the event
    /// leaves none.
    /// </summary>
    public MarkPlace? OnEvent(GameEvent gameEvent, DrawnWorld world)
    {
        if (gameEvent is BulletImpact { PropId: null } impact)
        {
            var place = ShotMarks.Place(impact, world);
            if (place is not null)
            {
                Put(impact.Weapon, place);
            }

            return place;
        }

        if (SparksOf(gameEvent) is var (point, normal))
        {
            Add(new BulletStrike(point, normal, SeedFor(point, _made++), sparksOnly: true));
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="gameEvent"/> only throws sparks off a body: they may have to wait for the weapon to arrive, so they come
    /// from what <see cref="HeldBlows.Shown"/> has (issue #1618).
    /// </summary>
    public static bool IsSparks(GameEvent gameEvent) => SparksOf(gameEvent) is not null;

    private static (Vector3 Point, Vector3 Normal)? SparksOf(GameEvent gameEvent) => gameEvent switch
    {
        AttackDeflected off => (off.Point, off.Normal),
        HitGuarded guarded => (guarded.Point, guarded.Normal),
        _ => null,
    };

    /// <summary>
    /// The strike of a shot of <paramref name="weapon"/> at <paramref name="place"/>; nothing for a weapon without a strike.
    /// </summary>
    public void Put(WeaponKind weapon, MarkPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (Makes(weapon))
        {
            Add(new BulletStrike(place, SeedFor(place.Point, _made++)));
        }
    }

    private void Add(BulletStrike strike)
    {
        _strikes.Add(strike);
        if (_strikes.Count > MaxStrikes)
        {
            _strikes.RemoveAt(0);
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> pass; strikes whose hole has gone are removed.</summary>
    public void Step(float frameSeconds)
    {
        foreach (var strike in _strikes)
        {
            strike.Step(frameSeconds);
        }

        _strikes.RemoveAll(strike => !strike.IsAlive);
    }

    /// <summary>The place and the strength of the strongest light of the strikes now (strength 0 when none shines).</summary>
    public (Vector3 Position, float Strength) Light()
    {
        var best = (Position: Vector3.Zero, Strength: 0f);
        foreach (var strike in _strikes)
        {
            if (strike.LightStrength > best.Strength)
            {
                best = (strike.LightPosition, strike.LightStrength);
            }
        }

        return best;
    }
}
