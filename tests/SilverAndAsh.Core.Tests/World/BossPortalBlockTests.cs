using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Tests.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1342: the boss portal stops shots and bodies block by block exactly where its visible stone stands, and leaves
/// the way in front of it free - on all four mirrored places, with the passage along Z and along X. And Gorm still walks
/// through it.
/// </summary>
public class BossPortalBlockTests
{
    private const float Tick = 1f / SimulationClock.TicksPerSecond;

    // A thin body, so the stop shows one block only: 5 cm to each side, 4 cm high, flying (no steps onto stone).
    private const float Thin = 0.05f;
    private const float ThinHeight = 0.04f;

    private static readonly (float Side, float Front)[] Mirrored = [(1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f)];

    // The stone as the model has it (tools/models/tuer_rahmen_schlank.py, written out here on purpose, not read from
    // BossPortalShape): the place across the passage and the height of the probe, then the faces it must meet - towards
    // the room (metres from the door plane) and towards the passage (metres from its middle, probed at the depth).
    public static TheoryData<string, float, float, float, float, float> Stone => new()
    {
        // block          across  up      front   side    depth
        { "jamb run 1", 1.66f, 1f, 1f, 1.6f, 0.925f },
        { "jamb run 2", 1.5f, 1f, 0.85f, 1.4f, 0.725f },
        { "jamb run 3", 1.3f, 1f, 0.6f, 1.2f, 0.475f },
        { "jamb run 4", 1.1f, 1f, 0.35f, 1f, 0.175f },
        { "jamb run 1, at the floor", 1.66f, 0.1f, 1f, 1.6f, 0.925f },
        { "jamb run 4, below the springing", 1.1f, 3.1f, 0.35f, 1f, 0.175f },
        { "front arch", 1.66f, 3.25f, 1f, 1.6f, 0.75f },
        { "buttress, at the floor", 1.86f, 0.1f, 1.24f, 1.72f, 1.12f },
        { "buttress", 1.86f, 2f, 1.24f, 1.72f, 1.12f },
        { "buttress, below its cover plate", 1.86f, 5.2f, 1.24f, 1.72f, 1.12f },
        { "cover plate", 1.86f, 5.37f, 1.3f, 1.66f, 1.15f },
    };

