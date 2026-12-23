using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE ONLY (issue #1457, round 2): the stack as three crates of its own. Each breaks on its own blow. The top crate
/// stands on the big one: when that one gives way, the top one tips off it, stays whole and comes to rest on the floor.
/// Where a crate falls is scripted here; in the game that is a rule of Core.
/// </summary>
internal sealed partial class BreakPropView
{
    private const string Big = "crate_1";
    private const string Side = "crate_2";
    private const string Top = "crate_3";

    // Ticks after the big crate parts until the top one touches the floor: the flight of a body dropping its 70 cm with
    // the kick below.
    private const int Landing = 31;
    private const float Kick = 1.2f;

    private string? _crate;
    private Vector3 _foot;

    private sealed class CrateStack
    {
        private readonly Vector3 _position;
        private readonly Dictionary<string, BreakPropView> _crates = [];
        private readonly List<Plank> _planks = [];

        public CrateStack(BreakConfig config, Vector3 position)
        {
            _position = position;
            foreach (var name in new[] { Big, Side, Top })
            {
                _crates[name] = new BreakPropView(config with { Prop = "kiste" }, position) { _crate = name };
            }
        }

        public void Strike(long tick, Vector3 direction, Vector3 eye, Vector3 along)
        {
            // The crate the aim runs into first; a blow that passes them all takes the nearest.
            var standing = _crates.Keys.Where(name => _crates[name]._hit is null && !Falling(name, tick)).ToList();
            if (standing.Count == 0)
            {
                return;
            }

            var aim = Vector3.Normalize(along);
            var target = standing.MinBy(name =>
            {
                var (min, max) = Bounds([Posed(name, tick)]);
                return Enters(eye, aim, min, max) ?? (100f + Vector3.Cross((min + max) / 2f - eye, aim).Length());
            })!;

            var crate = _crates[target];
            var whole = Posed(target, tick);
            var (low, high) = Bounds([whole]);
            crate.Load();
            crate._intact = new Dictionary<string, Shape> { [target] = whole };
            crate._foot = new Vector3((low.X + high.X) / 2f, low.Y, (low.Z + high.Z) / 2f);
            crate._hit = tick;
            crate._direction = direction;
            if (target == Top)
            {
                DropPlanks(crate, tick);
            }

            Console.WriteLine($"probe kiste: {target} struck at tick {tick}, its foot at {crate._foot.X:0.00} {low.Y:0.00} {crate._foot.Z:0.00}");
        }

        public void Draw(long ticks, Matrix4x4 world, LevelShader shader)
        {
            foreach (var (name, crate) in _crates)
            {
                crate.Load();
                crate._world = world;
                crate._shader = shader;
                if (crate._hit is { } hit && ticks >= hit)
                {
                    crate.DrawBreak(ticks - hit, world, world, shader);
                }
                else
                {
                    crate.DrawShape(Posed(name, ticks), world);
                }
            }

            var brush = _crates[Top];
            foreach (var plank in _planks)
            {
                if (plank.Pose(ticks, _crates[Big]._hit) is { } pose)
                {
                    brush.DrawShape(plank.Shape, pose * world);
                }
            }
        }

        // The two boards the accepted rubble keeps of the top crate.
        private void DropPlanks(BreakPropView top, long tick)
        {
            var bigGone = _crates[Big]._hit is not null;
            var from = top._intact![Top].Centre;
            var i = 0;
            foreach (var plank in top._broken![Top].Components())
            {
                var centre = plank.Centre;
                var thin = plank.Axes().Thin;
                thin = thin.Y < 0f ? -thin : thin;
                var cross = Vector3.Cross(thin, Vector3.UnitY);
                var flat = cross.LengthSquared() < 1e-8f
                    ? Quaternion.Identity
                    : Quaternion.CreateFromAxisAngle(Vector3.Normalize(cross), MathF.Acos(Math.Clamp(thin.Y, -1f, 1f)));
                var relative = plank.Relative(centre);
                var half = -Lowest(relative, flat, Vector3.One);

                // On the lid of the big crate if that still stands, else on the floor beside the fallen one.
                var rest = bigGone
                    ? top._foot with { Y = half } + new Vector3(i == 0 ? 0.3f : -0.28f, 0f, i == 0 ? 0.24f : 0.12f)
                    : centre with { Y = 0.702f + half };
                _planks.Add(new Plank(relative, centre, from, rest, flat, tick + 4, bigGone));
                i++;
            }
        }

        private bool Falling(string name, long tick) =>
            name == Top && _crates[Big]._hit is { } big && tick >= big && tick < big + 4 + Landing + 12;

        // The whole crate where it is at `ticks`. Only the top one ever moves.
        private Shape Posed(string name, long ticks)
        {
            var crate = _crates[name];
            crate.Load();
            var whole = crate._intact![name];
            if (name != Top || crate._hit is not null || _crates[Big]._hit is not { } big || ticks < big + 4)
            {
                return whole;
            }

            return whole.Transformed(Fall(whole, (int)(ticks - big - 4)));
        }

        // Kicked off the bursting lid to the player's left: it flies as a thrown body, tips a quarter turn about an axis
        // of its own, comes down flat, bounces once and rocks before it lies still. The numbers were searched so that
        // the box passes clear of what stays standing of the big crate and of its neighbour.
        private static Matrix4x4 Fall(Shape whole, int t)
        {
            var centre = whole.Centre;

            // The way it flies, and the side of its own it tips over (the box stands turned by 71 degrees).
            var away = Vector3.Normalize(new Vector3(-0.966f, 0f, 0.259f));
            var axis = Vector3.Cross(Vector3.UnitY, Vector3.Normalize(new Vector3(-0.946f, 0f, 0.326f)));
            const float Distance = 0.8f;

            var u = Math.Clamp((t + 1f) / Landing, 0f, 1f);
            var seconds = u * Landing / 60f;
            var slide = Distance * u;
            var angle = 90f * MathF.Pow(u, 1.3f);
            var height = centre.Y + (Kick * seconds) - (4.905f * seconds * seconds);

            var after = t - Landing + 1;
            var hop = 0f;
            if (after > 0)
            {
                // It comes down, rocks over the edge it landed on and settles.
                angle = 90f + (after < 9 ? 9f * MathF.Sin(MathF.PI * after / 9f) : after < 16 ? -4f * MathF.Sin(MathF.PI * (after - 9) / 7f) : 0f);
                hop = after < 9 ? 0.05f * MathF.Sin(MathF.PI * after / 9f) : 0f;
                slide = Distance + (0.03f * MathF.Min(1f, after / 9f));
            }

            var turn = Matrix4x4.CreateFromAxisAngle(axis, angle * MathF.PI / 180f);
            var lowest = float.MaxValue;
            foreach (var corner in whole.Corners)
            {
                lowest = MathF.Min(lowest, Vector3.Transform(corner.P - centre, turn).Y);
            }

            var at = centre + (away * slide);
            at.Y = after >= 0 ? -lowest + hop : MathF.Max(height, -lowest);

            return Matrix4x4.CreateTranslation(-centre) * turn * Matrix4x4.CreateTranslation(at);
        }

        // Where the aim enters the box, if it does.
        private static float? Enters(Vector3 from, Vector3 aim, Vector3 min, Vector3 max)
        {
            var near = 0f;
            var far = float.MaxValue;
            float[] o = [from.X, from.Y, from.Z], d = [aim.X, aim.Y, aim.Z], lo = [min.X, min.Y, min.Z], hi = [max.X, max.Y, max.Z];
            for (var i = 0; i < 3; i++)
            {
                var inverse = 1f / (MathF.Abs(d[i]) < 1e-6f ? 1e-6f : d[i]);
                var a = (lo[i] - o[i]) * inverse;
                var b = (hi[i] - o[i]) * inverse;
                near = MathF.Max(near, MathF.Min(a, b));
                far = MathF.Min(far, MathF.Max(a, b));
            }

            return near <= far ? near : null;
        }
    }

    // A board left over from the top crate: flung out of the crate, and it falls again if what it lies on gives way.
    private sealed record Plank(Shape Shape, Vector3 Accepted, Vector3 From, Vector3 Rest, Quaternion Flat, long Start, bool OnFloor)
    {
        private const int Flight = 16;
        private const int Drop = 12;

        public Matrix4x4? Pose(long ticks, long? bigHit)
        {
            var t = ticks - Start;
            if (t < 0)
            {
                return null;
            }

            var u = Math.Clamp((t + 1f) / Flight, 0f, 1f);
            var at = Vector3.Lerp(From, Rest, 1f - ((1f - u) * (1f - u)));
            at.Y = float.Lerp(From.Y, Rest.Y, u * u) + (0.3f * 4f * u * (1f - u));
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (1f - u) * 4f) * Flat;
            if (!OnFloor && bigHit is { } big && ticks >= big + 4)
            {
                // Down with the lid, into the place the accepted rubble has it.
                var v = Math.Clamp((ticks - big - 4 + 1f) / Drop, 0f, 1f);
                at = Vector3.Lerp(Rest, Accepted, v * v);
                turn = v >= 1f ? Quaternion.Identity : Quaternion.Slerp(Flat, Quaternion.Identity, v * v);
            }

            return Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
        }
    }

    private void Load()
    {
        _intact ??= ProbeModels.Load("props-paket1-1399/modell/kistenstapel.glb");
        _broken ??= ProbeModels.Load(BrokenPath("kistenstapel"));
    }

    private void BuildCrate(Vector3 direction, bool melee)
    {
        switch (_crate)
        {
            case Big:
                BuildBigCrate(direction, melee);
                break;
            case Side:
                BuildSideCrate(direction, melee);
                break;
            default:
                BuildTopCrate(direction, melee);
                break;
        }
    }

    // The top crate bursts into its boards, wherever it stands. On the floor some of them stay lying as its rubble
    // (the accepted broken model keeps only two boards of this crate, placed for a stack that fell as one).
    private void BuildTopCrate(Vector3 direction, bool melee)
    {
        var whole = _intact![Top];
        var centre = whole.Centre;
        var onFloor = _foot.Y < 0.1f;
        var index = 620;
        var stays = 0;
        foreach (var piece in whole.Components())
        {
            var size = Extent(piece);
            var longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
            if (longest < 0.2f || index % 3 == 2)
            {
                index++;
                continue;
            }

            var radial = Vector3.Normalize((piece.Centre - centre) with { Y = 0f } + new Vector3(0.001f, 0f, 0f));
            var keep = onFloor && stays < 6 && index % 3 == 0;
            var velocity = (radial * Between(index, 1, 0.5f, keep ? 1.1f : 2.0f)) + (direction * Between(index, 2, 0.4f, keep ? 0.9f : 1.6f))
                + new Vector3(0f, Between(index, 3, 0.4f, 1.9f), 0f);
            AddFly(piece, velocity, spin: 8f, bounce: 0.2f, vanish: keep ? 100000 : 22, seed: index++, pop: radial * 0.05f);
            stays += keep ? 1 : 0;
        }

        Splinters(direction, melee, count: 16, centre + new Vector3(0f, 0f, 0.2f), first: 660);
        Dust(direction, 10, centre + new Vector3(0f, -0.12f, 0.2f), Wood, 0.04f, first: 690);
        Away(direction, melee, centre, first: 710);
    }
}
