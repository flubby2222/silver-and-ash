using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The falls of <see cref="GhoulDeathFall"/>, worked out beforehand for a set of poses at death (keys) and read from a file: for each
/// style and body the same keys, for each key a sample every tick with the place of the trunk and the turn of each part
/// (72 bytes). What the pose at death has different from the key that is closest fades out at the start (<see cref="GhoulDeathPlay"/>).
/// </summary>
public sealed class GhoulDeathTable
{
    /// <summary>A sample every so many ticks.</summary>
    public const int Stride = 1;

    /// <summary>Samples of one fall: from the pose at death to where nothing moves any more.</summary>
    public const int Samples = 65;

    private const int Parts = 11;
    private const float PlaceStep = 0.0001f;
    private const float TurnStep = 0.70710678f / short.MaxValue;

    private readonly Dictionary<(GhoulDeathStyle Style, bool Strong), Sample[][]> _falls = [];

    /// <summary>Part 1 to 10 hang on these; all are joined to the trunk, also the thighs.</summary>
    internal static readonly int[] Parents = [-1, 0, 1, 0, 3, 0, 5, 0, 7, 0, 9];

    /// <summary>One pose: where the trunk is, and the turn of each part relative to the one it hangs on.</summary>
    internal sealed record Sample(Vector3 Place, Quaternion[] Turns)
    {
        public Quaternion World(int part) => Parents[part] < 0 ? Turns[part] : World(Parents[part]) * Turns[part];
    }

    /// <summary>Reads what <see cref="Write"/> has written.</summary>
    public static GhoulDeathTable Read(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        var table = new GhoulDeathTable();
        for (var sets = (int)reader.ReadByte(); sets > 0; sets--)
        {
            var (style, strong, keys) = ((GhoulDeathStyle)reader.ReadByte(), reader.ReadByte() == 1, (int)reader.ReadByte());
            table._falls[(style, strong)] = [.. Enumerable.Range(0, keys).Select(_ => Enumerable.Range(0, Samples).Select(_ => ReadSample(reader)).ToArray())];
        }

        return table;
    }

    /// <summary>Adds the falls of one style and body; each fall gives the frames of all parts in a tick.</summary>
    public void Add(GhoulDeathStyle style, bool strong, IEnumerable<Func<int, Matrix4x4[]>> falls) =>
        _falls[(style, strong)] = [.. falls.Select(fall => Enumerable.Range(0, Samples).Select(i => SampleOf(fall(i * Stride))).ToArray())];

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)_falls.Count);
        foreach (var ((style, strong), falls) in _falls.OrderBy(f => f.Key))
        {
            writer.Write((byte)style);
            writer.Write((byte)(strong ? 1 : 0));
            writer.Write((byte)falls.Length);
            foreach (var sample in falls.SelectMany(f => f))
            {
                WriteSample(writer, sample);
            }
        }
    }

    internal Sample[][] Falls(GhoulDeathStyle style, bool strong) => _falls[(style, strong)];

    internal static Sample SampleOf(ReadOnlySpan<Matrix4x4> frames)
    {
        var world = new Quaternion[Parts];
        var turns = new Quaternion[Parts];
        for (var i = 0; i < Parts; i++)
        {
            world[i] = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(frames[i]));
            turns[i] = i == 0 ? world[0] : Quaternion.Normalize(Quaternion.Conjugate(world[Parents[i]]) * world[i]);
        }

        return new(frames[0].Translation, turns);
    }

    private static Sample ReadSample(BinaryReader reader)
    {
        var place = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * PlaceStep;
        var turns = new Quaternion[Parts];
        for (var i = 0; i < Parts; i++)
        {
            turns[i] = Unpack(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
        }

        return new(place, turns);
    }

    private static void WriteSample(BinaryWriter writer, Sample sample)
    {
        foreach (var value in new[] { sample.Place.X, sample.Place.Y, sample.Place.Z })
        {
            writer.Write((short)MathF.Round(value / PlaceStep));
        }

        foreach (var turn in sample.Turns)
        {
            var (a, b, c) = Pack(turn);
            writer.Write(a);
            writer.Write(b);
            writer.Write(c);
        }
    }

    // The largest of the four numbers of a turn follows from the other three; which one it is, is told by the lowest bit of two of them.
    private static (short A, short B, short C) Pack(Quaternion q)
    {
        float[] v = [q.X, q.Y, q.Z, q.W];
        var most = Enumerable.Range(0, 4).MaxBy(i => MathF.Abs(v[i]));
        var sign = v[most] < 0f ? -1f : 1f;
        var rest = Enumerable.Range(0, 4).Where(i => i != most).Select(i => (int)MathF.Round(Math.Clamp(sign * v[i] / TurnStep, -32766f, 32766f))).ToArray();
        return ((short)((rest[0] & ~1) | (most & 1)), (short)((rest[1] & ~1) | (most >> 1)), (short)rest[2]);
    }

    private static Quaternion Unpack(short a, short b, short c)
    {
        var most = (a & 1) | ((b & 1) << 1);
        var rest = new Vector3(a & ~1, b & ~1, c) * TurnStep;
        var large = MathF.Sqrt(MathF.Max(0f, 1f - rest.LengthSquared()));
        return Quaternion.Normalize(most switch
        {
            0 => new(large, rest.X, rest.Y, rest.Z),
            1 => new(rest.X, large, rest.Y, rest.Z),
            2 => new(rest.X, rest.Y, large, rest.Z),
            _ => new(rest.X, rest.Y, rest.Z, large),
        });
    }
}

