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
    /// <paramref name="reaction"/> flashes the figure and jerks it back after a hit (issue #1398); the pose of the blow
    /// goes on unchanged under it, and a red eye is never covered by the flash.
    /// </summary>
    void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing, HitReaction reaction);
}

/// <summary>Loading the crypt warden's view and drawing the showroom's wardens.</summary>
internal static class CryptWardenViews
{
    /// <summary>
    /// The model from <paramref name="directory"/> with the picture of the red eye, or the placeholder if one of them is
    /// missing or broken (a warning in the log). Needs the window.
    /// </summary>
    public static ICryptWardenView Load(string directory, FileLog? log, LevelShader shader)
    {
        var model = TexturedModel.TryLoad(Path.Combine(directory, CryptWardenLook.FileName), CryptWardenLook.Parts, log, [CryptWardenLook.AnnouncePictureFile]);
        return model is null ? new PlaceholderCryptWardenView() : new ModelCryptWardenView(model, shader);
    }

    /// <summary>Draws every warden of <paramref name="wardens"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this ICryptWardenView figure, IReadOnlyList<ExhibitCryptWarden> wardens, ViewCone view)
    {
        foreach (var warden in wardens)
        {
            if (view.MaySee(warden.Position + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(CryptWardenLook.SwingTickOf(warden.Stance), warden.Stance == CryptWardenStance.Announce, warden.Position, warden.Facing, default);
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
    /// the blow), the eye red while it draws back for the blow, flashing and jerking by <paramref name="reactions"/>
    /// after a hit. Call between BeginFigures and EndFigures.
    /// </summary>
    public static void DrawEnemies(this ICryptWardenView figure, IReadOnlyList<CryptWarden> wardens, CryptWardenReactions reactions, ViewCone view)
    {
        // PROBE #1264, NOT FOR MAIN: dead wardens stay and fall by the table until they are gone.
        foreach (var warden in wardens.Where(warden => warden.IsDead && !warden.IsGone && !warden.Emergence.IsHidden))
        {
            (figure as ModelCryptWardenView)?.DrawDead(warden, reactions.Of(warden.Id));
        }

        foreach (var warden in wardens.Where(warden => !warden.IsDead && !warden.Emergence.IsHidden))
        {
            var shown = warden.ShownPosition;
            if (view.MaySee(shown + new Vector3(0f, CryptWardenLook.Height / 2f, 0f), CryptWardenLook.BoundingRadius))
            {
                figure.Draw(CryptWardenSwing.TickOf(warden), warden.IsAnnouncingBlow, shown, warden.Facing, reactions.Of(warden.Id));
                (figure as ModelCryptWardenView)?.Remember(warden);
            }
        }
    }
}

/// <summary>The model, posed every frame by <see cref="CryptWardenSwing"/>; the red eye is the model's second picture on the part "eyes".</summary>
internal sealed class ModelCryptWardenView(TexturedModel model, LevelShader shader) : ICryptWardenView
{
    private static readonly int EyesIndex = IndexOf(CryptWardenLook.Eyes);

    private readonly Vector3[] _pivots = model.Rig.Pivots.ToArray();
    private readonly Matrix4x4[] _posed = new Matrix4x4[CryptWardenLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[CryptWardenLook.Parts.Count];

    public void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing, HitReaction reaction)
    {
        CryptWardenSwing.Pose(swingTick, _pivots, _posed);
        var place = reaction.Jerk * ModelPlacement.Place(position, facing);
        for (var i = 0; i < _frames.Length; i++)
        {
            _frames[i] = _posed[i] * place;
        }

        // The flash and its colours as the ghoul's: white, blood red for a critical hit.
        var colour = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, reaction.Flash);
        }

        for (var i = 0; i < _frames.Length; i++)
        {
            if (!redEye || i != EyesIndex)
            {
                model.DrawPart(i, _frames[i]);
            }
        }

        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, 0f);
        }

        // The red eye warns of the blow: drawn after the flash, so a hit never covers it.
        if (redEye)
        {
            model.DrawPart(EyesIndex, _frames[EyesIndex], alternate: 0);
        }
    }

