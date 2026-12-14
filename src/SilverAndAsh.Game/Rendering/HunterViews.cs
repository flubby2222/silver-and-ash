using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How the hunter is drawn (issue #948, see <see cref="HunterLook"/>) - swappable like the other figures: the model, or
/// boxes without the file. Pure presentation; where the hunter stands decides Core. Kept apart from the player's own
/// view (first person) so a later co-op view of another player can use the same figure (decision record 0003).
/// </summary>
internal interface IHunterView : IDisposable
{
    /// <summary>Draws a hunter standing at <paramref name="position"/>, looking along <paramref name="facing"/>.</summary>
    void Draw(Vector3 position, Vector3 facing);
}

/// <summary>Loading the hunter's view and drawing the showroom's hunters.</summary>
internal static class HunterViews
{
    /// <summary>The model from <paramref name="directory"/>, or the placeholder if it is missing or broken (a warning in the log). Needs the window.</summary>
    public static IHunterView Load(string directory, FileLog? log)
    {
        var model = TexturedModel.TryLoad(Path.Combine(directory, HunterLook.FileName), HunterLook.Parts, log);
        return model is null ? new PlaceholderHunterView() : new ModelHunterView(model);
    }

    /// <summary>Draws every hunter of <paramref name="hunters"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this IHunterView figure, IReadOnlyList<ExhibitHunter> hunters, ViewCone view)
    {
        foreach (var hunter in hunters)
        {
            if (view.MaySee(hunter.Position + new Vector3(0f, HunterLook.Height / 2f, 0f), HunterLook.BoundingRadius))
            {
                figure.Draw(hunter.Position, hunter.Facing);
            }
        }
    }
}

/// <summary>The model: nothing moves in the file, every part stays at rest.</summary>
internal sealed class ModelHunterView(TexturedModel model) : IHunterView
{
    private readonly Matrix4x4[] _turns = new Matrix4x4[HunterLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[HunterLook.Parts.Count];

    public void Draw(Vector3 position, Vector3 facing)
    {
        _turns.AsSpan().Fill(Matrix4x4.Identity);
        model.Rig.Pose(_turns, ModelPlacement.Place(position, facing), _frames);
        model.Draw(_frames);
    }

    public void Dispose() => model.Dispose();
}

/// <summary>Boxes in place of the model: legs, coat, head and a hat.</summary>
internal sealed class PlaceholderHunterView : IHunterView
{
    private static readonly Color Coat = new(48, 44, 52, 255);
    private static readonly Color Skin = new(150, 120, 100, 255);

    public void Draw(Vector3 position, Vector3 facing)
    {
        var body = ModelPlacement.Place(position, facing);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.45f, 0f) * body, new Vector3(0.4f, 0.9f, 0.3f), Coat);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.2f, 0f) * body, new Vector3(0.55f, 0.7f, 0.35f), Coat);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.65f, 0f) * body, new Vector3(0.22f, 0.25f, 0.22f), Skin);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.82f, 0f) * body, new Vector3(0.5f, 0.08f, 0.5f), Coat);
    }

    public void Dispose()
    {
    }
}
