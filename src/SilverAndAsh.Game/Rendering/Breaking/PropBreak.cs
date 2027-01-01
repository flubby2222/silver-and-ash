using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering.Breaking;

/// <summary>
/// One prop going to pieces (issue #1443), with the motions accepted in #1449 and #1457. Everything is a function of the
/// ticks since the blow: the pieces that stay are the accepted broken model, moved from where they sat on the whole one,
/// and at rest they are drawn exactly as it is. What the broken model does not keep is cut from the whole model, flies
/// and shrinks away. All of it is reckoned in the model's own space, whose front (+z) faces the one who broke it.
/// </summary>
internal sealed partial class PropBreak
{
    /// <summary>The light per side, the same as every model's.</summary>
    internal static readonly FacingBrightness Facing = new(
        LookSettings.WallFacingPlusXBrightness, LookSettings.WallFacingMinusXBrightness,
        LookSettings.FloorBrightness, LookSettings.CeilingBrightness,
        LookSettings.WallFacingPlusZBrightness, LookSettings.WallFacingMinusZBrightness);

    // Flying crumbs stay at least two pixels of the 480 lines high picture at 2 m, or they are only noise.
    private const float Smallest = 0.012f;

    private const string Barrel = "fass";
    private const string Urn = "urne";
    private const string Jug = "tonkrug";
    private const string Pumpkin = "kuerbis";
    private const string Bucket = "eimer";
    private const string Table = "tisch";
    private const string Chair = "stuhl";
    private const string Crate = "kiste";
    private const string Pew = "betbank";

    private static readonly Color[] Wood = [new(113, 94, 65, 255), new(134, 118, 90, 255), new(157, 143, 114, 255)];
    private static readonly Color[] Clay = [new(112, 89, 66, 255), new(132, 113, 91, 255), new(155, 138, 115, 255)];
    private static readonly Color[] ClayDust = [new(132, 113, 91, 255), new(155, 138, 115, 255), new(178, 165, 142, 255)];
    private static readonly Color[] Pulp = [new(101, 53, 18, 255), new(122, 68, 22, 255), new(137, 80, 26, 255)];
    private static readonly Color Seed = new(176, 163, 131, 255);

    private readonly string _prop;
    private readonly string? _crate;
    private readonly IReadOnlyDictionary<string, Shape> _intact;
    private readonly IReadOnlyDictionary<string, Shape> _broken;
    private readonly IReadOnlyDictionary<string, Shape>? _damaged;
    private readonly Vector3 _foot;
    private readonly List<Still> _still = [];
    private readonly List<Morph> _morphs = [];
    private readonly List<Fly> _flies = [];
    private readonly List<Bit> _bits = [];
    private readonly List<Mover> _movers = [];
    private readonly List<Blend> _blends = [];
    private Vector3 _direction;
    private bool _melee;
    private bool _built;
    private LevelShader? _shader;
    private (Color Colour, float Amount) _flash;

    /// <param name="model">The name of the prop's model (<see cref="PropModels"/>).</param>
    /// <param name="node">The node of the model that is this prop, or null for the whole file.</param>
    /// <param name="intact">The parts of the whole model by name, in the model's space.</param>
    /// <param name="broken">Those of the broken one.</param>
    /// <param name="foot">The middle of the prop's foot in that space.</param>
    /// <param name="damaged">Those of the damaged one, which stands after a blow it survived, or null without one.</param>
    public PropBreak(
        string model, string? node, IReadOnlyDictionary<string, Shape> intact, IReadOnlyDictionary<string, Shape> broken, Vector3 foot,
        IReadOnlyDictionary<string, Shape>? damaged = null)
    {
        _damaged = damaged;
        _crate = node;
        _prop = node is null ? model : Crate;
        (_intact, _broken, _foot) = (intact, broken, foot);
    }

    // Ticks the whole prop holds under the blow before it parts: heavier things hold longer.
    private int Burst => _prop switch { Barrel => 2, Urn or Jug => 1, Bucket => 2, Chair => 3, _ => 4 };

