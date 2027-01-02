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
internal partial interface ICryptWardenView : IDisposable
{
    /// <summary>
    /// Draws a warden at <paramref name="film"/> of its blow and call (<see cref="CryptWardenSwing"/>; tick 0 is the guard),
    /// a star of the size <paramref name="star"/> in its eye (<see cref="CounterStar"/>, 0 for none), standing at <paramref name="position"/>, looking along <paramref name="facing"/>.
    /// <paramref name="reaction"/> flashes the figure and jerks it back after a hit (issue #1398); the pose of the blow
    /// goes on unchanged under it, and the star is never covered by the flash. <paramref name="healFlash"/> brightens the
    /// figure after another warden's ring healed it (issue #1608); the flash of a hit goes first. <paramref name="recoil"/>
    /// lays the pose of a blow over it all (issue #1686); the star stays in the eye of that pose. <paramref name="woundLight"/>
    /// is the light of the ember in the back (issue #1802, <see cref="CryptWardenWoundLook.Light"/>). It notes in <paramref name="shown"/> where its parts are (issue #1875).
    /// </summary>
    void Draw(WardenFilm film, float star, Vector3 position, Vector3 facing, HitReaction reaction, float healFlash, WardenRecoil recoil = default, float woundLight = 1f, DrawnFigure? shown = null);
}

/// <summary>Loading the crypt warden's view and drawing the showroom's wardens.</summary>
internal static class CryptWardenViews
{
    /// <summary>
    /// The model from <paramref name="directory"/> with the pictures of the dying eye and lantern and the table
    /// of his death, or the placeholder if the model or a picture is missing or broken (a warning in the log; without the
    /// table only a dead warden vanishes). Needs the window.
    /// </summary>
    public static ICryptWardenView Load(string directory, FileLog? log, LevelShader shader)
    {
        var model = TexturedModel.TryLoad(
            Path.Combine(directory, CryptWardenLook.FileName), CryptWardenLook.Parts, log,
            [CryptWardenDeathLook.GlimmerPictureFile, CryptWardenDeathLook.DarkPictureFile]);
        var wound = model is null ? null : TexturedModel.TryLoad(Path.Combine(directory, CryptWardenWoundLook.FileName), CryptWardenWoundLook.Parts, log);
        return model is null
            ? new PlaceholderCryptWardenView()
            : new ModelCryptWardenView(model, wound, shader, CryptWardenDeathTable.TryLoad(Path.Combine(directory, CryptWardenDeathTable.FileName), log));
    }

    /// <summary>Draws every warden of <paramref name="wardens"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this ICryptWardenView figure, IReadOnlyList<ExhibitCryptWarden> wardens, ViewCone view)
    {
        foreach (var warden in wardens)
        {
            if (view.MaySee(warden.Position + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(new WardenFilm(CryptWardenLook.SwingTickOf(warden.Stance)), warden.Stance == CryptWardenStance.Announce ? 1f : 0f, warden.Position, warden.Facing, default, 0f);
            }
        }
    }
}

/// <summary>The crypt wardens of the level (issue #335) as the figure draws them.</summary>
internal static class CryptWardenEnemyViews
{
    /// <summary>
    /// Draws every living crypt warden of <paramref name="wardens"/> that is out of its hiding place and that
    /// <paramref name="view"/> may see, in the pose of its blow or its call (<see cref="CryptWardenReactions.FilmOf"/>;
    /// at rest outside both), a star in its eye while it can be countered, flashing and giving way by <paramref name="reactions"/>
    /// after a hit, brightening by <paramref name="signs"/> after a heal; where they are goes into <paramref name="figures"/> (issue #1875). Call between BeginFigures and EndFigures.
    /// </summary>
    public static void DrawEnemies(
        this ICryptWardenView figure, IReadOnlyList<CryptWarden> wardens, CryptWardenReactions reactions, CryptWardenHealSigns signs, ViewCone view, DrawnFigures figures)
    {
        foreach (var warden in wardens.Where(warden => (!warden.IsDead || reactions.StillStands(warden.Id)) && !warden.Emergence.IsHidden))
        {
            // Before the cull: the time of the pose goes on out of sight as well.
            var recoil = reactions.RecoilOf(warden);
            var film = reactions.FilmOf(warden);
            var shown = warden.ShownPosition;
            if (view.MaySee(shown + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(
                    film, reactions.StarOf(warden), shown, warden.Facing, reactions.Of(warden.Id),
                    signs.FlashOf(warden.Id), recoil, reactions.WoundLightOf(warden), figures.Of(warden.Id));
            }
        }
    }
}

/// <summary>The model, posed every frame by <see cref="CryptWardenSwing"/>; the star of the counter stands before the part "eyes".</summary>
internal sealed partial class ModelCryptWardenView(TexturedModel model, TexturedModel? wound, LevelShader shader, CryptWardenDeathTable? death) : ICryptWardenView
{
    private const int MarkIndex = 0;   // the order of CryptWardenWoundLook.Parts
    private const int CoreIndex = 1;

