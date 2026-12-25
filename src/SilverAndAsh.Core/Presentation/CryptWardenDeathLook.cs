using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the lantern or the eye of a dying crypt warden shows.</summary>
public enum CryptWardenGlow
{
    /// <summary>As in life.</summary>
    Lit,

    /// <summary>Half dark.</summary>
    Glimmering,

    /// <summary>Out.</summary>
    Dark,
}

/// <summary>
/// How a dying crypt warden looks, by the ticks since his death (issue #1546, accepted probe #1264): the pose - from the
/// one he was in to the table of the fall -, the way out of walls and columns, the lantern that flickers out, the eye, the
/// ring he had announced, and the body that falls apart into dots. Pure rules of the picture: no state, no random numbers.
/// </summary>
public static class CryptWardenDeathLook
{
    /// <summary>Over so many ticks the pose he died in fades into the fall.</summary>
    public const float BlendTicks = 12f;

    /// <summary>The falling apart takes so many ticks, the body first, the staff and lantern a little later.</summary>
    public const float DissolveTicks = 20f;

    /// <summary>The staff and the lantern are gone with the body's time; the body starts to go this many ticks before that.</summary>
    public const float BodyLead = 26f;

    /// <summary>The ring he had announced is gone after so many ticks.</summary>
    public const float RingTicks = 24f;

    /// <summary>The picture next to the model with the lantern and the eye half dark (tools/models/warden_r6_dunkel.py).</summary>
    public const string GlimmerPictureFile = "warden_r6_glimm.png";

    /// <summary>The same with both out.</summary>
    public const string DarkPictureFile = "warden_r6_aus.png";

    /// <summary>So many ticks the loot takes from the belt to the floor.</summary>
    public const float FallTicks = 14f;

    /// <summary>Where on his belt the loot hangs, in figure space (kneeling).</summary>
    public static readonly Vector3 Belt = new(-0.4f, 0.45f, 0.45f);

    // From which tick on the flames go out, and the last tick of the eye's glimmer.
    private const float FlickerStart = 100f;
    private const float EyeEnd = 121f;

    // The way out of the stone is worked out from here on (before that he is still on his way out), every so many ticks.
    private const int FreeFrom = 16;
    private const int Every = 4;

    // The lantern's flicker: until which tick after death it shows what.
    private static readonly (float Until, CryptWardenGlow Glow)[] Flicker =
    [
        (FlickerStart, CryptWardenGlow.Lit), (104f, CryptWardenGlow.Glimmering), (107f, CryptWardenGlow.Dark),
        (110f, CryptWardenGlow.Lit), (113f, CryptWardenGlow.Dark), (117f, CryptWardenGlow.Glimmering),
    ];

    // The ring's flicker: until which tick after death it has how much of its light left.
    private static readonly (float Until, float Left)[] RingFlicker =
        [(4f, 0.8f), (8f, 0f), (12f, 0.45f), (17f, 0f), (20f, 0.2f), (RingTicks, 0f)];

    /// <summary>What the lantern shows <paramref name="ticks"/> ticks after death: it flickers and goes out.</summary>
    public static CryptWardenGlow Lantern(float ticks)
    {
        foreach (var (until, glow) in Flicker)
        {
            if (ticks < until)
            {
                return glow;
            }
        }

        return CryptWardenGlow.Dark;
    }

    /// <summary>What the eye shows: as the lantern, but it glimmers a moment longer at the end.</summary>
    public static CryptWardenGlow Eye(float ticks) =>
        ticks >= 117f && ticks < EyeEnd ? CryptWardenGlow.Glimmering : Lantern(ticks);

    /// <summary>How much of the light of the announced ring is left, 0..1; 0 also from <see cref="RingTicks"/> on, when it is gone.</summary>
    public static float RingLight(float ticks)
    {
        foreach (var (until, left) in RingFlicker)
        {
            if (ticks < until)
            {
                return left;
            }
        }

        return 0f;
    }

    /// <summary>
    /// The share of the pixels of a part left out, 0 (whole) to 1 (gone). The body of a warden that lies for
    /// <paramref name="corpseTicks"/> goes first, the staff and lantern (<paramref name="staff"/>) last, ending with that time.
    /// </summary>
    public static float Dissolve(float ticks, int corpseTicks, bool staff)
    {
        var start = corpseTicks - (staff ? DissolveTicks : BodyLead);
        return Math.Clamp((ticks - start) / DissolveTicks, 0f, 1f);
    }

    /// <summary>How much of the pose he died in is still there, 1 at death to 0 after <see cref="BlendTicks"/>.</summary>
    public static float Keep(float ticks)
    {
        var x = Math.Clamp(ticks / BlendTicks, 0f, 1f);
        return 1f - (x * x * (3f - (2f * x)));
    }