    // PROBE #1264, NOT FOR MAIN.
    private readonly Dictionary<int, Vector3> _way = [];
    private int _dim = -1;
    private int _out = -1;
    private readonly TodProbe? _tod = TodProbe.FromEnvironment("SILVER_TOD_WAECHTER");
    private readonly Dictionary<int, Matrix4x4[]> _lastAlive = [];
    private readonly Dictionary<int, long> _diedAt = [];

    public void Remember(CryptWarden warden)
    {
        if (_tod is null)
        {
            return;
        }

        var frames = new Matrix4x4[_posed.Length];
        CryptWardenSwing.Pose(CryptWardenSwing.TickOf(warden), _pivots, frames);
        _lastAlive[warden.Id] = frames;
    }

    public void DrawDead(CryptWarden warden, HitReaction reaction)
    {
        if (_tod is null)
        {
            return;
        }

        var effects = TodEffekte.Folder;
        if (!_diedAt.TryGetValue(warden.Id, out var died))
        {
            _diedAt[warden.Id] = died = TodProbe.WorldTick;
            if (effects is not null)
            {
                if (_dim < 0)
                {
                    _dim = model.ProbeAddPicture(Path.Combine(effects, "warden_r6_glimm.png"));
                    _out = model.ProbeAddPicture(Path.Combine(effects, "warden_r6_aus.png"));
                }

                var way = WayOut(warden);
                _way[warden.Id] = way;
                Console.WriteLine($"PROBE #1264: warden pushed out of the stone by {way.Length():0.00} m");
                TodEffekte.Deaths.Add((warden.Position, warden.Position + way, warden.Facing, died));
            }
        }

        var since = (int)(TodProbe.WorldTick - died);
        var bodies = new Matrix4x4[_tod.Bodies];
        _tod.Frames(since, bodies);
        var place = ModelPlacement.Place(warden.ShownPosition, warden.Facing)
            * Matrix4x4.CreateTranslation(_way.GetValueOrDefault(warden.Id) * GhoulDeathRoom.Share(since));
        // As the ghoul: from the pose last shown alive, the difference fades over 12 ticks.
        var u = Math.Clamp(since / 12f, 0f, 1f);
        var keep = 1f - (u * u * (3f - (2f * u)));
        for (var i = 0; i < _frames.Length; i++)
        {
            var frame = Matrix4x4.CreateTranslation(_pivots[i]) * bodies[i];
            if (keep > 0f && _lastAlive.TryGetValue(warden.Id, out var alive)
                && Matrix4x4.Decompose(alive[i], out _, out var fromTurn, out var fromPlace)
                && Matrix4x4.Decompose(frame, out _, out var toTurn, out var toPlace))
            {
                frame = Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(toTurn, fromTurn, keep))
                    * Matrix4x4.CreateTranslation(Vector3.Lerp(toPlace, fromPlace, keep));
            }

            var name = CryptWardenLook.Parts[i].Name;
            var stage = effects is null ? 0 : i == EyesIndex ? TodEffekte.Eye(since) : name == "lantern" ? TodEffekte.Lamp(since) : 0;
            if (effects is not null)
            {
                shader.ProbeDissolve(TodEffekte.Dissolve(since, name is "pole" or "lantern"));
            }

            model.DrawPart(i, frame * place, alternate: stage == 0 ? null : stage == 1 ? _dim : _out);
        }

