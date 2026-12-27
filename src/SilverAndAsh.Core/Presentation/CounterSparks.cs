using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The colour of a part of a counter's impact; <see cref="CounterSparks.Colour"/> says which palette colour it is.</summary>
public enum CounterShade
{
    /// <summary>The heart of the flash and a young golden spark (Messing/Gold 7).</summary>
    Gold,

    /// <summary>The rim of the flash and a golden spark going out (Messing/Gold 5).</summary>
    DarkGold,

    /// <summary>The points of the flash and a young silver spark (Eisen 7).</summary>
    Silver,

    /// <summary>A silver spark going out (Eisen 5).</summary>
    DarkSilver,
}

/// <summary>One hard square of a spark in the world: its centre and its side in metres, and its colour.</summary>
public readonly record struct CounterSpark(Vector3 Centre, float Size, CounterShade Shade);

/// <summary>
/// The impact of a counter (issue #1087): where the weapon arrives (<see cref="CounterLanded"/>) a small hard flash in silver and gold
/// for five ticks and a few sparks that fly apart in short streaks. One per countered enemy, whoever struck. All of it a calculation
/// without any drawing and without randomness; the seconds are the real time of the frames, as for the other effects.
/// </summary>
public sealed class CounterSparks
{
    /// <summary>The sparks of one impact.</summary>
    public const int SparkCount = 8;

    /// <summary>The squares of all sparks of one impact: each is a streak of three.</summary>
    public const int SquareCount = SparkCount * Streak;

    /// <summary>The corners of the flash: its points and the notches between them.</summary>
    public const int FlashCorners = 16;

    /// <summary>The layers of the flash, the lowest first.</summary>
    public const int FlashLayers = 3;

    private const int Streak = 3;
    private const float Gravity = 7f;
    private const float SparkSize = 0.036f;
    private const float StreakSeconds = 0.011f;

    // How big the flash is in its ticks 0, 1, 2 ...
    private static readonly float[] FlashByTick = [0.75f, 1f, 1f, 0.7f, 0.35f];

    // The points of the flash, no two alike (a splintering blow, not a star), as shares of the longest.
    private static readonly float[] Points = [1f, 0.42f, 0.7f, 0.3f, 0.88f, 0.5f, 0.62f, 0.34f];

    // The layers: how far the longest point and the notches between the points reach (metres).
    private static readonly (float Point, float Notch, CounterShade Shade)[] Flash =
    [
        (0.29f, 0.075f, CounterShade.DarkGold),
        (0.25f, 0.055f, CounterShade.Silver),
        (0.14f, 0.04f, CounterShade.Gold),
    ];

    // The sparks: the angle round the way of the blow (degrees, 0 = to the side, 90 = up), the speed that way and back along the
    // blow (metres per second), and how many ticks they live. More of them upwards and to the sides than down.
    private static readonly (float Angle, float Speed, float Back, int Ticks)[] Sparks =
    [
        (12f, 3.3f, 0.8f, 15), (48f, 2.5f, 1.3f, 18), (79f, 3.4f, 0.5f, 16), (112f, 2.3f, 1.1f, 19),
        (146f, 3.1f, 0.9f, 15), (184f, 2.7f, 0.4f, 17), (232f, 2.0f, 1.2f, 13), (318f, 2.2f, 0.7f, 14),
    ];

    private readonly List<Impact> _impacts = [];

    private sealed class Impact(int id, Vector3 place, Vector3 direction)
    {
        public int Id { get; } = id;
        public Vector3 Place { get; } = place;
        public Vector3 Direction { get; } = direction;
        public float Age { get; set; }
    }

    /// <summary>How many impacts show now.</summary>
    public int Count => _impacts.Count;

    /// <summary>The ramp and the colour of every <see cref="CounterShade"/>, for <see cref="EffectColours.All"/>.</summary>
    public static (string Ramp, (byte R, byte G, byte B) Colour) Colour(CounterShade shade) => shade switch
    {
        CounterShade.Gold => (EffectColours.Brass, (238, 228, 160)),
        CounterShade.DarkGold => (EffectColours.Brass, (214, 170, 64)),
        CounterShade.Silver => (EffectColours.Iron, (198, 205, 210)),
        _ => (EffectColours.Iron, (126, 144, 165)),
    };

