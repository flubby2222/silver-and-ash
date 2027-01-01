using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Rendering.Breaking;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the props of a world (issue #1443): the whole model while one stands, the harm a hit has left on it, the way it
/// goes to pieces (<see cref="PropBreak"/>), a crate falling off the one that broke, and the rubble that stays. All of it
/// is read from the state of the world (<see cref="GameWorld.Props"/>) and its tick; this view only remembers when it saw
/// each hit. A missing model: a plain box while the prop stands. What shines on a prop (issue #1446) burns as long as one
/// sees it stand (<see cref="PropLights"/>).
/// </summary>
internal sealed class PropView : IDisposable
{
    // Fog and view cone: rubble and flying pieces stay within this of the prop.
    private const float BoundingRadius = 2.5f;

    // A falling crate rocks by this much and hops by this much when it comes down.
    private const float FallTilt = 0.45f;
    private const float FallLift = 0.2f;
    private const float LandHop = 0.04f;
    private const int LandHopTicks = 10;

    // Ticks in which rubble comes down when what it lay on is gone.
    private const int LowerTicks = 18;

    private static readonly Color StandIn = new(113, 94, 65, 255);

    private readonly Dictionary<(string Model, bool Broken), TexturedModel> _models;
    private readonly Dictionary<(string Model, bool Broken), Dictionary<string, Shape>> _shapes = [];
    private readonly Dictionary<string, TexturedModel> _damaged;
    private readonly Dictionary<string, Dictionary<string, Shape>> _damagedShapes = [];
    private readonly Dictionary<int, Shown> _shown = [];
    private readonly Dictionary<string, (TexturedModel Model, ModelFlames Flames)> _flames;
    private readonly PropLights _lights = new();
    private GameWorld? _world;

    private PropView(
        Dictionary<(string Model, bool Broken), TexturedModel> models,
        Dictionary<string, TexturedModel> damaged,
        Dictionary<string, (TexturedModel Model, ModelFlames Flames)> flames) => (_models, _damaged, _flames) = (models, damaged, flames);

    // What this view remembers of one piece.
    private sealed class Shown
    {
        public int Hits;
        public PropBreak? Break;
        public long BreakTick = long.MaxValue;
        public float BreakYaw;
        public long? LoweredFrom;
        public PropFall? Fall;
        public long FallStart;
    }

    /// <summary>
    /// Loads the models of all props from <paramref name="directory"/> (<see cref="PropModels"/>). A missing or broken one:
    /// a warning in the log and the stand-in. Needs the window.
    /// </summary>
    public static PropView Load(string directory, FileLog? log)
    {
        var models = new Dictionary<(string Model, bool Broken), TexturedModel>();
        foreach (var name in PropModels.Models)
        {
            foreach (var broken in PropModels.HasBroken(name) ? new[] { false, true } : [false])
            {
                var path = Path.Combine(directory, PropModels.FileName(name, broken));
                if (TexturedModel.TryLoad(path, PropModels.Parts(name), log) is { } model)
                {
                    models[(name, broken)] = model;
                }
            }
        }

        var damaged = new Dictionary<string, TexturedModel>();
        foreach (var name in PropModels.Models.Where(PropModels.HasDamaged))
        {
            var path = Path.Combine(directory, PropModels.DamagedFileName(name));
            if (TexturedModel.TryLoad(path, PropModels.Parts(name), log) is { } model)
            {
                damaged[name] = model;
            }
        }

        var flames = new Dictionary<string, (TexturedModel Model, ModelFlames Flames)>();
        foreach (var name in PropLibrary.Kinds.Select(kind => kind.Light?.FlameModel).OfType<string>().Distinct())
        {
            if (TexturedModel.TryLoad(Path.Combine(directory, $"{name}.glb"), [new RigPart(ModelFlames.Part, null)], log) is { } model)
            {
                flames[name] = (model, new ModelFlames(model));
            }
        }

        return new PropView(models, damaged, flames);
    }

    /// <summary>The level by whose lights <paramref name="world"/> is drawn (<see cref="PropLights.Seen"/>).</summary>
    public Level LitLevel(GameWorld world) => _lights.Seen(world);

    /// <summary>
    /// Draws every prop of <paramref name="world"/> as it is now. Call between BeginFigures and EndFigures.
    /// </summary>
    public void Draw(GameWorld world, ViewCone viewCone, LevelShader shader, Vector3 eye)
    {
        if (!ReferenceEquals(world, _world))
        {
            _shown.Clear();
            _world = world;
        }

        foreach (var piece in world.Props)
        {
            var shown = Observe(world, piece);
            var prop = piece.Prop;
            var centre = new Vector3(prop.Centre.X, prop.Foot + (prop.Kind.Body.Height / 2f), prop.Centre.Y);
            if (!viewCone.MaySee(centre, BoundingRadius))
            {
                continue;
            }

            // A piece that burns takes less of the room's light: it stands right under its own flames.
            var burns = PropLights.Burns(piece, world.Ticks, world.Balance);
            if (burns)
            {
                shader.SetRoomLightShare(PropLights.OwnShare, PropLights.OwnWrap);
            }

            if (shown.Break is { } broken)
            {
                DrawHit(world, piece, shown, broken, shader, RightSeenFrom(eye, centre));
            }
            else
            {
                DrawStanding(world, piece, shown);
            }

            if (burns)
            {
                shader.SetRoomLightShare(1f);
                DrawFlames(prop, world.Ticks, shader);
            }
        }
    }

    // The flames of a prop, moving with its light.
    private void DrawFlames(Prop prop, long tick, LevelShader shader)
    {
        if (prop.Light is not { } light || !_flames.TryGetValue(prop.Kind.Light!.FlameModel, out var flames))
        {
            return;
        }

        var placement = Matrix4x4.CreateRotationY(prop.Turns * MathF.PI / 2f)
            * Matrix4x4.CreateTranslation(prop.Centre.X, prop.Foot, prop.Centre.Y);
        shader.SetGlow(1f);
        flames.Flames.Draw(placement, mirrored: false, RoomLighting.FlameTick(light, tick), seed: 0);
        shader.SetGlow(0f);
    }

    public void Dispose()
    {
        foreach (var model in _models.Values.Concat(_damaged.Values).Concat(_flames.Values.Select(flames => flames.Model)))
        {
            model.Dispose();
        }
    }

    private static Vector3 RightSeenFrom(Vector3 eye, Vector3 centre)
    {
        var across = Vector3.Cross((centre - eye) with { Y = 0f }, Vector3.UnitY);
        return across.LengthSquared() > 1e-8f ? Vector3.Normalize(across) : Vector3.UnitX;
    }

    // Takes over what the world says has happened to a piece since the last picture.
    private Shown Observe(GameWorld world, PropPiece piece)
    {
        if (!_shown.TryGetValue(piece.Id, out var shown) || piece.Hits < shown.Hits)
        {
            _shown[piece.Id] = shown = new Shown();
        }

        if (piece.Fall is { } fall && shown.Fall != fall)
        {
            shown.Fall = fall;
            shown.FallStart = PropImpact.GoneFromTick(world, piece) ?? fall.StartTick;
        }

        if (piece.Hits > shown.Hits)
        {
            TakeHits(world, piece, shown, piece.HitBy);
        }

        return shown;
    }

    private void TakeHits(GameWorld world, PropPiece piece, Shown shown, WeaponKind? weapon)
    {
        var model = piece.Prop.Kind.Model;
        if (shown.Break is null)
        {
            if (Shapes(model, broken: false) is not { } whole || Shapes(model, broken: true) is not { } pieces)
            {
                shown.Hits = piece.Hits;
                return;
            }

            shown.Break = BreakFor(world, piece.Prop, whole, pieces);
        }

        var visual = piece.HitTick + PropImpact.DelayTicks(weapon, world.Balance);
        var melee = PropImpact.Swings(weapon);
        var placed = Yaw(piece.Prop);
        for (var hit = shown.Hits; hit < piece.Hits && hit < piece.HitsToBreak - 1; hit++)
        {
            var mark = piece.Marks[hit] - new Vector3(piece.Prop.Centre.X, FloorUnder(world, piece.Prop), piece.Prop.Centre.Y);
            shown.Break.Harmed(visual, IntoModel(Way(piece.HitDirection, melee), placed), IntoModel(mark, placed));
        }

        shown.Hits = piece.Hits;
        if (piece.Condition == PropCondition.Broken)
        {
            shown.BreakYaw = BreakYaw(world.Level, piece);
            shown.BreakTick = PropImpact.GoneFromTick(world, piece) ?? visual;
            shown.Break.Strike(IntoModel(Way(piece.HitDirection, melee), shown.BreakYaw), melee);
        }
    }

    // A swing sweeps across to the right of the one who swings, a shot or a dash goes straight on.
    private static Vector3 Way(Vector3 direction, bool melee) =>
        melee ? (direction * 0.7f) + (new Vector3(-direction.Z, 0f, direction.X) * 0.75f) : direction;

    private static Vector3 IntoModel(Vector3 world, float yaw) => Vector3.Transform(world, Matrix4x4.CreateRotationY(-yaw));

    // Round props turn their broken side to the one who broke them, a crate as far as its square foot allows (quarter
    // turns); furniture stays as it was placed. Pieces too wide for the room to a wall are turned out from it.
    private static float BreakYaw(Level level, PropPiece piece)
    {
        var facing = MathF.Atan2(-piece.HitDirection.X, -piece.HitDirection.Z);
        var quarter = MathF.PI / 2f;
        return PropRemains.TurnFromWall(level, piece.Prop) ?? piece.Prop.Kind switch
        {
            { Body.IsRound: true } => facing,
            { Node: not null } => MathF.Round(facing / quarter) * quarter,
            _ => Yaw(piece.Prop),
        };
    }

    // How a prop stands before anything happens to it: by its quarter turns, or as its room set it (issue #1855).
    private static float Yaw(Prop prop) => float.DegreesToRadians(prop.Pose.Degrees);

    private PropBreak BreakFor(GameWorld world, Prop prop, Dictionary<string, Shape> whole, Dictionary<string, Shape> pieces)
    {
        var kind = prop.Kind;
        var pivot = NodePivot(kind, broken: false);
        var above = prop.Foot - FloorUnder(world, prop);

        // The pieces are cut and thrown in a space whose y = 0 is the floor: a crate on top starts that much higher.
        var shift = new Vector3(0f, above - pivot.Y, 0f);
        Dictionary<string, Shape> Own(Dictionary<string, Shape> parts) => kind.Node is { } node
            ? new Dictionary<string, Shape> { [node] = parts[node].Moved(shift) }
            : parts.ToDictionary(part => part.Key, part => part.Value.Moved(shift));

        var damaged = DamagedShapes(kind.Model) is { } harmed ? Own(harmed) : null;
        return new PropBreak(kind.Model, kind.Node, Own(whole), Own(pieces), new Vector3(pivot.X, above, pivot.Z), damaged);
    }

    // The parts of a model as triangles that can be cut, or null without the model.
    private Dictionary<string, Shape>? Shapes(string model, bool broken)
    {
        if (_shapes.TryGetValue((model, broken), out var known))
        {
            return known;
        }

        if (!_models.TryGetValue((model, broken), out var loaded))
        {
            return null;
        }

        var shapes = PartsOf(loaded);
        _shapes[(model, broken)] = shapes;
        return shapes;
    }

    // The same of the damaged file, or null for a model without one.
    private Dictionary<string, Shape>? DamagedShapes(string model)
    {
        if (!_damagedShapes.TryGetValue(model, out var shapes) && _damaged.TryGetValue(model, out var loaded))
        {
            _damagedShapes[model] = shapes = PartsOf(loaded);
        }

        return shapes;
    }

    private static Dictionary<string, Shape> PartsOf(TexturedModel loaded) => loaded.Rig.Names
        .Select((name, index) => (Name: name, Shape: Shape.Of(loaded, index)))
        .ToDictionary(part => part.Name, part => part.Shape);

    // Where the node of a crate has its own middle in the model of the stack; zero for a prop that is a whole file.
    private Vector3 NodePivot(PropKind kind, bool broken) =>
        kind.Node is { } node && _models.TryGetValue((kind.Model, broken), out var model)
            ? model.Rig.Pivots[IndexOf(model, node)]
            : Vector3.Zero;

    private static int IndexOf(TexturedModel model, string node) =>
        model.Rig.Names.Select((name, index) => (Name: name, Index: index)).First(part => part.Name == node).Index;

    private static float FloorUnder(GameWorld world, Prop prop)
    {
        var (x, z) = Level.ToGrid(prop.Centre.X, prop.Centre.Y);
        return world.Level.CellCenter(x, z).Y;
    }

    // From the model's space to the world: turned about the prop's own middle and put where it stands.
    private static Matrix4x4 Frame(Vector3 pivot, float yaw, Prop prop, float height) =>
        Matrix4x4.CreateTranslation(-pivot.X, 0f, -pivot.Z) * Matrix4x4.CreateRotationY(yaw)
        * Matrix4x4.CreateTranslation(prop.Centre.X, height, prop.Centre.Y);

    // A prop that was hit: as it was until the blow is seen to arrive, then the harm or the break.
    private void DrawHit(GameWorld world, PropPiece piece, Shown shown, PropBreak broken, LevelShader shader, Vector3 right)
    {
        var prop = piece.Prop;
        var floor = FloorUnder(world, prop);
        var pivot = NodePivot(prop.Kind, broken: false);
        var placed = Frame(pivot, Yaw(prop), prop, floor);
        var now = world.Ticks;
        if (now < shown.BreakTick)
        {
            if (broken.IsHarmed)
            {
                broken.DrawDamaged(now, placed, shader, right);
            }
            else
            {
                DrawModel(prop, Matrix4x4.Identity, prop.Foot);
            }

            return;
        }

        var faced = Frame(pivot, shown.BreakYaw, prop, floor);
        var rest = faced * Matrix4x4.CreateTranslation(0f, -Lowered(world, piece, shown, floor), 0f);
        broken.DrawBreak(now - shown.BreakTick, faced, rest, shader, right);
        broken.DrawBlowBits(now, placed, right);
    }

    // How far rubble has come down because what it lay on is gone.
    private float Lowered(GameWorld world, PropPiece piece, Shown shown, float floor)
    {
        var above = piece.Prop.Foot - floor;
        if (above < 0.01f || world.Props.Any(other => other.IsStanding && PropStrike.RestsOn(piece.Prop, other.Prop)))
        {
            return 0f;
        }

        if (shown.LoweredFrom is null)
        {
            var support = world.Props.FirstOrDefault(other => other.Condition == PropCondition.Broken && PropStrike.RestsOn(piece.Prop, other.Prop));
            var seen = support is not null && _shown.TryGetValue(support.Id, out var below) && below.BreakTick < long.MaxValue
                ? below.BreakTick
                : world.Ticks;
            shown.LoweredFrom = Math.Max(seen, shown.BreakTick);
        }

        var u = Math.Clamp((world.Ticks - shown.LoweredFrom.Value) / (float)LowerTicks, 0f, 1f);
        return above * u * u;
    }

    // A prop nobody has hit: standing, falling, or just landed.
    private void DrawStanding(GameWorld world, PropPiece piece, Shown shown)
    {
        var prop = piece.Prop;
        if (piece.Condition == PropCondition.Broken)
        {
            return;
        }

        if (piece.Fall is { } fall)
        {
            var u = Math.Clamp((world.Ticks - shown.FallStart) / (float)Math.Max(1L, fall.LandTick - shown.FallStart), 0f, 1f);
            var at = Vector2.Lerp(fall.From.Centre, fall.To.Centre, u);
            var foot = float.Lerp(fall.From.Foot, fall.To.Foot, u * u) + (FallLift * 4f * u * (1f - u));
            var moving = new Prop(prop.Kind, at.X, at.Y, foot, prop.Turns) { Pose = prop.Pose };
            var away = fall.To.Centre - fall.From.Centre;
            var tilt = Matrix4x4.Identity;
            if (away.LengthSquared() > 1e-6f)
            {
                var axis = Vector3.Normalize(new Vector3(away.Y, 0f, -away.X));
                var middle = new Vector3(at.X, foot + (prop.Kind.Body.Height / 2f), at.Y);
                tilt = Matrix4x4.CreateTranslation(-middle)
                    * Matrix4x4.CreateFromAxisAngle(axis, FallTilt * MathF.Sin(MathF.PI * u))
                    * Matrix4x4.CreateTranslation(middle);
            }

            DrawModel(moving, tilt, foot);
            return;
        }

        var height = prop.Foot;
        if (shown.Fall is { } landed && world.Ticks - landed.LandTick is var since && since is >= 0 and < LandHopTicks)
        {
            height += LandHop * MathF.Sin(MathF.PI * since / LandHopTicks);
        }

        DrawModel(prop, Matrix4x4.Identity, height);
    }

    // The whole model of a prop (of a crate only its node), then moved by `after`.
    private void DrawModel(Prop prop, Matrix4x4 after, float height)
    {
        if (!_models.TryGetValue((prop.Kind.Model, false), out var model))
        {
            DrawStandIn(prop, height);
            return;
        }

        var pivot = NodePivot(prop.Kind, broken: false);
        var mirrored = prop.Pose.IsMirrored;
        var frame = Matrix4x4.CreateTranslation(-pivot) * (mirrored ? Matrix4x4.CreateScale(-1f, 1f, 1f) : Matrix4x4.Identity)
            * Matrix4x4.CreateRotationY(Yaw(prop)) * Matrix4x4.CreateTranslation(prop.Centre.X, height, prop.Centre.Y) * after;
        for (var i = 0; i < model.Rig.Count; i++)
        {
            if (prop.Kind.Node is null || model.Rig.Names[i] == prop.Kind.Node)
            {
                model.DrawMirrorablePart(i, Matrix4x4.CreateTranslation(model.Rig.Pivots[i]) * frame, mirrored);
            }
        }
    }

    private static void DrawStandIn(Prop prop, float height)
    {
        var ground = prop.Ground;
        var size = ground.Max - ground.Min;
        Raylib.DrawCube(
            new Vector3(prop.Centre.X, height + (prop.Kind.Body.Height / 2f), prop.Centre.Y),
            size.X, prop.Kind.Body.Height, size.Y, StandIn);
    }
}
