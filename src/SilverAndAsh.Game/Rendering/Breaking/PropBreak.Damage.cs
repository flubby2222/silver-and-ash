using System.Numerics;
using Raylib_cs;

namespace SilverAndAsh.Game.Rendering.Breaking;

// Blows a prop survives (issue #1443, motions of #1457 round 2): each leaves a harm on the table that stays, chosen by
// where it lands. The break starts from that battered picture and ends in the accepted rubble.
internal sealed partial class PropBreak
{
    // Ticks a harm takes to settle in, and ticks the whole table trembles after a blow.
    private const int HarmTicks = 8;
    private const int JoltTicks = 9;

    private const float TopHeight = 0.783f;
    private const float Hinge = 0.55f;

    private readonly List<Blow> _blows = [];
    private List<Shape>? _topParts;
    private List<Shape>? _frameParts;
    private List<Shape>? _clutterParts;

    private enum Harm
    {
        /// <summary>The two front boards snap in the middle and sag.</summary>
        Top,

        /// <summary>The front leg on the player's left buckles, the table lists to that side.</summary>
        Leg,

        /// <summary>The trestle on the player's right is knocked splay-legged, that end drops.</summary>
        Trestle,
    }

    private sealed record Blow(long Tick, Vector3 Direction, Harm Harm, List<Bit> Bits);

    // How far the table has given way, each harm from 0 to 1 (a little over while it drops in).
    private sealed record Worn(float Top, float Leg, float Trestle, float Jug);

    /// <summary>True once it has taken a blow it survived.</summary>
    public bool IsHarmed => _blows.Count > 0;

    /// <summary>
    /// A blow that does not break it, from <paramref name="tick"/> on: <paramref name="direction"/> and
    /// <paramref name="spot"/> in the model's space. On the table it leaves a harm where it lands; other props only shake.
    /// </summary>
    public void Harmed(long tick, Vector3 direction, Vector3 spot)
    {
        var harm = spot.X < -0.25f ? Harm.Leg : spot.X > 0.25f ? Harm.Trestle : Harm.Top;
        for (var i = 0; i < 2 && _blows.Any(b => b.Harm == harm); i++)
        {
            harm = (Harm)(((int)harm + 1) % 3);
        }

        var at = _prop != Table
            ? spot
            : harm switch
            {
                Harm.Leg => new Vector3(-0.66f, 0.36f, 0.3f),
                Harm.Trestle => new Vector3(0.62f, 0.32f, 0.3f),
                _ => new Vector3(0f, 0.8f, 0.33f),
            };
        _blows.Add(new Blow(tick, direction, harm, BlowBits(direction, at, 800 + (_blows.Count * 40))));
    }

    // The short answer to a blow that does not break it: a few splinters and a puff, at the place of the harm.
    private List<Bit> BlowBits(Vector3 direction, Vector3 origin, int first)
    {
        var bits = new List<Bit>();
        for (var i = first; i < first + 8; i++)
        {
            var velocity = (-direction * Between(i, 60, 0.1f, 0.8f))
                + new Vector3(Between(i, 61, -1.3f, 1.3f), Between(i, 62, 0.5f, 2.2f), Between(i, 63, -0.2f, 0.7f));
            var start = origin + new Vector3(Between(i, 64, -0.07f, 0.07f), Between(i, 65, -0.04f, 0.04f), 0f);
            bits.Add(new Bit(BitKind.Sliver, 0, start, velocity, i % 3 == 0 ? Wood[1] : Wood[2],
                Between(i, 66, 0.07f, 0.13f), Between(i, 67, 0.024f, 0.034f), Between(i, 68, 26f, 38f), i));
        }

        for (var i = first + 8; i < first + 14; i++)
        {
            var velocity = new Vector3(Between(i, 70, -0.7f, 0.7f), Between(i, 71, 0f, 0.7f), Between(i, 72, -0.2f, 0.5f));
            bits.Add(new Bit(BitKind.Dust, 0, origin + (velocity * 0.05f), velocity, Wood[i % Wood.Length],
                Between(i, 73, 0.024f, 0.04f), 0f, Between(i, 74, 14f, 26f), i));
        }

        return bits;
    }

