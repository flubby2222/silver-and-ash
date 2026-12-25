using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One light as the shader gets it this tick: place and reach, colour at its brightness now and wrap.</summary>
public readonly record struct RoomLightSource(Vector4 Place, Vector4 Colour);

/// <summary>
/// The light of the fixed lights of a level (issue #1409). The graphics card runs the same formulas in the level shader
/// (assets/shaders/level.fs, <c>roomGlow</c>) for every pixel - here they live once more in C#, so they can be tested.
/// If you change one, change the other.
/// </summary>
public static class RoomLighting
{
    /// <summary>The most light (in shares of the surface's own colour, strongest channel) all lights together add.</summary>
    public const float MostLight = 1.2f;

    /// <summary>Metres the point of a surface is moved toward the eye before walls are looked for: off the wall it lies on.</summary>
    public const float Lift = 0.02f;

    /// <summary>Metres inside the face of a door's cell at which the search for walls starts (<see cref="IsHidden"/>).</summary>
    public const float FaceInset = 0.001f;

    /// <summary>How the light falls off: 1 at the source, gently (smoothstep, no rings) to 0 at the reach.</summary>
    public static float Fall(float distance, float reach)
    {
        var left = Math.Clamp(1f - (distance / reach), 0f, 1f);
        return left * left * (3f - (2f * left));
    }

    /// <summary>
    /// How much of the light a surface gets for the way it faces: <paramref name="toward"/> is the dot product of its
    /// normal and the direction to the light. Turned away it gets <paramref name="wrap"/>, facing it 1.
    /// </summary>
    public static float Facing(float toward, float wrap)
    {
        var t = Math.Clamp((toward + 0.02f) / 0.47f, 0f, 1f);
        var turned = t * t * (3f - (2f * t));
        return turned + ((1f - turned) * wrap);
    }

    /// <summary>The sum of all lights scaled down, hue kept, if its strongest channel passes <see cref="MostLight"/>.</summary>
    public static Vector3 Cap(Vector3 sum)
    {
        var most = MathF.Max(sum.X, MathF.Max(sum.Y, sum.Z));
        return most > MostLight ? sum * (MostLight / most) : sum;
    }

