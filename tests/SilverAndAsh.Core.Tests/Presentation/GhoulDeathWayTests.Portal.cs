using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public partial class GhoulDeathWayTests
{
    // How deep in millimetres the body may still lap into the portal's stone: its corners jut like the corner of a wall,
    // and the way out is worked out with a few points only (the measured most is 75 mm, beside the buttress).
    private const float PortalMost = 85f;

    // Every other direction: measuring against the portal is slow.
    private static readonly int[] PortalTurns = [0, 90, 180, 270];

    public static TheoryData<bool, bool, GhoulDeathStyle, bool> PortalPlaces
    {
        get
        {
            var data = new TheoryData<bool, bool, GhoulDeathStyle, bool>();
            // Both ways the passage can run with the door open, and once shut.
            foreach (var (alongZ, open) in new[] { (true, true), (false, true), (true, false) })
            {
                foreach (var row in DyingGhoul.Deaths())
                {
                    data.Add(alongZ, open, (GhoulDeathStyle)row[0], (bool)row[1]);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(PortalPlaces))]
    public void At_the_boss_portal_the_body_lies_outside_of_its_stone(bool alongZ, bool open, GhoulDeathStyle style, bool strong)
    {
        var hall = new PortalHall(alongZ);
        var level = open ? Opened(hall) : hall.World().Level;
        Assert.Single(level.Portals);
        var body = DyingGhoul.Of(strong);
        var untouched = 0f;
        foreach (var (name, motion) in DyingGhoul.MainPoses)
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, body.Pose(motion));
            foreach (var (spot, at) in PortalSpots(hall, strong, open))
            {
                foreach (var turn in PortalTurns)
                {
                    var place = Matrix4x4.CreateScale(strong ? 1.3f : 1f) *
                        Matrix4x4.CreateRotationY(turn * MathF.PI / 180f) * Matrix4x4.CreateTranslation(at);
                    var way = new GhoulDeathWay(level, play, place, BeginsWith(play, place));

                    var depth = body.DepthInStone(level, End(play, place * Matrix4x4.CreateTranslation(way.At(GhoulDeathTable.Samples))));

                    Assert.True(depth <= PortalMost, $"{name}, {spot}, turned by {turn}: {depth:0} mm in the stone.");
                    // Once is enough: measuring a body deep in the portal's stone is slow.
                    untouched = untouched > 100f ? untouched : body.DepthInStone(level, End(play, place));
                }
            }
        }

        Assert.True(untouched > 100f, "Without the way out it would lie in the stone - otherwise this test shows nothing.");
    }

    // Places beside the stone, from where the round body of the ghoul is just clear of it. Behind a closed door only those
    // in front of the wall exist.
    private static IEnumerable<(string Spot, Vector3 At)> PortalSpots(PortalHall hall, bool strong, bool open)
    {
        var clear = (BodySizes.Ghoul.Radius * (strong ? 1.3f : 1f)) + 0.01f;
        yield return ("before the buttress", hall.At(-1.86f, -(BossPortalShape.Buttress.AlongTo + clear)));
        yield return ("beside the buttress", hall.At(BossPortalShape.Buttress.AcrossFrom - clear, -(BossPortalShape.HalfDepth + clear)));
        if (open)
        {
            yield return ("at the jamb in the opening", hall.At(-(BossPortalShape.OpeningHalfWidth - clear), 0f));
            yield return ("at the mouth of the portal", hall.At(1.6f - clear, -0.9f));
        }
    }

    // The level of the hall after the boss door was opened with F, as in the game.
    private static Level Opened(PortalHall hall)
    {
        var world = hall.World();
        world.Ghouls[0].PlaceAt(hall.At(3f, -6f));
        world.Player.PlaceAt(hall.At(0f, -2f));
        var towards = hall.At(0f, 0f) - world.Player.Position;
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(-(MathF.Atan2(towards.X, towards.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity, 0f),
        });
        world.Tick(PlayerInput.None with { Interact = true });
        for (var tick = 0; tick < 600 && world.Doors[0].OpenFraction < 1f; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(1f, world.Doors[0].OpenFraction);
        return world.Level;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Over_the_stone_and_between_it_nothing_is_in_the_stone(bool alongZ)
    {
        var hall = new PortalHall(alongZ);
        var level = Opened(hall);
        var feet = hall.At(0f, -3f);
        var feetOnGround = new Vector2(feet.X, feet.Z);

        // Between the jambs, under the middle of the arch, over the cover plate and over the doorway's ceiling.
        Vector3[] free =
        [
            hall.At(0f, 0f) + new Vector3(0f, 0.2f, 0f),
            hall.At(0.9f, 0f) + new Vector3(0f, 2f, 0f),
            hall.At(0f, 0f) + new Vector3(0f, 4f, 0f),
            hall.At(-1.86f, -1.1f) + new Vector3(0f, 5.6f, 0f),
        ];
        Assert.All(free, point => Assert.Equal(Vector2.Zero, GhoulDeathRoom.WayOut(level, feetOnGround, [point])));

        // The same places on the ground plane lie in the stone lower down or beside: there the way leads out of it.
        Vector3[] stone =
        [
            hall.At(1.1f, 0f) + new Vector3(0f, 0.2f, 0f),
            hall.At(-1.86f, -1.1f) + new Vector3(0f, 0.2f, 0f),
            hall.At(-1.86f, -1.1f) + new Vector3(0f, 5.35f, 0f),
        ];
        Assert.All(stone, point =>
        {
            var way = GhoulDeathRoom.WayOut(level, feetOnGround, [point]);
            var moved = point + new Vector3(way.X, 0f, way.Y);

            Assert.InRange(way.Length(), 0.05f, 0.4f);
            Assert.DoesNotContain(level.Portals, portal => portal.Contains(moved));
        });
    }
}
