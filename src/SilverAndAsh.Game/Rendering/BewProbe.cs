using System.Numerics;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE #1538, NOT FOR MAIN: a movement table (.bew) named by SILVER_BEW. One 3 x 4 matrix per bone and tick, from the
/// corners as they stand in the model file to the world; each corner of a part belongs to one bone.
/// </summary>
internal sealed class BewProbe
{
    private readonly Dictionary<string, byte[]> _bodyOfCorner;
    private readonly Matrix4x4[] _frames;

    private BewProbe(int bodies, int ticks, Dictionary<string, byte[]> bodyOfCorner, Matrix4x4[] frames)
    {
        Bodies = bodies;
        Ticks = ticks;
        _bodyOfCorner = bodyOfCorner;
        _frames = frames;
    }

    /// <summary>The world tick of the picture being drawn (set by the painter).</summary>
    public static long WorldTick { get; set; }

    public static BewProbe? Current { get; } = Load(Environment.GetEnvironmentVariable("SILVER_BEW"));

    public int Bodies { get; }

    public int Ticks { get; }

    public byte[] BodyOfCorner(string part) => _bodyOfCorner[part];

    public ReadOnlySpan<Matrix4x4> Frames(long tick) =>
        _frames.AsSpan((int)Math.Clamp(tick, 0, Ticks - 1) * Bodies, Bodies);

    private static BewProbe? Load(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "BEW1")
        {
            throw new InvalidDataException(path);
        }

        var bodies = reader.ReadInt32();
        var ticks = reader.ReadInt32();
        var parts = new Dictionary<string, byte[]>();
        for (var i = reader.ReadInt32(); i > 0; i--)
        {
            var name = new string(reader.ReadChars(reader.ReadInt32()));
            parts[name] = reader.ReadBytes(reader.ReadInt32());
        }

        var frames = new Matrix4x4[ticks * bodies];
        var m = new float[12];
        for (var i = 0; i < frames.Length; i++)
        {
            for (var k = 0; k < 12; k++)
            {
                m[k] = reader.ReadSingle();
            }

            frames[i] = new Matrix4x4(m[0], m[4], m[8], 0f, m[1], m[5], m[9], 0f, m[2], m[6], m[10], 0f, m[3], m[7], m[11], 1f);
        }

        return new BewProbe(bodies, ticks, parts, frames);
    }
}
