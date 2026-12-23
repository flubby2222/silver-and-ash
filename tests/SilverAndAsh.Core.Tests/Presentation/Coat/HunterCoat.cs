using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// The hunter's model and its coat rig with <see cref="Balance.Default"/>, built once for a test class (about half a
/// second), and the showroom's hunter as the game places it.
/// </summary>
public sealed class HunterCoat
{
    /// <summary>Reads the model of the repository and builds the rig.</summary>
    public HunterCoat()
    {
        Parts = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + HunterLook.FileName)));
        Shape = CoatShape.From(Parts);
        Rig = CoatRig.Build(Shape, Balance.Default.Coat);
        Legs = [Parts["leg_hose"], Parts["boot_l"], Parts["boot_r"]];
    }

    /// <summary>The parts of the model by name.</summary>
    public IReadOnlyDictionary<string, GlbMesh> Parts { get; }

    /// <summary>The coat's shape in the model.</summary>
    public CoatShape Shape { get; }

    /// <summary>The rig with the balance of the game.</summary>
    public CoatRig Rig { get; }

    /// <summary>Trousers and boots: the coat must not pass through them.</summary>
    public GlbMesh[] Legs { get; }

    /// <summary>The showroom's hunter (ShowroomExhibits): its place and the way it looks.</summary>
    public static ExhibitHunter Hunter => new(new Vector3(89f, 0f, 13f), Vector3.UnitZ);

    /// <summary>The player's values the loop walks with.</summary>
    public static PlayerBalance Player => Balance.Default.Player;

    /// <summary>The coat's corners as they hang now.</summary>
    public Vector3[] CornersOf(CoatSway sway)
    {
        var corners = new Vector3[Rig.CornerCount];
        sway.Corners(corners);
        return corners;
    }

    /// <summary>How many coat triangles cut a triangle of the legs.</summary>
    public int LegCuts(Vector3[] corners) => HandZone.Cutting(corners, Rig.Triangles, Legs).Count();

    /// <summary>A coat hung at rest at tick 0 of the showroom's loop.</summary>
    public CoatSway AtLoopStart()
    {
        var sway = new CoatSway(Rig);
        var start = ShowroomHunterCycle.Pose(0, Hunter, Player);
        sway.Reset(start.Position, start.Yaw);
        return sway;
    }

    /// <summary>Steps <paramref name="sway"/> through ticks <paramref name="from"/> + 1 to <paramref name="to"/> of the loop.</summary>
    public static void Run(CoatSway sway, long from, long to)
    {
        for (var t = from + 1; t <= to; t++)
        {
            var pose = ShowroomHunterCycle.Pose(t, Hunter, Player);
            sway.Step(pose.Position, pose.Yaw);
        }
    }
}
