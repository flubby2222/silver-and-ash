using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>
/// Issue #694: a body in the corner between two blocks of a real boss portal's stone. In the corner of one stepped jamb
/// every push points away from the other block too, so one pass is enough there. Only a body wider than the opening meets
/// blocks that push against each other - the left and the right jamb - and needs the further passes. No figure is that
/// wide today (<see cref="BodySizes.WidestFigureDiameter"/>), so this body is wider than all of them.
/// </summary>
public class PortalStoneWedgeTests
{
    private const float MiddleX = 10f;
    private const float DoorPlaneZ = 9f;
    private const float Radius = 1.2f;
    private const float Height = BodySizes.Player.Height;
    private const float Gravity = 20f;
    private const float Speed = 2.8f;

    [Theory]
    [InlineData(0f, 6f)]       // on the floor: wedged between the innermost runs of the two jambs
    [InlineData(3.3f, 7.4f)]   // falling: at the jambs its feet are 0.2 m below the ledges on them - it steps up and is wedged between the arches
    public void A_body_wider_than_the_opening_stops_wedged_between_both_sides_and_never_in_the_stone(float startY, float startZ)
    {
        Assert.True(Radius > BossPortalShape.OpeningHalfWidth, "It would fit through - the test would prove nothing.");
        var onTheLedge = startY > 0f;
        var level = Hall();
        var portal = Assert.Single(level.Portals);
        var steering = new EnemySteering(Radius, Height, Gravity, repathTicks: 1);
        var position = new Vector3(MiddleX - 0.1f, startY, startZ);
        var velocity = Vector3.Zero;

        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond; tick++)
        {
            (position, velocity) = steering.Walk(level, position, velocity, new Vector3(0f, 0f, Speed), []);

            Assert.True(DeepestIn(portal, position) < 0.001f, $"tick {tick}: {DeepestIn(portal, position)} m in the stone at {position}");
        }

        // Both corners of the innermost run touch it: the middle stands as far before them as Pythagoras says.
        var innermost = BossPortalShape.Runs - 1;
        var corners = onTheLedge ? BossPortalShape.ArchEnd(innermost) : BossPortalShape.RunEnd(innermost);
        var before = MathF.Sqrt((Radius * Radius) - (BossPortalShape.OpeningHalfWidth * BossPortalShape.OpeningHalfWidth));
        Assert.Equal(onTheLedge ? BossPortalShape.Spring : 0f, position.Y, 0.001f);
        Assert.Equal(MiddleX, position.X, 0.002f);
        Assert.Equal(DoorPlaneZ - corners - before, position.Z, 0.002f);
    }

    // How deep the circle reaches into the ground plan of any block beside the body: every block from a step above its
    // feet to its head (reckoned here once more, so a mistake in the collision does not hide itself).
    private static float DeepestIn(BossPortal portal, Vector3 position)
    {
        var middle = new Vector2(position.X, position.Z);
        var deepest = 0f;
        foreach (var stone in portal.Footprint(float.NegativeInfinity, float.PositiveInfinity))
        {
            if (stone.Top > position.Y + BodySizes.Player.StepHeight && stone.Bottom < position.Y + Height - 0.001f)
            {
                deepest = MathF.Max(deepest, Radius - Vector2.Distance(middle, Vector2.Clamp(middle, stone.Min, stone.Max)));
            }
        }

        return deepest;
    }

    // Two rooms under 6 m, joined by the two cells of a boss door in the wall of row 4, with the portal in it.
    private static Level Hall()
    {
        var cells = new Cell[10, 10];
        for (var x = 0; x < 10; x++)
        {
            for (var z = 0; z < 10; z++)
            {
                var isWall = x is 0 or 9 || z is 0 or 9 || (z == 4 && x is not (4 or 5));
                cells[x, z] = isWall ? Cell.Wall : new Cell(false, 0f, BossPortalShape.Height);
            }
        }

        return new Level(cells, 2, 2).WithPortals([new BossPortal(MiddleX, DoorPlaneZ, 0f, PassesAlongZ: true)]);
    }
}