/// <summary>
/// Plays one fall from a <see cref="GhoulDeathTable"/>: the key closest to the pose at death, moved so that the hands and feet that
/// carry stand where they stood. The rest of the difference fades out over the first ticks; a hand or foot on the floor keeps its
/// own spot until it lets go, and elbow and knee make up for it. No randomness, no static state.
/// </summary>
public sealed class GhoulDeathPlay
{
    // Over so many ticks the pose at death turns into the one of the key.
    private const float FadeTicks = 12f;

    // Corners of a forearm or shin farther from the elbow or knee than this (squared) belong to the hand or foot.
    private const float Far = 0.06f;

    private readonly GhoulDeathTable.Sample[] _fall;
    private readonly Matrix4x4[][] _poses;
    private readonly Vector3[] _pivots;
    private readonly Vector3 _shift;
    private readonly Vector3[] _placeOff = new Vector3[11];
    private readonly Quaternion[] _turnOff = new Quaternion[11];
    private readonly Limb[] _limbs = new Limb[4];

    /// <param name="table">The falls.</param>
    /// <param name="style">Which death.</param>
    /// <param name="strong">Whether this is the body of the stronger ghoul.</param>
    /// <param name="start">The frames of the parts as last shown, in the figure's space (before size, facing and place).</param>
    public GhoulDeathPlay(GhoulDeathTable table, GhoulDeathStyle style, bool strong, ReadOnlySpan<Matrix4x4> start)
    {
        ArgumentNullException.ThrowIfNull(table);
        _pivots = strong ? GhoulDeathBody.StrongPivots : GhoulDeathBody.OrdinaryPivots;
        var points = strong ? GhoulDeathBody.StrongPoints : GhoulDeathBody.OrdinaryPoints;
        var falls = table.Falls(style, strong);
        var from = start.ToArray();
        var (key, least) = (0, float.MaxValue);
        for (var i = 0; i < falls.Length; i++)
        {
            var (shift, off) = Difference(from, Pose(falls[i][0]), points);
            if (off < least)
            {
                (key, least, _shift) = (i, off, shift);
            }
        }

        _fall = falls[key];
        _poses = [.. _fall.Select(Pose)];
        var now = GhoulDeathTable.SampleOf(start);
        for (var i = 0; i < _turnOff.Length; i++)
        {
            _turnOff[i] = Quaternion.Normalize(Quaternion.Conjugate(_fall[0].Turns[i]) * now.Turns[i]);
            _turnOff[i] = _turnOff[i].W < 0f ? -_turnOff[i] : _turnOff[i];
            var parent = GhoulDeathTable.Parents[i];
            _placeOff[i] = i == 0
                ? now.Place - _fall[0].Place - _shift
                : Vector3.Transform(start[i].Translation - start[parent].Translation, Quaternion.Conjugate(now.World(parent))) - (_pivots[i] - _pivots[parent]);
        }

        for (var i = 0; i < _limbs.Length; i++)
        {
            _limbs[i] = NewLimb(4 + (2 * i), points[4 + (2 * i)], from);
        }
    }

