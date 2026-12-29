using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1630: the plain pointed bar of an ordinary enemy; the measure of 40 x 5 stays.</summary>
public class NormalLifeBarShapeTests
{
    private static readonly HudColor Blood = new(200, 30, 40);

    public static TheoryData<int> Widths() => new()
    {
        EnemyLifeBarLayout.WidthPx(EnemyClass.Normal, EnemyLifeBarLayout.NearMetres),
        EnemyLifeBarLayout.WidthPx(EnemyClass.Normal, EnemyLifeBarLayout.FarMetres),
    };

    // The columns of the middle row that hold the red of the fill.
    private static int[] Filled(int width, float share) => NormalLifeBarShape.Pixels(width, share)
        .Where(pixel => pixel.Y == 2 && pixel.Colour == Blood).Select(pixel => pixel.X).Order().ToArray();

    [Theory]
    [MemberData(nameof(Widths))]
    public void The_bar_keeps_its_width_and_five_rows_with_one_dark_row_below(int width)
    {
        var pixels = NormalLifeBarShape.Pixels(width, 1f).ToList();

        Assert.Equal(5, EnemyLifeBarLayout.HeightPx(EnemyClass.Normal));
        Assert.Equal((0, width - 1), (pixels.Min(pixel => pixel.X), pixels.Max(pixel => pixel.X)));
        Assert.Equal((0, 5), (pixels.Min(pixel => pixel.Y), pixels.Max(pixel => pixel.Y)));
        Assert.Equal(pixels.Count, pixels.Select(pixel => (pixel.X, pixel.Y)).Distinct().Count());
        // The row below is the dark seam only, inset by the points.
        Assert.Equal(Enumerable.Range(2, width - 4), pixels.Where(pixel => pixel.Y == 5).Select(pixel => pixel.X));
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public void Both_ends_are_pointed(int width)
    {
        var pixels = NormalLifeBarShape.Pixels(width, 0.5f).Where(pixel => pixel.Y < 5).ToList();
        int[] Rows(int column) => pixels.Where(pixel => pixel.X == column).Select(pixel => pixel.Y).Order().ToArray();

        foreach (var (outer, inner, whole) in new[] { (0, 1, 2), (width - 1, width - 2, width - 3) })
        {
            Assert.Equal(new[] { 2 }, Rows(outer));
            Assert.Equal(new[] { 1, 2, 3 }, Rows(inner));
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Rows(whole));
        }
    }

    [Theory]
    [InlineData(40, 1f, 38)]
    [InlineData(40, 0.5f, 19)]
    [InlineData(40, 0.25f, 10)] // 9.5 rounds to the even column
    [InlineData(40, 0f, 0)]
    [InlineData(20, 1f, 18)]
    [InlineData(20, 0.5f, 9)]
    public void The_red_glass_fills_from_the_left_by_the_share_of_life(int width, float share, int columns)
    {
        Assert.Equal(Enumerable.Range(1, columns), Filled(width, share));
    }
}