    // The first three props are accepted as they are; the others show fresh wood where they were cut open.
    private bool FreshInside => _prop is not (Barrel or Urn or Jug or Pumpkin);

    // The colour of fresh broken wood, clay and rind.
    private Color Break => _prop switch
    {
        Urn or Jug => ClayDust[2],
        Pumpkin => Pulp[2],
        _ => Wood[2],
    };

    /// <summary>The blow that breaks it: the way it went in the model's space. Said once, before the first <see cref="DrawBreak"/>.</summary>
    public void Strike(Vector3 direction, bool melee)
    {
        (_direction, _melee) = (direction, melee);
        _built = false;
    }

    /// <summary>
    /// Draws the prop <paramref name="age"/> ticks after the blow reached it. What stays is drawn in
    /// <paramref name="rest"/> (the same as <paramref name="world"/> unless the whole rubble comes down off something),
    /// what flies always over the floor of <paramref name="world"/>. Call between BeginFigures and EndFigures.
    /// </summary>
    public void DrawBreak(long age, Matrix4x4 world, Matrix4x4 rest, LevelShader shader, Vector3 right)
    {
        _shader = shader;
        Build();
        if (age < Burst)
        {
            DrawStruck((int)age, _direction, world, shader);
            return;
        }

        var t = age - Burst;
        foreach (var still in _still)
        {
            DrawShape(still.Shape, rest);
        }

        foreach (var morph in _morphs)
        {
            if (morph.Hidden && t < morph.Delay)
            {
                continue;
            }

            if (morph.Glint && t < morph.End)
            {
                shader.SetFlash(Break, 0.45f);
                DrawShape(morph.Shape, morph.Pose((int)t) * rest, darkest: 0.9f);
                shader.SetFlash(Break, 0f);
            }
            else
            {
                DrawShape(morph.Shape, morph.Pose((int)t) * rest);
            }
        }

        DrawMovers((int)t, rest);

        // Cut pieces are open where they were cut: draw both sides.
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();

        // The first ticks of a flying piece are bright, so the burst reads at once; after that they never sink into the floor.
        var glint = MathF.Max(0.17f, 0.4f - (0.05f * t));
        if (FreshInside)
        {
            // The inner side of a cut piece is what one looks at through its open end: pale, freshly split wood.
            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableBackfaceCulling();
            Rlgl.SetCullFace(0);
            shader.SetFlash(Break, 0.7f);
            DrawFlies((int)t, world, darkest: 0.85f);
            shader.SetFlash(Break, 0f);
            Rlgl.DrawRenderBatchActive();
            Rlgl.SetCullFace(1);
        }

        shader.SetFlash(Break, glint);
        DrawFlies((int)t, world, darkest: FreshInside ? 0.85f : 0.72f);
        shader.SetFlash(Break, 0f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        foreach (var bit in _bits)
        {
            bit.Draw(age, world, right);
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    private void DrawFlies(int t, Matrix4x4 world, float darkest)
    {
        foreach (var fly in _flies)
        {
            if (fly.Pose(t) is { } pose)
            {
                DrawShape(fly.Shape, pose * world, darkest);
            }
        }
    }

    // The hit itself, before anything parts: wood jolts, clay tips, the pumpkin gives in like something soft.
    private void DrawStruck(int age, Vector3 direction, Matrix4x4 world, LevelShader shader)
    {
        Matrix4x4 struck;
        Color flash;
        if (_prop == Pumpkin)
        {
            var squash = (age + 1f) / Burst;
            struck = Matrix4x4.CreateScale(1f + (0.22f * squash), 1f - (0.32f * squash), 1f + (0.22f * squash))
                * Matrix4x4.CreateTranslation(direction * (0.05f * squash));
            flash = new Color(137, 80, 26, 255);
        }
        else
        {
            var axis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, direction));
            var (tilt, shove) = _prop switch
            {
                Barrel => (0.11f, 0.025f),
                Bucket => (0.17f, 0.05f),
                Chair => (0.13f, 0.04f),
                Table => (0.04f, 0.035f),
                Crate => (0.07f, 0.03f),
                _ => (0.07f, 0.025f),
            };
            struck = Matrix4x4.CreateFromAxisAngle(axis, tilt * (age + 1f) / Burst) * Matrix4x4.CreateTranslation(direction * shove);

            // A single crate tips about its own foot, not about the middle of the stack.
            struck = Matrix4x4.CreateTranslation(-_foot) * struck * Matrix4x4.CreateTranslation(_foot);
            flash = _prop is Urn or Jug ? ClayDust[2] : Wood[2];
        }

        Flash(flash, age == 0 ? 0.55f : 0.3f);
        DrawWhole(struck * world);
        Flash(flash, 0f);
    }

    // The prop as it stood before the last blow: whole, or with the harm the blows before have left. A piece with a damaged
    // model (issue #1531) shows that one once its first blow has arrived.
    private void DrawWhole(Matrix4x4 world, bool arrived = true)
    {
        if (_crate is not null)
        {
            DrawShape(_intact[_crate], world);
        }
        else if (_prop == Table && _blows.Count > 0)
        {
            DrawWorn(WornOut, world);
        }
        else
        {
            var parts = _damaged is not null && _blows.Count > 0 && arrived ? _damaged : _intact;
            foreach (var shape in parts.Values)
            {
                DrawShape(shape, world);
            }
        }
    }

    // A flash that the open ends of a cut part can put back after they have drawn their own.
    private void Flash(Color colour, float amount)
    {
        _flash = (colour, amount);
        _shader!.SetFlash(colour, amount);
    }

    private static void DrawShape(Shape shape, Matrix4x4 frame, float darkest = 0f)
    {
        Rlgl.CheckRenderBatchLimit(shape.Corners.Count);
        Rlgl.SetTexture(shape.Texture.Id);
        Rlgl.Begin(DrawMode.Triangles);
        foreach (var corner in shape.Corners)
        {
            var p = Vector3.Transform(corner.P, frame);
            var brightness = MathF.Max(darkest, SmoothShading.Brightness(Vector3.TransformNormal(corner.N, frame), Facing));
            var level = (byte)Math.Clamp(MathF.Round(brightness * 255f), 0f, 255f);
            Rlgl.Color4ub(level, level, level, 255);
            Rlgl.TexCoord2f(corner.Uv.X, corner.Uv.Y);
            Rlgl.Vertex3f(p.X, p.Y, p.Z);
        }

        Rlgl.End();
        Rlgl.SetTexture(Rlgl.GetTextureIdDefault());
    }

    // Cuts the pieces once, at the blow: what the blow decides (the way it went) goes into their flight.
    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _still.Clear();
        _morphs.Clear();
        _flies.Clear();
        _bits.Clear();
        _movers.Clear();
        _blends.Clear();
        if (Builders.TryGetValue(_prop, out var build))
        {
            build(this, _direction, _melee);
        }
        else
        {
            // A prop without a motion of its own is its broken model at once.
            _still.AddRange(_broken.Values.Select(shape => new Still(shape)));
        }
    }