    [Theory]
    [MemberData(nameof(Stone))]
    public void A_shot_hits_each_block_at_its_face_and_not_before(string block, float across, float up, float front, float side, float depth)
    {
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var fromTheRoom = At(portal, (sideways * across) + (ahead * 2.5f), up);
            AssertHit(block, level, fromTheRoom, -ahead, 2.5f - front, ahead);

            var fromThePassage = At(portal, ahead * depth, up);
            AssertHit(block, level, fromThePassage, sideways, side, -sideways);
        }
    }

    // The splay behind the front arch (issue #1574), 0.05 m above the springing: a straight slope from 1.6 m to either side
    // at 0.35 m before the door plane to 1 m in it. Bodies meet it as steps whose edges lie in its middle. The inner step is
    // only 0.0583 m deep to either side of the door plane: a body fits between its neighbours only right in the plane.
    public static TheoryData<string, float, float, float, float, float> SplaySteps => new()
    {
        { "splay, outer step", 1.5f, 3.25f, 0.2917f, 1.4f, 0.2333f },
        { "splay, middle step", 1.3f, 3.25f, 0.175f, 1.2f, 0.1167f },
        { "splay, inner step", 1.1f, 3.25f, 0.0583f, 1f, 0f },
    };

    [Theory]
    [InlineData(1.5f, 0.2917f)]
    [InlineData(1.3f, 0.175f)]
    [InlineData(1.1f, 0.0583f)]
    public void A_shot_hits_the_splay_on_its_slope_from_the_room_and_from_the_passage(float across, float along)
    {
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var normal = Vector3.Normalize((ahead * 0.6f) - (sideways * 0.35f));
            AssertHit("splay", level, At(portal, (sideways * across) + (ahead * 2.5f), 3.25f), -ahead, 2.5f - along, normal);
            AssertHit("splay", level, At(portal, ahead * along, 3.25f), sideways, across, normal);
        }
    }

    [Theory]
    [MemberData(nameof(Stone))]
    [MemberData(nameof(SplaySteps))]
    public void A_body_flies_tick_by_tick_up_to_the_face_of_each_block_and_stops_there(string block, float across, float up, float front, float side, float depth)
    {
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var fromTheRoom = At(portal, (sideways * across) + (ahead * 2f), up);
            AssertStops(block, level, fromTheRoom, -ahead, 2f - front - Thin);

            var fromThePassage = At(portal, ahead * depth, up);
            AssertStops(block, level, fromThePassage, sideways, side - Thin);
        }
    }

    [Theory]
    [InlineData(1.5f, 0.675f)]  // on the second run of the jamb ...
    [InlineData(1.3f, 0.45f)]   // ... the third ...
    [InlineData(1.1f, 0.22f)]   // ... and the fourth: above it the arch stands further back
    public void A_shot_from_above_hits_the_ledge_a_jamb_leaves_before_its_arch(float across, float along)
    {
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var above = At(portal, (sideways * across) + (ahead * along), 3.4f);
            AssertHit("ledge", level, above, -Vector3.UnitY, 0.2f, Vector3.UnitY);
        }
    }

    [Theory]
    [InlineData("plinth", 1f, 0.3f)]
    [InlineData("plinth", 1.5f, 0.1f)]
    [InlineData("impost", 1.2f, 3.14f)]
    [InlineData("impost", 1.55f, 3.14f)]
    public void Nothing_stops_a_shot_or_a_body_where_the_plinth_and_the_impost_stood(string block, float across, float up)
    {
        // Both stood 0.125 m out of the wall face, up to 0.72 m wide beside the opening. The model has lost them (#1335).
        const float InTheOldBlock = 1.06f;
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var from = At(portal, (ahead * InTheOldBlock), up);
            Assert.True(Raycast.AgainstLevel(level, from, sideways, across) is null, $"{block}: a shot from {from} stopped");

            var (at, _) = Fly(level, from, sideways, ticks: (int)MathF.Ceiling(across / (2f * Tick)));
            Assert.True(Vector3.Dot(at - from, sideways) >= across - 0.001f, $"{block}: a body stopped at {at}");
        }
    }

    [Theory]
    [InlineData(2)]  // he comes from the cell in line with one half of the doorway ...
    [InlineData(3)]  // ... and with the other
    [InlineData(0)]  // and from beside it, round the buttress
    [InlineData(5)]
    public void Gorm_walks_through_the_portal_to_a_player_beyond_it_and_never_stands_in_its_stone(int column)
    {
        // Gorm without attacks, so he walks all the way; every step is his own (Gorm.Act), as in the boss room.
        var balance = Balance.Default with { Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f } };
        var level = LevelParser.Parse("......\n......\n......\n##..##\n......\n......\n..P...");
        var high = Cell.Floor with { CeilingHeight = BossPortalShape.Height };
        var open = Enumerable.Range(0, 6).SelectMany(x => Enumerable.Range(0, 7).Select(z => (x, z)))
            .Where(cell => cell.z != 3 || cell.x is 2 or 3);
        const float DoorPlaneZ = 7f;
        level = level.WithCells(open.Select(cell => (cell.x, cell.z, high))).WithPortals([new BossPortal(6f, DoorPlaneZ, 0f, PassesAlongZ: true)]);
        var player = new Player(level, new Random(0), balance: balance);
        var start = level.CellCenter(column, 0);
        var gorm = new Gorm(9, start, new Random(1), Vector3.UnitZ, balance);
        var wear = new ColumnWear(balance.Columns.HitsToBreak);
        var beyond = DoorPlaneZ + BossPortalShape.Reach + BodySizes.Gorm.Radius;

        for (var tick = 0; tick < 30 * SimulationClock.TicksPerSecond && gorm.Position.Z < beyond; tick++)
        {
            player.Tick(PlayerInput.None);
            gorm.Act(level, [player], [player.Body], [], columns: wear);
            Assert.False(
                BossPortalStoneTests.InStone(level, gorm.Position, BodySizes.Gorm.Radius, BodySizes.Gorm.Height),
                $"tick {tick}: Gorm stands in the stone at {gorm.Position}");
        }

        Assert.True(gorm.Position.Z >= beyond, $"Gorm got from {start} only to {gorm.Position}");
    }

    [Theory]
    [InlineData("cover plate", 1.86f, 1.27f, true, 5.2f, true)]
    [InlineData("below the cover plate, before the buttress", 1.86f, 1.27f, true, 3f, false)]
    [InlineData("foot of the buttress", 1.86f, 1.21f, true, 0f, true)]
    [InlineData("before the foot of the buttress", 1.86f, 1.27f, true, 0f, false)]
    [InlineData("jamb", 0.85f, 0.45f, false, 2f, true)]
    [InlineData("above the ledge of the jamb", 0.85f, 0.45f, false, 3.25f, false)]
    public void A_flier_is_blocked_at_the_heights_of_the_stone_and_only_there(
        string place, float across, float along, bool besideIt, float feet, bool blocked)
    {
        // Issue #694: unlike a column the portal does not stop a body at every height, so a bat learns here that it must
        // climb or sink. `along` is the point of the bat nearest to the door plane where it is before the stone (besideIt),
        // else its middle.
        foreach (var (level, portal, sideways, ahead) in Places())
        {
            var at = At(portal, (sideways * across) + (ahead * (along + (besideIt ? BodySizes.Bat.Radius : 0f))), feet);

            Assert.True(
                CharacterCollision.BlockedAtHeight(level, at, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight) == blocked,
                $"{place}: a bat at {at} is {(blocked ? "not " : "")}blocked");
        }
    }

    [Theory]
    [InlineData(0f, true)]    // jumps off the cover plate
    [InlineData(0.8f, false)] // falls onto it
    [InlineData(0.8f, true)]  // rises above it
    public void The_stone_under_the_feet_is_no_ceiling(float above, bool jumps)
    {
        // Issue #694: over the cover plate a body moves tick by tick exactly as over a plain floor at the plate's height.
        const float Ceiling = 10f;
        var plate = BossPortalShape.CoverPlate;
        var player = Balance.Default.Player;
        var floorOfPlateHeight = Cell.Floor with { FloorHeight = plate.Top, CeilingHeight = Ceiling };
        foreach (var (level, portal, sideways, ahead) in Places(Ceiling))
        {
            var plain = level.WithPortals([]).WithCells(
                Enumerable.Range(0, 6).SelectMany(x => Enumerable.Range(0, 6).Select(z => (x, z, floorOfPlateHeight))));
            // Near its front edge: further back the body would reach the arches too, whose top is another step up.
            var overThePlate = (sideways * ((plate.AcrossFrom + plate.AcrossTo) / 2f)) + (ahead * (BossPortalShape.HalfDepth + BodySizes.Player.Radius + 0.02f));
            var start = (Position: At(portal, overThePlate, plate.Top + above), Velocity: new Vector3(0f, jumps ? player.JumpSpeed : 0f, 0f), IsGrounded: false);
            var (onStone, onFloor) = (start, start);
            var highest = start.Position.Y;

            for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond; tick++)
            {
                onStone = Fall(level, onStone.Position, onStone.Velocity);
                onFloor = Fall(plain, onFloor.Position, onFloor.Velocity);

                Assert.True(onStone == onFloor, $"tick {tick}: over the plate {onStone}, over a floor {onFloor}");
                highest = MathF.Max(highest, onStone.Position.Y);
            }

            Assert.True(onStone.IsGrounded, $"never landed: {onStone}");
            Assert.Equal(plate.Top, onStone.Position.Y);
            Assert.Equal(jumps, highest > start.Position.Y + 0.5f);
        }

        (Vector3 Position, Vector3 Velocity, bool IsGrounded) Fall(Level level, Vector3 position, Vector3 velocity) =>
            CharacterCollision.MoveVertically(
                level, position, velocity, BodySizes.Player.Radius, BodySizes.Player.Height, player.Gravity, SimulationClock.SecondsPerTick);
    }

    [Theory]
    [InlineData(0f, 0f)]       // a falling stone asks for its middle
    [InlineData(0.1f, 0f)]     // a piece of loot for its square
    [InlineData(0.04f, 0.06f)] // and with a gap round it
    public void The_ground_plan_of_the_stone_is_covered_right_up_to_each_of_its_sides(float halfWidth, float gap)
    {
        // Issue #627: the cover plate reaches out furthest. Its outer side, its front and the side towards the passage,
        // on all mirrored places and along both axes: so each block is asked from smaller and larger X and Z.
        const float Hair = 0.005f;
        var plate = BossPortalShape.CoverPlate;
        var (acrossMiddle, alongMiddle) = ((plate.AcrossFrom + plate.AcrossTo) / 2f, (plate.AlongFrom + plate.AlongTo) / 2f);
        var reach = halfWidth + gap;
        foreach (var (_, portal, sideways, ahead) in Places())
        {
            AssertSide("outer side", hair => (sideways * (plate.AcrossTo + reach + hair)) + (ahead * alongMiddle));
            AssertSide("front", hair => (sideways * acrossMiddle) + (ahead * (plate.AlongTo + reach + hair)));
            AssertSide("side towards the passage", hair => (sideways * (plate.AcrossFrom - reach - hair)) + (ahead * alongMiddle));

            void AssertSide(string side, Func<float, Vector3> beside)
            {
                Assert.True(Covers(beside(-Hair)), $"{side}, {sideways}, {ahead}: just inside it is free");
                Assert.False(Covers(beside(Hair)), $"{side}, {sideways}, {ahead}: just outside it is covered");
            }

            bool Covers(Vector3 beside)
            {
                var at = At(portal, beside, 0f);
                return portal.Covers(new Vector2(at.X, at.Z), halfWidth, gap);
            }
        }
    }

    private static void AssertHit(string block, Level level, Vector3 from, Vector3 direction, float distance, Vector3 normal)
    {
        var hit = Raycast.AgainstLevel(level, from, direction, 4f);
        Assert.True(hit is not null, $"{block}: the shot from {from} along {direction} hit nothing");
        var flown = Vector3.Dot(hit.Value.Point - from, direction);
        Assert.True(MathF.Abs(flown - distance) < 0.012f, $"{block}: from {from} along {direction} it flew {flown}, the stone is {distance} away");
        Assert.True(Vector3.Dot(hit.Value.Normal, normal) > 0.99f, $"{block}: from {from} along {direction} the normal is {hit.Value.Normal}");
    }

    private static void AssertStops(string block, Level level, Vector3 from, Vector3 direction, float distance)
    {
        // Two seconds at 2 m/s are longer than any of these ways.
        var (at, _) = Fly(level, from, direction, ticks: 2 * SimulationClock.TicksPerSecond);
        var flown = Vector3.Dot(at - from, direction);
        Assert.True(MathF.Abs(flown - distance) < 0.001f, $"{block}: from {from} along {direction} it flew {flown}, the stone is {distance} away");
        Assert.True((at - from - (direction * flown)).Length() < 0.001f, $"{block}: pushed aside to {at}");
    }

    private static (Vector3 Position, Vector3 Velocity) Fly(Level level, Vector3 from, Vector3 direction, int ticks)
    {
        const float Speed = 2f;
        var body = (Position: from, Velocity: direction * Speed);
        for (var tick = 0; tick < ticks; tick++)
        {
            body = CharacterCollision.Move(level, body.Position, direction * Speed, Thin, Tick, ThinHeight, float.PositiveInfinity);
        }

        return body;
    }

    private static Vector3 At(BossPortal portal, Vector3 beside, float up) => new Vector3(portal.X, portal.Floor + up, portal.Z) + beside;

    // An open floor 12 x 12 m with the portal alone on it - no wall hides a wrong block - the passage along Z and along X,
    // and each of the four mirrored places: the directions out of the middle across the passage and out of the door plane.
    private static IEnumerable<(Level Level, BossPortal Portal, Vector3 Sideways, Vector3 Ahead)> Places(float ceiling = BossPortalShape.Height)
    {
        var high = Cell.Floor with { CeilingHeight = ceiling };
        var open = LevelParser.Parse("P.....\n......\n......\n......\n......\n......")
            .WithCells(Enumerable.Range(0, 6).SelectMany(x => Enumerable.Range(0, 6).Select(z => (x, z, high))));
        foreach (var alongZ in new[] { true, false })
        {
            var portal = new BossPortal(6f, 6f, 0f, alongZ);
            var level = open.WithPortals([portal]);
            foreach (var (side, front) in Mirrored)
            {
                yield return alongZ
                    ? (level, portal, Vector3.UnitX * side, Vector3.UnitZ * front)
                    : (level, portal, Vector3.UnitZ * side, Vector3.UnitX * front);
            }
        }
    }
}
