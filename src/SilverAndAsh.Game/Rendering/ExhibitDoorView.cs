using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The doors only the showroom shows (issue #1574, <see cref="ExhibitDoorLook"/>): merchant, loot room and barred door,
/// opening and closing in a loop. Their stone frames are <see cref="DoorView"/>'s (<see cref="DoorView.DrawFrame"/>). A
/// door without its model or without the frame of a face is left out: the doorway stays a bare opening.
/// </summary>
internal sealed class ExhibitDoorView : IDisposable
{
    // As for a door of one cell (DoorView): 2 m wide, 3.5 m high, open leaves within 0.65 m of the wall's faces.
    private const float MiddleHeight = 1.75f;
    private const float BoundingRadius = 2.75f;

    private readonly Dictionary<ExhibitDoorKind, TexturedModel> _models;
    private readonly Matrix4x4[] _turns;
    private readonly Matrix4x4[] _frames;

    private ExhibitDoorView(Dictionary<ExhibitDoorKind, TexturedModel> models)
    {
        _models = models;
        var most = Enum.GetValues<ExhibitDoorKind>().Max(kind => ExhibitDoorLook.Parts(kind).Count);
        _turns = new Matrix4x4[most];
        _frames = new Matrix4x4[most];
    }

    /// <summary>Loads the models from <paramref name="directory"/>. A missing or broken one: a warning in the log. Needs the window.</summary>
    public static ExhibitDoorView Load(string directory, FileLog? log)
    {
        var models = new Dictionary<ExhibitDoorKind, TexturedModel>();
        foreach (var kind in Enum.GetValues<ExhibitDoorKind>())
        {
            if (TexturedModel.TryLoad(Path.Combine(directory, ExhibitDoorLook.FileName(kind)), ExhibitDoorLook.Parts(kind), log) is { } model)
            {
                models[kind] = model;
            }
        }

        return new ExhibitDoorView(models);
    }

    /// <summary>
    /// Draws every door of <paramref name="doors"/> that <paramref name="view"/> may see, its bolt back and its leaves open
    /// as <paramref name="pose"/> says, in its frame from <paramref name="frames"/>. Call between BeginFigures and EndFigures.
    /// </summary>
    public void Draw(
        IReadOnlyList<ExhibitDoor> doors, (float Unlocked, float Open) pose, ViewCone view, SurfaceVariants surfaces, LevelTextures textures, DoorView frames)
    {
        foreach (var door in doors)
        {
            var frame = ExhibitDoorLook.FrameKind(door.Kind);
            if (_models.TryGetValue(door.Kind, out var model)
                && view.MaySee(door.Position + new Vector3(0f, MiddleHeight, 0f), BoundingRadius)
                && frames.DrawFrame(frame, door.X, door.Z, door.Side, door.Position, surfaces, textures))
            {
                DrawLeaves(model, door.Kind, pose, Matrix4x4.CreateRotationY(DoorPose.Yaw(frame, door.Side)) * Matrix4x4.CreateTranslation(door.Position));
            }
        }
    }

    public void Dispose()
    {
        foreach (var model in _models.Values)
        {
            model.Dispose();
        }
    }

    private void DrawLeaves(TexturedModel model, ExhibitDoorKind kind, (float Unlocked, float Open) pose, Matrix4x4 place)
    {
        var parts = ExhibitDoorLook.Parts(kind);
        var turns = _turns.AsSpan(0, parts.Count);
        var frames = _frames.AsSpan(0, parts.Count);
        ExhibitDoorLook.Turns(kind, pose.Unlocked, pose.Open, turns);
        model.Rig.Pose(turns, place, frames);
        for (var i = 0; i < parts.Count; i++)
        {
            if (ExhibitDoorLook.Shows(parts[i].Name, pose.Unlocked))
            {
                model.DrawPart(i, frames[i]);
            }
        }
    }
}