    private static readonly int EyesIndex = IndexOf(CryptWardenLook.Eyes);
    private static readonly int TorsoIndex = IndexOf(CryptWardenLook.Torso);

    private readonly FigureSkin _skin = model.Skin();
    private readonly Vector3[] _pivots = model.Rig.Pivots.ToArray();
    private readonly Matrix4x4[] _posed = new Matrix4x4[CryptWardenLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[CryptWardenLook.Parts.Count];

    public void Draw(WardenFilm film, float star, Vector3 position, Vector3 facing, HitReaction reaction, float healFlash, WardenRecoil recoil = default, float woundLight = 1f, DrawnFigure? shown = null)
    {
        CryptWardenSwing.Pose(film, _pivots, _posed);
        WardenRecoilPose.Apply(recoil, _pivots, _posed);
        reaction = recoil.Under(reaction);
        var place = reaction.Jerk * ModelPlacement.Place(position, facing);
        for (var i = 0; i < _frames.Length; i++)
        {
            _frames[i] = _posed[i] * place;
        }

        shown?.Show(_skin, _frames);

        // The flash and its colours as the ghoul's: white, blood red for a critical hit - and before the brightening of a heal.
        var (colour, amount) = reaction.Flash > 0f
            ? (reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor, reaction.Flash)
            : (CryptWardenHealSignView.Tint, healFlash);
        if (amount > 0f)
        {
            shader.SetFlash(colour, amount);
        }

        for (var i = 0; i < _frames.Length; i++)
        {
            model.DrawPart(i, _frames[i]);
        }

        DrawWound(_frames[TorsoIndex], woundLight);

        if (amount > 0f)
        {
            shader.SetFlash(colour, 0f);
        }

        // After the flash, so a hit never covers it; clear of the hood and the raised arms.
        CounterStarView.Draw(shader, EnemyEyes.CryptWarden, _frames[EyesIndex], star, 0.45f);
    }

    // The add-on in the back goes with the torso, through every pose. The flash and the falling apart of the figure hold for it as well.
    private void DrawWound(Matrix4x4 torso, float light)
    {
        if (wound is null)
        {
            return;
        }

        wound.DrawPart(MarkIndex, torso);
        shader.SetGlow(light);
        wound.DrawPart(CoreIndex, torso, tint: light, unlit: true);
        shader.SetGlow(0f);
    }

    public void Dispose()
    {
        model.Dispose();
        wound?.Dispose();
    }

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

/// <summary>Boxes in place of the models: legs, body, head, a pole at rest or raised, a star in the eye while it can be countered.</summary>
internal sealed partial class PlaceholderCryptWardenView : ICryptWardenView
{
    private static readonly Color Cloth = new(60, 56, 64, 255);
    private static readonly Color Wood = new(92, 64, 44, 255);
    private static readonly Color Socket = new(24, 20, 20, 255);
    private static readonly Vector3 EyeSize = new(0.07f, 0.05f, 0.03f);
    private static readonly EnemyEyes BoxEye = new([Vector3.Zero], EnemyEyes.CryptWarden.Scale);

    // The boxes have no pose of a blow: they keep the jerk.
    public void Draw(WardenFilm film, float star, Vector3 position, Vector3 facing, HitReaction reaction, float healFlash, WardenRecoil recoil = default, float woundLight = 1f, DrawnFigure? shown = null)
    {
        var body = reaction.Jerk * ModelPlacement.Place(position, facing);
        var flash = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        Color Shown(Color color) => reaction.Flash > 0f ? GormFloorEffects.Blend(color, flash, reaction.Flash)
            : GormFloorEffects.Blend(color, CryptWardenHealSignView.Tint, healFlash);

        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.6f, 0f) * body, new Vector3(0.6f, 1.2f, 0.4f), Shown(Cloth));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.6f, 0f) * body, new Vector3(0.9f, 0.9f, 0.55f), Shown(Cloth));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 2.25f, 0.05f) * body, new Vector3(0.4f, 0.5f, 0.4f), Shown(Socket));

        var pole = film.SwingTick > 0f || film.CallWeight > 0.5f
            ? Matrix4x4.CreateRotationX(-0.6f) * Matrix4x4.CreateTranslation(0.7f, 2.0f, 0.1f)
            : Matrix4x4.CreateTranslation(0.6f, 1.1f, 0.2f);
        ShadedBox.Draw(pole * body, new Vector3(0.1f, 2.2f, 0.1f), Shown(Wood));

        var eye = Matrix4x4.CreateTranslation(-0.05f, 2.28f, 0.21f) * body;
        ShadedBox.Draw(eye, EyeSize, Shown(Socket));
        CounterStarView.Draw(null, BoxEye, eye, star, 0.45f);
    }

    public void Dispose()
    {
    }
}
