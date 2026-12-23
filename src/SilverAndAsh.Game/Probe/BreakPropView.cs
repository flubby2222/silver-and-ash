using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE ONLY (issue #1449): one prop that breaks when the player swings or shoots. Everything is a function of the ticks
/// since the hit, so a film of the same ticks looks the same. The pieces that stay are the accepted broken model, moved
/// from where they sat on the whole one; at rest their transform is exactly none. What the broken model does not keep is
/// cut from the whole model, flies and shrinks away.
/// </summary>
internal sealed partial class BreakPropView
{
    private const float Gravity = 9.81f;
    private const float Tick = 1f / 60f;

    // Ticks from the swing until the blade reaches the prop, and from the shot until the bullet does.
    private const int MeleeDelay = 8;
    private const int ShotDelay = 1;

    // The prop's front (model +z) faces the player, who looks along the world's +z.
    private const float Yaw = MathF.PI;

    private static readonly FacingBrightness Facing = new(
        LookSettings.WallFacingPlusXBrightness, LookSettings.WallFacingMinusXBrightness,
        LookSettings.FloorBrightness, LookSettings.CeilingBrightness,
        LookSettings.WallFacingPlusZBrightness, LookSettings.WallFacingMinusZBrightness);

    private static readonly Color[] Wood = [new(113, 94, 65, 255), new(134, 118, 90, 255), new(157, 143, 114, 255)];
    private static readonly Color[] Clay = [new(112, 89, 66, 255), new(132, 113, 91, 255), new(155, 138, 115, 255)];
    private static readonly Color[] ClayDust = [new(132, 113, 91, 255), new(155, 138, 115, 255), new(178, 165, 142, 255)];
    private static readonly Color[] Pulp = [new(101, 53, 18, 255), new(122, 68, 22, 255), new(137, 80, 26, 255)];
    private static readonly Color Seed = new(176, 163, 131, 255);

    private readonly BreakConfig _config;
    private readonly Vector3 _position;
    private readonly string _prop;
    private readonly List<Still> _still = [];
    private readonly List<Morph> _morphs = [];
    private readonly List<Fly> _flies = [];
    private readonly List<Bit> _bits = [];
    private Dictionary<string, Shape>? _intact;
    private Dictionary<string, Shape>? _broken;
    private readonly CrateStack? _stack;
    private long? _hit;
    private Vector3 _direction;
    private bool _built;
    private Matrix4x4 _world;
    private LevelShader? _shader;
    private (Color Colour, float Amount) _flash;

    public BreakPropView(BreakConfig config, Vector3 position)
    {
        _config = config;
        _prop = config.Prop;
        _position = position;
        if (_prop == "kistenstapel" && !config.Reference)
        {
            _stack = new CrateStack(config, position);
        }
    }

    // Flying crumbs stay at least two pixels of the 480 lines high picture, or they are only noise.
    private float Smallest => 2f * _config.Metres / 342.8f;

    // Ticks the whole prop holds under the blow before it parts: heavier things hold longer.
    private int Burst => _prop switch { "fass" => 2, "urne" => 1, "eimer" => 2, "stuhl" => 3, _ => 4 };

    // The first three props are accepted as they are; the new ones show fresh wood where they were cut open.
    private bool FreshInside => _prop is not ("fass" or "urne" or "kuerbis");

    /// <summary>A swing or a shot of the player - the probe's only trigger, not a rule.</summary>
    public void OnEvent(GameEvent gameEvent, long ticks)
    {
        if (_config.Reference)
        {
            return;
        }

        var (delay, direction, origin, aim) = gameEvent switch
        {
            // The blade sweeps from the left hand across to the right; the player looks along +z, so right is -x.
            MeleeSwung swing => (MeleeDelay, Flat(swing.Direction) * 0.7f - new Vector3(0.75f, 0f, 0f), swing.Origin, swing.Direction),
            ShotFired shot => (ShotDelay, Flat(shot.Direction), shot.Origin, shot.Direction),
            _ => (-1, Vector3.Zero, Vector3.Zero, Vector3.Zero),
        };
        if (delay < 0)
        {
            return;
        }

        // The blow in the prop's own space: from the eyes along the aim.
        var eye = Local(origin - _position) with { Y = origin.Y - _position.Y };
        var along = Local(aim) with { Y = aim.Y };
        if (_stack is not null)
        {
            _stack.Strike(ticks + delay, direction, eye, along);
        }
        else
        {
            Take(ticks + delay, direction, eye, along);
        }
    }

    /// <summary>Draws the prop as it is at <paramref name="ticks"/>. Call between BeginFigures and EndFigures.</summary>
    public void Draw(long ticks, LevelShader shader)
    {
        if (!SmokeProbe.Target)
        {
            return;
        }

        _intact ??= ProbeModels.Load($"props-paket1-1399/modell/{_prop}.glb");
        _broken ??= ProbeModels.Load(BrokenPath(_prop));
        var world = _world = Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(_position);
        _shader = shader;
        if (_config.Reference)
        {
            foreach (var shape in _broken.Values)
            {
                DrawShape(shape, world);
            }

            return;
        }

        if (_stack is not null)
        {
            _stack.Draw(ticks, world, shader);
            return;
        }

        var age = _hit is { } hit ? ticks - hit : -1;
        if (age >= 0)
        {
            DrawBreak(age, world, world, shader);
            DrawBlowBits(ticks, world);
        }
        else if (_blows.Count > 0 && Hits > 1)
        {
            DrawDamaged(ticks, world, shader);
        }
        else
        {
            foreach (var shape in _intact.Values)
            {
                DrawShape(shape, world);
            }
        }
    }

    // From the blow on. What stays is drawn in `rest` (the same as `world` unless the whole rubble sits on something),
    // what flies always over the floor of the world.
    private void DrawBreak(long age, Matrix4x4 world, Matrix4x4 rest, LevelShader shader)
    {
        _world = rest;
        _shader = shader;
        Build();
        var local = Local(_direction);
        if (age < Burst)
        {
            DrawStruck((int)age, local, world, shader);
            DrawBits(age, world);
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

            var glinting = morph.Glint && t < morph.End;
            if (glinting)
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

        DrawMovers((int)t);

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
        if (FreshInside)
        {
            Rlgl.DrawRenderBatchActive();
            Rlgl.DisableBackfaceCulling();
        }

        DrawBits(age, world);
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

    // The props of the first round live in modell/, those redone in the second in modell_r2/.
    private static string BrokenPath(string prop) => prop is "fass" or "eimer" or "tisch"
        ? $"props-zerbrochen-1418/modell/{prop}_zerbrochen.glb"
        : $"props-zerbrochen-1418/modell_r2/{prop}_zerbrochen.glb";

    private static Vector3 Flat(Vector3 v) => Vector3.Normalize(v with { Y = 0f });

    // World direction into the prop's space (turned by Yaw = pi).
    private static Vector3 Local(Vector3 world) => new(-world.X, 0f, -world.Z);

    private static Vector3 Radial(float degrees) => new(MathF.Sin(degrees * MathF.PI / 180f), 0f, MathF.Cos(degrees * MathF.PI / 180f));

    private static float AngleOf(Vector3 p) => MathF.Atan2(p.X, p.Z) * 180f / MathF.PI;

    private static float AngleGap(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 360f));

    // Stable per piece, the same in every run.
    private static float Noise(int index, int salt) => ChestReveal.Hash(index, 1449 + (salt * 37));

    private static float Between(int index, int salt, float from, float to) => float.Lerp(from, to, Noise(index, salt));

    // The hit itself, before anything parts: wood jolts, clay tips, the pumpkin gives in like something soft.
    private void DrawStruck(int age, Vector3 direction, Matrix4x4 world, LevelShader shader)
    {
        Matrix4x4 struck;
        Color flash;
        if (_prop == "kuerbis")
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
                "fass" => (0.11f, 0.025f),
                "eimer" => (0.17f, 0.05f),
                "stuhl" => (0.13f, 0.04f),
                "tisch" => (0.04f, 0.035f),
                "kiste" => (0.07f, 0.03f),
                _ => (0.07f, 0.025f),
            };
            struck = Matrix4x4.CreateFromAxisAngle(axis, tilt * (age + 1f) / Burst) * Matrix4x4.CreateTranslation(direction * shove);
            if (_crate is not null)
            {
                // A single crate tips about its own foot, not about the middle of the stack.
                struck = Matrix4x4.CreateTranslation(-_foot) * struck * Matrix4x4.CreateTranslation(_foot);
            }
            flash = _prop == "urne" ? new Color(178, 165, 142, 255) : new Color(157, 143, 114, 255);
        }

        Flash(flash, age == 0 ? 0.55f : 0.3f);
        if (_crate is not null)
        {
            DrawShape(_intact![_crate], struck * world);
        }
        else if (Hits > 1)
        {
            DrawWorn(WornOut, struck * world);
        }
        else
        {
            foreach (var shape in _intact!.Values)
            {
                DrawShape(shape, struck * world);
            }
        }

        Flash(flash, 0f);
    }

    // A flash that the open ends of a cut part can put back after they have drawn their own.
    private void Flash(Color colour, float amount)
    {
        _flash = (colour, amount);
        _shader!.SetFlash(colour, amount);
    }

    // The colour of fresh broken wood, clay and rind.
    private Color Break => _prop switch
    {
        "urne" => ClayDust[2],
        "kuerbis" => Pulp[2],
        _ => Wood[2],
    };

    private void DrawShape(Shape shape, Matrix4x4 frame, float darkest = 0f)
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

    private void DrawBits(long age, Matrix4x4 world)
    {
        foreach (var bit in _bits)
        {
            bit.Draw(age, Local(_direction), world, _position);
        }
    }

    // Cuts the pieces once, at the hit: what the blow decides (the direction) goes into their flight.
    private void Build()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        var direction = Local(_direction);
        var side = _config.Melee;
        switch (_prop)
        {
            case "fass":
                BuildBarrel(direction, side);
                break;
            case "urne":
                BuildUrn(direction, side);
                break;
            case "kuerbis":
                BuildPumpkin(direction, side);
                break;
            case "eimer":
                BuildBucket(direction, side);
                break;
            case "tisch":
                BuildTable(direction, side);
                break;
            case "stuhl":
                BuildChair(direction, side);
                break;
            case "kiste":
                BuildCrate(direction, side);
                break;
            default:
                throw new InvalidOperationException("No break for " + _prop);
        }

        var cut = _flies.Sum(f => f.Shape.Triangles);
        var kept = _still.Sum(s => s.Shape.Triangles) + _morphs.Sum(m => m.Shape.Triangles)
            + _movers.Where(m => m.Until == int.MaxValue).Sum(m => m.Shapes.Sum(s => s.Triangles)) + _blends.Sum(b => b.To.Triangles);
        var moving = _morphs.Count + _movers.Where(m => m.Until == int.MaxValue).Sum(m => m.Shapes.Count) + _blends.Count;
        var last = _morphs.Select(m => m.End).Concat(_movers.Where(m => m.Until == int.MaxValue).Select(m => m.End))
            .Concat(_blends.Select(b => b.End)).Concat(_flies.Where(f => f.Gone < 100000).Select(f => f.Gone)).Concat(_bits.Select(b => b.Start - Burst + (int)b.Life)).Max();
        var bits = _bits.Sum(b => b.Triangles);
        Console.WriteLine($"probe {_prop} {(side ? "melee" : "shot")} {_config.Metres} m: still {_still.Count} pieces, moved {moving}, "
            + $"cut and flying {_flies.Count} ({cut} tris), bits {_bits.Count} ({bits} tris), final {kept} tris, last tick {Burst + last}");
    }

    // Wood: the front staves break in two and are flung out, two broken lengths topple forward, the hoops spring off.
    private void BuildBarrel(Vector3 direction, bool melee)
    {
        var staves = _broken!["staves"].Components();
        var lids = _broken["lid"].Components();
        var hoops = _broken["hoops"].Components();
        var rest = staves[0];
        _still.Add(new Still(rest));

        var intactStaves = _intact!["staves"].Components();
        var bung = intactStaves.Single(s => s.Triangles == 20);
        var floor = staves.Single(s => s.Triangles == 36);
        _still.Add(new Still(floor));
        var brokenBung = staves.Single(s => s.Triangles == 20);
        AddRigid(brokenBung, bung, delay: 0, ticks: 22, arc: 0.12f, turns: 2, seed: 3);

        // The two broken lengths: from upright on the front of the barrel, over its foot, onto the floor.
        var lengths = staves.Where(s => s.Triangles == 76).ToList();
        for (var i = 0; i < lengths.Count; i++)
        {
            var angle = AngleOf(lengths[i].Centre) < 0f ? -42f : 20f;
            AddUpright(lengths[i], angle, radius: 0.29f, height: 0.42f, delay: i * 2, ticks: 22 + (i * 4), arc: 0.06f, turns: 0, seed: i);
        }

        // Lid halves from the top down.
        var lid = _intact["lid"];
        AddFlat(lids[0], lid.Centre + new Vector3(0.05f, 0f, 0.08f), delay: 1, ticks: 24, arc: 0.1f, seed: 5);
        AddFlat(lids[1], lid.Centre + new Vector3(-0.08f, 0f, -0.08f), delay: 0, ticks: 20, arc: 0.04f, seed: 6);

        // Hoops: the foot hoop stays where it was, the middle one drops and leans; the two others jump off.
        var whole = _intact["hoops"].Components().OrderBy(h => h.Centre.Y).ToList();
        var low = hoops.OrderBy(h => h.Centre.Y).ToList();
        AddFlat(low[0], whole[0].Centre, delay: 0, ticks: 10, arc: 0f, seed: 7);
        AddFlat(low[1], whole[2].Centre, delay: 2, ticks: 30, arc: 0.1f, seed: 8);
        AddFly(whole[3], (direction * 2.2f) + new Vector3(1.0f, 1.7f, 0f), spin: 8f, bounce: 0.3f, vanish: 40, seed: 9);
        AddFly(whole[1], (direction * 2.4f) + new Vector3(-1.6f, 0.8f, 0.4f), spin: 7f, bounce: 0.2f, vanish: 36, seed: 10);

        // Everything of the staves above the jagged rest, in two lengths each.
        var index = 20;
        foreach (var stave in intactStaves.Where(s => s.Triangles != 20))
        {
            var angle = AngleOf(stave.Centre);
            var height = RestHeight(rest, angle, 18f);
            var slant = Vector3.Normalize(new Vector3(MathF.Cos(angle * MathF.PI / 180f), 0f, -MathF.Sin(angle * MathF.PI / 180f)));
            var upper = stave.Clip(p => p.Y - MathF.Max(0.02f, height - 0.03f) - (Vector3.Dot(p, slant) * 0.6f));
            var split = MathF.Max(height + 0.16f, Between(index, 1, 0.34f, 0.62f));
            var parts = split < 0.82f
                ? new[] { upper.Clip(p => split + (Vector3.Dot(p, slant) * 1.2f) - p.Y), upper.Clip(p => p.Y - split - (Vector3.Dot(p, slant) * 1.2f)) }
                : [upper];
            foreach (var part in parts.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 3.0f, lift: 1.6f, spin: 11f, bounce: 0.2f, vanish: 34, spread: 16);
            }
        }

        Slivers(direction, melee, count: melee ? 22 : 26, origin: new Vector3(0f, 0.55f, 0.3f));
        Dust(direction, 14, new Vector3(0f, 0.5f, 0.25f), Wood, 0.03f);
    }

    // Clay: the front bursts into many shards at once; the lid jumps up and drops; a little dust.
    private void BuildUrn(Vector3 direction, bool melee)
    {
        var body = _broken!["body"].Components();
        var shell = body[0];
        var foot = body.Single(b => b.Triangles == 60);
        var handle = body.Single(b => b.Triangles == 36);
        _still.Add(new Still(shell));
        _still.Add(new Still(foot));
        _still.Add(new Still(handle));
        AddRigid(_broken["lid"], _intact!["lid"], delay: 1, ticks: 26, arc: 0.28f, turns: 1, seed: 2);

        // The three big shards on the floor come off the front.
        var onFloor = body.Where(b => b.Triangles is 44 or 32).ToList();
        for (var i = 0; i < onFloor.Count; i++)
        {
            var angle = AngleOf(onFloor[i].Centre) * 0.6f;
            AddUpright(onFloor[i], angle, radius: 0.17f, height: 0.3f, delay: 0, ticks: 17 + (i * 3), arc: 0.1f, turns: 1, seed: 11 + i);
        }

        var intact = _intact["body"].Components();
        var whole = intact[0];
        var other = intact.Single(c => c.Triangles == 36 && c.Centre.X > 0f);
        Scatter(other, direction, melee, 40, speed: 3.0f, lift: 1.8f, spin: 12f, bounce: 0.3f, vanish: 32, spread: 0);

        var index = 41;
        for (var sector = 0; sector < 10; sector++)
        {
            var from = (sector * 36f) - 180f;
            var height = RestHeight(shell, from + 18f, 24f);
            var piece = Sector(whole, from, 36f).Clip(p => p.Y - MathF.Max(0.06f, height));
            var split = MathF.Max(height + 0.08f, Between(index, 1, 0.24f, 0.4f));
            var slant = Radial(from + 108f);
            foreach (var part in new[]
            {
                piece.Clip(p => split + (Vector3.Dot(p, slant) * 0.8f) - p.Y),
                piece.Clip(p => p.Y - split - (Vector3.Dot(p, slant) * 0.8f)),
            }.Where(part => part.Triangles > 0))
            {
                Scatter(part, direction, melee, index++, speed: 3.4f, lift: 1.4f, spin: 15f, bounce: 0.3f, vanish: 30, spread: 14);
            }
        }

        Crumbs(direction, melee, 14, new Vector3(0f, 0.32f, 0.15f), Clay, 0.016f, 0.03f, ticks: 48);
        Dust(direction, 30, new Vector3(0f, 0.28f, 0.1f), ClayDust, 0.038f);
    }

    // Soft: it gives in, the rind falls open in petals, pulp and seeds splat flat.
    private void BuildPumpkin(Vector3 direction, bool melee)
    {
        var body = _broken!["body"].Components();
        var bowl = body[0];
        _still.Add(new Still(bowl));
        foreach (var inner in body.Where(b => b.Triangles == 40 || (b.Triangles == 32 && b.Centre.X < 0f)))
        {
            _still.Add(new Still(inner));
        }

        // The wedges fold up round the middle and fall open.
        var wedges = body.Where(b => b.Triangles == 44 || (b.Triangles == 32 && b.Centre.X > 0f)).ToList();
        for (var i = 0; i < wedges.Count; i++)
        {
            AddPetal(wedges[i], lift: 1.15f, delay: i, ticks: 18 + (i * 3));
        }

        var cap = body.Single(b => b.Triangles == 120);
        AddFlat(cap, new Vector3(0f, 0.3f, 0f), delay: 0, ticks: 26, arc: 0.22f, seed: 4);

        var stems = _broken["stem"].Components();
        var wholeStems = _intact!["stem"].Components();
        for (var i = 0; i < stems.Count; i++)
        {
            AddRigid(stems[i], wholeStems[i], delay: 0, ticks: 28, arc: 0.3f, turns: 1, seed: 6);
        }

        var whole = _intact["body"];
        var index = 70;
        for (var sector = 0; sector < 7; sector++)
        {
            var from = (sector * 360f / 7f) - 180f;
            var height = RestHeight(bowl, from + 25f, 30f);
            var part = Sector(whole, from, 360f / 7f).Clip(p => p.Y - MathF.Max(0.14f, height));
            if (part.Triangles > 0)
            {
                Scatter(part, direction, melee, index++, speed: 1.7f, lift: 0.9f, spin: 7f, bounce: 0f, vanish: 36, spread: 8);
            }
        }

        Lumps(direction, melee, 30, new Vector3(0f, 0.22f, 0.12f));
        Dust(direction, 18, new Vector3(0f, 0.24f, 0.18f), Pulp, 0.045f);
    }

    private static Shape Sector(Shape shape, float from, float width)
    {
        var a = Radial(from + 90f);
        var b = Radial(from + width + 90f);
        return shape.Clip(p => Vector3.Dot(p, a)).Clip(p => -Vector3.Dot(p, b));
    }

    // How high the piece that stays reaches at this angle (0: nothing stays there).
    private static float RestHeight(Shape rest, float degrees, float within)
    {
        var height = 0f;
        foreach (var corner in rest.Corners)
        {
            var p = corner.P;
            if (((p.X * p.X) + (p.Z * p.Z)) > 0.02f && AngleGap(AngleOf(p), degrees) < within)
            {
                height = MathF.Max(height, p.Y);
            }
        }

        return height;
    }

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
    private static float Lowest(Shape shape, Quaternion turn, Vector3 scale)
    {
        var lowest = 0f;
        foreach (var corner in shape.Corners)
        {
            lowest = MathF.Min(lowest, Vector3.Transform(corner.P * scale, turn).Y);
        }

        return lowest;
    }

    private sealed record Still(Shape Shape);

    // A piece of the broken model on its way from its place on the whole one.
    private sealed record Morph(
        Shape Shape, Vector3 To, Vector3 From, Quaternion Turn, int Delay, int Ticks, float Arc, Vector3 Axis, int Turns, bool Squash, Vector3 Bulge,
        bool Hidden = false, bool Glint = false)
    {
        // Ticks after the burst at which it lies exactly as the broken model has it.
        public int End => Delay + Ticks + 6;

        public Matrix4x4 Pose(int t)
        {
            if (t >= End)
            {
                return Matrix4x4.CreateTranslation(To);
            }

            var u = Math.Clamp((t - Delay + 1f) / Ticks, 0f, 1f);
            var quick = 1f - ((1f - u) * (1f - u));
            var turn = Quaternion.Slerp(Turn, Quaternion.Identity, quick);
            if (Turns != 0)
            {
                turn = Quaternion.CreateFromAxisAngle(Axis, MathF.Tau * Turns * u) * turn;
            }

            var at = Vector3.Lerp(From, To, quick) + (u < 1f ? Bulge * MathF.Sin(MathF.PI * quick) : Vector3.Zero);
            at.Y = float.Lerp(From.Y, To.Y, u * u) + (Arc * 4f * u * (1f - u));
            var scale = Vector3.One;
            var bounce = 0f;
            var after = t - Delay - Ticks + 1;
            if (after > 0)
            {
                var k = MathF.Sin(MathF.PI * MathF.Min(after, 6) / 6f);
                if (Squash)
                {
                    scale = new Vector3(1f + (0.08f * k), 1f - (0.2f * k), 1f + (0.08f * k));
                }
                else
                {
                    bounce = 0.035f * k;
                }
            }

            at.Y = MathF.Max(at.Y, -Lowest(Shape, turn, scale)) + bounce;
            return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
        }
    }

    // A cut piece: thrown, spinning, lands flat and shrinks away.
    private sealed record Fly(
        Shape Shape, Vector3 From, Vector3 Velocity, Vector3 Axis, float Spin, Vector3 Thin, float Bounce, int VanishAt, int Delay, bool Hidden,
        Vector3 Home)
    {
        private const int Shrink = 8;
        private const float Drag = 4f;

        // Seconds of full speed that a slowed piece has covered after `time`.
        private static float Covered(float time) => (1f - MathF.Exp(-Drag * time)) / Drag;

        public int Gone => Delay + VanishAt + Shrink;

        public Matrix4x4? Pose(int t)
        {
            // Before its turn comes a piece is still part of the prop (or drawn by the group it falls with).
            if (t < Delay)
            {
                return Hidden ? null : Matrix4x4.CreateTranslation(Home);
            }

            t -= Delay;
            var scale = 1f - Math.Clamp((t - VanishAt) / (float)Shrink, 0f, 1f);
            if (scale <= 0f)
            {
                return null;
            }

            var time = (t + 1) * Tick;

            // Half thickness: where the centre rests once the piece lies flat.
            var flat = Flattened(Quaternion.Identity);
            var rest = -Lowest(Shape, flat, Vector3.One);
            var drop = MathF.Max(0f, From.Y - rest);
            var land = (Velocity.Y + MathF.Sqrt((Velocity.Y * Velocity.Y) + (2f * Gravity * drop))) / Gravity;
            Vector3 at;
            Quaternion turn;
            if (time < land)
            {
                at = From + (new Vector3(Velocity.X, 0f, Velocity.Z) * Covered(time));
                at.Y = From.Y + (Velocity.Y * time) - (0.5f * Gravity * time * time);
                turn = Quaternion.CreateFromAxisAngle(Axis, Spin * time);
            }
            else
            {
                var after = time - land;
                var slide = (1f - MathF.Exp(-8f * after)) / 8f;
                var up = Bounce * MathF.Abs(Velocity.Y - (Gravity * land));
                at = From + (new Vector3(Velocity.X, 0f, Velocity.Z) * (Covered(land) + (slide * 0.6f * MathF.Exp(-Drag * land))));
                at.Y = rest + MathF.Max(0f, (up * after) - (0.5f * Gravity * after * after));
                var landing = Quaternion.CreateFromAxisAngle(Axis, Spin * land);
                turn = Quaternion.Slerp(landing, Flattened(landing), Math.Clamp(after / 0.1f, 0f, 1f));
            }

            var low = -Lowest(Shape, turn, new Vector3(scale));
            at.Y = scale < 1f ? low : MathF.Max(at.Y, low);
            return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
        }

        // The turn nearest to `from` that lays the thin side up or down.
        private Quaternion Flattened(Quaternion from)
        {
            var thin = Vector3.Transform(Thin, from);
            var target = thin.Y < 0f ? -Vector3.UnitY : Vector3.UnitY;
            var cross = Vector3.Cross(thin, target);
            if (cross.LengthSquared() < 1e-8f)
            {
                return from;
            }

            var angle = MathF.Acos(Math.Clamp(Vector3.Dot(thin, target), -1f, 1f));
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(cross), angle) * from;
        }
    }

    private enum BitKind
    {
        Sliver,
        Lump,
        Splat,
        Dust,
    }

    // A small flat-coloured thing without texture: splinter, crumb, pulp, speck of dust.
    private sealed record Bit(
        BitKind Kind, int Start, Vector3 From, Vector3 Velocity, Color Colour, float Length, float Width, float Life, int Index)
    {
        public int Triangles => Kind switch { BitKind.Dust => 2, BitKind.Splat => 8, _ => 4 };

        public void Draw(long age, Vector3 direction, Matrix4x4 world, Vector3 propPosition)
        {
            var t = age - Start;
            if (t < 0 || t >= Life)
            {
                return;
            }

            var time = (t + 1) * Tick;
            var shrink = Math.Clamp((Life - t) / (Life * 0.3f), 0f, 1f);
            if (Kind == BitKind.Dust)
            {
                var drift = (1f - MathF.Exp(-6f * time)) / 6f;
                var at = From + (Velocity * drift) - new Vector3(0f, 0.35f * time * time, 0f);
                var half = Length * shrink * float.Lerp(0.6f, 1.2f, MathF.Min(1f, t / 8f)) / 2f;
                at.Y = MathF.Max(at.Y, half);
                Square(Vector3.Transform(at, world), half);
                return;
            }

            // Thrown until it reaches the floor, then it stays where it came down.
            var rest = Kind == BitKind.Splat ? 0.004f : Width * 0.4f;
            var land = (Velocity.Y + MathF.Sqrt((Velocity.Y * Velocity.Y) + (2f * Gravity * MathF.Max(0f, From.Y - rest)))) / Gravity;
            var flying = time < land;
            var moment = flying ? time : land;
            var position = From + (Velocity * moment) - new Vector3(0f, 0.5f * Gravity * moment * moment, 0f);
            position.Y = flying ? MathF.Max(position.Y, rest) : rest;
            var spin = Quaternion.CreateFromAxisAngle(
                Vector3.Normalize(new Vector3(MathF.Sin(Index * 2.1f), MathF.Cos(Index * 1.3f), 0.6f)), moment * (9f + (Index % 5)));
            var turn = flying ? spin : Quaternion.CreateFromAxisAngle(Vector3.UnitY, Index * 2.4f);

            var scale = Kind switch
            {
                // A splat spreads out flat where it lands.
                BitKind.Splat when !flying => new Vector3(1.6f, 0.2f, 1.6f) * shrink,
                _ => new Vector3(shrink),
            };
            var (x, y, z) = Kind == BitKind.Sliver
                ? (Length / 2f, Width / 2f, Width * 0.35f)
                : (Length / 2f, Length * 0.4f, Length * 0.45f);
            var frame = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(position) * world;
            if (Kind == BitKind.Splat)
            {
                Blob(frame, x, y, z);
            }
            else
            {
                Tetra(frame, x, y, z);
            }
        }

        // Six corners, eight faces: a fat lump of pulp. It is wet and stays light.
        private void Blob(Matrix4x4 frame, float x, float y, float z)
        {
            Span<Vector3> p = [new(x, 0f, 0f), new(0f, 0f, z), new(-x * 0.8f, 0f, 0f), new(0f, 0f, -z * 0.7f), new(0f, y, 0f), new(0f, -y * 0.6f, 0f)];
            for (var i = 0; i < p.Length; i++)
            {
                p[i] = Vector3.Transform(p[i], frame);
            }

            Rlgl.CheckRenderBatchLimit(24);
            Rlgl.Begin(DrawMode.Triangles);
            for (var i = 0; i < 4; i++)
            {
                Face(p[i], p[(i + 1) % 4], p[4], 1f - (0.08f * i));
                Face(p[(i + 1) % 4], p[i], p[5], 0.72f);
            }

            Rlgl.End();
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, float shade)
        {
            Rlgl.Color4ub((byte)(Colour.R * shade), (byte)(Colour.G * shade), (byte)(Colour.B * shade), 255);
            Rlgl.Vertex3f(a.X, a.Y, a.Z);
            Rlgl.Vertex3f(b.X, b.Y, b.Z);
            Rlgl.Vertex3f(c.X, c.Y, c.Z);
        }

        // A dust speck: a flat square facing the camera's line (the player looks along the world's +z).
        private void Square(Vector3 centre, float half)
        {
            Rlgl.CheckRenderBatchLimit(6);
            Rlgl.Begin(DrawMode.Triangles);
            Rlgl.Color4ub(Colour.R, Colour.G, Colour.B, 255);
            var a = centre + new Vector3(-half, -half, 0f);
            var b = centre + new Vector3(half, -half, 0f);
            var c = centre + new Vector3(half, half, 0f);
            var d = centre + new Vector3(-half, half, 0f);
            foreach (var p in new[] { a, b, c, a, c, d })
            {
                Rlgl.Vertex3f(p.X, p.Y, p.Z);
            }

            Rlgl.End();
        }

        // Four corners, four faces, each in its own shade.
        private void Tetra(Matrix4x4 frame, float x, float y, float z)
        {
            Span<Vector3> p =
            [
                Vector3.Transform(new Vector3(-x, -y, z * 0.3f), frame),
                Vector3.Transform(new Vector3(x, -y * 0.6f, 0f), frame),
                Vector3.Transform(new Vector3(x * 0.2f, -y, -z), frame),
                Vector3.Transform(new Vector3(-x * 0.3f, y, 0f), frame),
            ];
            ReadOnlySpan<int> faces = [0, 1, 3, 1, 2, 3, 2, 0, 3, 0, 2, 1];
            var middle = (p[0] + p[1] + p[2] + p[3]) / 4f;
            Rlgl.CheckRenderBatchLimit(faces.Length);
            Rlgl.Begin(DrawMode.Triangles);
            for (var f = 0; f < faces.Length; f += 3)
            {
                var a = p[faces[f]];
                var b = p[faces[f + 1]];
                var c = p[faces[f + 2]];
                var normal = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(normal, ((a + b + c) / 3f) - middle) < 0f)
                {
                    normal = -normal;
                }

                var shade = SmoothShading.Brightness(normal, Facing);
                Rlgl.Color4ub((byte)(Colour.R * shade), (byte)(Colour.G * shade), (byte)(Colour.B * shade), 255);
                Rlgl.Vertex3f(a.X, a.Y, a.Z);
                Rlgl.Vertex3f(b.X, b.Y, b.Z);
                Rlgl.Vertex3f(c.X, c.Y, c.Z);
            }

            Rlgl.End();
        }
    }
}