    /// <summary>How many ticks the fall has run.</summary>
    public int Ticks { get; private set; }

    /// <summary>One tick further.</summary>
    public void Step() => Ticks = Math.Min(GhoulDeathFall.RestTicks, Ticks + 1);

    /// <summary>The frames of all parts in the figure's space, in the order of <see cref="GhoulPose.Parts"/>.</summary>
    public void Frames(Span<Matrix4x4> frames)
    {
        var at = MathF.Min((float)Ticks / GhoulDeathTable.Stride, GhoulDeathTable.Samples - 1);
        var index = Math.Min((int)at, GhoulDeathTable.Samples - 2);
        var u = at - index;
        var left = 1f - Smooth(Ticks / FadeTicks);
        Span<Quaternion> turns = stackalloc Quaternion[11];
        for (var i = 0; i < turns.Length; i++)
        {
            turns[i] = Quaternion.Normalize(Turn(i, index, u) * Quaternion.Slerp(Quaternion.Identity, _turnOff[i], left));
        }

        Hang(turns, Place(index, u) + _shift + (_placeOff[0] * left), left, frames);
        for (var i = 0; i < _limbs.Length; i++)
        {
            Stand(_limbs[i], 4 + (2 * i), index, u, left, frames);
        }
    }

    // Between two samples the way is curved: it starts from standstill and has no corners.
    private Vector3 Place(int index, float u)
    {
        var (a, b, c, d) = Weights(u);
        return (_fall[Before(index)].Place * a) + (_fall[index].Place * b) + (_fall[index + 1].Place * c) + (_fall[After(index)].Place * d);
    }

    private Quaternion Turn(int part, int index, float u)
    {
        var (a, b, c, d) = Weights(u);
        var middle = _fall[index].Turns[part];
        return Quaternion.Normalize((Near(_fall[Before(index)].Turns[part]) * a) + (middle * b) + (Near(_fall[index + 1].Turns[part]) * c) + (Near(_fall[After(index)].Turns[part]) * d));

        Quaternion Near(Quaternion q) => Quaternion.Dot(q, middle) < 0f ? -q : q;
    }

    private static int Before(int index) => index == 0 ? 1 : index - 1;

    private static int After(int index) => Math.Min(GhoulDeathTable.Samples - 1, index + 2);

    // Catmull-Rom.
    private static (float A, float B, float C, float D) Weights(float u)
    {
        var (u2, u3) = (u * u, u * u * u);
        return ((-u + (2f * u2) - u3) / 2f, (2f - (5f * u2) + (3f * u3)) / 2f, (u + (4f * u2) - (3f * u3)) / 2f, (u3 - u2) / 2f);
    }

    // Hangs the parts on each other; what the joints had at death that they do not have in the model closes.
    private void Hang(ReadOnlySpan<Quaternion> turns, Vector3 trunk, float left, Span<Matrix4x4> frames)
    {
        Span<Quaternion> world = stackalloc Quaternion[11];
        for (var i = 0; i < world.Length; i++)
        {
            var parent = GhoulDeathTable.Parents[i];
            world[i] = Quaternion.Normalize(parent < 0 ? turns[i] : world[parent] * turns[i]);
            frames[i] = Matrix4x4.CreateFromQuaternion(world[i]);
            frames[i].Translation = parent < 0 ? trunk : frames[parent].Translation + Vector3.Transform(_pivots[i] - _pivots[parent] + (_placeOff[i] * left), world[parent]);
        }
    }