        shader.ProbeDissolve(0f);
    }

    private Vector3 WayOut(CryptWarden warden)
    {
        var place = ModelPlacement.Place(warden.ShownPosition, warden.Facing);
        var bodies = new Matrix4x4[_tod!.Bodies];
        var points = new List<Vector3>();
        for (var tick = 16; tick <= 112; tick += 3)
        {
            _tod.Frames(tick, bodies);
            for (var i = 0; i < _frames.Length; i++)
            {
                var toWorld = Matrix4x4.CreateTranslation(_pivots[i]) * bodies[i] * place;
                var last = Vector3.Zero;
                var corners = model.ProbeCorners(i);
                for (var c = 0; c < corners.Count; c++)
                {
                    var point = Vector3.Transform(corners[c], toWorld);
                    points.Add(point);
                    if (c > 0)
                    {
                        points.Add((point + last) / 2f);
                    }

                    last = point;
                }
            }
        }

        var way = GhoulDeathRoom.WayOut(TodEffekte.Level!, place.Translation, points);
        var push = new Vector3(way.X, 0f, way.Y);
        Console.WriteLine($"PROBE #1264: deepest corner in the stone: standing {Deepest(warden, Vector3.Zero, 0, 0) * 1000f:0} mm; ticks 18-150 unpushed {Deepest(warden, Vector3.Zero, 18, 150) * 1000f:0} mm, pushed {Deepest(warden, push, 18, 150) * 1000f:0} mm; ticks 0-17 pushed {Deepest(warden, push, 0, 17) * 1000f:0} mm");
        return push;
    }

    // The deepest any corner gets into a wall or a column: every tick of the fall, the push as it is drawn.
    private float Deepest(CryptWarden warden, Vector3 push, int first, int last)
    {
        var level = TodEffekte.Level!;
        var bodies = new Matrix4x4[_tod!.Bodies];
        var deepest = 0f;
        for (var tick = first; tick <= last; tick++)
        {
            _tod.Frames(tick, bodies);
            var place = ModelPlacement.Place(warden.ShownPosition, warden.Facing) * Matrix4x4.CreateTranslation(push * GhoulDeathRoom.Share(tick));
            for (var i = 0; i < _frames.Length; i++)
            {
                var toWorld = Matrix4x4.CreateTranslation(_pivots[i]) * bodies[i] * place;
                foreach (var corner in model.ProbeCorners(i))
                {
                    var point = Vector3.Transform(corner, toWorld);
                    var (x, z) = SilverAndAsh.Core.World.Level.ToGrid(point.X, point.Z);
                    if (level[x, z].IsSolid)
                    {
                        const float size = SilverAndAsh.Core.World.Level.CellSize;
                        var inX = point.X - (x * size);
                        var inZ = point.Z - (z * size);
                        var depth = float.MaxValue;
                        if (!level[x - 1, z].IsSolid) { depth = Math.Min(depth, inX); }
                        if (!level[x + 1, z].IsSolid) { depth = Math.Min(depth, size - inX); }
                        if (!level[x, z - 1].IsSolid) { depth = Math.Min(depth, inZ); }
                        if (!level[x, z + 1].IsSolid) { depth = Math.Min(depth, size - inZ); }
                        deepest = Math.Max(deepest, depth == float.MaxValue ? size : depth);
                    }

                    foreach (var column in level.Columns)
                    {
                        var away = new Vector2(point.X - column.X, point.Z - column.Z).Length();
                        deepest = Math.Max(deepest, SilverAndAsh.Core.World.Column.Radius - away);
                    }
                }
            }
        }

        return deepest;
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

    public void Draw(float swingTick, bool redEye, Vector3 position, Vector3 facing, HitReaction reaction)
    {
        var body = reaction.Jerk * ModelPlacement.Place(position, facing);
        var flash = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        Color Shown(Color color) => reaction.Flash > 0f ? GormFloorEffects.Blend(color, flash, reaction.Flash) : color;

        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.6f, 0f) * body, new Vector3(0.6f, 1.2f, 0.4f), Shown(Cloth));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.6f, 0f) * body, new Vector3(0.9f, 0.9f, 0.55f), Shown(Cloth));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 2.25f, 0.05f) * body, new Vector3(0.4f, 0.5f, 0.4f), Shown(Socket));

        var announce = redEye;
        var pole = announce
            ? Matrix4x4.CreateRotationX(-0.6f) * Matrix4x4.CreateTranslation(0.7f, 2.0f, 0.1f)
            : Matrix4x4.CreateTranslation(0.6f, 1.1f, 0.2f);
        ShadedBox.Draw(pole * body, new Vector3(0.1f, 2.2f, 0.1f), Shown(Wood));

        var eye = Matrix4x4.CreateTranslation(-0.05f, 2.28f, 0.21f) * body;
        if (announce)
        {
            ShadedBox.DrawGlowing(eye, EyeSize, Eye);
        }
        else
        {
            ShadedBox.Draw(eye, EyeSize, Shown(Socket));
        }
    }

    public void Dispose()
    {
    }
}