    // How far each harm has gone at `ticks`: it drops in within a few ticks and overshoots once.
    private Worn StateAt(long ticks)
    {
        float Level(Harm harm, int late = 0)
        {
            var blow = _blows.FirstOrDefault(b => b.Harm == harm);
            if (blow is null)
            {
                return 0f;
            }

            var age = ticks - blow.Tick - late;
            if (age < 0)
            {
                return 0f;
            }

            var u = MathF.Min(1f, (age + 1f) / HarmTicks);
            var after = age - HarmTicks + 1;
            return (u * u) + (after > 0 && after < 8 ? 0.16f * MathF.Sin(MathF.PI * after / 8f) : 0f);
        }

        // The jug goes over a moment after the board has given way under it.
        return new Worn(Level(Harm.Top), Level(Harm.Leg), Level(Harm.Trestle), Level(Harm.Top, late: 3));
    }

    // Both harms fully settled: where the break starts from.
    private Worn WornOut => new(
        _blows.Any(b => b.Harm == Harm.Top) ? 1f : 0f, _blows.Any(b => b.Harm == Harm.Leg) ? 1f : 0f,
        _blows.Any(b => b.Harm == Harm.Trestle) ? 1f : 0f, _blows.Any(b => b.Harm == Harm.Top) ? 1f : 0f);