    // Brings the hand or foot to where it is in the table, or to its own spot as long as it stands there: elbow or knee bends until
    // it is as far away as it has to be, then the whole limb turns around shoulder or hip. Nothing of it goes into the floor. In the
    // air it swings freely.
    private void Stand(Limb limb, int lower, int index, float u, float left, Span<Matrix4x4> frames)
    {
        var (end, goal) = Sole(limb.Points, _poses[index][lower], _poses[index + 1][lower], u);
        var way = Math.Clamp((Ticks - limb.Leaves) / MathF.Max(1f, limb.Lands - limb.Leaves), 0f, 1f);
        goal += _shift + (new Vector3(limb.Off.X, 0f, limb.Off.Z) * (1f - Smooth(1.5f * way))) + new Vector3(0f, limb.Off.Y * left, 0f);
        goal = Vector3.Lerp(goal, Vector3.Transform(end, frames[lower]), Smooth(2f * MathF.Min(limb.Leaves > 0f ? way : 1f, 1f - way)));
        var floor = MathF.Min(0f, limb.Low) * left;
        var (hinge, turn) = (Quaternion.CreateFromRotationMatrix(frames[lower]), Quaternion.CreateFromRotationMatrix(frames[lower - 1]));
        var (anchor, elbow) = (frames[lower - 1].Translation, frames[lower].Translation);
        for (var round = 0; round < 6; round++)
        {
            hinge = Bent(hinge, elbow - anchor, end, (goal - anchor).Length());
            var swing = Between(Vector3.Normalize(elbow + Vector3.Transform(end, hinge) - anchor), Vector3.Normalize(goal - anchor));
            (turn, hinge) = (Quaternion.Normalize(swing * turn), Quaternion.Normalize(swing * hinge));
            elbow = anchor + Vector3.Transform(elbow - anchor, swing);
            var low = float.MaxValue;
            foreach (var point in limb.Points)
            {
                low = MathF.Min(low, Vector3.Transform(point, hinge).Y + elbow.Y);
            }

            if (low >= floor - 0.0002f)
            {
                break;
            }

            goal.Y += floor - low;
        }

        (frames[lower - 1], frames[lower]) = (Matrix4x4.CreateFromQuaternion(turn), Matrix4x4.CreateFromQuaternion(hinge));
        (frames[lower - 1].Translation, frames[lower].Translation) = (anchor, elbow);
    }

