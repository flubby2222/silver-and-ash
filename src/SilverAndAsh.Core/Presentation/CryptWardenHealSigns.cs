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
/// design/proben/effekt/flaechenangriff-1332/): when the wave of light reaches an enemy, sparks run in from the floor round
/// it and three crosses rise from over its head. A sign belongs to the enemy that really got health
/// (<see cref="CryptWardenRingHealed"/>; none comes for one at full health) and goes with it, dead or alive. Only the
/// calculation, in ticks and metres; the game draws it. Reads the events of every tick, then <see cref="Tick(GameWorld)"/>.
/// </summary>
public sealed class CryptWardenHealSigns
{
    /// <summary>Ticks a sign lasts from the moment the wave reaches the enemy.</summary>
    public const int LifeTicks = 54;

    /// <summary>Side of a cross, in metres.</summary>
    public const float CrossSize = 0.48f;

    /// <summary>Side of a spark, in metres.</summary>
    public const float SparkSize = 0.07f;

    /// <summary>How far over the head of the enemy a cross starts, in metres.</summary>
    public const float CrossOverHead = 0.15f;

    /// <summary>How far a cross rises, in metres.</summary>
    public const float CrossRise = 0.9f;

    /// <summary>Radius of the circle on the floor the sparks start from, in metres.</summary>
    public const float SparkCircle = 1.3f;

    /// <summary>Where the sparks meet: this share of the enemy's height (the chest of the probe's figure of 1.75 m).</summary>
    public const float SparkGoalShare = 1.35f / 1.75f;

    private const int Crosses = 3;
    private const int CrossEveryTicks = 9;
    private const int CrossTicks = 34;
    private const float CrossApart = 0.22f;
    private const int Sparks = 10;
    private const int SparkEndTick = 34;
    private const float SparkFlightTicks = 26f;
    private const float SparkStartHeight = 0.08f;

    private readonly List<Sign> _signs = [];

    /// <summary>The signs on the way or showing.</summary>
    public int Count => _signs.Count;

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
                (sign.Foot, sign.Height) = (enemy.ShownPosition, enemy.Body.Height);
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
        _signs.SelectMany(sign => Particles(sign.Age ?? -1, sign.Foot, sign.Height, right));

    /// <summary>
    /// The parts of one sign <paramref name="age"/> ticks after the wave reached an enemy of <paramref name="height"/> metres
    /// standing on <paramref name="foot"/>. None before it arrived or once the sign is over.
    /// </summary>
    public static IEnumerable<HealParticle> Particles(int age, Vector3 foot, float height, Vector3 right)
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
                var up = height + CrossOverHead + (CrossRise * own / CrossTicks);
                yield return new HealParticle(
                    foot + (right * ((k - 1) * CrossApart)) + new Vector3(0f, up, 0f), CrossSize, Step(4 - (own / 12)), IsCross: true);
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
            var goal = foot + new Vector3(0f, height * SparkGoalShare, 0f);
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

        public float Height { get; set; }

        // Ticks since the wave reached the enemy, negative on the way there; null before the first tick of the sign.
        public int? Age { get; set; }
    }
}
