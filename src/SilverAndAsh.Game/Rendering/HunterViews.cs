using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How the hunter is drawn (issue #948, see <see cref="HunterLook"/>) - swappable like the other figures: the model, or
/// boxes without the file. Pure presentation; where the hunter stands decides Core. Kept apart from the player's own
/// view (first person) so a later co-op view of another player can use the same figure (decision record 0003).
/// </summary>
internal interface IHunterView : IDisposable
{
    /// <summary>
    /// Draws the showroom's hunters that <paramref name="view"/> may see, each where its loop (<see cref="ShowroomHunterCycle"/>)
    /// has taken it after <paramref name="worldTicks"/> ticks. Call between BeginFigures and EndFigures.
    /// </summary>
    void Draw(IReadOnlyList<ExhibitHunter> hunters, ViewCone view, long worldTicks, Balance balance);
}

/// <summary>Loading the hunter's view.</summary>
internal static class HunterViews
{
    /// <summary>The model from <paramref name="directory"/>, or the placeholder if it is missing or broken (a warning in the log). Needs the window.</summary>
    public static IHunterView Load(string directory, FileLog? log)
    {
        var path = Path.Combine(directory, HunterLook.FileName);
        var model = TexturedModel.TryLoad(path, HunterLook.Parts, log);
        return model is null ? new PlaceholderHunterView() : new ModelHunterView(model, path, log);
    }

    /// <summary>Whether <paramref name="view"/> may see a hunter standing at <paramref name="position"/>.</summary>
    public static bool MaySee(this ViewCone view, Vector3 position) =>
        view.MaySee(position + new Vector3(0f, HunterLook.Height / 2f, 0f), HunterLook.BoundingRadius);
}

/// <summary>
/// The model: every part stays as in the file, but the coat swings (issue #1135). Its rig is built from the same file the
/// first time a hunter is drawn (about half a second, once per balance); if the file cannot be read for it, the coat hangs
/// still (a warning in the log). Each hunter keeps its own coat, stepped through every tick since the last picture.
/// </summary>
internal sealed class ModelHunterView(TexturedModel model, string path, FileLog? log) : IHunterView
{
    private static readonly int LeftHalf = IndexOf(CoatShape.LeftHalf);
    private static readonly int RightHalf = IndexOf(CoatShape.RightHalf);

    private readonly Matrix4x4[] _turns = new Matrix4x4[HunterLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[HunterLook.Parts.Count];
    private readonly List<ShowroomHunterCoat> _coats = [];
    private CoatBalance? _builtFor;
    private CoatRig? _rig;
    private Vector3[] _corners = [];
    private IReadOnlyList<ExhibitHunter>? _hunters;

    public void Draw(IReadOnlyList<ExhibitHunter> hunters, ViewCone view, long worldTicks, Balance balance)
    {
        Prepare(hunters, balance.Coat);
        for (var i = 0; i < hunters.Count; i++)
        {
            var pose = _rig is null ? ShowroomHunterCycle.Pose(worldTicks, hunters[i], balance.Player) : _coats[i].Follow(worldTicks, hunters[i], balance.Player);
            if (!view.MaySee(pose.Position))
            {
                continue;
            }

            _turns.AsSpan().Fill(Matrix4x4.Identity);
            model.Rig.Pose(_turns, ModelPlacement.Place(pose.Position, pose.Facing), _frames);
            if (_rig is null)
            {
                model.Draw(_frames);
                continue;
            }

            for (var p = 0; p < _frames.Length; p++)
            {
                if (p != LeftHalf && p != RightHalf)
                {
                    model.DrawPart(p, _frames[p]);
                }
            }

            _coats[i].Sway.Corners(_corners);
            DrawHalf(LeftHalf, _corners.AsSpan(0, _rig.LeftCount));
            DrawHalf(RightHalf, _corners.AsSpan(_rig.LeftCount));
        }
    }

    public void Dispose() => model.Dispose();

    private static int IndexOf(string name) => HunterLook.Parts.Select(part => part.Name).ToList().IndexOf(name);

    // The coat's corners are in model coordinates; the model's are relative to the part's pivot.
    private void DrawHalf(int part, Span<Vector3> corners)
    {
        var pivot = model.Rig.Pivots[part];
        for (var c = 0; c < corners.Length; c++)
        {
            corners[c] -= pivot;
        }

        model.DrawBent(part, _frames[part], corners);
    }

    // The rig once per balance, a coat per hunter, new coats for a new list.
    private void Prepare(IReadOnlyList<ExhibitHunter> hunters, CoatBalance values)
    {
        if (!ReferenceEquals(values, _builtFor))
        {
            _builtFor = values;
            _rig = BuildRig(values);
            _hunters = null;
        }

        if (_rig is null || (ReferenceEquals(hunters, _hunters) && _coats.Count == hunters.Count))
        {
            return;
        }

        _hunters = hunters;
        _coats.Clear();
        _coats.AddRange(hunters.Select(_ => new ShowroomHunterCoat(_rig)));
    }

    private CoatRig? BuildRig(CoatBalance values)
    {
        try
        {
            var rig = CoatRig.Build(CoatShape.Read(File.ReadAllBytes(path)), values);
            if (rig.LeftCount != model.CornerCount(LeftHalf) || rig.CornerCount - rig.LeftCount != model.CornerCount(RightHalf))
            {
                log?.Warning($"Model '{path}': the coat has other corners than raylib loaded - it hangs still.");
                return null;
            }

            _corners = new Vector3[rig.CornerCount];
            return rig;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Warning($"Model '{path}': the coat cannot swing ({exception.Message}) - it hangs still.");
            return null;
        }
    }
}

/// <summary>Boxes in place of the model: legs, coat, head and a hat.</summary>
internal sealed class PlaceholderHunterView : IHunterView
{
    private static readonly Color Coat = new(48, 44, 52, 255);
    private static readonly Color Skin = new(150, 120, 100, 255);

    public void Draw(IReadOnlyList<ExhibitHunter> hunters, ViewCone view, long worldTicks, Balance balance)
    {
        foreach (var hunter in hunters)
        {
            var pose = ShowroomHunterCycle.Pose(worldTicks, hunter, balance.Player);
            if (view.MaySee(pose.Position))
            {
                Draw(pose.Position, pose.Facing);
            }
        }
    }

    public void Dispose()
    {
    }

    private static void Draw(Vector3 position, Vector3 facing)
    {
        var body = ModelPlacement.Place(position, facing);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.45f, 0f) * body, new Vector3(0.4f, 0.9f, 0.3f), Coat);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.2f, 0f) * body, new Vector3(0.55f, 0.7f, 0.35f), Coat);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.65f, 0f) * body, new Vector3(0.22f, 0.25f, 0.22f), Skin);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.82f, 0f) * body, new Vector3(0.5f, 0.08f, 0.5f), Coat);
    }
}
