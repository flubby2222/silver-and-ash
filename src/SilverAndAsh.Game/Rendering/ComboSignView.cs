using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the combo sign (issue #1016) pixel by pixel into the small picture: pale gold with a dark rim, so it holds before
/// a bright ground. Two versions for the choice after the film: by default the hand that is next (blade or bullet); with the
/// environment variable <c>SILVERANDASH_COMBO_SIGN=a</c> one fixed sign, blade and firearm crossed. The rejected one goes.
/// </summary>
internal static class ComboSignView
{
    private static readonly Color Light = new(238, 228, 160, 255);
    private static readonly Color Shade = new(227, 202, 111, 255);
    private static readonly Color Rim = new(20, 14, 24, 255);

    private static readonly bool Crossed = Environment.GetEnvironmentVariable("SILVERANDASH_COMBO_SIGN") == "a";

    // Nine rows of nine pixels, the highest bit the left column. The rim around them is added when drawn.
    private static readonly int[] Blade =
    [
        0b000000011,
        0b000000111,
        0b000001110,
        0b000011100,
        0b010111000,
        0b001110000,
        0b001100000,
        0b011010000,
        0b110000000,
    ];

    private static readonly int[] Bullet =
    [
        0b000010000,
        0b000111000,
        0b001111100,
        0b001111100,
        0b000000000,
        0b001111100,
        0b001111100,
        0b001111100,
        0b011111110,
    ];

    // The blade from the lower left, its point at the upper right; a firearm across it, its blunt muzzle at the upper left
    // and its grip hanging down at the lower right.
    private static readonly int[] CrossedBoth =
    [
        0b111000001,
        0b111000011,
        0b111000110,
        0b011101100,
        0b001111000,
        0b010111100,
        0b001100111,
        0b011000111,
        0b110000110,
    ];

    /// <summary>Draws <paramref name="signs"/> in the order they come, seen by <paramref name="camera"/>.</summary>
    public static void Draw(IReadOnlyList<ComboSign> signs, Camera3D camera, int pictureWidth, int pictureHeight)
    {
        foreach (var sign in signs)
        {
            var point = Raylib.GetWorldToScreenEx(sign.Anchor, camera, pictureWidth, pictureHeight);
            var (left, top) = ComboSignLayout.Place(sign, (int)MathF.Round(point.X), (int)point.Y);
            Draw(sign.NextHand, left, top);
        }
    }

    /// <summary>Draws the sign for <paramref name="nextHand"/> with its top left pixel, rim included, at the given place.</summary>
    public static void Draw(WeaponHand nextHand, int left, int top)
    {
        var rows = Crossed ? CrossedBoth : nextHand == WeaponHand.Melee ? Blade : Bullet;
        for (var y = 0; y < ComboSignLayout.SizePx; y++)
        {
            for (var x = 0; x < ComboSignLayout.SizePx; x++)
            {
                if (IsSet(rows, x - 1, y - 1))
                {
                    Raylib.DrawRectangle(left + x, top + y, 1, 1, y <= ComboSignLayout.SizePx / 2 ? Light : Shade);
                }
                else if (TouchesSet(rows, x - 1, y - 1))
                {
                    Raylib.DrawRectangle(left + x, top + y, 1, 1, Rim);
                }
            }
        }
    }

    private static bool IsSet(int[] rows, int x, int y) =>
        y >= 0 && y < rows.Length && x >= 0 && x < rows.Length && (rows[y] & (1 << (rows.Length - 1 - x))) != 0;

    private static bool TouchesSet(int[] rows, int x, int y) =>
        Enumerable.Range(-1, 3).Any(dy => Enumerable.Range(-1, 3).Any(dx => IsSet(rows, x + dx, y + dy)));
}
