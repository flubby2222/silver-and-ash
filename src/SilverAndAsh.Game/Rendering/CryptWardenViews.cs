using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How a crypt warden is drawn (issue #530, see <see cref="CryptWardenLook"/>) - swappable like the other figures: the
/// model of its pose, or boxes without the files. Pure presentation; where it stands and in which pose decides Core.
/// </summary>
internal interface ICryptWardenView : IDisposable
{
    /// <summary>
    /// Draws a warden at film tick <paramref name="swingTick"/> of its blow (<see cref="CryptWardenSwing"/>; 0 is the guard),
    /// the eye red if <paramref name="redEye"/>, standing at <paramref name="position"/>, looking along <paramref name="facing"/>.
    /// </summary>
    void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing);
}

/// <summary>Loading the crypt warden's view and drawing the showroom's wardens.</summary>
internal static class CryptWardenViews
{
    /// <summary>
    /// The model from <paramref name="directory"/> with the picture of the red eye, or the placeholder if one of them is
    /// missing or broken (a warning in the log). Needs the window.
    /// </summary>
    public static ICryptWardenView Load(string directory, FileLog? log)
    {
        var model = TexturedModel.TryLoad(Path.Combine(directory, CryptWardenLook.FileName), CryptWardenLook.Parts, log, [CryptWardenLook.AnnouncePictureFile]);
        return model is null ? new PlaceholderCryptWardenView() : new ModelCryptWardenView(model);
    }

    /// <summary>Draws every warden of <paramref name="wardens"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this ICryptWardenView figure, IReadOnlyList<ExhibitCryptWarden> wardens, ViewCone view)
    {
        foreach (var warden in wardens)
        {
            if (view.MaySee(warden.Position + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(CryptWardenLook.SwingTickOf(warden.Stance), warden.Stance == CryptWardenStance.Announce, warden.Position, warden.Facing);
            }
        }
    }
}

/// <summary>The crypt wardens of the level (issue #335) as the figure draws them.</summary>
internal static class CryptWardenEnemyViews
{
    /// <summary>
    /// Draws every living crypt warden of <paramref name="wardens"/> that is out of its hiding place and that
    /// <paramref name="view"/> may see, in the pose of its blow (<see cref="CryptWardenSwing.TickOf"/>; at rest outside
    /// the blow), the eye red while it draws back for the blow. Call between BeginFigures and EndFigures.
    /// </summary>
    public static void DrawEnemies(this ICryptWardenView figure, IReadOnlyList<CryptWarden> wardens, ViewCone view)
    {
        foreach (var warden in wardens.Where(warden => !warden.IsDead && !warden.Emergence.IsHidden))
        {
            var shown = warden.ShownPosition;
            if (view.MaySee(shown + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(CryptWardenSwing.TickOf(warden), warden.IsAnnouncingBlow, shown, warden.Facing);
            }
        }
    }
}

/// <summary>The model, posed every frame by <see cref="CryptWardenSwing"/>; the red eye is the model's second picture on the part "eyes".</summary>
internal sealed class ModelCryptWardenView(TexturedModel model) : ICryptWardenView
{
    private static readonly int EyesIndex = IndexOf(CryptWardenLook.Eyes);

    private readonly Vector3[] _pivots = model.Rig.Pivots.ToArray();
    private readonly Matrix4x4[] _posed = new Matrix4x4[CryptWardenLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[CryptWardenLook.Parts.Count];

    public void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing)
    {
        CryptWardenSwing.Pose(swingTick, _pivots, _posed);
        var place = ModelPlacement.Place(position, facing);
        for (var i = 0; i < _frames.Length; i++)
        {
            _frames[i] = _posed[i] * place;
        }

        if (!redEye)
        {
            model.Draw(_frames);
            return;
        }

        for (var i = 0; i < _frames.Length; i++)
        {
            model.DrawPart(i, _frames[i], alternate: i == EyesIndex ? 0 : null);
        }
    }

    public void Dispose() => model.Dispose();

    private static int IndexOf(string name)
    {
        for (var i = 0; i < CryptWardenLook.Parts.Count; i++)
        {
            if (CryptWardenLook.Parts[i].Name == name)
            {
                return i;
            }
        }

        throw new InvalidOperationException(name);
    }
}

/// <summary>Boxes in place of the models: legs, body, head, a pole at rest or raised, a red eye only while announcing.</summary>
internal sealed class PlaceholderCryptWardenView : ICryptWardenView
{
    private static readonly Color Cloth = new(60, 56, 64, 255);
    private static readonly Color Wood = new(92, 64, 44, 255);
    private static readonly Color Socket = new(24, 20, 20, 255);
    private static readonly Color Eye = new(170, 24, 24, 255);
    private static readonly Vector3 EyeSize = new(0.07f, 0.05f, 0.03f);

    public void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing)
    {
        var body = ModelPlacement.Place(position, facing);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.6f, 0f) * body, new Vector3(0.6f, 1.2f, 0.4f), Cloth);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.6f, 0f) * body, new Vector3(0.9f, 0.9f, 0.55f), Cloth);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 2.25f, 0.05f) * body, new Vector3(0.4f, 0.5f, 0.4f), Socket);

        var announce = redEye;
        var pole = announce
            ? Matrix4x4.CreateRotationX(-0.6f) * Matrix4x4.CreateTranslation(0.7f, 2.0f, 0.1f)
            : Matrix4x4.CreateTranslation(0.6f, 1.1f, 0.2f);
        ShadedBox.Draw(pole * body, new Vector3(0.1f, 2.2f, 0.1f), Wood);

        var eye = Matrix4x4.CreateTranslation(-0.05f, 2.28f, 0.21f) * body;
        if (announce)
        {
            ShadedBox.DrawGlowing(eye, EyeSize, Eye);
        }
        else
        {
            ShadedBox.Draw(eye, EyeSize, Socket);
        }
    }

    public void Dispose()
    {
    }
}
