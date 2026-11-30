using System.Collections.Frozen;
using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The colour step of a part of the muzzle blast; <see cref="MuzzleBlast.Colour"/> says which palette colour it is.</summary>
public enum BlastShade
{
    /// <summary>The wide flash, outer layer (Messing/Gold 6; consecrated: Stoff 7).</summary>
    FlashOuter,

    /// <summary>The flash's bright core (Messing/Gold 7; consecrated: Eisen 7).</summary>
    FlashInner,

    /// <summary>Smoke the flash still colours, one of two alternating steps (Messing/Gold 5; consecrated: Stoff 6).</summary>
    FreshSmokeDark,

    /// <summary>Smoke the flash still colours, the other step (Messing/Gold 6; consecrated: Eisen 6).</summary>
    FreshSmokeLight,

    /// <summary>The youngest grey smoke (Stein 12).</summary>
    SmokeYoung,

    /// <summary>Smoke a little older (Stein 10).</summary>
    SmokeMiddle,

    /// <summary>Smoke that is thinning (Stein 8).</summary>
    SmokeOld,

    /// <summary>The last of the smoke before it is gone (Stein 6).</summary>
    SmokeLast,
}

/// <summary>
/// One hard square of the muzzle blast, in metres in the picture plane at the muzzle: <paramref name="Along"/> the barrel's
/// direction as it runs on the screen, <paramref name="Side"/> across it (positive: to the left of the barrel's direction),
/// <paramref name="Rise"/> straight up on the screen, <paramref name="Size"/> the side of the square.
/// </summary>
public readonly record struct BlastSquare(float Along, float Side, float Rise, float Size, BlastShade Shade);

/// <summary>
/// The muzzle blast of a shot (issues #361 and #853, probe C "Pulverdampf", docs/design/art-bible.md, section Effekte):
/// a flat flash cone for three ticks, a cloud of ten hard squares of smoke that grows and stands for 0.6 s, and a short
/// warm light on the surroundings. All of it a calculation in ticks and metres without any drawing - the game draws
/// the squares and the cone and lights the world with the numbers (the same formulas as the probe's picture, in
/// design/proben/effekte/muendungsfeuer/muendungsfeuer.py; its numbers are pixels of a picture 480 lines high at the
/// muzzle's depth, <see cref="PixelMetres"/> turns them into metres). Rifle, blunderbuss and the bullet impact can use the
/// same pieces later: a different origin and direction, the same smoke and light.
/// </summary>
public static class MuzzleBlast
{
    /// <summary>How many ticks the flash cone shows (50 ms).</summary>
    public const int FlashTicks = 3;

    /// <summary>The flat layers of the flash cone: the wide one and the bright core.</summary>
    public const int FlashLayers = 2;

    /// <summary>How many squares of smoke there are.</summary>
    public const int PuffCount = 10;

    /// <summary>How long one square of smoke lives, in ticks (0.6 s).</summary>
    public const int PuffLife = 36;

    /// <summary>The last tick that still shows anything: the latest start (4) plus <see cref="PuffLife"/>, less one.</summary>
    public const int LastTick = 4 + PuffLife - 1;

    /// <summary>
    /// How many metres one pixel of the probe is at the muzzle: a picture 480 lines high with a field of view of 70 degrees
    /// sees 2 * 0.466 m * tan(35 degrees) = 0.6526 m over its height at the muzzle's depth of 0.466 m.
    /// </summary>
    public const float PixelMetres = 0.001358f;

    /// <summary>How far in front of the muzzle the flash cone starts: 2 probe pixels. (The centre of the light sits at the muzzle itself.)</summary>
    public const float ConeStart = 2f * PixelMetres;

    /// <summary>
    /// The world distance, in metres, at which the light of the muzzle has died away. My provisional choice (issue #853): the
    /// probe is a flat picture without a world, so the probe gives no reach; the human judges it in the game.
    /// </summary>
    public const float LightReach = 2.5f;

    /// <summary>The steps the light falls in: the fall-off is rounded to eighths, so it shows as coarse rings, as in the probe.</summary>
    public const float LightSteps = 8f;

    // The random numbers of the smoke, one row per square: when it starts, how far it flies, its side, its size and rise.
    // Taken from the probe (numpy default_rng(363).uniform(0, 1, (10, 4)), rounded to four digits).
    private static readonly float[][] Dice =
    [
        [0.9506f, 0.9071f, 0.5152f, 0.1391f],
        [0.9289f, 0.2671f, 0.9137f, 0.9606f],
        [0.6680f, 0.4378f, 0.7233f, 0.5594f],
        [0.8144f, 0.3322f, 0.9764f, 0.2454f],
        [0.6856f, 0.5928f, 0.4792f, 0.0365f],
        [0.7159f, 0.7557f, 0.7627f, 0.9828f],
        [0.5017f, 0.4077f, 0.4099f, 0.3952f],
        [0.3307f, 0.7618f, 0.0200f, 0.1108f],
        [0.0641f, 0.7235f, 0.8343f, 0.4053f],
        [0.4594f, 0.5384f, 0.6055f, 0.7335f],
    ];

