using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One health bar over an enemy's head (issues #1279, #1315), read-only like <see cref="EnemyStatusReadout"/>: which enemy,
/// its class, how much of its life is left, the point just above its head where the bar stands and how far the eye is from
/// it. The measures in picture pixels come from <see cref="EnemyLifeBarLayout"/> and depend on the class and the distance.
/// <paramref name="ComboReady"/>: the enemy waits for the hit of the other hand (issue #1016) - the frame glows gold.
/// </summary>
public sealed record EnemyLifeBar(int EnemyId, EnemyClass Class, float Share, Vector3 Anchor, float Distance, bool ComboReady = false)
{
    /// <summary>Width of the bar in picture pixels at this distance.</summary>
    public int WidthPx => EnemyLifeBarLayout.WidthPx(Class, Distance);

    /// <summary>Height of the bar's frame in picture pixels.</summary>
    public int HeightPx => EnemyLifeBarLayout.HeightPx(Class);

    /// <summary>Radius of the gem in the bottom edge, 0 for an ordinary bar.</summary>
    public int GemRadiusPx => EnemyLifeBarLayout.GemRadiusPx(Class, Distance);

    /// <summary>How far the lowest row of the frame stands above the head: the gap and the part of the gem that hangs below the frame.</summary>
    public int BottomLiftPx => EnemyLifeBarLayout.GapAboveHeadPx + EnemyLifeBarLayout.GemDropPx(GemRadiusPx);

    /// <summary>How far the top of the bar (with the finials of an elite plus) stands above the head: what the strip takes.</summary>
    public int TopLiftPx => BottomLiftPx + HeightPx + EnemyLifeBarLayout.FinialPx(Class);

    /// <summary>
    /// How far the lowest line of the status timers stands above the head: over the bar and over the strip of
    /// <see cref="EnemyLifeBarLayout.NumberStripPx"/> pixels that stays free for the damage numbers (issue #343).
    /// </summary>
    public int TimerLiftPx => TopLiftPx + EnemyLifeBarLayout.NumberStripPx;
}

/// <summary>
/// The health bars over the enemies' heads (issues #1279, #1315): which class shows one, how large it is at which distance,
/// where it stands, and which enemies get one in the frame. Core decides, the game only draws (<c>EnemyLifeBarView</c>).
/// <para>
/// <b>Room for the damage numbers (#343):</b> the bar takes a fixed strip over the head - <see cref="GapAboveHeadPx"/> of air,
/// then the frame (<see cref="HeightPx"/>, with the gem hanging below it and the finials of an elite plus above it). The strip
/// of <see cref="NumberStripPx"/> pixels directly above the bar's top stays free for the numbers; the timers of the status
/// effects stand above that strip and are lifted by <see cref="EnemyLifeBar.TimerLiftPx"/>.
/// </para>
/// </summary>
public static class EnemyLifeBarLayout
{
    /// <summary>Air between the head and the lowest row of the frame, in picture pixels.</summary>
    public const int GapAboveHeadPx = 3;

    /// <summary>The strip over the bar's top that stays free for the damage numbers (issue #343), in picture pixels.</summary>
    public const int NumberStripPx = 10;

    /// <summary>At this distance (metres) and nearer a bar has its widest form.</summary>
    public const float NearMetres = 4f;

    /// <summary>At this distance (metres) and farther a bar has its narrowest form.</summary>
    public const float FarMetres = 10f;

    /// <summary>Bars farther away than this (metres) are not shown.</summary>
    public const float LimitMetres = 14f;

    /// <summary>How far above the top of the head the bar's anchor lies, in metres (as the status timers' anchor).</summary>
    public const float HeadClearance = 0.05f;

    // Measures of a bar in picture pixels of the 854 x 480 picture, from the approved sample piece (#1308, style B).
    private readonly record struct BarStyle(int NearWidth, int FarWidth, int Height, int NearGem, int FarGem, int Finial);

    // The table: one entry per class that shows a bar over its head. The boss is not in it, his bar stands in the HUD.
    private static readonly IReadOnlyDictionary<EnemyClass, BarStyle> Styles = new Dictionary<EnemyClass, BarStyle>
    {
        [EnemyClass.Normal] = new(40, 20, 5, 0, 0, 0),
        [EnemyClass.Elite] = new(48, 26, 7, 4, 3, 0),
        [EnemyClass.ElitePlus] = new(58, 32, 7, 5, 4, 2),
    };

    /// <summary>The colour of the gem in the bottom edge of an elite's bar (sapphire blue), as in the palette (<c>lebensbalken</c>).</summary>
    public static HudColor EliteGem { get; } = new(40, 82, 170);

    /// <summary>The colour of the gem in the bottom edge of an elite plus's bar (amber orange), as in the palette (<c>lebensbalken</c>).</summary>
    public static HudColor ElitePlusGem { get; } = new(234, 128, 38);

    /// <summary>The colour of the gem of <paramref name="enemyClass"/>; none for a class without a gem.</summary>
    public static HudColor? GemColour(EnemyClass enemyClass) => enemyClass switch
    {
        EnemyClass.Elite => EliteGem,
        EnemyClass.ElitePlus => ElitePlusGem,
        _ => null,
    };

