using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The colour step of a part of the healing sign, pale green to almost white (Haut/Knochen 3 to 7);
/// <see cref="CryptWardenHealSigns.Colour"/> says which colour it is.
/// </summary>
public enum HealShade
{
    Deep,
    Low,
    Middle,
    Light,
    Pale,
}

/// <summary>
/// One part of a healing sign: its place in world metres, its side in metres, its colour step and whether it is a cross (a
/// flat one that faces the viewer) or a spark.
/// </summary>
public readonly record struct HealParticle(Vector3 Centre, float Size, HealShade Shade, bool IsCross);

/// <summary>
/// The signs over the enemies the crypt warden's ring healed (issue #1608; accepted probe I of issue #1332 in
/// design/proben/effekt/flaechenangriff-1332/): when the wave of light reaches an enemy, it brightens for a moment, sparks
/// run in from the floor round it and three crosses rise from its head. The crosses are as large as the probe's against the
/// body they hang over (a small enemy gets small ones) and stand far enough apart to read one by one. A sign belongs to the enemy that really got health
/// (<see cref="CryptWardenRingHealed"/>; none comes for one at full health) and goes with it, dead or alive. Only the
/// calculation, in ticks and metres; the game draws it. Reads the events of every tick, then <see cref="Tick(GameWorld)"/>.
/// </summary>
public sealed class CryptWardenHealSigns
{
    /// <summary>Ticks a sign lasts from the moment the wave reaches the enemy.</summary>
    public const int LifeTicks = 54;

    /// <summary>Side of the probe's cross, in metres: what a body at least as tall as the probe's figure gets.</summary>
    public const float LargestCross = 0.48f;

    /// <summary>Height of the probe's figure, in metres.</summary>
    public const float ProbeFigureHeight = 1.75f;

    /// <summary>Side of a cross over a smaller body, as a share of the width of that body.</summary>
    public const float CrossShare = 0.4f;

    /// <summary>Side of a spark, in metres.</summary>
    public const float SparkSize = 0.07f;

    /// <summary>How far over the top of the head the middle of a cross starts, as a share of its side: it starts on the head.</summary>
    public const float CrossOverHead = 1f / 6f;

    /// <summary>
    /// How far to the side of each other two crosses stand, as a share of their side: from two thirds on, two flat crosses
    /// cannot cover each other.
    /// </summary>
    public const float CrossApart = 0.8f;

    /// <summary>How far a cross rises, in metres.</summary>
    public const float CrossRise = 0.9f;

    /// <summary>Radius of the circle on the floor the sparks start from, in metres.</summary>
    public const float SparkCircle = 1.3f;

    /// <summary>Where the sparks meet: this share of the height of the enemy's head (the chest of the probe's figure of 1.75 m).</summary>
    public const float SparkGoalShare = 1.35f / 1.75f;

    private const int Crosses = 3;
    private const int CrossEveryTicks = 9;
    private const int CrossTicks = 34;
    private const float FullFlash = 0.6f;
    private const float FadingFlash = 0.3f;
    private const int FlashStepTicks = 4;
    private const int Sparks = 10;
    private const int SparkEndTick = 34;
    private const float SparkFlightTicks = 26f;
    private const float SparkStartHeight = 0.08f;

    private readonly List<Sign> _signs = [];

    /// <summary>The signs on the way or showing.</summary>
    public int Count => _signs.Count;

    /// <summary>The side of the crosses over an enemy whose body is <paramref name="radius"/> metres round and <paramref name="height"/> high.</summary>
    public static float CrossSizeFor(float radius, float height) =>
        height >= ProbeFigureHeight ? LargestCross : MathF.Min(LargestCross, 2f * radius * CrossShare);

    /// <summary>
    /// How much the body of enemy <paramref name="enemyId"/> brightens now, towards <see cref="HealShade.Light"/>: a short,
    /// weak flash when the wave reaches it (the probe's, two steps of four ticks), else 0. A hit flash goes first.
    /// </summary>
    public float FlashOf(int enemyId)
    {
        var flash = 0f;
        foreach (var sign in _signs.Where(sign => sign.EnemyId == enemyId))
        {
            flash = MathF.Max(flash, FlashAt(sign.Age ?? -1));
        }

        return flash;
    }

    private static float FlashAt(int age) =>
        age < 0 || age >= 2 * FlashStepTicks ? 0f : age < FlashStepTicks ? FullFlash : FadingFlash;