    // How strongly the surroundings light up in ticks 0 to 3: the share of their own colour added in the middle.
    private static readonly float[] LightByTick = [0.50f, 0.38f, 0.18f, 0.06f];

    // The flash gets smaller each tick: its scale in ticks 0 to 2.
    private static readonly float[] FlashScale = [1f, 0.65f, 0.35f];

    /// <summary>
    /// The colours of the muzzle blast: name, ramp of the main palette, colour; for the normal and the consecrated shot.
    /// Every one is a step of its ramp (checked by a test against assets/palette/hauptpalette.json).
    /// </summary>
    public static IReadOnlyList<(string Name, string Ramp, (byte R, byte G, byte B) Colour)> Colours { get; } =
    [
        ("flash outer", EffectColours.Brass, (227, 202, 111)),
        ("flash inner", EffectColours.Brass, (238, 228, 160)),
        ("fresh smoke dark", EffectColours.Brass, (214, 170, 64)),
        ("fresh smoke light", EffectColours.Brass, (227, 202, 111)),
        ("smoke young", EffectColours.Stone, (132, 113, 121)),
        ("smoke middle", EffectColours.Stone, (113, 97, 104)),
        ("smoke old", EffectColours.Stone, (95, 81, 88)),
        ("smoke last", EffectColours.Stone, (79, 67, 73)),
        ("consecrated flash outer", EffectColours.Cloth, (168, 181, 199)),
        ("consecrated flash inner", EffectColours.Iron, (198, 205, 210)),
        ("consecrated fresh smoke dark", EffectColours.Cloth, (126, 145, 178)),
        ("consecrated fresh smoke light", EffectColours.Iron, (163, 175, 187)),
    ];

    /// <summary>
    /// The weapons whose shot makes a muzzle blast with smoke and light (issues #853, #878): the pistol and the two long
    /// weapons. The same blast, as the player decided (a scaled pistol flash for the long weapons was turned down).
    /// </summary>
    private static readonly FrozenSet<Gameplay.WeaponKind> BlastWeapons =
        new[] { Gameplay.WeaponKind.Pistol, Gameplay.WeaponKind.Rifle, Gameplay.WeaponKind.Blunderbuss }.ToFrozenSet();

    /// <summary>Whether a shot of <paramref name="weapon"/> makes the muzzle blast.</summary>
    public static bool Has(Gameplay.WeaponKind weapon) => BlastWeapons.Contains(weapon);

    /// <summary>
    /// The palette colour of <paramref name="shade"/>. The consecrated shot keeps its own, pale cold colour in flash and
    /// fresh smoke (the old pale blue-white, now steps of the palette); the grey smoke is the same.
    /// </summary>
    public static (byte R, byte G, byte B) Colour(BlastShade shade, bool consecrated)
    {
        var index = (int)shade;
        if (consecrated && shade <= BlastShade.FreshSmokeLight)
        {
            index += 8;
        }

        return Colours[index].Colour;
    }

    /// <summary>How strongly the surroundings light up in <paramref name="tick"/> (0 to 3): 0.50, 0.38, 0.18, 0.06, then 0.</summary>
    public static float LightStrength(int tick) => tick >= 0 && tick < LightByTick.Length ? LightByTick[tick] : 0f;

    /// <summary>
    /// How much of the light's strength a place <paramref name="distance"/> metres from the light's centre gets (0 to 1): the
    /// square of the way left to <see cref="LightReach"/>, rounded to eighths. The shader has the same formula
    /// (<c>muzzleGlow</c> in assets/shaders/level.fs).
    /// </summary>
    public static float LightFall(float distance)
    {
        var fall = MathF.Pow(Math.Clamp(1f - (distance / LightReach), 0f, 1f), 2f);
        return MathF.Floor((fall * LightSteps) + 0.5f) / LightSteps;
    }

