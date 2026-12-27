using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>
/// Issue #661: rays and the collision of bodies run many times a tick, so none of them may make an object - the garbage
/// collector would have to clear them away and hold the game for a moment.
/// </summary>
public class CollisionAllocationTests
{
    private const float Radius = BodySizes.Player.Radius;
    private const float Height = BodySizes.Player.Height;
    private const float Step = BodySizes.Player.StepHeight;
    private const float Tick = SimulationClock.SecondsPerTick;

    private static readonly BossPortal Portal = new(8f, 8f, 0f, PassesAlongZ: true);

    // An open floor from 2 to 14 m, 10 m high, walls round it: the portal in the middle, a column at (4, 4).
    private static readonly Level Hall = MakeHall();

    // Each question answers whether it found what stands there - so it is asked where it has to do its whole work.
    private static readonly Dictionary<string, Func<bool>> Questions = new()
    {
        ["ColumnAt"] = () => Hall.ColumnAt(new Vector3(4f, 1f, 4f)) is not null && Hall.ColumnAt(new Vector3(12f, 1f, 3f)) is null,
        ["a shot at the column"] = () => Raycast.AgainstLevel(Hall, new Vector3(4f, 1f, 7f), -Vector3.UnitZ, 20f) is { Distance: > 2f and < 3f },
        ["a shot at the wall"] = () => Raycast.AgainstLevel(Hall, new Vector3(12f, 1f, 7f), -Vector3.UnitZ, 20f) is { Distance: > 4.9f and < 5.1f },
        ["a shot at the portal"] = () => Raycast.AgainstLevel(Hall, new Vector3(9.86f, 1f, 12f), -Vector3.UnitZ, 20f) is { Distance: > 2.7f and < 2.8f },
        ["sight through the portal"] = () => LineOfSight.IsClear(Hall, new Vector3(8f, 1f, 12f), new Vector3(8f, 1f, 4f)),
        ["no sight through its stone"] = () => !LineOfSight.IsClear(Hall, new Vector3(9.86f, 1f, 12f), new Vector3(9.86f, 1f, 4f)),
        ["FloorAndCeiling"] = () => CharacterCollision.FloorAndCeiling(Hall, new Vector3(2.2f, 0f, 2.2f), Radius) is (0f, 10f),
        ["Overlaps"] = () => CharacterCollision.Overlaps(Hall, new Vector3(2.2f, 0f, 2.2f), Radius) && !CharacterCollision.Overlaps(Hall, new Vector3(12f, 0f, 4f), Radius),
        ["BlockedAtHeight"] = () => !CharacterCollision.BlockedAtHeight(Hall, new Vector3(2.2f, 0f, 2.2f), Radius, Height, Step),
        ["Move into a corner"] = () => CharacterCollision.Move(Hall, new Vector3(2.4f, 0f, 2.4f), new Vector3(-6f, 0f, -6f), Radius, Tick).Velocity == Vector3.Zero,
        ["Move against the portal"] = () => CharacterCollision.Move(Hall, new Vector3(9.86f, 0f, 9.6f), new Vector3(0f, 0f, -6f), Radius, Tick, climbs: true).Velocity == Vector3.Zero,
        ["MoveVertically on the floor"] = () => Fall(new Vector3(12f, 0f, 4f)) is (0f, true),
        ["MoveVertically on the cover plate"] = () => Fall(new Vector3(9.86f, BossPortalShape.CoverPlate.Top, 9.5f)) is (> 5.4f, true),
        ["the ground plan of the portal"] = () => Portal.Covers(new Vector2(9.86f, 9.1f), 0.1f) && Portal.StandsOn(new Vector2(9.86f, 9.1f)),
    };

    public static TheoryData<string> Names => [.. Questions.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void It_makes_no_object(string name)
    {
        var ask = Questions[name];

        // The first time the runtime itself makes objects (it sets up types and tables).
        Assert.True(ask(), $"{name}: did not find what stands there");

        const int Times = 20;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Times; i++)
        {
            ask();
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(bytes == 0, $"{name}: {bytes / (double)Times:0.#} bytes each time");
    }

    private static (float Y, bool IsGrounded) Fall(Vector3 position)
    {
        var (at, _, isGrounded) = CharacterCollision.MoveVertically(
            Hall, position, Vector3.Zero, Radius, Height, Balance.Default.Player.Gravity, Tick);
        return (at.Y, isGrounded);
    }

    private static Level MakeHall()
    {
        var high = Cell.Floor with { CeilingHeight = 10f };
        return LevelParser.Parse("########\n#P.....#\n#......#\n#......#\n#......#\n#......#\n#......#\n########")
            .WithCells(Enumerable.Range(1, 6).SelectMany(x => Enumerable.Range(1, 6).Select(z => (x, z, high))))
            .WithColumns([new Column(4f, 4f)])
            .WithPortals([Portal]);
    }
}
