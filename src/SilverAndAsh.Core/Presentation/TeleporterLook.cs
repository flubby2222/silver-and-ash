using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The teleporter "circle of mirrors" (issue #1575, replaces the horn crystal of issues #436 and #480): three silver mirrors
/// round a round plate, a fire bowl on each. Three models from tools/models/teleporter.py, one per
/// <see cref="TeleporterState"/>; each has the parts "body" (stone and iron) and "crystal" (the mirror glass - the name of
/// the first teleporter is kept). Neither part moves in its file; the flames are drawn over the bowls
/// (<see cref="TeleporterFlames"/>). The teleporter stands with its origin on the floor in the middle of its cell, turned
/// as its plan says (<see cref="TeleporterPlan.Facing"/>). The glass of a found teleporter shines by itself: no shading by
/// direction, no lantern fall-off (<see cref="Glows"/>). The only sources of light are the flames in the bowls, painted
/// into the textures; a dormant teleporter has none.
/// </summary>
public static class TeleporterLook
{
    public const string Body = "body";
    public const string Crystal = "crystal";

    /// <summary>Height above the floor of the point a player looks at: about the middle of the mirrors.</summary>
    public const float LookHeight = 1.5f;

    /// <summary>
    /// Half the height of the whole teleporter with its flames and sparks (the plate on the floor up to the highest spark):
    /// the middle of the sphere the view cone tests lies this high.
    /// </summary>
    public const float HalfHeight = 1.95f;

    /// <summary>Radius of the sphere round that middle that holds the whole teleporter.</summary>
    public const float BoundingRadius = 2.2f;

    /// <summary>How bright a glowing part stays at any distance (the floor for the lantern; 1 = full light).</summary>
    public const float Glow = 1f;

    private static readonly RigPart[] All = [new(Body, null), new(Crystal, null)];

    /// <summary>The parts of every model, in the order of the rig.</summary>
    public static IReadOnlyList<RigPart> Parts => All;

    /// <summary>The file of the teleporter in <paramref name="state"/>.</summary>
    public static string FileName(TeleporterState state) => state switch
    {
        TeleporterState.Dormant => "teleporter_locked.glb",
        TeleporterState.Active => "teleporter_unlocked.glb",
        TeleporterState.InUse => "teleporter_in_use.glb",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    /// <summary>True for the part that shines by itself: the mirror glass, and only once the teleporter is found.</summary>
    public static bool Glows(string part, TeleporterState state) => state != TeleporterState.Dormant && part == Crystal;

    /// <summary>The name of the place a teleporter marks, as the travel choice shows it.</summary>
    public static string PlaceName(TeleporterSite site) => site switch
    {
        TeleporterSite.Start => "Start Hall",
        TeleporterSite.BossGate => "Boss Gate",
        TeleporterSite.Midway => "Midway Hall",
        TeleporterSite.Far => "Far Hall",
        _ => throw new ArgumentOutOfRangeException(nameof(site), site, null),
    };
}
