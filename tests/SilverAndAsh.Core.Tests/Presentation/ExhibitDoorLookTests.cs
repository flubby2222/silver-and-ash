using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1574: the doors of merchant and loot room and the barred door have their models, but no place in the game yet -
/// the showroom opens and closes them.
/// </summary>
public class ExhibitDoorLookTests
{
    private const int MostTriangles = 400;

    // The parts of the open door may not reach into the middle of the passage (as DoorModelTests).
    private const float Doorway = 0.3f;

    private static byte[] Model(ExhibitDoorKind kind) => File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{ExhibitDoorLook.FileName(kind)}"));

    public static TheoryData<ExhibitDoorKind> Kinds => [.. Enum.GetValues<ExhibitDoorKind>()];

    // Every corner of the shown parts in the file's space, by part.
    private static Dictionary<string, List<Vector3>> Posed(ExhibitDoorKind kind, float unlocked, float open)
    {
        var bytes = Model(kind);
        var file = GlbScene.Read(bytes);
        var corners = GlbVertices.Read(bytes);
        var parts = ExhibitDoorLook.Parts(kind);
        var turns = new Matrix4x4[parts.Count];
        var frames = new Matrix4x4[parts.Count];
        ExhibitDoorLook.Turns(kind, unlocked, open, turns);
        new Rig(parts, parts.Select(part => file.Single(p => p.Name == part.Name).Pivot).ToArray()).Pose(turns, Matrix4x4.Identity, frames);
        return Enumerable.Range(0, parts.Count)
            .Where(i => ExhibitDoorLook.Shows(parts[i].Name, unlocked))
            .ToDictionary(i => parts[i].Name, i => corners[parts[i].Name].Select(corner => Vector3.Transform(corner, frames[i])).ToList());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_file_has_exactly_the_parts_that_move_and_at_most_400_triangles(ExhibitDoorKind kind)
    {
        var bytes = Model(kind);

        Assert.Equal(ExhibitDoorLook.Parts(kind).Select(part => part.Name).Order(), GlbScene.Read(bytes).Select(part => part.Name).Order());
        Assert.InRange(GlbMeshes.Read(bytes).Values.Sum(mesh => mesh.Triangles.Count / 3), 1, MostTriangles);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Fully_open_the_door_leaves_the_doorway_towards_the_back_of_its_frame(ExhibitDoorKind kind)
    {
        foreach (var (part, corners) in Posed(kind, 1f, 1f).Where(posed => posed.Key != ExhibitDoorLook.Pintle))
        {
            Assert.DoesNotContain(corners, at => MathF.Abs(at.X) < Doorway && MathF.Abs(at.Z) < Doorway);
            Assert.True(corners.Average(at => at.Z) < 0f, $"{part} of the {kind} door swings to the front.");
        }

        Assert.Equal(kind == ExhibitDoorKind.Gate, DoorPose.OpensOneWay(ExhibitDoorLook.FrameKind(kind)));
    }

    [Fact]
    public void The_padlock_goes_first_then_the_bar_hangs_down_and_the_bolt_slides_back()
    {
        foreach (var part in new[] { ExhibitDoorLook.Padlock, ExhibitDoorLook.Shackle, ExhibitDoorLook.Bail })
        {
            Assert.True(ExhibitDoorLook.Shows(part, 0f));
            Assert.False(ExhibitDoorLook.Shows(part, 0.01f));
        }

        Assert.True(ExhibitDoorLook.Shows(ExhibitDoorLook.Bolt, 1f));

        // The bar lies across both leaves; free it hangs at its right end and no longer reaches the left leaf.
        var barred = Posed(ExhibitDoorKind.Loot, 0f, 0f)[ExhibitDoorLook.Bolt];
        var free = Posed(ExhibitDoorKind.Loot, 1f, 0f)[ExhibitDoorLook.Bolt];
        Assert.True(barred.Min(at => at.X) < -0.3f && barred.Max(at => at.Y) - barred.Min(at => at.Y) < 0.3f);
        Assert.True(free.Min(at => at.X) > 0f, $"The free bar still reaches to x = {free.Min(at => at.X)}.");
        Assert.True(free.Min(at => at.Y) < barred.Min(at => at.Y) - 0.5f && free.Min(at => at.Y) > 0f);

        var shut = Posed(ExhibitDoorKind.Gate, 0f, 0f)[ExhibitDoorLook.Bolt];
        var back = Posed(ExhibitDoorKind.Gate, 1f, 0f)[ExhibitDoorLook.Bolt];
        Assert.Equal(ExhibitDoorLook.BoltTravel, back[0].X - shut[0].X, 0.0001f);
    }

    [Fact]
    public void The_hooks_of_the_barred_door_stay_in_the_stone()
    {
        Assert.Equal(Posed(ExhibitDoorKind.Gate, 0f, 0f)[ExhibitDoorLook.Pintle], Posed(ExhibitDoorKind.Gate, 1f, 1f)[ExhibitDoorLook.Pintle]);
    }
}