    /// <summary>
    /// True if an enemy of <paramref name="enemyClass"/> shows a bar: an ordinary one only with the setting on, an elite
    /// and an elite plus always, the boss never.
    /// </summary>
    public static bool ShowsBar(EnemyClass enemyClass, bool ordinaryBarsOn) =>
        Styles.ContainsKey(enemyClass) && (enemyClass != EnemyClass.Normal || ordinaryBarsOn);

    /// <summary>Width of the bar in picture pixels: the near width up to <see cref="NearMetres"/>, the far width from <see cref="FarMetres"/>, in between a straight line.</summary>
    public static int WidthPx(EnemyClass enemyClass, float distance) =>
        Blend(StyleOf(enemyClass).NearWidth, StyleOf(enemyClass).FarWidth, distance);

    /// <summary>Height of the frame in picture pixels.</summary>
    public static int HeightPx(EnemyClass enemyClass) => StyleOf(enemyClass).Height;

    /// <summary>Radius of the gem in picture pixels, 0 for an ordinary bar.</summary>
    public static int GemRadiusPx(EnemyClass enemyClass, float distance) =>
        Blend(StyleOf(enemyClass).NearGem, StyleOf(enemyClass).FarGem, distance);

    /// <summary>How far a gem of radius <paramref name="gemRadius"/> hangs below the frame (0 without a gem).</summary>
    public static int GemDropPx(int gemRadius) => gemRadius > 0 ? Math.Max(0, (2 * gemRadius) - 2) : 0;

    /// <summary>The finials above the bar of an elite plus, in picture pixels (0 for the others).</summary>
    public static int FinialPx(EnemyClass enemyClass) => StyleOf(enemyClass).Finial;

    /// <summary>
    /// The bars to draw in this frame, the farthest first (a nearer bar is drawn over a farther one): of every enemy that is
    /// alive and out, whose class shows a bar (<see cref="ShowsBar"/>), that stands within <see cref="LimitMetres"/>, in front
    /// of the camera and not behind a wall (<see cref="ShowroomLabelSight"/>, as the status timers).
    /// </summary>
    public static IReadOnlyList<EnemyLifeBar> Of(GameWorld world, Vector3 eye, Vector3 forward, bool ordinaryBarsOn) =>
        Of(world, eye, forward, ordinaryBarsOn, null);

    /// <summary>
    /// The same, with the bar standing as high above the head as the timers of the status effects do
    /// (<paramref name="timerLift"/>: enemy id to <see cref="EnemyStatusReadout.TimerLift"/> in metres), so it does not
    /// cover the sparks of a stun or the flames. With <paramref name="comboPlayerId"/> the bars say which enemies are
    /// ready for that player's combo of both hands (<see cref="GameWorld.IsComboReady"/>).
    /// </summary>
    public static IReadOnlyList<EnemyLifeBar> Of(
        GameWorld world, Vector3 eye, Vector3 forward, bool ordinaryBarsOn, IReadOnlyDictionary<int, float>? timerLift,
        int? comboPlayerId = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        var bars = new List<EnemyLifeBar>();
        foreach (var enemy in world.Enemies)
        {
            if (enemy.IsDead || enemy.IsHidden || !ShowsBar(enemy.Class, ordinaryBarsOn))
            {
                continue;
            }

            var body = enemy.Body;
            var head = enemy.ShotBodies.MaxBy(shot => shot.Position.Y + shot.Height);
            var top = head.Position.Y + head.Height - body.Position.Y;
            var lift = timerLift is not null && timerLift.TryGetValue(enemy.Id, out var metres) ? metres : 0f;
            var anchor = enemy.ShownPosition + new Vector3(0f, top + HeadClearance + lift, 0f);
            var distance = Vector3.Distance(eye, anchor);
            if (distance > LimitMetres || Vector3.Dot(anchor - eye, forward) < 0.5f || !ShowroomLabelSight.Sees(world.Level, eye, anchor))
            {
                continue;
            }

            var share = enemy.MaxHealth > 0 ? Math.Clamp(enemy.Health / (float)enemy.MaxHealth, 0f, 1f) : 0f;
            var ready = comboPlayerId is { } player && world.IsComboReady(enemy.Id, player);
            bars.Add(new EnemyLifeBar(enemy.Id, enemy.Class, share, anchor, distance, ready));
        }

        return bars.OrderByDescending(bar => bar.Distance).ThenBy(bar => bar.EnemyId).ToList();
    }

    private static BarStyle StyleOf(EnemyClass enemyClass) =>
        Styles.TryGetValue(enemyClass, out var style)
            ? style
            : throw new ArgumentOutOfRangeException(nameof(enemyClass), enemyClass, "This class shows no bar over its head.");

    private static int Blend(int near, int far, float distance)
    {
        var amount = Math.Clamp((distance - NearMetres) / (FarMetres - NearMetres), 0f, 1f);
        return (int)MathF.Round(near + ((far - near) * amount));
    }
}