    /// <summary>Reads one event of the tick.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is CryptWardenRingHealed healed)
        {
            _signs.Add(new Sign { WardenId = healed.WardenId, EnemyId = healed.AllyId, Foot = healed.Place ?? Vector3.Zero });
        }
    }

    /// <summary>One tick of the world, after its events: the signs grow older and go with their enemies. Not while the world stands still.</summary>
    public void Tick(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Tick(world.Enemies, world.CryptWardens);
    }

    internal void Tick(IEnumerable<IEnemy> enemies, IReadOnlyList<CryptWarden> wardens)
    {
        foreach (var sign in _signs)
        {
            // An enemy that is gone leaves its sign where it was last.
            if (enemies.FirstOrDefault(enemy => enemy.Id == sign.EnemyId) is { } enemy)
            {
                // The head is where the shot bodies end, as for the life bars: a ghoul's sits low and in front of it.
                var body = enemy.Body;
                var head = enemy.ShotBodies.MaxBy(shot => shot.Position.Y + shot.Height);
                sign.Foot = enemy.ShownPosition;
                sign.HeadTop = head.Position.Y + head.Height - body.Position.Y;
                sign.HeadOffset = (head.Position - body.Position) with { Y = 0f };
                sign.Cross = CrossSizeFor(body.Radius, body.Height);
            }

            sign.Age = sign.Age is { } age ? age + 1 : -ArrivalTicks(sign, wardens.FirstOrDefault(warden => warden.Id == sign.WardenId));
        }

        _signs.RemoveAll(sign => sign.Age >= LifeTicks);
    }

    /// <summary>
    /// What shows now. <paramref name="right"/>: the level direction to the viewer's right, along which the crosses stand
    /// side by side.
    /// </summary>
    public IEnumerable<HealParticle> Particles(Vector3 right) =>
        _signs.SelectMany(sign => Particles(sign.Age ?? -1, sign.Foot, sign.HeadTop, sign.HeadOffset, sign.Cross, right));

    /// <summary>
    /// The parts of one sign <paramref name="age"/> ticks after the wave reached an enemy standing on <paramref name="foot"/>,
    /// whose head ends <paramref name="headTop"/> metres over it and <paramref name="headOffset"/> to the side, with crosses of
    /// side <paramref name="cross"/>. None before it arrived or once the sign is over.
    /// </summary>
    public static IEnumerable<HealParticle> Particles(int age, Vector3 foot, float headTop, Vector3 headOffset, float cross, Vector3 right)
    {
        if (age < 0 || age >= LifeTicks)
        {
            yield break;
        }

        for (var k = 0; k < Crosses; k++)
        {
            var own = age - (k * CrossEveryTicks);
            if (own >= 0 && own < CrossTicks)
            {
                var up = headTop + (cross * CrossOverHead) + (CrossRise * own / CrossTicks);
                var place = foot + headOffset + (right * ((k - 1) * CrossApart * cross)) + new Vector3(0f, up, 0f);
                yield return new HealParticle(place, cross, Step(4 - (own / 12)), IsCross: true);
            }
        }

        for (var k = 0; age < SparkEndTick && k < Sparks; k++)
        {
            var share = Math.Clamp((age - (k % 3 * 3)) / SparkFlightTicks, 0f, 1f);
            if (share <= 0f || share >= 1f)
            {
                continue;
            }

            var eased = share * share * (3f - (2f * share));
            var angle = MathF.Tau * k / Sparks;
            var start = foot + new Vector3(MathF.Cos(angle) * SparkCircle, SparkStartHeight, MathF.Sin(angle) * SparkCircle);
            var goal = foot + new Vector3(0f, headTop * SparkGoalShare, 0f);
            yield return new HealParticle(Vector3.Lerp(start, goal, eased), SparkSize, Step(1 + (int)(eased * 3f)), IsCross: false);
        }
    }

    /// <summary>The colour of a step: Haut/Knochen 3 to 7.</summary>
    public static (byte R, byte G, byte B) Colour(HealShade shade) => shade switch
    {
        HealShade.Deep => (109, 118, 96),
        HealShade.Low => (140, 148, 115),
        HealShade.Middle => (170, 172, 139),
        HealShade.Light => (195, 192, 164),
        HealShade.Pale => (216, 210, 192),
        _ => throw new ArgumentOutOfRangeException(nameof(shade), shade, null),
    };

    private static HealShade Step(int step) => (HealShade)Math.Clamp(step, (int)HealShade.Deep, (int)HealShade.Pale);

    // Ticks from the release until the wave of light (issue #1566) is where the enemy stands.
    private static int ArrivalTicks(Sign sign, CryptWarden? warden)
    {
        if (warden is null)
        {
            return 0;
        }

        var from = warden.LastRelease?.Place ?? warden.ShownPosition;
        var share = Math.Clamp(EnemySteering.FlatDistance(from, sign.Foot) / warden.RingRadius, 0f, 1f);
        return (int)MathF.Round(share * CryptWardenRingWave.SpreadTicks);
    }

    private sealed class Sign
    {
        public required int WardenId { get; init; }

        public required int EnemyId { get; init; }

        public required Vector3 Foot { get; set; }

        public float HeadTop { get; set; }

        public Vector3 HeadOffset { get; set; }

        public float Cross { get; set; }

        // Ticks since the wave reached the enemy, negative on the way there; null before the first tick of the sign.
        public int? Age { get; set; }
    }
}
