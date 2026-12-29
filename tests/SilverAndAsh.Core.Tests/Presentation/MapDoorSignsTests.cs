using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The signs of the doors on the map (issue #1488).</summary>
public class MapDoorSignsTests
{
    // The kinds a door on the map can show closed: an unbroken cracked wall never shows.
    private static readonly DoorKind[] ShownClosed = [DoorKind.Normal, DoorKind.Iron, DoorKind.Locked, DoorKind.Boss];

    [Theory]
    [InlineData(DoorKind.Normal, MapDoorMark.None)]
    [InlineData(DoorKind.Iron, MapDoorMark.IronPlate)]
    [InlineData(DoorKind.Locked, MapDoorMark.Padlock)]
    [InlineData(DoorKind.Boss, MapDoorMark.Skull)]
    public void A_closed_door_shows_the_mark_of_its_kind(DoorKind kind, MapDoorMark mark) =>
        Assert.Equal(mark, MapDoorSigns.Of(kind).MarkFor(open: false));

    [Fact]
    public void Kinds_differ_by_the_form_of_their_mark_and_by_colour()
    {
        var signs = ShownClosed.Select(MapDoorSigns.Of).ToList();

        Assert.Equal(signs.Count, signs.Select(sign => sign.MarkFor(open: false)).Distinct().Count());
        Assert.Equal(signs.Count, signs.Select(sign => sign.Colour).Distinct().Count());
    }

    [Theory]
    [InlineData(DoorKind.Normal, MapDoorMark.None)]
    [InlineData(DoorKind.Iron, MapDoorMark.None)]
    [InlineData(DoorKind.Locked, MapDoorMark.None)]
    [InlineData(DoorKind.Boss, MapDoorMark.Skull)]
    [InlineData(DoorKind.Cracked, MapDoorMark.None)]
    public void An_open_door_loses_its_mark_only_the_boss_door_keeps_the_skull(DoorKind kind, MapDoorMark mark) =>
        Assert.Equal(mark, MapDoorSigns.Of(kind).MarkFor(open: true));

    // Issue #1570, from the playtest of 0.14.0: "the metal door symbol is somehow huge on the map". A map cell is at most
    // 28 window pixels wide, whatever the window; on a large level it shrinks to a few pixels, while the padlock and the
    // skull keep at least 10 canvas pixels of a canvas 480 high. The plate stays in its cell or weighs no more than the
    // padlock, whose body is 0.7 of its height wide.
    [Theory]
    [InlineData(480)]
    [InlineData(720)]
    [InlineData(1080)]
    [InlineData(1440)]
    public void The_iron_plate_stays_in_its_door_cell_or_weighs_no_more_than_the_padlock(int windowHeight)
    {
        var smallestMark = 10f * windowHeight / 480f;
        for (var tenths = 30; tenths <= 280; tenths++)
        {
            var cell = tenths / 10f;
            var plate = MapIronPlate.For(cell, smallestMark);
            var padlockWidth = MathF.Max(cell * 0.7f, smallestMark) * 0.7f;

            Assert.True(
                plate.Outer <= cell || plate.Outer <= padlockWidth + 0.5f,
                $"Cell {cell}: the plate with its rim is {plate.Outer} wide, the padlock {padlockWidth}.");
        }
    }

    [Theory]
    [InlineData(480)]
    [InlineData(720)]
    [InlineData(1080)]
    [InlineData(1440)]
    public void The_iron_plate_is_the_square_of_its_door_and_never_shrinks_out_of_sight(int windowHeight)
    {
        var smallestMark = 10f * windowHeight / 480f;
        for (var tenths = 30; tenths <= 280; tenths++)
        {
            var cell = tenths / 10f;
            var plate = MapIronPlate.For(cell, smallestMark);

            // The square of a door is 70 % of its cell; beside large marks the plate is not smaller than 0.65 of them.
            var wanted = MathF.Max(cell * 0.7f, smallestMark * 0.65f);
            Assert.InRange(plate.Outer, wanted - 0.51f, wanted + 0.51f);
        }
    }

    // The window heights of issue #1570: the smallest mark is 10 canvas pixels, the canvas 480 high.
    [Theory]
    [InlineData(480)]
    [InlineData(720)]
    [InlineData(1080)]
    [InlineData(1440)]
    public void The_four_rivets_of_the_iron_plate_stay_apart(int windowHeight)
    {
        var smallestMark = 10f * windowHeight / 480f;
        for (var tenths = 30; tenths <= 280; tenths++)
        {
            var cell = tenths / 10f;
            var plate = MapIronPlate.For(cell, smallestMark);

            Assert.True(plate.Rivet >= 1 && plate.Inset >= 1, $"Cell {cell}: {plate}.");
            Assert.True(plate.Side - (2 * plate.Inset) - (2 * plate.Rivet) >= 1, $"Cell {cell}: the rivets touch ({plate}).");
        }
    }

    [Fact]
    public void Every_kind_of_door_has_a_sign()
    {
        foreach (var kind in Enum.GetValues<DoorKind>())
        {
            Assert.True(Enum.IsDefined(MapDoorSigns.Of(kind).Mark));
        }
    }
}
