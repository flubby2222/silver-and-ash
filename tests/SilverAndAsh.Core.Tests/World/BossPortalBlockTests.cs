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

    // The stone as the model has it (tools/models/boss_portal.py, written out here on purpose, not read from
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
        { "arch run 1", 1.66f, 3.25f, 1f, 1.6f, 0.75f },
        { "arch run 2", 1.5f, 3.25f, 0.5f, 1.4f, 0.4f },
        { "arch run 3", 1.3f, 3.25f, 0.3f, 1.2f, 0.2f },
        { "arch run 4", 1.1f, 3.25f, 0.095f, 1f, 0.047f },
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

    [Theory]
    [MemberData(nameof(Stone))]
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
    private static IEnumerable<(Level Level, BossPortal Portal, Vector3 Sideways, Vector3 Ahead)> Places()
    {
        var high = Cell.Floor with { CeilingHeight = BossPortalShape.Height };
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
