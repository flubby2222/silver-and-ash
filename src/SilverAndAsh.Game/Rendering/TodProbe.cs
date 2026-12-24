using System.Numerics;

using SilverAndAsh.Core.World;

using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE #1264, NOT FOR MAIN: a death table of design/proben/animation/tode-skelett-waechter-1264/ (.tod), read from the
/// file named by the environment variable. One transform per body and tick, applied to the corners as they stand in the
/// model file; each corner of a part belongs to one body.
/// </summary>
internal static class TodEffekte
{
    /// <summary>The folder with the dark pictures; set = the effects of round 2 are shown.</summary>
    public static string? Folder => Environment.GetEnvironmentVariable("SILVER_TOD_EFFEKTE") is { Length: > 0 } folder ? folder : null;

    public static Level? Level { get; set; }

    /// <summary>Where the loot fell (the warden's own place), where the body is drawn, its facing, the tick of the death.</summary>
    public static List<(Vector3 Spot, Vector3 Feet, Vector3 Facing, long Died)> Deaths { get; } = [];

    // Front left of the body as the player sees it, clear of the staff (figure space).
    private static readonly Vector3[] Spots = [new(-1.25f, 0f, 0.8f), new(-1.3f, 0f, 0.55f), new(-1.15f, 0f, 1.45f), new(-1.35f, 0f, 1.1f), new(-1.0f, 0f, 0.45f)];

    // Tick after the death at which the loot falls from his belt: he kneels (tick 32) and catches himself.
    private const int Falls = 38;

    /// <summary>False: not to be seen yet. Else <paramref name="bottom"/> is moved clear of the body.</summary>
    public static bool Place(Vector3 spot, int id, ref Vector3 bottom)
    {
        foreach (var death in Deaths.Where(death => Vector3.DistanceSquared(death.Spot, spot) < 0.01f))
        {
            var since = TodProbe.WorldTick - death.Died;
            if (since < Falls)
            {
                return false;
            }

            var place = ModelPlacement.Place(death.Feet, death.Facing);
            var local = Spots[id % Spots.Length];
            var target = Vector3.Transform(local, place);
            var (x, z) = SilverAndAsh.Core.World.Level.ToGrid(target.X, target.Z);
            if (Level is { } level && level[x, z].IsSolid)
            {
                target = Vector3.Transform(local with { X = -local.X }, place);
            }

            var u = Math.Clamp((since - Falls) / 14f, 0f, 1f);
            bottom = Vector3.Lerp(Vector3.Transform(new Vector3(-0.4f, 0.45f, 0.45f), place), target, u) + new Vector3(0f, 0.8f * u * (1f - u), 0f);
            return true;
        }

        return true;
    }

    /// <summary>The lantern's picture: 0 as it is, 1 glimmering, 2 out. It gutters after the last jerk (tick 94).</summary>
    public static int Lamp(long since) => since switch
    {
        < 100 => 0,
        < 104 => 1,
        < 107 => 2,
        < 110 => 0,
        < 113 => 2,
        < 117 => 1,
        _ => 2,
    };

    /// <summary>The eye goes out last.</summary>
    public static int Eye(long since) => since switch { < 100 => 0, < 117 => Lamp(since), < 121 => 1, _ => 2 };

    /// <summary>The corpse thins out in the dot pattern before it is gone at tick 150: the body first, the staff last.</summary>
    public static float Dissolve(long since, bool staff) => Math.Clamp((since - (staff ? 130f : 124f)) / 20f, 0f, 1f);
}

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
