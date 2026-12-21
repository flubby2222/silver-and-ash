using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The stone of the boss portal in a running world (issue #598): the jambs leave a passage only as wide as the opening
/// (2 m at the door plane), the buttresses stand out of the wall beside it, and a shot at the stone ends there. Where the
/// model has no stone - the plinths and imposts went with issue #1335 - nothing stops anybody (issue #1342).
/// </summary>
public class BossPortalStoneTests
{
    // Room 0 (start) in row 0, the boss door in cells (2, 1) and (3, 1) - its portal's middle at x 6 m, its door plane
    // at z 3 m - and room 1 (boss room) in rows 2-9. The player starts at the middle of cell (2, 0): x 5 m, a metre
    // beside the middle of the opening, right in front of the left jamb.
    private const string Map =
        "#.P..#\n##..##\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#...G#\n######";

    // The same with a bat in the start room (cell (4, 0)), awake: the world flies it (issue #627).
    private const string BatMap =
        "#.P.B#\n##..##\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#....#\n#...G#\n######";

    private const float MiddleX = 6f;
    private const float DoorPlaneZ = 3f;
    private const float Radius = BodySizes.Player.Radius;

    // The middle of the left buttress (1.72-2 m beside the middle of the passage).
    private const float BesideTheButtressX = MiddleX - 1.86f;

    // So high a floor in front of the portal that a jumping player's head reaches the cover plate (5.3 m).
    private const float HighFront = 2.6f;

    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);

    // Move.X goes to the view's right: looking along +Z that is world -X, towards the left jamb.
    private static readonly PlayerInput StrafeToTheLeftJamb = new(new Vector2(1f, 0f), Vector2.Zero, false);
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    [Fact]
    public void The_world_frames_its_boss_door_with_a_portal_at_the_middle_of_both_cells()
    {
        var world = World();

        var portal = Assert.Single(world.Level.Portals);
        Assert.Equal(new BossPortal(MiddleX, DoorPlaneZ, 0f, PassesAlongZ: true), portal);
    }

    [Fact]
    public void A_player_who_walks_straight_at_the_buttress_stops_in_front_of_it()
    {
        // The buttress stands 0.24 m out of the wall (z 1.76 m), from the floor up (issue #1342: before that a plinth the
        // model no longer has stood here).
        var world = World();
        RunTicks(world, PressF, 1);
        world.Player.PlaceAt(new Vector3(BesideTheButtressX, 0f, 1f));

        RunTicks(world, Forward, 120);

        var at = world.Player.Position;
        Assert.Equal(DoorPlaneZ - BossPortalShape.Buttress.AlongTo - Radius, at.Z, 0.01f);
        Assert.Equal(BesideTheButtressX, at.X, 0.01f);
        Assert.False(CharacterCollision.Overlaps(world.Level, at, Radius));
        Assert.False(world.Rooms[1].IsSealed);
    }

    [Fact]
    public void A_player_who_walks_straight_on_a_metre_beside_the_middle_slides_along_the_stepped_jamb_into_the_opening()
    {
        // Issue #1342: a plinth stopped him here until it went from the model (issue #1335) - an invisible stop. Now he
        // passes its place and slides along the corners of the jamb's runs, never into the stone.
        var world = World();
        RunTicks(world, PressF, 1);
        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Doors.BossOpenTime) + 1);
        Assert.Equal(5f, world.Player.Position.X);

        for (var tick = 0; tick < 300 && world.Player.Position.Z < 6f; tick++)
        {
            world.Tick(Forward);
            Assert.False(InStone(world.Level, world.Player.Position, Radius, BodySizes.Player.Height), $"tick {tick}: {world.Player.Position}");
        }

        Assert.True(world.Player.Position.Z >= 6f, $"stopped at {world.Player.Position}");
    }

    [Fact]
    public void A_player_who_jumps_to_the_foot_of_the_jamb_lands_on_the_floor_where_the_plinth_stood()
    {
        // Issue #1342: until then a plinth stood here, 1-2 m beside the middle, 0.125 m out of the wall and 0.5 m high, and
        // he landed on it - in the picture on nothing. He jumps in front of the opening, 0.3 m beside the middle, drifting
        // slowly (a tenth of full input) towards the left jamb, his body reaching over the old plinth's place.
        const float PlinthFrom = 1f;
        const float PlinthOut = 1.125f;
        var world = World();
        RunTicks(world, PressF, 1);
        var start = new Vector3(MiddleX - 0.3f, 0f, DoorPlaneZ - PlinthOut + 0.075f - Radius);
        world.Player.PlaceAt(start);
        Assert.False(InStone(world.Level, start, Radius, BodySizes.Player.Height));

        var drift = new PlayerInput(new Vector2(0.1f, 0f), Vector2.Zero, false);
        RunTicks(world, drift with { Jump = true }, 1);
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && !world.Player.IsGrounded; tick++)
        {
            world.Tick(drift);

            var at = world.Player.Position;
            Assert.False(InStone(world.Level, at + new Vector3(0f, 0.01f, 0f), Radius, BodySizes.Player.Height - 0.01f), $"tick {tick}: {at}");
        }

        Assert.True(world.Player.IsGrounded, $"never landed: {world.Player.Position}");
        RunTicks(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond);

        var standing = world.Player.Position;
        Assert.Equal(0f, standing.Y, 0.001f);
        Assert.True(world.Player.IsGrounded);
        Assert.InRange(MiddleX - standing.X, PlinthFrom - Radius + 0.01f, BossPortalShape.HalfWidth);
        Assert.True(standing.Z + Radius > DoorPlaneZ - PlinthOut, $"not at the plinth's place: {standing}");
        Assert.False(InStone(world.Level, standing + new Vector3(0f, 0.01f, 0f), Radius, BodySizes.Player.Height - 0.01f));
        RunTicks(world, PlayerInput.None, SimulationClock.TicksPerSecond);
        Assert.Equal(standing, world.Player.Position);
    }

    [Fact]
    public void A_player_who_jumps_below_the_cover_plate_bumps_his_head_and_stays_on_his_line()
    {
        // Issue #635: he stands in front of the left buttress, below its cover plate, which juts 6 cm further out - since
        // issue #1342 the only stone of the portal over anybody's head (the impost this test jumped at is no longer in the
        // model). The floor in front of the portal lies so high here that his jump would carry his head past the plate's
        // bottom (5.3 m). The plate is a ceiling: his head stops at its bottom, he loses his upward speed there and comes
        // down where he stood - he is not pushed away from the buttress.
        var world = World(frontFloor: HighFront, ceiling: 8f);
        var plate = BossPortalShape.CoverPlate;
        var belowThePlate = BelowTheCoverPlate(HighFront, Radius);
        world.Player.PlaceAt(belowThePlate);
        RunTicks(world, PlayerInput.None, 10);
        Assert.True(world.Player.IsGrounded);
        Assert.Equal(belowThePlate, world.Player.Position);

        world.Tick(PlayerInput.None with { Jump = true });
        var highest = 0f;
        var bumped = 0;
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && !world.Player.IsGrounded; tick++)
        {
            var before = world.Player.Velocity.Y;
            world.Tick(PlayerInput.None);

            var at = world.Player.Position;
            Assert.Equal(belowThePlate.X, at.X, 0.0001f);
            Assert.Equal(belowThePlate.Z, at.Z, 0.0001f);
            Assert.True(at.Y + BodySizes.Player.Height <= plate.Bottom + 0.0001f, $"tick {tick}: his head at {at.Y + BodySizes.Player.Height}");
            Assert.False(InStone(world.Level, at + new Vector3(0f, 0.01f, 0f), Radius, BodySizes.Player.Height - 0.02f), $"tick {tick}: {at}");
            if (before > 0f && world.Player.Velocity.Y <= 0f && at.Y + BodySizes.Player.Height > plate.Bottom - 0.001f)
            {
                bumped++;
            }

            highest = MathF.Max(highest, at.Y);
        }

        // His head really reached the plate and stopped rising there - the test would prove nothing otherwise.
        Assert.Equal(1, bumped);
        Assert.Equal(plate.Bottom - BodySizes.Player.Height, highest, 0.0001f);
        Assert.True(world.Player.IsGrounded, $"never landed: {world.Player.Position}");
        Assert.Equal(belowThePlate, world.Player.Position);
    }

    [Theory]
    [InlineData(BesideTheButtressX, 0.5f, HighFront, 5.3f)]
    [InlineData(MiddleX - 1.3f, 0.01f, 0.5f, 3.2f)]
    public void A_player_who_jumps_beside_the_cover_plate_or_where_the_impost_was_rises_to_the_full_height_of_his_jump(
        float x, float outOfTheWall, float floor, float passes)
    {
        // Fehlerzweig of issue #635: the same jump half a metre out from the wall - the plate is a ceiling only above
        // him, here his head rises past its bottom. And issue #1342: right at the wall 1.3 m beside the middle, from as
        // high as the plinth was, his head rises past 3.075-3.2 m, where an impost the model no longer has stopped it.
        var world = World(frontFloor: floor, ceiling: 8f);
        var inFront = new Vector3(x, floor, DoorPlaneZ - BossPortalShape.HalfDepth - Radius - outOfTheWall);
        world.Player.PlaceAt(inFront);
        RunTicks(world, PlayerInput.None, 10);

        world.Tick(PlayerInput.None with { Jump = true });
        var highest = 0f;
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && !world.Player.IsGrounded; tick++)
        {
            world.Tick(PlayerInput.None);
            highest = MathF.Max(highest, world.Player.Position.Y);
        }

        Assert.True(highest + BodySizes.Player.Height > passes, $"his head rose only to {highest + BodySizes.Player.Height}");
        Assert.True(world.Player.IsGrounded);
        Assert.Equal(inFront.X, world.Player.Position.X, 0.0001f);
        Assert.Equal(inFront.Z, world.Player.Position.Z, 0.0001f);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.00005f, false)]
    [InlineData(0f, true)]
    [InlineData(0.00005f, true)]
    public void A_head_at_the_cover_plate_s_bottom_has_it_as_a_ceiling_and_is_not_pushed_aside(float intoTheStone, bool ghoul)
    {
        // Issue #635, the border between ceiling and stone in the way: a body in front of the left buttress below the
        // cover plate (the impost until issue #1342), its head exactly at the plate's bottom or 0.05 mm into it (less than
        // the 0.1 mm a head may touch it). The plate is its ceiling - rising stops there - and not in its way: standing
        // still it is not pushed off its place. The rule holds for every body, not only a player's: also for a ghoul
        // (0.4 m wide, 1 m high).
        var level = World(ceiling: 8f).Level;
        var plate = BossPortalShape.CoverPlate;
        var (radius, height) = ghoul
            ? (BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height)
            : (BodySizes.Player.Radius, BodySizes.Player.Height);
        var at = BelowTheCoverPlate(plate.Bottom + intoTheStone - height, radius);
        var player = Balance.Default.Player;

        var (moved, _) = CharacterCollision.Move(level, at, Vector3.Zero, radius, SimulationClock.SecondsPerTick, height);
        var (risen, velocity, _) = CharacterCollision.MoveVertically(
            level, at, new Vector3(0f, player.JumpSpeed, 0f), radius, height, player.Gravity, SimulationClock.SecondsPerTick);

        Assert.Equal(at.X, moved.X);
        Assert.Equal(at.Z, moved.Z);
        Assert.True(velocity.Y <= 0f, $"still rising at {velocity.Y} m/s");
        Assert.True(risen.Y + height <= plate.Bottom + intoTheStone, $"its head rose to {risen.Y + height}");
    }

    [Fact]
    public void A_player_who_jumps_below_the_cover_plate_of_a_raised_portal_stays_on_his_line_though_his_head_rounds_into_it()
    {
        // Issue #635, the same jump as on floor 0, but every cell 2.69 m up. There the head stopped at the plate's bottom
        // does not come out at that bottom again in float32: (7.99 - 1.8) + 1.8 is a hair (0.5 micrometres) above 7.99.
        // He is not pushed off his line for that hair - his head only touches the plate.
        const float Floor = 2.69f;
        var world = World(floor: Floor, frontFloor: HighFront, ceiling: 8f);
        var portal = Assert.Single(world.Level.Portals);
        Assert.Equal(Floor, portal.Floor);
        var bottom = Floor + BossPortalShape.CoverPlate.Bottom;
        var belowThePlate = BelowTheCoverPlate(HighFront + Floor, Radius);
        world.Player.PlaceAt(belowThePlate);
        RunTicks(world, PlayerInput.None, 10);
        Assert.Equal(belowThePlate, world.Player.Position);

        world.Tick(PlayerInput.None with { Jump = true });
        var roundedIn = 0;
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && !world.Player.IsGrounded; tick++)
        {
            world.Tick(PlayerInput.None);

            var at = world.Player.Position;
            Assert.Equal(belowThePlate.X, at.X, 0.0001f);
            Assert.Equal(belowThePlate.Z, at.Z, 0.0001f);
            Assert.True(at.Y + BodySizes.Player.Height <= bottom + 0.0001f, $"tick {tick}: his head at {at.Y + BodySizes.Player.Height}");
            roundedIn += at.Y + BodySizes.Player.Height > bottom ? 1 : 0;
        }

        // His head really came out above the plate's bottom - the test would prove nothing otherwise.
        Assert.True(roundedIn >= 1, "his head never rounded above the plate's bottom");
        Assert.True(world.Player.IsGrounded, $"never landed: {world.Player.Position}");
        Assert.Equal(belowThePlate, world.Player.Position);
    }

    [Fact]
    public void A_player_who_strafes_at_a_jamb_in_the_doorway_stops_at_the_opening()
    {
        var world = World();
        StandInTheDoorway(world);
        Assert.InRange(world.Player.Position.Z, DoorPlaneZ - BossPortalShape.RunStart(2), DoorPlaneZ + BossPortalShape.RunStart(2));

        RunTicks(world, StrafeToTheLeftJamb, 120);

        // At the door plane the innermost run leaves 1 m to either side of the middle.
        var at = world.Player.Position;
        Assert.Equal(MiddleX - (BossPortalShape.OpeningHalfWidth - Radius), at.X, 0.01f);
        Assert.False(CharacterCollision.Overlaps(world.Level, at, Radius));
        RunTicks(world, StrafeToTheLeftJamb, 30);
        Assert.Equal(at.X, world.Player.Position.X, 0.001f);
    }

    [Fact]
    public void A_player_who_walks_through_the_opening_gets_into_the_boss_room_without_touching_the_stone()
    {
        var world = World();
        RunTicks(world, PressF, 1);

        for (var tick = 0; tick < 300 && world.Player.Position.Z < 6f; tick++)
        {
            world.Tick(IntoTheOpening(world));
            Assert.False(CharacterCollision.Overlaps(world.Level, world.Player.Position, Radius), $"tick {tick}: {world.Player.Position}");
        }

        Assert.True(world.Player.Position.Z >= 6f);
        Assert.True(world.Rooms[1].IsSealed);
    }

    [Fact]
    public void A_player_in_the_outer_reveal_at_the_hard_stop_is_pushed_into_the_opening_and_not_into_the_buttress()
    {
        // In co-op a second player can still stand in the doorway when the leaves stop. The outer reveal - 0.65 m into
        // the boss room, 0.8 m beside the middle - is free of stone; clamped to the door box (2 m to either side)
        // instead of the opening, the push would set the player into the buttress.
        var world = World();
        var door = world.Doors[0];
        RunTicks(world, PressF, 1);
        for (var tick = 0; tick < 300 && !world.Rooms[1].IsSealed; tick++)
        {
            world.Tick(IntoTheOpening(world));
        }

        Assert.True(world.Rooms[1].IsSealed);
        Assert.False(door.Blocks);
        var inTheReveal = new Vector3(MiddleX - 0.8f, 0f, DoorPlaneZ + 0.65f);
        Assert.False(CharacterCollision.Overlaps(world.Level, inTheReveal, Radius));
        world.Player.PlaceAt(inTheReveal);

        for (var tick = 0; tick < 200 && !door.Blocks; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var at = world.Player.Position;
        Assert.True(door.Blocks);
        Assert.False(CharacterCollision.Overlaps(world.Level, at, Radius), $"the player is at {at}");
        var inside = BossPortalShape.OpeningHalfWidth - Radius;
        Assert.InRange(at.X, MiddleX - inside - 1e-4f, MiddleX + inside + 1e-4f);
    }

    // A bat flies over any floor, but not through stone: hit by a charged club, it flies with the push (Bat.Act) at its
    // hover height (2.2 m, below the springing) - into the jamb in the doorway, the buttress in the boss room, or on
    // through the opening.
    [Fact]
    public void A_bat_knocked_at_a_jamb_in_the_doorway_stops_at_the_opening()
    {
        var world = World(BatMap);

        var at = KnockBat(world, new Vector3(MiddleX, BodySizes.Bat.HoverHeight, DoorPlaneZ), -Vector3.UnitX);

        Assert.Equal(MiddleX - (BossPortalShape.OpeningHalfWidth - BodySizes.Bat.Radius), at.X, 0.01f);
        Assert.Equal(DoorPlaneZ, at.Z, 0.001f);
    }

    [Fact]
    public void A_bat_knocked_at_a_buttress_stops_in_front_of_it()
    {
        // The left buttress stands 1.72-2 m beside the middle (x 4-4.28 m), up to 1.24 m in front of the door plane; the
        // bat comes at the middle of its face (nearer its edge it would round the stepped corner into the opening).
        var world = World(BatMap);
        var buttress = BossPortalShape.Buttress;
        var x = MiddleX - ((buttress.AcrossFrom + buttress.AcrossTo) / 2f);

        var at = KnockBat(world, new Vector3(x, BodySizes.Bat.HoverHeight, 5.5f), -Vector3.UnitZ);

        Assert.Equal(DoorPlaneZ + buttress.AlongTo + BodySizes.Bat.Radius, at.Z, 0.01f);
        Assert.Equal(x, at.X, 0.001f);
    }

    [Fact]
    public void A_bat_knocked_through_the_opening_flies_on_through_it()
    {
        var world = World(BatMap);

        var at = KnockBat(world, new Vector3(MiddleX, BodySizes.Bat.HoverHeight, 5.5f), -Vector3.UnitZ);

        Assert.True(at.Z < DoorPlaneZ - 1f, $"the bat is at {at}");
        Assert.Equal(MiddleX, at.X, 0.001f);
    }

    // Knocks the world's bat away with a charged club from where it is placed and lets the world fly the push out, tick
    // by tick (GameWorld.Tick, issue #627); it never enters the stone.
    private static Vector3 KnockBat(GameWorld world, Vector3 from, Vector3 direction)
    {
        // The door open (the bars lifted, the leaves swung back), so only the stone stands in the way.
        RunTicks(world, PressF, 1);
        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Doors.BossOpenTime) + 1);
        Assert.False(world.Doors[0].Blocks);
        var bat = Assert.Single(world.Bats);
        bat.PlaceAt(from);
        var club = Balance.Default.Club;
        bat.Knockback.Blow(direction, club.ChargedKnockback, club.KnockbackTime);
        for (var tick = 0; tick < 60 && bat.Knockback.IsActive; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(InStone(world.Level, bat.Position, BodySizes.Bat.Radius, BodySizes.Bat.Height), $"tick {tick}: {bat.Position}");
        }

        Assert.False(bat.Knockback.IsActive);
        Assert.Equal(BodySizes.Bat.HoverHeight, bat.Position.Y, 0.001f);
        return bat.Position;
    }

    /// <summary>
    /// True if a body (feet at <paramref name="at"/>) touches the portal's stone anywhere from its feet to its top - the
    /// portal's own geometry, independent of the collision's step rule, so it holds for walking and flying bodies alike.
    /// </summary>
    internal static bool InStone(Level level, Vector3 at, float radius, float height)
    {
        var portal = Assert.Single(level.Portals);
        for (var y = at.Y; y <= at.Y + height; y += 0.1f)
        {
            for (var angle = 0f; angle < MathF.Tau; angle += MathF.Tau / 16f)
            {
                var edge = at + new Vector3(MathF.Cos(angle) * radius * 0.99f, y - at.Y, MathF.Sin(angle) * radius * 0.99f);
                if (portal.Contains(edge))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [Fact]
    public void A_shot_at_a_jamb_ends_on_its_face()
    {
        var world = World();
        StandInTheDoorway(world);
        world.Player.View.ApplyMouse(new Vector2(MathF.PI / 2f, 0f), 1f);   // from +Z to -X: the left jamb
        Assert.Equal(-1f, world.Player.View.Forward.X, 0.0001f);

        world.Tick(Shoot);

        var impact = Assert.Single(world.Events.OfType<BulletImpact>());
        Assert.Equal(MiddleX - BossPortalShape.OpeningHalfWidth, impact.Point.X, 0.01f);
        Assert.Equal(Vector3.UnitX, impact.Normal);
    }

    [Theory]
    [InlineData(2.9f)]
    [InlineData(3.1f)]
    [InlineData(3.3f)]
    [InlineData(3.5f)]
    public void A_shot_at_the_upper_corner_of_a_cover_plate_ends_on_its_face(float x)
    {
        // Issue #642: a player in the start room, beside the left cover plate (x 4-4.34 m, 1.7-2 m in z, 5.3-5.45 m up),
        // shoots steeply up at its outer face (x 4 m) 1.2 cm below its top edge. Only about 1.3 cm of the shot lie in the
        // stone before it comes out of the top - a long step of 0.1 m would land past the corner, and the shot would end
        // on the wall or the ceiling behind it. From four places, so the long steps fall differently. Until issue #1342
        // the shot went down at the buttress's bottom edge, 0.5 m above the floor; now the buttress stands on the floor.
        var world = World(ceiling: 8f);
        var plate = BossPortalShape.CoverPlate;
        var target = new Vector3(MiddleX - plate.AcrossTo, plate.Top - 0.012f, 1.8f);
        var at = new Vector3(x, 0f, DoorPlaneZ - BossPortalShape.HalfDepth - Radius - 0.05f);
        world.Player.PlaceAt(at);
        RunTicks(world, PlayerInput.None, 10);
        Assert.Equal(at, world.Player.Position);

        var eye = world.Player.EyePosition;
        var aim = Vector3.Normalize(target - eye);
        var view = world.Player.View;
        view.ApplyMouse(new Vector2(view.YawRadians - MathF.Atan2(aim.X, aim.Z), view.PitchRadians - MathF.Asin(aim.Y)), 1f);
        Assert.True(Vector3.Distance(aim, view.Forward) < 1e-5f, $"aims along {view.Forward}, not {aim}");

        // It really comes out of the top, still in front of the wall (z 2 m): it would end somewhere else, not on the
        // plate's outer face.
        var leaves = eye + (aim * ((plate.Top - eye.Y) / aim.Y));
        Assert.True(leaves.Z < DoorPlaneZ - BossPortalShape.HalfDepth, $"leaves the plate at {leaves}");
        Assert.True(Vector3.Distance(target, leaves) < 0.02f, $"leaves the plate at {leaves}");

        world.Tick(Shoot);

        var impact = Assert.Single(world.Events.OfType<BulletImpact>());
        Assert.Equal(-Vector3.UnitX, impact.Normal);
        Assert.True(Vector3.Distance(target, impact.Point) < 0.01f, $"the shot ended at {impact.Point}");
    }

    [Fact]
    public void A_shot_through_the_opening_flies_on_to_the_far_wall()
    {
        var world = World();
        StandInTheDoorway(world);

        world.Tick(Shoot);

        var impact = Assert.Single(world.Events.OfType<BulletImpact>());
        Assert.Equal(20f, impact.Point.Z, 0.01f);
        Assert.Equal(-Vector3.UnitZ, impact.Normal);
    }

    // Feet at that height in front of the left buttress, a centimetre clear of it: the cover plate juts 6 cm further out
    // than the buttress, so it lies above the edge of the body.
    private static Vector3 BelowTheCoverPlate(float feet, float radius) =>
        new(BesideTheButtressX, feet, DoorPlaneZ - BossPortalShape.Buttress.AlongTo - radius - 0.01f);

    // floor: every cell raised by that much, floor and ceiling alike - the portal stands on it. frontFloor: the start
    // room's floor in front of the portal that much higher. ceiling: the height of the ceiling above floor.
    private static GameWorld World(
        string map = Map, float floor = 0f, float frontFloor = 0f, float ceiling = Cell.DefaultCeilingHeight)
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 6, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Boss, "boss", 0, 2, 6, 8, 1, Rows(2, 9), [(4, 9)], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South, DoorKind.Boss) { MoreCells = [(3, 1)] }];
        var level = LevelParser.Parse(map);
        level = level.WithCells(
            Enumerable.Range(0, level.Depth).SelectMany(z => Enumerable.Range(0, level.Width).Select(x =>
                (x, z, level[x, z] with { FloorHeight = floor + (z == 0 ? frontFloor : 0f), CeilingHeight = ceiling + floor }))));
        return new GameWorld(level, 1, Balance.Default, doors, rooms);

        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z), (4, z) }).ToList();
    }

    // Opens the door, walks into the opening up to the door plane and lets the player come to rest there.
    private static void StandInTheDoorway(GameWorld world)
    {
        RunTicks(world, PressF, 1);
        for (var tick = 0; tick < 300 && world.Player.Position.Z < DoorPlaneZ - 0.2f; tick++)
        {
            world.Tick(IntoTheOpening(world));
        }

        RunTicks(world, PlayerInput.None, 60);
        Assert.False(world.Rooms[1].IsSealed);
    }

    // Forward (+Z) and towards the middle of the opening, in the player's own view.
    private static PlayerInput IntoTheOpening(GameWorld world)
    {
        var aside = Math.Clamp((MiddleX - world.Player.Position.X) * 2f, -1f, 1f);
        var direction = new Vector3(aside, 0f, 1f);
        var view = world.Player.View;
        return new PlayerInput(new Vector2(Vector3.Dot(direction, view.FlatRight), Vector3.Dot(direction, view.FlatForward)), Vector2.Zero, false);
    }
}
