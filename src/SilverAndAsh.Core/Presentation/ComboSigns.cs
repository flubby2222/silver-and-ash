using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The small sign under the life bar of an enemy that waits for the other hand (issue #1016), read-only like
/// <see cref="EnemyLifeBar"/>: which enemy, the point its bar stands at, how far the eye is from it and the hand whose hit
/// would be critical now. There is one whether or not the bar itself is shown.
/// </summary>
public sealed record ComboSign(int EnemyId, EnemyClass Class, Vector3 Anchor, float Distance, WeaponHand NextHand);

/// <summary>
/// Which enemies carry a combo sign and where it stands: under the life bar, at its right end, beside the gem of an elite.
/// The boss's sign stands under his bar in the HUD (<see cref="HudLayout"/>). The sign was rejected and is no longer
/// drawn (issue #1017, the marks beside the crosshair replace it); this layout goes together with its tests.
/// </summary>
public static class ComboSignLayout
{
    /// <summary>Width and height of the sign in picture pixels, its dark rim included; the same at every distance.</summary>
    public const int SizePx = 11;

    // The wings of an elite plus reach this far beyond the radius of its gem (EnemyLifeBarView).
    private const int WingsPx = 3;

    /// <summary>
    /// The signs to draw in this frame, the farthest first: of every enemy but the boss that waits for the other hand of
    /// player <paramref name="playerId"/> and whose bar would be seen (<see cref="EnemyLifeBarLayout.Of(GameWorld, Vector3,
    /// Vector3, bool)"/>) - with the setting for the bars off as well.
    /// </summary>
    public static IReadOnlyList<ComboSign> Of(
        GameWorld world, Vector3 eye, Vector3 forward, IReadOnlyDictionary<int, float>? timerLift, int playerId)
    {
        ArgumentNullException.ThrowIfNull(world);
        var signs = new List<ComboSign>();
        foreach (var enemy in world.Enemies)
        {
            if (world.ComboHand(enemy.Id, playerId) is { } next
                && EnemyLifeBarLayout.ShowsBar(enemy.Class, ordinaryBarsOn: true)
                && EnemyLifeBarLayout.TryAnchor(world, enemy, eye, forward, timerLift, out var anchor, out var distance))
            {
                signs.Add(new ComboSign(enemy.Id, enemy.Class, anchor, distance, next));
            }
        }

        return signs.OrderByDescending(sign => sign.Distance).ThenBy(sign => sign.EnemyId).ToList();
    }

    /// <summary>
    /// The top left pixel of the sign, for the anchor of <paramref name="sign"/> at picture column <paramref name="centre"/>
    /// and row <paramref name="anchorRow"/>: one pixel under the lowest row of the bar's frame, ending with the bar's right
    /// end, but never over the gem or the wings beside it.
    /// </summary>
    public static (int Left, int Top) Place(ComboSign sign, int centre, int anchorRow)
    {
        ArgumentNullException.ThrowIfNull(sign);
        var width = EnemyLifeBarLayout.WidthPx(sign.Class, sign.Distance);
        var gem = EnemyLifeBarLayout.GemRadiusPx(sign.Class, sign.Distance);
        var gemReach = sign.Class == EnemyClass.ElitePlus ? gem + WingsPx : gem;
        var barBottom = anchorRow - EnemyLifeBarLayout.GapAboveHeadPx - EnemyLifeBarLayout.GemDropPx(gem);
        var atTheEnd = centre - (width / 2) + width - SizePx;
        var besideTheGem = centre + gemReach + 2;
        return (Math.Max(atTheEnd, besideTheGem), barBottom + 1);
    }
}
