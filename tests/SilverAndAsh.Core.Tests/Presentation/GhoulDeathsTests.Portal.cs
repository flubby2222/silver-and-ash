using System.Numerics;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public partial class GhoulDeathsTests
{
    public enum PortalSpot
    {
        AtTheJambInTheOpening,
        BackToTheButtress,
        BesideTheButtress,
    }

    public static TheoryData<PortalSpot, GhoulDeathStyle, bool, bool> KilledAtThePortal
    {
        get
        {
            var data = new TheoryData<PortalSpot, GhoulDeathStyle, bool, bool>();
            foreach (var spot in Enum.GetValues<PortalSpot>())
            {
                foreach (var row in DyingGhoul.Deaths())
                {
                    data.Add(spot, (GhoulDeathStyle)row[0], (bool)row[1], true);
                    data.Add(spot, (GhoulDeathStyle)row[0], (bool)row[1], false);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(KilledAtThePortal))]
    public void Killed_in_a_fight_at_the_boss_portal_it_lies_outside_of_its_stone(PortalSpot spot, GhoulDeathStyle style, bool strong, bool alongZ)
    {
        var hall = new PortalHall(alongZ);
        var seed = Enumerable.Range(1, 1000).First(seed => new GhoulDeathChoice(seed).Next() == style);
        var shown = new Shown(hall.Map, DyingGhoul.Table, strong, seed, hall.Doors);
        Open(shown, hall);
        var (ghoul, player) = Stand(spot, BodySizes.Ghoul.Radius * shown.Ghoul.SizeScale);
        shown.Ghoul.PlaceAt(hall.At(ghoul.X, ghoul.Y));
        shown.World.Player.PlaceAt(hall.At(player.X, player.Y));
        shown.Frames.Clear();
        shown.Frame();

        shown.Fight();
        for (var tick = 0; tick < Lying; tick++)
        {
            shown.Tick(PlayerInput.None);
        }

        Assert.Single(shown.World.Level.Portals);
        Assert.Equal(style, shown.Deaths.StyleOf(shown.Ghoul.Id));
        Assert.Contains(shown.Ghoul.Id, shown.Falling);
        var depth = DyingGhoul.Of(strong).DepthInStone(shown.World.Level, shown.Frames[shown.Ghoul.Id]);
        Assert.True(depth <= 85f, $"{depth:0} mm in the stone.");
    }

    // Where the ghoul and the player stand, in the portal's measure (across, along).
    private static (Vector2 Ghoul, Vector2 Player) Stand(PortalSpot spot, float radius)
    {
        var clear = radius + 0.01f;
        var front = -(BossPortalShape.Buttress.AlongTo + clear);
        return spot switch
        {
            // Along the jamb, facing out of the portal.
            PortalSpot.AtTheJambInTheOpening => (
                new(-(BossPortalShape.OpeningHalfWidth - clear), 0.3f),
                new(-(BossPortalShape.OpeningHalfWidth - clear), -1.4f)),
            PortalSpot.BackToTheButtress => (new(-1.86f, front), new(-1.86f, front - 1.7f)),
            _ => (
                new(BossPortalShape.Buttress.AcrossFrom - clear, -(BossPortalShape.HalfDepth + clear)),
                new(BossPortalShape.Buttress.AcrossFrom - clear - 0.3f, -(BossPortalShape.HalfDepth + clear) - 1.7f)),
        };
    }

    // Opens the boss door with F and waits until its leaves stand open.
    private static void Open(Shown shown, PortalHall hall)
    {
        shown.Ghoul.PlaceAt(hall.At(3f, -6f));
        shown.World.Player.PlaceAt(hall.At(0f, -2f));
        Face(shown.World.Player, hall.At(0f, 0f) + new Vector3(0f, 1.2f, 0f));
        shown.Tick(PlayerInput.None with { Interact = true });
        for (var tick = 0; tick < 600 && shown.World.Doors[0].OpenFraction < 1f; tick++)
        {
            shown.Tick(PlayerInput.None);
        }

        Assert.Equal(1f, shown.World.Doors[0].OpenFraction);
    }
}