    /// <summary>
    /// Where a piece of loot is drawn that lies at <paramref name="at"/>, <paramref name="ticks"/> ticks after the warden's
    /// death: from <paramref name="belt"/> it drops there in an arc, from <see cref="GameWorld.WardenLootDelayTicks"/> on.
    /// </summary>
    public static Vector3 Fall(float ticks, Vector3 belt, Vector3 at)
    {
        var u = Math.Clamp((ticks - GameWorld.WardenLootDelayTicks) / FallTicks, 0f, 1f);
        return Vector3.Lerp(belt, at, u) + new Vector3(0f, 0.8f * u * (1f - u), 0f);
    }

    /// <summary>
    /// The frames (figure space) of the warden <paramref name="ticks"/> ticks after death: the fall of
    /// <paramref name="table"/>, faded in from <paramref name="died"/>, the pose he was in. Head, arms and staff are faded
    /// against the part they hang on (<see cref="CryptWardenLook.Parts"/>), so no joint comes apart on the way; the legs
    /// each in the figure's space, so the feet stay on the floor.
    /// </summary>
    public static void Pose(CryptWardenDeathTable table, float ticks, ReadOnlySpan<Matrix4x4> died, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(table);
        table.Frames(ticks, frames);
        var keep = Keep(ticks);
        if (keep <= 0f)
        {
            return;
        }

        var fall = frames.ToArray();
        for (var i = 0; i < frames.Length; i++)
        {
            var parent = FadedOn[i];
            var from = parent < 0 ? died[i] : died[i] * Inverse(died[parent]);
            var to = parent < 0 ? fall[i] : fall[i] * Inverse(fall[parent]);
            var local = Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(
                Quaternion.CreateFromRotationMatrix(to), Quaternion.CreateFromRotationMatrix(from), keep));
            local.Translation = Vector3.Lerp(to.Translation, from.Translation, keep);
            frames[i] = parent < 0 ? local : local * frames[parent];
        }
    }

    /// <summary>
    /// The flat way in metres that keeps the fallen warden out of walls, columns and stairs (<see cref="GhoulDeathRoom"/>),
    /// worked out once at death. <paramref name="triangles"/> are those of each part, three corners each around its pivot,
    /// <paramref name="place"/> where he stood and looked (figure space -> world).
    /// </summary>
    public static Vector3 WayOut(Level level, CryptWardenDeathTable table, IReadOnlyList<IReadOnlyList<Vector3>> triangles, Matrix4x4 place)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(triangles);
        var each = triangles.Select(CornersAndEdges).ToArray();
        var points = new List<Vector3>();
        var frames = new Matrix4x4[CryptWardenLook.Parts.Count];
        for (var tick = FreeFrom; tick < table.Samples + Every - 1; tick += Every)
        {
            table.Frames(tick, frames);
            for (var part = 0; part < frames.Length; part++)
            {
                var toWorld = frames[part] * place;
                points.AddRange(each[part].Select(point => Vector3.Transform(point, toWorld)));
            }
        }

        var way = GhoulDeathRoom.WayOut(level, place.Translation, points);
        return new(way.X, 0f, way.Y);
    }

    // The corners of the triangles and the middle of their edges (a corner of the wall or a column can stick in between
    // two corners), each place once.
    private static Vector3[] CornersAndEdges(IReadOnlyList<Vector3> triangles)
    {
        var points = new HashSet<Vector3>();
        for (var i = 0; i < triangles.Count; i++)
        {
            points.Add(triangles[i]);
            points.Add((triangles[i] + triangles[i % 3 == 2 ? i - 2 : i + 1]) / 2f);
        }

        return [.. points];
    }

    // For each part, the number of the part it is faded against, or -1; a part comes after the one it hangs on. The legs
    // (chains that do not hang on the torso) are faded on their own.
    private static readonly int[] FadedOn = [.. CryptWardenLook.Parts.Select(FadedOnOf)];

    private static int FadedOnOf(RigPart part)
    {
        var names = CryptWardenLook.Parts.Select(other => other.Name).ToList();
        var root = part;
        while (root.Parent is { } above)
        {
            root = CryptWardenLook.Parts[names.IndexOf(above)];
        }

        return root.Name == CryptWardenLook.Torso && part.Parent is { } parent ? names.IndexOf(parent) : -1;
    }

    private static Matrix4x4 Inverse(Matrix4x4 frame) =>
        Matrix4x4.Invert(frame, out var inverse) ? inverse : throw new ArgumentException("A part without a place.", nameof(frame));
}
