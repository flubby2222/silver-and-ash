using System.Numerics;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE #1264, NOT FOR MAIN: a death table of design/proben/animation/tode-skelett-waechter-1264/ (.tod), read from the
/// file named by the environment variable. One transform per body and tick, applied to the corners as they stand in the
/// model file; each corner of a part belongs to one body.
/// </summary>
internal sealed class TodProbe
{
    private readonly Vector3[] _origins;
    private readonly Dictionary<string, byte[]> _bodyOfCorner;
    private readonly float[] _values;

    private TodProbe(Vector3[] origins, Dictionary<string, byte[]> bodyOfCorner, int ticks, float[] values)
    {
        _origins = origins;
        _bodyOfCorner = bodyOfCorner;
        Ticks = ticks;
        _values = values;
    }

    /// <summary>The world tick of the picture being drawn (set by the painter).</summary>
    public static long WorldTick { get; set; }

    public int Ticks { get; }

    public int Bodies => _origins.Length;

    public byte[] BodyOfCorner(string part) => _bodyOfCorner[part];

    public static TodProbe? FromEnvironment(string variable)
    {
        var path = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "TOD1")
        {
            throw new InvalidDataException(path);
        }

        var bodies = reader.ReadInt32();
        var ticks = reader.ReadInt32();
        var origins = new Vector3[bodies];
        for (var i = 0; i < bodies; i++)
        {
            origins[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        var parts = new Dictionary<string, byte[]>();
        for (var i = reader.ReadInt32(); i > 0; i--)
        {
            var name = new string(reader.ReadChars(reader.ReadInt32()));
            parts[name] = reader.ReadBytes(reader.ReadInt32());
        }

        var values = new float[ticks * bodies * 7];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = reader.ReadSingle();
        }

        return new TodProbe(origins, parts, ticks, values);
    }

    /// <summary>Per body: corner as in the file -> figure space at <paramref name="tick"/> (held at the last tick).</summary>
    public void Frames(int tick, Span<Matrix4x4> frames)
    {
        var at = Math.Clamp(tick, 0, Ticks - 1) * Bodies * 7;
        for (var b = 0; b < Bodies; b++)
        {
            var i = at + (b * 7);
            var turn = new Quaternion(_values[i + 3], _values[i + 4], _values[i + 5], _values[i + 6]);
            frames[b] = Matrix4x4.CreateTranslation(-_origins[b]) * Matrix4x4.CreateFromQuaternion(turn)
                * Matrix4x4.CreateTranslation(_values[i], _values[i + 1], _values[i + 2]);
        }
    }
}
