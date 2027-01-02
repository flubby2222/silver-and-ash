using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How a crossbow skeleton is drawn (issue #497, see <see cref="CrossbowSkeletonLook"/>) - swappable like the other
/// figures: the model, or boxes without its files. Pure presentation; where it stands and in which pose
/// decides Core.
/// </summary>
internal interface ICrossbowSkeletonView : IDisposable
{
    /// <summary>Draws a skeleton in <paramref name="stance"/> (announcing: with the star in its eyes) standing at <paramref name="position"/>, looking along <paramref name="facing"/>.</summary>
    void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing);

    /// <summary>
    /// Draws <paramref name="skeleton"/> of the level (issue #334) with every part where <paramref name="bones"/> says, moved by
    /// <paramref name="shake"/> while it trembles (issue #1529), flashing by <paramref name="reaction"/> after a hit and by <paramref name="healFlash"/> (0..1) when a crypt warden heals it, with the tint and
    /// the outline of its status effects, a star of the size <paramref name="star"/> in its eye sockets (<see cref="CounterStar"/>, 0 for none).
    /// It notes in <paramref name="shown"/> where its parts are (issue #1875).
    /// </summary>
    void Draw(CrossbowSkeleton skeleton, IReadOnlyList<BonePlacement> bones, HitReaction reaction, float healFlash, Vector3 shake, float star, DrawnFigure? shown = null);

    /// <summary>Draws one of its bolts with its middle at <paramref name="centre"/>, in flight or stuck, along <paramref name="direction"/>.</summary>
    void DrawBolt(Vector3 centre, Vector3 direction);
}

/// <summary>Loading the crossbow skeleton's view and drawing the showroom's skeletons.</summary>
internal static class CrossbowSkeletonViews
{
    // The figure is 1.86 m high and about 1 m across with the crossbow; from the middle at half height a little more than 1.2 m.
    private const float BoundingRadius = 1.3f;

    // So far in front of the face the star is drawn (metres): clear of the hands and the crossbow it aims with. Nobody comes nearer than this while it aims.
    internal const float StarClear = 0.6f;

    /// <summary>
    /// The model from <paramref name="directory"/>, or the placeholder if it is missing or broken (a warning in the log). Needs the window.
    /// </summary>
    public static ICrossbowSkeletonView Load(string directory, FileLog? log, LevelShader shader)
    {
        var model = TexturedModel.TryLoad(
            Path.Combine(directory, CrossbowSkeletonLook.FileName), CrossbowSkeletonLook.Parts, log);
        return model is null ? new PlaceholderCrossbowSkeletonView() : new ModelCrossbowSkeletonView(model, shader);
    }

    /// <summary>Draws every skeleton of <paramref name="skeletons"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this ICrossbowSkeletonView figure, IReadOnlyList<ExhibitCrossbowSkeleton> skeletons, ViewCone view)
    {
        foreach (var skeleton in skeletons)
        {
            if (view.MaySee(skeleton.Position + new Vector3(0f, CrossbowSkeletonLook.Height / 2f, 0f), BoundingRadius))
            {
                figure.Draw(skeleton.Stance, skeleton.Position, skeleton.Facing);
            }
        }
    }
}

/// <summary>The model in the pose of <see cref="CrossbowSkeletonLook.Pose"/>; the star of the counter stands before the eye sockets of the skull.</summary>
internal sealed class ModelCrossbowSkeletonView(TexturedModel model, LevelShader shader) : ICrossbowSkeletonView
{
    private static readonly int SkullIndex = CrossbowSkeletonLook.Parts.ToList().FindIndex(part => part.Name == CrossbowSkeletonLook.Skull);

    // Without the bolt: it lies in the crossbow only while that is drawn.
    private readonly FigureSkin _skin = model.Skin(part => !CrossbowBolts.Parts.Contains(part));
    private readonly Matrix4x4[] _turns = new Matrix4x4[CrossbowSkeletonLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[CrossbowSkeletonLook.Parts.Count];
    private readonly Matrix4x4[] _shifted = new Matrix4x4[CrossbowSkeletonLook.Parts.Count];

    public void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing)
    {
        CrossbowSkeletonLook.Pose(stance, _turns);
        model.Rig.Pose(_turns, ModelPlacement.Place(position, facing), _frames);
        for (var part = 0; part < _frames.Length; part++)
        {
            model.DrawPart(part, _frames[part]);
        }

        CounterStarView.Draw(shader, EnemyEyes.CrossbowSkeleton, _frames[SkullIndex], stance == CrossbowSkeletonStance.Announce ? 1f : 0f, CrossbowSkeletonViews.StarClear);
    }

