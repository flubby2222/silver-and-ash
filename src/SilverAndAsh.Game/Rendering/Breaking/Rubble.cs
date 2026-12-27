using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering.Breaking;

// What a prop going to pieces is made of (issue #1443, the accepted motions of #1449 and #1457). Everything is a function
// of the ticks since the burst, so the same ticks look the same.

internal static class Motion
{
    public const float Gravity = 9.81f;
    public const float Tick = 1f / 60f;
}

internal sealed record Still(Shape Shape);

// A piece of the broken model on its way from its place on the whole one.
internal sealed record Morph(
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

        at.Y = MathF.Max(at.Y, -PropBreak.Lowest(Shape, turn, scale)) + bounce;
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
    }
}

// A cut piece: thrown, spinning, lands flat and shrinks away.
internal sealed record Fly(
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

        var time = (t + 1) * Motion.Tick;

        // Half thickness: where the centre rests once the piece lies flat.
        var flat = Flattened(Quaternion.Identity);
        var rest = -PropBreak.Lowest(Shape, flat, Vector3.One);
        var drop = MathF.Max(0f, From.Y - rest);
        var land = (Velocity.Y + MathF.Sqrt((Velocity.Y * Velocity.Y) + (2f * Motion.Gravity * drop))) / Motion.Gravity;
        Vector3 at;
        Quaternion turn;
        if (time < land)
        {
            at = From + (new Vector3(Velocity.X, 0f, Velocity.Z) * Covered(time));
            at.Y = From.Y + (Velocity.Y * time) - (0.5f * Motion.Gravity * time * time);
            turn = Quaternion.CreateFromAxisAngle(Axis, Spin * time);
        }
        else
        {
            var after = time - land;
            var slide = (1f - MathF.Exp(-8f * after)) / 8f;
            var up = Bounce * MathF.Abs(Velocity.Y - (Motion.Gravity * land));
            at = From + (new Vector3(Velocity.X, 0f, Velocity.Z) * (Covered(land) + (slide * 0.6f * MathF.Exp(-Drag * land))));
            at.Y = rest + MathF.Max(0f, (up * after) - (0.5f * Motion.Gravity * after * after));
            var landing = Quaternion.CreateFromAxisAngle(Axis, Spin * land);
            turn = Quaternion.Slerp(landing, Flattened(landing), Math.Clamp(after / 0.1f, 0f, 1f));
        }

        var low = -PropBreak.Lowest(Shape, turn, new Vector3(scale));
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

internal enum BitKind
{
    Sliver,
    Lump,
    Splat,
    Dust,
}

// A small flat-coloured thing without texture: splinter, crumb, pulp, speck of dust.
internal sealed record Bit(
    BitKind Kind, int Start, Vector3 From, Vector3 Velocity, Color Colour, float Length, float Width, float Life, int Index)
{
    public int Triangles => Kind switch { BitKind.Dust => 2, BitKind.Splat => 8, _ => 4 };

    public void Draw(long age, Matrix4x4 world, Vector3 right)
    {
        var t = age - Start;
        if (t < 0 || t >= Life)
        {
            return;
        }

        var time = (t + 1) * Motion.Tick;
        var shrink = Math.Clamp((Life - t) / (Life * 0.3f), 0f, 1f);
        if (Kind == BitKind.Dust)
        {
            var drift = (1f - MathF.Exp(-6f * time)) / 6f;
            var at = From + (Velocity * drift) - new Vector3(0f, 0.35f * time * time, 0f);
            var half = Length * shrink * float.Lerp(0.6f, 1.2f, MathF.Min(1f, t / 8f)) / 2f;
            at.Y = MathF.Max(at.Y, half);
            Square(Vector3.Transform(at, world), half, right);
            return;
        }

        // Thrown until it reaches the floor, then it stays where it came down.
        var rest = Kind == BitKind.Splat ? 0.004f : Width * 0.4f;
        var land = (Velocity.Y + MathF.Sqrt((Velocity.Y * Velocity.Y) + (2f * Motion.Gravity * MathF.Max(0f, From.Y - rest)))) / Motion.Gravity;
        var flying = time < land;
        var moment = flying ? time : land;
        var position = From + (Velocity * moment) - new Vector3(0f, 0.5f * Motion.Gravity * moment * moment, 0f);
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

    // A dust speck: a flat square turned to the camera, whose right is `right`.
    private void Square(Vector3 centre, float half, Vector3 right)
    {
        Rlgl.CheckRenderBatchLimit(6);
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(Colour.R, Colour.G, Colour.B, 255);
        var (across, up) = (right * half, Vector3.UnitY * half);
        var (a, b, c, d) = (centre - across - up, centre + across - up, centre + across + up, centre - across + up);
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

            var shade = SmoothShading.Brightness(normal, PropBreak.Facing);
            Rlgl.Color4ub((byte)(Colour.R * shade), (byte)(Colour.G * shade), (byte)(Colour.B * shade), 255);
            Rlgl.Vertex3f(a.X, a.Y, a.Z);
            Rlgl.Vertex3f(b.X, b.Y, b.Z);
            Rlgl.Vertex3f(c.X, c.Y, c.Z);
        }

        Rlgl.End();
    }
}

internal sealed record Mover(
    List<Shape> Shapes, Quaternion FromTurn, Vector3 From, Quaternion ToTurn, Vector3 To, Vector3 Pivot, int Delay, int Ticks, int Until,
    bool Hidden)
{
    private const int Settle = 6;

    public int End => Delay + Ticks + Settle;

    // Rocking with the blow before the fall: it starts at Tilt (where the struck pose ended), swings out by Reel
    // towards Toward and comes back, while the group hops.
    public Vector3 Toward { get; init; }

    public float Tilt { get; init; }

    public float Reel { get; init; }

    public float Hop { get; init; }

    public float Bounce { get; init; } = 0.03f;

    // Pieces of the broken model, started where their twin on the whole one stood.
    public static Mover ToRest(List<Shape> shapes, Quaternion turn, Vector3 now, Vector3 was, int delay, int ticks)
    {
        var (min, max) = PropBreak.Bounds(shapes);
        var pivot = (min + max) / 2f;
        var from = Vector3.Transform(pivot - now, turn) + was;
        return new Mover(shapes, turn, from, Quaternion.Identity, pivot, pivot, delay, ticks, int.MaxValue, Hidden: false);
    }

    public Matrix4x4 Pose(int t)
    {
        if (t >= End && ToTurn == Quaternion.Identity && To == Pivot)
        {
            return Matrix4x4.Identity;
        }

        var u = Math.Clamp((t - Delay + 1f) / Ticks, 0f, 1f);
        var fall = u * u;
        var turn = Quaternion.Slerp(FromTurn, ToTurn, fall);
        var at = Vector3.Lerp(From, To, fall);
        var after = t - Delay - Ticks + 1;
        var bounce = after > 0 ? Bounce * MathF.Sin(MathF.PI * MathF.Min(after, Settle) / Settle) : 0f;

        var lowest = float.MaxValue;
        foreach (var shape in Shapes)
        {
            foreach (var corner in shape.Corners)
            {
                lowest = MathF.Min(lowest, Vector3.Transform(corner.P - Pivot, turn).Y);
            }
        }

        var reel = Math.Clamp((t + 1f) / (Delay + Ticks), 0f, 1f);
        var swing = MathF.Sin(MathF.PI * reel);
        at.Y = MathF.Max(at.Y, -lowest) + bounce + (Hop * swing);
        var pose = Matrix4x4.CreateTranslation(-Pivot) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
        var angle = (Tilt * (1f - reel)) + (Reel * swing);
        if (angle < 1e-4f)
        {
            return pose;
        }

        var foot = new Vector3(at.X, 0f, at.Z);
        return pose * Matrix4x4.CreateTranslation(-foot)
            * Matrix4x4.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, Toward), angle) * Matrix4x4.CreateTranslation(foot);
    }
}

// A piece that is crushed: every corner travels from where it was on the whole model to where the broken one has it.
internal sealed record Blend(Shape From, Shape To, int Delay, int Ticks)
{
    private const int Settle = 6;

    public int End => Delay + Ticks + Settle;

    public Shape At(int t)
    {
        if (t >= End)
        {
            return To;
        }

        var u = Math.Clamp((t - Delay + 1f) / Ticks, 0f, 1f);
        var after = t - Delay - Ticks + 1;
        var k = (u * u) + (after > 0 ? 0.08f * MathF.Sin(MathF.PI * MathF.Min(after, Settle) / Settle) : 0f);
        var corners = new List<Corner>(To.Corners.Count);
        for (var i = 0; i < To.Corners.Count; i++)
        {
            var p = Vector3.Lerp(From.Corners[i].P, To.Corners[i].P, k);
            corners.Add(To.Corners[i] with { P = p with { Y = MathF.Max(0f, p.Y) }, N = Vector3.Lerp(From.Corners[i].N, To.Corners[i].N, u) });
        }

        return To with { Corners = corners };
    }
}