    // Turns forearm or shin on its hinge until the end is so far from shoulder or hip, or as far as it reaches; it stays bent to the
    // side it is bent to.
    private static Quaternion Bent(Quaternion hinge, Vector3 bone, Vector3 end, float reach)
    {
        var axis = Vector3.Transform(Vector3.UnitX, hinge);
        var arm = Vector3.Transform(end, hinge);
        var along = axis * Vector3.Dot(axis, arm);
        var (a, b) = (Vector3.Dot(bone, arm - along), Vector3.Dot(bone, Vector3.Cross(axis, arm)));
        var (most, stretched) = (MathF.Sqrt((a * a) + (b * b)), MathF.Atan2(b, a));
        var wish = (((reach * reach) - bone.LengthSquared() - arm.LengthSquared()) / 2f) - Vector3.Dot(bone, along);
        var bent = MathF.Acos(Math.Clamp(wish / MathF.Max(most, 1e-6f), -1f, 1f));
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, stretched + (stretched > 0f ? -bent : bent)) * hinge);
    }

    // The point of the hand or foot that carries it (in between when it rolls from one corner onto another), and where the table has it.
    private static (Vector3 End, Vector3 Goal) Sole(Vector3[] points, Matrix4x4 a, Matrix4x4 b, float u)
    {
        var lowest = float.MaxValue;
        foreach (var point in points)
        {
            lowest = MathF.Min(lowest, float.Lerp(Vector3.Transform(point, a).Y, Vector3.Transform(point, b).Y, u));
        }

        var (end, goal, sum) = (Vector3.Zero, Vector3.Zero, 0f);
        foreach (var point in points)
        {
            var at = Vector3.Lerp(Vector3.Transform(point, a), Vector3.Transform(point, b), u);
            var weight = MathF.Exp((lowest - at.Y) / 0.004f);
            (end, goal, sum) = (end + (point * weight), goal + (at * weight), sum + weight);
        }

        return (end / sum, goal / sum);
    }

    // Where the hand or foot was at death seen from the table, and between which ticks the table has it in the air.
    private Limb NewLimb(int lower, Vector3[] points, Matrix4x4[] start)
    {
        var far = points.Where(p => p.LengthSquared() >= Far).ToArray();
        var heights = _poses.Select(pose => far.Min(p => Vector3.Transform(p, pose[lower]).Y)).ToArray();
        var top = Array.IndexOf(heights, heights[1..].Max(), 1);
        var (leaves, lands) = (int.MaxValue / 2, int.MaxValue);
        if (heights[top] > 0.006f)
        {
            (leaves, lands) = (top, top);
            while (leaves > 0 && heights[leaves] > 0.002f)
            {
                leaves--;
            }

            while (lands < heights.Length - 1 && heights[lands] > 0.002f)
            {
                lands++;
            }
        }

        var (end, goal) = Sole(far, _poses[0][lower], _poses[0][lower], 0f);
        return new(far, Vector3.Transform(end, start[lower]) - goal - _shift, far.Min(p => Vector3.Transform(p, start[lower]).Y), leaves * (float)GhoulDeathTable.Stride, lands * (float)GhoulDeathTable.Stride);
    }

    private Matrix4x4[] Pose(GhoulDeathTable.Sample sample)
    {
        var frames = new Matrix4x4[11];
        Hang(sample.Turns, sample.Place, 0f, frames);
        return frames;
    }

    // How far to move the key so that hands and feet on the floor stay, and how different the poses then still are.
    private static (Vector3 Shift, float Off) Difference(Matrix4x4[] from, Matrix4x4[] key, Vector3[][] points)
    {
        var stands = new List<Vector3>();
        for (var i = 4; i < 11; i += 2)
        {
            var low = points[i].MinBy(p => Vector3.Transform(p, from[i]).Y);
            var (now, then) = (Vector3.Transform(low, from[i]), Vector3.Transform(low, key[i]));
            if (now.Y < 0.02f && then.Y < 0.03f)
            {
                stands.Add((now - then) with { Y = 0f });
            }
        }

        var shift = stands.Count == 0 ? (from[0].Translation - key[0].Translation) with { Y = 0f } : stands.Aggregate(Vector3.Add) / stands.Count;
        var off = stands.Sum(s => (s - shift).LengthSquared()) * 4f;
        for (var i = 0; i < from.Length; i++)
        {
            off += (from[i].Translation - key[i].Translation - shift).LengthSquared();
            foreach (var tip in new[] { new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0f, 0.3f) })
            {
                off += (Vector3.Transform(tip, from[i]) - Vector3.Transform(tip, key[i]) - shift).LengthSquared();
            }
        }

        return (shift, off);
    }

    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        var w = 1f + Vector3.Dot(from, to);
        return w < 1e-5f ? Quaternion.Identity : Quaternion.Normalize(new(Vector3.Cross(from, to), w));
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    // One hand or foot: its corners, how far from the table it was at death, its lowest corner then, and its way through the air.
    private sealed record Limb(Vector3[] Points, Vector3 Off, float Low, float Leaves, float Lands);
}