    // How each model gives way: a new one is a new entry.
    private static readonly Dictionary<string, Action<PropBreak, Vector3, bool>> Builders = new()
    {
        [Barrel] = (prop, direction, melee) => prop.BuildBarrel(direction, melee),
        [Urn] = (prop, direction, melee) => prop.BuildUrn(direction, melee),
        [Jug] = (prop, direction, melee) => prop.BuildJug(direction, melee),
        [Pumpkin] = (prop, direction, melee) => prop.BuildPumpkin(direction, melee),
        [Bucket] = (prop, direction, melee) => prop.BuildBucket(direction, melee),
        [Table] = (prop, direction, melee) => prop.BuildTable(direction, melee),
        [Chair] = (prop, direction, melee) => prop.BuildChair(direction, melee),
        [Crate] = (prop, direction, melee) => prop.BuildCrate(direction, melee),
        [Pew] = (prop, direction, _) => prop.BuildPew(direction),
    };

    private static Vector3 Radial(float degrees) => new(MathF.Sin(degrees * MathF.PI / 180f), 0f, MathF.Cos(degrees * MathF.PI / 180f));

    private static float AngleOf(Vector3 p) => MathF.Atan2(p.X, p.Z) * 180f / MathF.PI;

    private static float AngleGap(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 360f));

    // Stable per piece, the same in every run.
    private static float Noise(int index, int salt) => ChestReveal.Hash(index, 1449 + (salt * 37));

    private static float Between(int index, int salt, float from, float to) => float.Lerp(from, to, Noise(index, salt));

    // A piece of the broken model that keeps its shape from the whole one (same corners in the same order).
    private void AddRigid(Shape broken, Shape whole, int delay, int ticks, float arc, int turns, int seed, float bulge = 0.16f)
    {
        var start = Quaternion.Identity;
        if (broken.Corners.Count == whole.Corners.Count)
        {
            start = Quaternion.CreateFromRotationMatrix(FrameOf(broken) is { } a && FrameOf(broken, whole) is { } b
                ? Matrix4x4.Transpose(a) * b
                : Matrix4x4.Identity);
        }

        Add(broken, whole.Centre, start, delay, ticks, arc, turns, seed, bulge);
    }

    // A broken length or shard that stood upright on the surface at this angle, its thin side outwards.
    private void AddUpright(Shape broken, float degrees, float radius, float height, int delay, int ticks, float arc, int turns, int seed)
    {
        var radial = Radial(degrees);
        AddAligned(broken, (radial * radius) + new Vector3(0f, height, 0f), Vector3.UnitY, radial, delay, ticks, arc, turns, seed);
    }

    // Starts a piece at `from` with its thin side along `thinTo` and, if given, its long side along `longTo`.
    private void AddAligned(Shape broken, Vector3 from, Vector3? longTo, Vector3 thinTo, int delay, int ticks, float arc, int turns, int seed,
        float bulge = 0.16f, bool glint = false)
    {
        var (major, _, minor) = broken.Axes();
        var target = longTo ?? Vector3.Normalize(Vector3.Cross(thinTo, MathF.Abs(thinTo.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var best = Quaternion.Identity;
        var bestW = -1f;
        foreach (var up in new[] { major, -major })
        {
            foreach (var thin in new[] { minor, -minor })
            {
                var now = Rows(up, Vector3.Cross(thin, up), thin);
                var to = Rows(target, Vector3.Cross(thinTo, target), thinTo);
                var turn = Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(now) * to);
                if (MathF.Abs(turn.W) > bestW)
                {
                    best = turn;
                    bestW = MathF.Abs(turn.W);
                }
            }
        }

        Add(broken, from, best, delay, ticks, arc, turns, seed, bulge);
        if (glint)
        {
            _morphs[^1] = _morphs[^1] with { Glint = true };
        }
    }

    // A round part (lid, hoop, cap) that lay level before the hit.
    private void AddFlat(Shape broken, Vector3 start, int delay, int ticks, float arc, int seed)
    {
        var minor = broken.Axes().Thin;
        if (minor.Y < 0f)
        {
            minor = -minor;
        }

        var cross = Vector3.Cross(minor, Vector3.UnitY);
        var turn = cross.LengthSquared() < 1e-8f
            ? Quaternion.Identity
            : Quaternion.CreateFromAxisAngle(Vector3.Normalize(cross), MathF.Acos(Math.Clamp(minor.Y, -1f, 1f)));
        Add(broken, start, turn, delay, ticks, arc, 0, seed);
    }

    // A pumpkin wedge: hinged at the foot, standing up before the hit.
    private void AddPetal(Shape broken, float lift, int delay, int ticks)
    {
        var centre = broken.Centre;
        var outward = Vector3.Normalize(centre with { Y = 0f });
        var axis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, outward));
        var hinge = outward * 0.1f;
        var start = Quaternion.CreateFromAxisAngle(axis, -lift);
        var from = hinge + Vector3.Transform(centre - hinge, start) + new Vector3(0f, 0.03f, 0f);
        _morphs.Add(new Morph(broken.Relative(centre), centre, from, start, delay, ticks, 0f, Vector3.UnitY, 0, Squash: true, Vector3.Zero));
    }

    private void Add(Shape broken, Vector3 start, Quaternion turn, int delay, int ticks, float arc, int turns, int seed,
        float bulge = 0.16f, bool hidden = false)
    {
        var centre = broken.Centre;
        var axis = Vector3.Normalize(new Vector3(Between(seed, 2, -1f, 1f), 0.2f, Between(seed, 3, -1f, 1f)));
        var outward = start with { Y = 0f };
        outward = outward.LengthSquared() > 1e-3f ? Vector3.Normalize(outward) * bulge : Vector3.Zero;
        _morphs.Add(new Morph(broken.Relative(centre), centre, start, turn, delay, ticks, arc, axis, turns, Squash: false, outward, hidden));
    }

    private void AddFly(Shape part, Vector3 velocity, float spin, float bounce, int vanish, int seed, Vector3 pop = default,
        int delay = 0, bool hidden = false)
    {
        var centre = part.Centre;
        var axis = Vector3.Normalize(new Vector3(Between(seed, 4, -1f, 1f), Between(seed, 5, -0.5f, 0.5f), Between(seed, 6, -1f, 1f)));
        var relative = part.Relative(centre);
        _flies.Add(new Fly(relative, centre + pop, velocity, axis, spin * Between(seed, 7, 0.6f, 1.3f), relative.Axes().Thin, bounce,
            vanish + (int)Between(seed, 8, 0f, 14f), delay, hidden, centre));
    }

    // A cut piece flung off: with the blow, out from the middle, a little up.
    private void Scatter(Shape part, Vector3 direction, bool melee, int index, float speed, float lift, float spin, float bounce, int vanish, int spread,
        int delay = 0)
    {
        var centre = part.Centre;
        var radial = centre with { Y = 0f };
        radial = radial.LengthSquared() > 1e-4f ? Vector3.Normalize(radial) : direction;
        var along = melee ? 1.0f : 1.35f;
        var out_ = melee ? 0.75f : 0.55f;

        // What flies against the blow (towards the player) is held back.
        var against = MathF.Max(0f, -Vector3.Dot(radial, direction));
        var velocity = ((direction * along) + (radial * out_ * (1f - (0.5f * against)))) * speed * Between(index, 2, 0.6f, 1.25f);
        velocity.Y = lift * Between(index, 3, 0.1f, 1.2f) * (0.4f + centre.Y);
        AddFly(part, velocity, spin, bounce, vanish - (spread / 2), index, radial * (melee ? 0.05f : 0.07f), delay);
    }

    private void Slivers(Vector3 direction, bool melee, int count, Vector3 origin)
    {
        for (var i = 0; i < count; i++)
        {
            var back = !melee && i % 5 == 0;
            var fan = new Vector3(Between(i, 10, -1f, 1f), 0f, Between(i, 11, -0.6f, 0.6f));
            var velocity = ((back ? -direction * 0.8f : direction * Between(i, 12, 1.2f, 3.0f)) + (fan * (melee ? 1.5f : 0.9f)))
                + new Vector3(0f, Between(i, 13, -0.3f, 2.0f), 0f);
            var start = origin + new Vector3(Between(i, 14, -0.2f, 0.2f), Between(i, 15, -0.3f, 0.3f), 0f);
            _bits.Add(new Bit(BitKind.Sliver, Burst, start, velocity, Wood[i % Wood.Length],
                Between(i, 16, 0.1f, 0.22f), Between(i, 17, 0.028f, 0.045f), Between(i, 18, 32f, 50f), i));
        }
    }

    private void Crumbs(Vector3 direction, bool melee, int count, Vector3 origin, Color[] colours, float from, float to, int ticks)
    {
        for (var i = 0; i < count; i++)
        {
            var fan = new Vector3(Between(i, 20, -1f, 1f), 0f, Between(i, 21, -1f, 1f));
            var velocity = (direction * Between(i, 22, 0.3f, melee ? 1.4f : 2.2f)) + fan + new Vector3(0f, Between(i, 23, 0f, 1.8f), 0f);
            var start = origin + new Vector3(Between(i, 24, -0.12f, 0.12f), Between(i, 25, -0.15f, 0.15f), 0f);
            var size = MathF.Max(Between(i, 26, from, to), Smallest);
            _bits.Add(new Bit(BitKind.Lump, Burst, start, velocity, colours[i % colours.Length], size, size, ticks * Between(i, 27, 0.7f, 1.1f), i));
        }
    }

    private void Dust(Vector3 direction, int count, Vector3 origin, Color[] colours, float size, int delay = 0, int first = 0)
    {
        for (var i = first; i < first + count; i++)
        {
            var fan = new Vector3(Between(i, 30, -1f, 1f), Between(i, 31, -0.3f, 0.9f), Between(i, 32, -1f, 1f));
            var velocity = (direction * Between(i, 33, 0.2f, 0.9f)) + (fan * 0.9f);
            var start = origin + (fan * 0.08f);
            _bits.Add(new Bit(BitKind.Dust, Burst + delay, start, velocity, colours[i % colours.Length],
                MathF.Max(size * Between(i, 34, 0.6f, 1.3f), Smallest), 0f, Between(i, 35, 20f, 40f), i));
        }
    }

    private void Lumps(Vector3 direction, bool melee, int count, Vector3 origin)
    {
        for (var i = 0; i < count; i++)
        {
            var seed = i % 3 == 0;
            var fan = new Vector3(Between(i, 40, -1f, 1f), 0f, Between(i, 41, -0.8f, 0.8f));
            var velocity = (direction * Between(i, 42, 0.5f, melee ? 2.6f : 3.4f)) + (fan * 1.5f) + new Vector3(0f, Between(i, 43, 0.4f, 2.6f), 0f);
            var start = origin + new Vector3(Between(i, 44, -0.14f, 0.14f), Between(i, 45, -0.08f, 0.1f), 0f);
            var size = MathF.Max(seed ? 0.028f : Between(i, 46, 0.06f, 0.12f), Smallest);
            _bits.Add(new Bit(BitKind.Splat, Burst, start, velocity, seed ? Seed : Pulp[i % Pulp.Length], size, size,
                Between(i, 47, 46f, 66f), i));
        }
    }

    private static Matrix4x4 Rows(Vector3 a, Vector3 b, Vector3 c) => new(
        a.X, a.Y, a.Z, 0f,
        b.X, b.Y, b.Z, 0f,
        c.X, c.Y, c.Z, 0f,
        0f, 0f, 0f, 1f);

    // An orthonormal frame from three corners of a shape, chosen on `shape` and read on `other` (same order).
    private static Matrix4x4? FrameOf(Shape shape, Shape? other = null)
    {
        var p = shape.Corners;
        var far = Enumerable.Range(0, p.Count).MaxBy(i => Vector3.DistanceSquared(p[i].P, p[0].P));
        var line = Vector3.Normalize(p[far].P - p[0].P);
        var third = Enumerable.Range(0, p.Count).MaxBy(i => Vector3.Cross(p[i].P - p[0].P, line).LengthSquared());
        var read = (other ?? shape).Corners;
        var a = Vector3.Normalize(read[far].P - read[0].P);
        var b = read[third].P - read[0].P;
        b = Vector3.Normalize(b - (a * Vector3.Dot(a, b)));
        return Rows(a, b, Vector3.Cross(a, b));
    }

    // The lowest point of a turned shape below its centre (to keep it on the floor).
    internal static float Lowest(Shape shape, Quaternion turn, Vector3 scale)
    {
        var lowest = 0f;
        foreach (var corner in shape.Corners)
        {
            lowest = MathF.Min(lowest, Vector3.Transform(corner.P * scale, turn).Y);
        }

        return lowest;
    }


    // Wood splinters at a place, for the props of this issue.
    private void Splinters(Vector3 direction, bool melee, int count, Vector3 origin, int first, int delay = 0)
    {
        for (var i = first; i < first + count; i++)
        {
            var back = !melee && i % 5 == 0;
            var fan = new Vector3(Between(i, 10, -1f, 1f), 0f, Between(i, 11, -0.6f, 0.6f));
            var velocity = (back ? -direction * 0.8f : direction * Between(i, 12, 0.9f, 2.6f)) + (fan * (melee ? 1.4f : 1.2f))
                + new Vector3(0f, Between(i, 13, 0f, 2.2f), 0f);
            var start = origin + new Vector3(Between(i, 14, -0.16f, 0.16f), Between(i, 15, -0.12f, 0.12f), 0f);
            _bits.Add(new Bit(BitKind.Sliver, Burst + delay, start, velocity, Wood[i % Wood.Length],
                Between(i, 16, 0.09f, 0.18f), Between(i, 17, 0.026f, 0.042f), Between(i, 18, 30f, 46f), i));
        }
    }

    // The shot's cue for its direction: a few pale splinters that leave the far side and climb over the prop.
    private void Away(Vector3 direction, bool melee, Vector3 origin, int first)
    {
        if (melee)
        {
            return;
        }

        for (var i = first; i < first + 14; i++)
        {
            var velocity = (direction * Between(i, 50, 2.0f, 4.2f)) + new Vector3(Between(i, 51, -1.5f, 1.5f), Between(i, 52, 1.2f, 3.2f), 0f);
            var start = origin + (direction * 0.2f) + new Vector3(Between(i, 53, -0.14f, 0.14f), Between(i, 54, -0.1f, 0.14f), 0f);
            _bits.Add(new Bit(BitKind.Sliver, Burst, start, velocity, Wood[2], Between(i, 55, 0.13f, 0.22f), 0.04f, Between(i, 56, 26f, 38f), i));
        }
    }

    // How far the corners of two pieces with the same build lie apart, on average.
    private static float Mismatch(Shape a, Shape b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Corners.Count; i++)
        {
            sum += Vector3.Distance(a.Corners[i].P, b.Corners[i].P);
        }

        return sum / Math.Max(1, a.Corners.Count);
    }

    internal static (Vector3 Min, Vector3 Max) Bounds(IEnumerable<Shape> shapes)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var shape in shapes)
        {
            foreach (var corner in shape.Corners)
            {
                min = Vector3.Min(min, corner.P);
                max = Vector3.Max(max, corner.P);
            }
        }

        return (min, max);
    }

    private static Vector3 Extent(Shape shape)
    {
        var (min, max) = Bounds([shape]);
        return max - min;
    }

    // The turn that takes a piece of the broken model back to how its twin stood on the whole one.
    private static Quaternion TurnFrom(Shape broken, Shape whole) =>
        broken.Corners.Count == whole.Corners.Count && FrameOf(broken) is { } a && FrameOf(broken, whole) is { } b
            ? Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(a) * b)
            : Quaternion.Identity;

    private void DrawMovers(int t, Matrix4x4 rest)
    {
        foreach (var mover in _movers)
        {
            if (t >= mover.Until || (mover.Hidden && t < mover.Delay))
            {
                continue;
            }

            var pose = mover.Pose(t);
            foreach (var shape in mover.Shapes)
            {
                DrawShape(shape, pose * rest);
            }
        }

        foreach (var blend in _blends)
        {
            DrawShape(blend.At(t), rest);
        }
    }
}
