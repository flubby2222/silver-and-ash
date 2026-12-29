using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The walk over the blocks of a boss portal (<see cref="BossPortal.Stones"/>, issue #661): in which order they come - a
/// body between two of them is pushed out block by block, so another order puts it elsewhere - and which a height still
/// touches.
/// </summary>
public class BossPortalStonesTests
{
    private const float X = 10f;
    private const float Z = 20f;

    // The sides of the four mirrored places in the order they come: across the passage, then along it.
    private static readonly (float Across, float Along)[] MirrorOrder = [(1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_blocks_come_one_after_the_other_each_with_its_four_mirrored_places_in_the_same_order(bool passesAlongZ)
    {
        var portal = new BossPortal(X, Z, 0f, passesAlongZ);
        var expected = BossPortalShape.Blocks.SelectMany(block => MirrorOrder.Select(side => (
            Across: Rounded(side.Across * (block.AcrossFrom + block.AcrossTo) / 2f),
            Along: Rounded(side.Along * (block.AlongFrom + block.AlongTo) / 2f),
            block.Bottom,
            block.Top)));

        var walked = Listed(portal.Footprint(float.NegativeInfinity, float.PositiveInfinity)).Select(stone =>
        {
            var middle = ((stone.Min + stone.Max) / 2f) - portal.Middle;
            return (
                Across: Rounded(passesAlongZ ? middle.X : middle.Y),
                Along: Rounded(passesAlongZ ? middle.Y : middle.X),
                stone.Bottom,
                stone.Top);
        });

        Assert.Equal(expected, walked);
    }

    [Fact]
    public void A_block_that_only_touches_the_heights_asked_for_is_not_in_the_way()
    {
        var portal = new BossPortal(X, Z, 0f, PassesAlongZ: true);
        var plate = BossPortalShape.CoverPlate;

        // Feet exactly on its top, and a head exactly at its bottom ...
        Assert.Equal(0, PlatesBetween(plate.Top, plate.Top + 2f));
        Assert.Equal(0, PlatesBetween(plate.Bottom - 2f, plate.Bottom));

        // ... and the next number that reaches into it.
        Assert.Equal(4, PlatesBetween(MathF.BitDecrement(plate.Top), plate.Top + 2f));
        Assert.Equal(4, PlatesBetween(plate.Bottom - 2f, MathF.BitIncrement(plate.Bottom)));

        int PlatesBetween(float from, float to) =>
            Listed(portal.Footprint(from, to)).Count(stone => stone.Bottom == plate.Bottom && stone.Top == plate.Top);
    }

    private static List<PortalStone> Listed(BossPortal.Stones stones)
    {
        var list = new List<PortalStone>();
        foreach (var stone in stones)
        {
            list.Add(stone);
        }

        return list;
    }

    // To the millimetre: the places are sums and differences of floats.
    private static float Rounded(float metres) => MathF.Round(metres, 3);
}