    /// <summary>Reads one event of the last tick of <paramref name="world"/>; a counter that lands starts its impact.</summary>
    public void OnEvent(GameEvent gameEvent, GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (gameEvent is CounterLanded landed)
        {
            _impacts.Add(new Impact(landed.TargetId, PlaceOf(landed, world), landed.Direction));
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events.</summary>
    public void Step(float frameSeconds)
    {
        foreach (var impact in _impacts)
        {
            impact.Age += frameSeconds;
        }

        _impacts.RemoveAll(impact => TickOf(impact) >= Sparks.Max(spark => spark.Ticks));
    }

    /// <summary>
    /// The outline of layer <paramref name="layer"/> of the flash of impact <paramref name="index"/>, as steps to the right and up in the
    /// picture from <paramref name="place"/>; null when it does not show (any more).
    /// </summary>
    public CounterShade? FlashLayer(int index, int layer, Span<Vector2> corners, out Vector3 place)
    {
        var impact = _impacts[index];
        place = impact.Place;
        var tick = TickOf(impact);
        if (tick >= FlashByTick.Length)
        {
            return null;
        }

        var (point, notch, shade) = Flash[layer];
        for (var corner = 0; corner < FlashCorners; corner++)
        {
            var reach = corner % 2 == 1 ? notch : MathF.Max(notch, point * Points[corner / 2]);
            var (sin, cos) = MathF.SinCos((corner * MathF.Tau / FlashCorners) + 0.3f + impact.Id);
            corners[corner] = new Vector2(cos, sin) * (reach * FlashByTick[tick]);
        }

        return shade;
    }

    /// <summary>The squares of the sparks of impact <paramref name="index"/> now; returns how many (at most <see cref="SquareCount"/>).</summary>
    public int Squares(int index, Span<CounterSpark> squares)
    {
        var impact = _impacts[index];
        var side = Vector3.Normalize(Vector3.Cross(impact.Direction, Vector3.UnitY));
        var tick = TickOf(impact);
        var count = 0;
        for (var i = 0; i < Sparks.Length; i++)
        {
            var (angle, speed, back, ticks) = Sparks[i];
            if (tick >= ticks)
            {
                continue;
            }

            var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180f);
            var velocity = (((side * cos) + (Vector3.UnitY * sin)) * speed) - (impact.Direction * back);
            var old = impact.Age * SimulationClock.TicksPerSecond / ticks;
            var shade = (i % 2 == 0, old < 0.55f) switch
            {
                (true, true) => CounterShade.Gold,
                (true, false) => CounterShade.DarkGold,
                (false, true) => CounterShade.Silver,
                _ => CounterShade.DarkSilver,
            };
            for (var part = Streak - 1; part >= 0; part--)
            {
                var age = MathF.Max(0f, impact.Age - (part * StreakSeconds));
                var centre = impact.Place + (velocity * age) - (Vector3.UnitY * (Gravity * age * age / 2f));
                squares[count++] = new CounterSpark(centre, SparkSize * (1f - (0.4f * old)) * (1f - (0.2f * part)), shade);
            }
        }

        return count;
    }

    // Where the weapon is seen to strike: the point the rules name lies on the body at the height of the eyes; a player aims
    // lower or higher than that, so it moves along the body to where this player looks.
    private static Vector3 PlaceOf(CounterLanded landed, GameWorld world)
    {
        if (world.Players.FirstOrDefault(player => player.Id == landed.PlayerId) is not { } player
            || world.Enemies.FirstOrDefault(enemy => enemy.Id == landed.TargetId) is not { } enemy)
        {
            return landed.Point;
        }

        var (eye, forward, body) = (player.EyePosition, player.View.Forward, enemy.Body);
        var away = new Vector2(landed.Point.X - eye.X, landed.Point.Z - eye.Z).Length();
        var flat = MathF.Max(0.1f, new Vector2(forward.X, forward.Z).Length());
        var height = eye.Y + (forward.Y / flat * away);

        // A bat the counter killed falls by the rules already, while the picture still shows it where it was struck. The point tells how
        // high its body was: Core puts it at the height of the eyes, or at the nearer end of the body.
        var feet = eye.Y < landed.Point.Y ? landed.Point.Y : MathF.Max(body.Position.Y, landed.Point.Y - body.Height);
        return landed.Point with { Y = Math.Clamp(height, feet + (body.Height * 0.25f), feet + (body.Height * 0.9f)) };
    }

    private static int TickOf(Impact impact) => (int)((impact.Age * SimulationClock.TicksPerSecond) + 0.001f);
}
