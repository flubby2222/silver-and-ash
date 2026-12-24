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

    [Fact]
    public void Every_kind_of_door_has_a_sign()
    {
        foreach (var kind in Enum.GetValues<DoorKind>())
        {
            Assert.True(Enum.IsDefined(MapDoorSigns.Of(kind).Mark));
        }
    }
}