    /// <summary>Draws the prop that still stands after a blow. Call between BeginFigures and EndFigures.</summary>
    public void DrawDamaged(long ticks, Matrix4x4 world, LevelShader shader, Vector3 right)
    {
        _shader = shader;
        var last = _blows[^1];
        var age = ticks - last.Tick;
        var frame = world;
        if (age >= 0 && age < JoltTicks)
        {
            // The whole table trembles with the blow and comes to rest again.
            var swing = MathF.Sin((age + 1) * 1.6f) * (1f - (age / (float)JoltTicks));
            var direction = last.Direction;
            var axis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, direction));
            frame = Matrix4x4.CreateFromAxisAngle(axis, 0.035f * swing) * Matrix4x4.CreateTranslation(direction * 0.03f * swing) * world;
        }

        var flash = age is >= 0 and < 2;
        if (flash)
        {
            Flash(Wood[2], age == 0 ? 0.45f : 0.25f);
        }

        if (_prop == Table)
        {
            DrawWorn(StateAt(ticks), frame);
        }
        else
        {
            DrawWhole(frame, arrived: ticks >= _blows[0].Tick);
        }
        if (flash)
        {
            Flash(Wood[2], 0f);
        }

        DrawBlowBits(ticks, world, right);
    }

    /// <summary>The splinters and the puff of the blows it survived, over the floor of <paramref name="world"/>.</summary>
    public void DrawBlowBits(long ticks, Matrix4x4 world, Vector3 right)
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        foreach (var blow in _blows)
        {
            foreach (var bit in blow.Bits)
            {
                bit.Draw(ticks - blow.Tick, world, right);
            }
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    // The whole table with its harms: every part posed where the state puts it.
    private void DrawWorn(Worn worn, Matrix4x4 world)
    {
        _topParts ??= _intact["top"].Components();
        _frameParts ??= _intact["frame"].Components();
        _clutterParts ??= _intact["clutter"].Components();
        var list = List(worn);

        foreach (var board in _topParts)
        {
            var front = board.Centre.Z > 0f;
            if (!front || worn.Top <= 0f)
            {
                DrawShape(board, list * world);
                continue;
            }

            var cut = Cut(board.Centre.Z);
            var gap = 0.016f * MathF.Min(1f, worn.Top);
            foreach (var left in new[] { true, false })
            {
                var side = left ? -1f : 1f;
                var half = board.Clip(p => (side * (p.X - cut - ((p.Z - board.Centre.Z) * 0.5f))) - gap);
                var frame = Sag(left, worn) * list * world;
                DrawOpen(half, frame);
                Teeth(new Vector3(cut + (side * gap), TopHeight - 0.02f, board.Centre.Z), -side, frame);
            }
        }

        foreach (var part in _frameParts)
        {
            var centre = part.Centre;
            var size = Extent(part);
            if (centre.X > 0.45f)
            {
                DrawShape(part, Splay(worn) * world);
            }
            else if (size.X > 1.2f)
            {
                DrawShape(part, Slipped(worn) * world);
            }
            else if (centre.X < -0.45f && centre.Y > 0.6f)
            {
                DrawShape(part, list * world);
            }
            else if (centre.X < -0.45f && centre.Z > 0.1f && size.Y > 0.5f && worn.Leg > 0f)
            {
                // The buckled leg: cut at the knee, both halves turned about their own ends.
                var upper = part.Clip(p => p.Y - 0.36f);
                var lower = part.Clip(p => 0.36f - p.Y);
                var high = Kink(true, worn) * world;
                var low = Kink(false, worn) * world;
                DrawOpen(upper, high);
                DrawOpen(lower, low);
                Teeth(new Vector3(centre.X, 0.36f, centre.Z), 0f, high, upright: -1f);
                Teeth(new Vector3(centre.X, 0.36f, centre.Z), 0f, low, upright: 1f);
            }
            else
            {
                DrawShape(part, world);
            }
        }

        foreach (var thing in _clutterParts)
        {
            DrawShape(thing, ClutterPose(thing, worn) * world);
        }
    }

    // A cut part is open at the break: its inside shows as pale fresh wood.
    private void DrawOpen(Shape shape, Matrix4x4 frame)
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.SetCullFace(0);
        var (colour, amount) = _flash;
        Flash(Wood[2], 0.85f);
        DrawShape(shape, frame, darkest: 0.9f);
        Flash(colour, amount);

        Rlgl.DrawRenderBatchActive();
        Rlgl.SetCullFace(1);
        DrawShape(shape, frame);
    }

    // Four coarse pale splinters standing out of a break, along x (boards) or along y (a leg).
    private static void Teeth(Vector3 at, float towards, Matrix4x4 frame, float upright = 0f)
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        Rlgl.CheckRenderBatchLimit(12);
        Rlgl.Begin(DrawMode.Triangles);
        for (var i = 0; i < 4; i++)
        {
            var colour = Wood[i % 2 == 0 ? 2 : 1];
            Rlgl.Color4ub(colour.R, colour.G, colour.B, 255);
            var across = -0.07f + (0.047f * i);
            var reach = i % 2 == 0 ? 0.075f : 0.045f;
            Span<Vector3> corners = upright == 0f
                ? [at + new Vector3(0f, 0.018f, across - 0.024f), at + new Vector3(0f, -0.012f, across + 0.024f),
                    at + new Vector3(towards * reach, i % 2 == 0 ? 0.035f : 0.006f, across)]
                : [at + new Vector3(-0.045f, 0f, (across * 0.6f) + 0.01f), at + new Vector3(0.02f, 0f, (across * 0.6f) - 0.01f),
                    at + new Vector3(across - 0.02f, upright * reach, 0.045f)];
            foreach (var corner in corners)
            {
                var p = Vector3.Transform(corner, frame);
                Rlgl.Vertex3f(p.X, p.Y, p.Z);
            }
        }

        Rlgl.End();
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    // Where a front board snaps (not the same place on both, so the break is jagged).
    private static float Cut(float z) => z > 0.2f ? 0.05f : -0.07f;

    // The half of a snapped board drops at the break, turning on the trestle that still carries it.
    private static Matrix4x4 Sag(bool left, Worn worn)
    {
        var pivot = new Vector3(left ? -Hinge : Hinge, TopHeight, 0f);
        return Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateRotationZ((left ? -0.19f : 0.19f) * worn.Top)
            * Matrix4x4.CreateTranslation(pivot);
    }

    // The top goes down at the end whose support has failed, the other end carries it.
    private static Matrix4x4 List(Worn worn) =>
        About(new Vector3(Hinge, 0.73f, 0f), Matrix4x4.CreateRotationZ(0.09f * worn.Leg))
        * About(new Vector3(-Hinge, 0.73f, 0f), Matrix4x4.CreateRotationZ(-0.1f * worn.Trestle))
        * About(new Vector3(0f, 0.73f, -0.3f), Matrix4x4.CreateRotationX(0.035f * (worn.Leg + worn.Trestle)));

    private static Matrix4x4 About(Vector3 pivot, Matrix4x4 turn) =>
        Matrix4x4.CreateTranslation(-pivot) * turn * Matrix4x4.CreateTranslation(pivot);

    // The two halves of the buckled leg: the knee goes out to the player's left and a little forward.
    private static Matrix4x4 Kink(bool upper, Worn worn)
    {
        var top = new Vector3(-Hinge, 0.675f, 0.26f);
        var foot = new Vector3(-Hinge, 0.07f, 0.26f);
        if (!upper)
        {
            return About(foot, Matrix4x4.CreateRotationZ(0.52f * worn.Leg) * Matrix4x4.CreateRotationX(0.18f * worn.Leg));
        }

        var drop = Vector3.Transform(top, List(worn)) - top;
        return About(top, Matrix4x4.CreateRotationZ(-0.48f * worn.Leg) * Matrix4x4.CreateRotationX(-0.16f * worn.Leg))
            * Matrix4x4.CreateTranslation(drop);
    }

    // The long stretcher pulled out of the knocked trestle: still held on the left, its right end down on the floor.
    private static Matrix4x4 Slipped(Worn worn) =>
        About(new Vector3(-Hinge, 0.24f, 0f), Matrix4x4.CreateRotationZ(-0.17f * worn.Trestle));

    // The knocked trestle: legs splayed outwards from the head, which has come down with the top.
    private static Matrix4x4 Splay(Worn worn)
    {
        var head = new Vector3(Hinge, 0.7f, 0f);
        var drop = Vector3.Transform(head, List(worn)) - head;
        return About(head, Matrix4x4.CreateRotationZ(0.5f * worn.Trestle) * Matrix4x4.CreateRotationY(-0.22f * worn.Trestle))
            * Matrix4x4.CreateTranslation(drop with { X = 0f });
    }

    // What stands on the table: slides to the low side, the jug goes over, the rest sits on whatever carries it.
    private static Matrix4x4 ClutterPose(Shape part, Worn worn)
    {
        (string Name, Vector2 At)[] things =
        [
            ("jug", new Vector2(0.53f, -0.18f)), ("cup", new Vector2(0.60f, 0.19f)), ("plate", new Vector2(0.29f, -0.20f)),
            ("book", new Vector2(0.24f, 0.11f)), ("knife", new Vector2(0.02f, 0.30f)), ("paper", new Vector2(0.01f, -0.05f)),
            ("scrap", new Vector2(-0.11f, -0.11f)),
        ];
        var here = new Vector2(part.Centre.X, part.Centre.Z);
        var (name, at) = things.MinBy(t => Vector2.DistanceSquared(t.At, here));
        var (slide, spin) = name switch
        {
            "plate" => (new Vector3((-0.19f * worn.Leg) - (0.08f * worn.Top) + (0.1f * worn.Trestle), 0f, 0.16f * MathF.Max(worn.Leg, worn.Top)), 0f),
            "book" => (new Vector3((-0.12f * worn.Leg) - (0.06f * worn.Top), 0f, 0.05f * worn.Trestle), (0.5f * worn.Top) + (0.3f * worn.Leg)),
            "knife" => (new Vector3((-0.2f * worn.Leg) + (0.12f * worn.Trestle), 0f, 0.02f * worn.Top), 0.9f * MathF.Max(worn.Leg, worn.Trestle)),
            "cup" => (new Vector3((0.08f * worn.Trestle) - (0.14f * worn.Leg), 0f, 0.04f * worn.Top), 0f),
            "jug" => (new Vector3(-0.04f * worn.Leg, 0f, 0f), 0f),
            _ => (new Vector3((-0.2f * worn.Leg) - (0.02f * worn.Top), 0f, 0.06f * worn.Leg), 0.8f * worn.Leg),
        };

        var pose = About(new Vector3(at.X, 0.78f, at.Y), Matrix4x4.CreateRotationY(spin)) * Matrix4x4.CreateTranslation(slide);
        if (name == "jug" && worn.Jug > 0f)
        {
            // Over its front edge, then lying on its side on the board.
            var edge = new Vector3(at.X, 0.785f, at.Y + 0.085f);
            pose = About(edge, Matrix4x4.CreateRotationX(MathF.PI / 2f * MathF.Min(worn.Jug, 1.04f))) * pose;
        }
        else if (name == "cup" && worn.Trestle > 0f)
        {
            var edge = new Vector3(at.X - 0.06f, 0.79f, at.Y);
            pose = About(edge, Matrix4x4.CreateRotationZ(MathF.PI / 2f * MathF.Min(worn.Trestle, 1.03f))) * pose;
        }

        var moved = new Vector2(at.X + slide.X, at.Y + slide.Z);
        if (moved.Y > 0.02f && worn.Top > 0f)
        {
            pose *= Sag(moved.X < Cut(moved.Y), worn);
        }

        return pose * List(worn);
    }

    // Moves the start of the last added piece of rubble to where the harm left it.
    private void PoseLastStart(Matrix4x4 pose)
    {
        var morph = _morphs[^1];
        _morphs[^1] = morph with { From = Vector3.Transform(morph.From, pose), Turn = Turned(morph.Turn, pose) };
    }

    private static Quaternion Turned(Quaternion turn, Matrix4x4 pose)
    {
        pose.Translation = Vector3.Zero;
        return Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateFromQuaternion(turn) * pose);
    }
}