    public void Draw(CrossbowSkeleton skeleton, IReadOnlyList<BonePlacement> bones, HitReaction reaction, float healFlash, Vector3 shake, float star, DrawnFigure? shown = null)
    {
        for (var part = 0; part < bones.Count; part++)
        {
            _frames[part] = bones[part].Frame * Matrix4x4.CreateTranslation(shake);
        }

        shown?.Show(_skin, _frames);

        // As the ghoul's: a hit flashes (white, blood red for a critical one) over the brightening of a heal, both over the tint of a status.
        var (colour, amount) = reaction.Flash > 0f
            ? (reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor, reaction.Flash)
            : healFlash > 0f ? (CryptWardenHealSignView.Tint, healFlash)
            : StatusView.Tint(StatusLooks.TintOf(skeleton));

        // The ring of Marked and Leech first, round the figure that is then drawn over it (issue #890).
        StatusOutlineView.Draw(
            shader, StatusLooks.OutlineOf(skeleton), skeleton.ShownPosition + shake + new Vector3(0f, CrossbowSkeletonLook.Height / 2f, 0f),
            _frames, _shifted, shifted => DrawParts(bones, shifted));
        if (amount > 0f)
        {
            shader.SetFlash(colour, amount);
        }

        DrawParts(bones, _frames);
        if (amount > 0f)
        {
            shader.SetFlash(colour, 0f);
        }

        // After the flash, so a hit never covers it.
        if (bones[SkullIndex].IsThere)
        {
            CounterStarView.Draw(shader, EnemyEyes.CrossbowSkeleton, _frames[SkullIndex], star, CrossbowSkeletonViews.StarClear);
        }
    }

    private void DrawParts(IReadOnlyList<BonePlacement> bones, Matrix4x4[] frames)
    {
        for (var part = 0; part < bones.Count; part++)
        {
            if (bones[part].IsThere)
            {
                model.DrawPart(part, frames[part]);
            }
        }
    }

    public void DrawBolt(Vector3 centre, Vector3 direction)
    {
        foreach (var part in CrossbowBolts.Parts)
        {
            model.DrawPart(part, CrossbowBolts.Place(model.Rig.Pivots[part], centre, direction).Frame);
        }
    }

    public void Dispose() => model.Dispose();
}

/// <summary>Boxes in place of the model: bones, a crossbow lowered or raised, a star in the eyes while it can be countered.</summary>
internal sealed class PlaceholderCrossbowSkeletonView : ICrossbowSkeletonView
{
    private static readonly Color Bone = new(196, 186, 160, 255);
    private static readonly Color Wood = new(92, 64, 44, 255);
    private static readonly Color Socket = new(24, 20, 20, 255);
    private static readonly Vector3 EyeSize = new(0.04f, 0.03f, 0.02f);
    private static readonly EnemyEyes BoxEyes = new([new(-0.045f, 1.76f, 0.125f), new(0.045f, 1.76f, 0.125f)], EnemyEyes.CrossbowSkeleton.Scale);
    private static readonly int SkullIndex = CrossbowSkeletonLook.Parts.ToList().FindIndex(part => part.Name == CrossbowSkeletonLook.Skull);

    public void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing)
    {
        var body = ModelPlacement.Place(position, facing);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.45f, 0f) * body, new Vector3(0.3f, 0.9f, 0.16f), Bone);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.25f, 0f) * body, new Vector3(0.36f, 0.7f, 0.18f), Bone);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.73f, 0.02f) * body, new Vector3(0.18f, 0.24f, 0.2f), Bone);

        var announce = stance == CrossbowSkeletonStance.Announce;
        var bow = announce
            ? Matrix4x4.CreateTranslation(0.12f, 1.45f, 0.35f)
            : Matrix4x4.CreateRotationX(0.6f) * Matrix4x4.CreateTranslation(0.2f, 0.95f, 0.25f);
        ShadedBox.Draw(bow * body, new Vector3(0.08f, 0.08f, 0.7f), Wood);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.3f) * bow * body, new Vector3(0.6f, 0.04f, 0.05f), Wood);

        foreach (var eye in BoxEyes.Points)
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(eye) * body, EyeSize, Socket);
        }

        CounterStarView.Draw(null, BoxEyes, body, announce ? 1f : 0f, CrossbowSkeletonViews.StarClear);
    }

    // A small box at every joint: enough to see where it stands and how it moves.
    public void Draw(CrossbowSkeleton skeleton, IReadOnlyList<BonePlacement> bones, HitReaction reaction, float healFlash, Vector3 shake, float star, DrawnFigure? shown = null)
    {
        var flash = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        var colour = reaction.Flash > 0f ? GormFloorEffects.Blend(Bone, flash, reaction.Flash)
            : healFlash > 0f ? GormFloorEffects.Blend(Bone, CryptWardenHealSignView.Tint, healFlash)
            : Bone;
        foreach (var bone in bones.Where(bone => bone.IsThere))
        {
            ShadedBox.Draw(bone.Frame * Matrix4x4.CreateTranslation(shake), new Vector3(0.14f), colour);
        }

        if (bones[SkullIndex].IsThere)
        {
            CounterStarView.Draw(null, EnemyEyes.CrossbowSkeleton, bones[SkullIndex].Frame * Matrix4x4.CreateTranslation(shake), star, CrossbowSkeletonViews.StarClear);
        }
    }

    public void DrawBolt(Vector3 centre, Vector3 direction) =>
        ShadedBox.Draw(CrossbowBolts.Place(CrossbowBolts.Middle, centre, direction).Frame, new Vector3(0.025f, 0.025f, 0.35f), Wood);

    public void Dispose()
    {
    }
}