    /// <summary>
    /// True if walls keep the light at (<paramref name="lightX"/>, <paramref name="lightZ"/>) from the point
    /// (<paramref name="x"/>, <paramref name="z"/>), seen from above: a solid cell lies on the straight way. Cells are taken
    /// as whole walls from floor to ceiling; columns, steps and figures cast no shadow.
    /// <para>A point inside a solid cell (a door's leaf, its frame, a niche) lies on one side of it. A cell with open
    /// neighbours along one axis only has its way through along that axis: the point is hidden on the half turned away from
    /// the light, and on the other half it is lit like the face of the cell there, so neither the jamb beside a door nor the
    /// other leaf of a double door shades it. A pillar or a corner (open along both) compares both axes.</para>
    /// </summary>
    public static bool IsHidden(Func<int, int, bool> isSolid, float x, float z, float lightX, float lightZ)
    {
        ArgumentNullException.ThrowIfNull(isSolid);
        var (cellX, cellZ) = Level.ToGrid(x, z);
        if (isSolid(cellX, cellZ))
        {
            var middle = new Vector2((cellX + 0.5f) * Level.CellSize, (cellZ + 0.5f) * Level.CellSize);
            var toward = new Vector2(lightX, lightZ) - middle;
            var alongX = !isSolid(cellX - 1, cellZ) || !isSolid(cellX + 1, cellZ);
            var alongZ = !isSolid(cellX, cellZ - 1) || !isSolid(cellX, cellZ + 1);
            var through = new Vector2(alongX ? 1f : 0f, alongZ ? 1f : 0f);
            if (Vector2.Dot((new Vector2(x, z) - middle) * through, toward) <= 0f)
            {
                return true;
            }

            if (alongX != alongZ)
            {
                const float Face = (Level.CellSize / 2f) - FaceInset;
                (x, z) = alongX ? (middle.X + MathF.CopySign(Face, toward.X), z) : (x, middle.Y + MathF.CopySign(Face, toward.Y));
            }
        }

        // Cell by cell to the light's cell, always over the nearer of the next two cell borders.
        var (endX, endZ) = Level.ToGrid(lightX, lightZ);
        var dx = (lightX - x) / Level.CellSize;
        var dz = (lightZ - z) / Level.CellSize;
        var (stepX, stepZ) = (Math.Sign(endX - cellX), Math.Sign(endZ - cellZ));
        var deltaX = dx == 0f ? float.MaxValue : MathF.Abs(1f / dx);
        var deltaZ = dz == 0f ? float.MaxValue : MathF.Abs(1f / dz);
        var nextX = dx == 0f ? float.MaxValue : ((dx > 0f ? cellX + 1 - (x / Level.CellSize) : (x / Level.CellSize) - cellX) * deltaX);
        var nextZ = dz == 0f ? float.MaxValue : ((dz > 0f ? cellZ + 1 - (z / Level.CellSize) : (z / Level.CellSize) - cellZ) * deltaZ);
        for (var steps = Math.Abs(endX - cellX) + Math.Abs(endZ - cellZ); steps > 0; steps--)
        {
            if (cellZ == endZ || (cellX != endX && nextX < nextZ))
            {
                cellX += stepX;
                nextX += deltaX;
            }
            else
            {
                cellZ += stepZ;
                nextZ += deltaZ;
            }

            if (isSolid(cellX, cellZ))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The lights of <paramref name="level"/> as they shine at <paramref name="tick"/>, in the level's order.</summary>
    public static IReadOnlyList<RoomLightSource> Sources(IReadOnlyList<RoomLight> lights, long tick)
    {
        ArgumentNullException.ThrowIfNull(lights);
        var sources = new RoomLightSource[lights.Count];
        for (var i = 0; i < lights.Count; i++)
        {
            sources[i] = Source(lights[i], tick);
        }

        return sources;
    }

    /// <summary>One light as it shines at <paramref name="tick"/>.</summary>
    public static RoomLightSource Source(RoomLight light, long tick)
    {
        var look = RoomLightLooks.Of(light.Kind);
        var flicker = LightFlicker.At(look.Flicker, tick, SeedOf(light));
        var colour = look.Colour * (look.Strength * flicker.Factor);
        return new RoomLightSource(new Vector4(light.Position + flicker.Offset, look.Reach), new Vector4(colour, look.Wrap));
    }

    /// <summary>
    /// The tick by which the flames of the candle stand <paramref name="light"/> are drawn, so they move with its light:
    /// <c>CandleFlame.PoseAt(candle, FlameTick(light, tick))</c>.
    /// </summary>
    public static long FlameTick(RoomLight light, long tick) => LightFlicker.CandleTick(tick, SeedOf(light));

    // Lights at different places flicker differently without anybody choosing a phase for them.
    private static int SeedOf(RoomLight light)
    {
        unchecked
        {
            var (x, y, z) = (light.Position.X, light.Position.Y, light.Position.Z);
            return (int)((MathF.Round(x * 100f) * 7919f) + (MathF.Round(y * 100f) * 104729f) + (MathF.Round(z * 100f) * 31f)) + light.Phase;
        }
    }

    /// <summary>
    /// The light a point of a surface gets from the lights of <paramref name="level"/> at <paramref name="tick"/>, as a share
    /// of its own colour per channel: what <c>roomGlow</c> in the shader adds before the fog. <paramref name="normal"/>
    /// points out of the surface toward the eye; <paramref name="grid"/> is the level's <see cref="RoomLightGrid"/>.
    /// </summary>
    public static Vector3 At(Level level, RoomLightGrid grid, Vector3 point, Vector3 normal, long tick, float wrap = 0f)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(grid);
        var lights = level.Lights();
        var x = point.X + (normal.X * Lift);
        var z = point.Z + (normal.Z * Lift);
        var (cellX, cellZ) = Level.ToGrid(x, z);
        var sum = Vector3.Zero;
        foreach (var index in grid.LightsAt(cellX, cellZ))
        {
            var source = Source(lights[index], tick);
            var toLight = new Vector3(source.Place.X, source.Place.Y, source.Place.Z) - point;
            var distance = MathF.Max(toLight.Length(), 0.001f);
            var fall = Fall(distance, source.Place.W);
            var facing = Facing(Vector3.Dot(normal, toLight / distance), MathF.Max(source.Colour.W, wrap));
            if (fall <= 0f || facing <= 0f || IsHidden(grid.IsSolid, x, z, source.Place.X, source.Place.Z))
            {
                continue;
            }

            sum += new Vector3(source.Colour.X, source.Colour.Y, source.Colour.Z) * (fall * facing);
        }

        return Cap(sum);
    }
}