    /// <summary>
    /// The points of one layer of the flash cone in <paramref name="tick"/> (0 to 2) as (along, side) in metres, five of them
    /// round from the root's left corner; returns false when the tick shows no flash. Layer 0 is the wide cone
    /// (<see cref="BlastShade.FlashOuter"/>), layer 1 the core (<see cref="BlastShade.FlashInner"/>) at 0.6 of it.
    /// </summary>
    public static bool FlashPolygon(int tick, int layer, Span<Vector2> points)
    {
        if (tick < 0 || tick >= FlashTicks || layer < 0 || layer >= FlashLayers || points.Length < 5)
        {
            return false;
        }

        var scale = layer == 0 ? 1f : 0.6f;
        var length = 62f * FlashScale[tick] * scale * PixelMetres;
        var width = 22f * FlashScale[tick] * scale * PixelMetres;
        var root = 7f * scale * PixelMetres;
        points[0] = new Vector2(ConeStart, root);
        points[1] = new Vector2(ConeStart + (length * 0.55f), width);
        points[2] = new Vector2(ConeStart + length, 0f);
        points[3] = new Vector2(ConeStart + (length * 0.55f), -width);
        points[4] = new Vector2(ConeStart, -root);
        return true;
    }

    /// <summary>
    /// Square <paramref name="index"/> (0 to 9) of the smoke in <paramref name="tick"/> (0 to <see cref="LastTick"/>); null
    /// before it starts (it wells up within the first 5 ticks) and after its 36 ticks.
    /// </summary>
    public static BlastSquare? Puff(int index, int tick)
    {
        var dice = Dice[index];
        var start = (int)(5f * dice[0]);
        if (tick < start)
        {
            return null;
        }

        var age = Math.Min((tick - start) / (float)PuffLife, 1f);
        if (age >= 1f)
        {
            return null;
        }

        var burst = Math.Min(age * 2f, 1f);
        var along = 8f + ((34f + (70f * dice[1])) * (1f - ((1f - burst) * (1f - burst)))) + (12f * age);
        var side = (dice[2] - 0.5f) * 70f * burst;
        var rise = 26f * age * (0.5f + dice[3]);
        var size = 12f + (22f * Math.Min(age * 2.2f, 1f) * (0.6f + (0.6f * dice[3])));
        return new BlastSquare(along * PixelMetres, side * PixelMetres, rise * PixelMetres, size * PixelMetres, SmokeShade(index, tick, age));
    }

    /// <summary>
    /// Fills <paramref name="squares"/> (at least <see cref="PuffCount"/> long) with the smoke of <paramref name="tick"/> in the
    /// order they are painted, the later over the earlier, and returns how many there are.
    /// </summary>
    public static int Puffs(int tick, Span<BlastSquare> squares)
    {
        var count = 0;
        for (var index = 0; index < PuffCount; index++)
        {
            if (Puff(index, tick) is { } square)
            {
                squares[count++] = square;
            }
        }

        return count;
    }

    // Fresh smoke in the first ticks takes the flash's gold, one of two steps by turns; later it greys with age.
    private static BlastShade SmokeShade(int index, int tick, float age)
    {
        if (tick < FlashTicks)
        {
            return index % 2 == 1 ? BlastShade.FreshSmokeLight : BlastShade.FreshSmokeDark;
        }

        return age switch
        {
            < 0.3f => BlastShade.SmokeYoung,
            < 0.6f => BlastShade.SmokeMiddle,
            < 0.85f => BlastShade.SmokeOld,
            _ => BlastShade.SmokeLast,
        };
    }
}

/// <summary>
/// The time of one muzzle blast for the picture: counts the real time since the shot and says the tick of the
/// <see cref="MuzzleBlast"/> to show. The frame that fires does not advance it, so tick 0 - the brightest flash - is always
/// seen at least once, however short the frames are.
/// </summary>
public sealed class MuzzleBlastClock
{
    private float _seconds;
    private bool _fresh;

    /// <summary>Whether a blast is on show.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Whether the shot was consecrated (the blast shows its pale cold colour).</summary>
    public bool Consecrated { get; private set; }

    /// <summary>The tick to show (0 is the shot's own tick); only meaningful while <see cref="IsActive"/>.</summary>
    public int Tick { get; private set; }

    /// <summary>A shot: starts the blast over from tick 0 (a second shot in the smoke of the first starts new smoke).</summary>
    public void Fire(bool consecrated)
    {
        IsActive = true;
        Consecrated = consecrated;
        _seconds = 0f;
        _fresh = true;
        Tick = 0;
    }

    /// <summary>Lets <paramref name="frameSeconds"/> pass; the blast ends after <see cref="MuzzleBlast.LastTick"/>.</summary>
    public void Step(float frameSeconds)
    {
        if (!IsActive)
        {
            return;
        }

        if (_fresh)
        {
            _fresh = false;
            return;
        }

        _seconds += frameSeconds;
        Tick = (int)MathF.Floor((_seconds / SimulationClock.SecondsPerTick) + 0.001f);
        if (Tick > MuzzleBlast.LastTick)
        {
            IsActive = false;
        }
    }

    /// <summary>How strongly the surroundings light up now (0 when no blast is on show).</summary>
    public float LightStrength => IsActive ? MuzzleBlast.LightStrength(Tick) : 0f;
}
