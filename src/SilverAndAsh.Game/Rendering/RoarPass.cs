using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the roar of Gorm (issue #1240): the falling dust, chips and floor dust as flat stone-coloured cubes in the world,
/// and the rings of shaken air as a pass of the finished small picture (assets/shaders/gorm_roar.fs). What and when comes
/// from <see cref="RoarEffect"/>; this class only draws. Without its shader the rings stay out (a warning in the log), the dust
/// and the shake still work. Needs the window.
/// </summary>
internal sealed class RoarPass : IDisposable
{
    private const int MostRings = RoarEffect.MostRings;

    private readonly Shader? _shader;
    private readonly int _centre;
    private readonly int _ringCount;
    private readonly int _ringShape;
    private readonly int _ringTrim;
    private readonly Vector4[] _shapes = new Vector4[MostRings];
    private readonly Vector4[] _trims = new Vector4[MostRings];

    private RoarPass(Shader? shader)
    {
        _shader = shader;
        if (shader is { } loaded)
        {
            _centre = Raylib.GetShaderLocation(loaded, "centre");
            _ringCount = Raylib.GetShaderLocation(loaded, "ringCount");
            _ringShape = Raylib.GetShaderLocation(loaded, "ringShape");
            _ringTrim = Raylib.GetShaderLocation(loaded, "ringTrim");
            SetColour(loaded, "edgeColour", RoarColours.Edge);
            SetColour(loaded, "hazeColour", RoarColours.Haze);
            SetColour(loaded, "echoColour", RoarColours.Echo);
        }
    }

    /// <summary>Loads the shader from <paramref name="shaderDirectory"/>; a missing or broken one gives a pass without rings.</summary>
    public static RoarPass Load(string shaderDirectory, FileLog? log)
    {
        var path = Path.Combine(shaderDirectory, "gorm_roar.fs");
        if (!File.Exists(path))
        {
            log?.Warning($"Shader '{path}' is missing - Gorm's roar has no rings.");
            return new RoarPass(null);
        }

        var shader = Raylib.LoadShader(null, path);
        if (!Raylib.IsShaderValid(shader) || Raylib.GetShaderLocation(shader, "ringCount") < 0 || Raylib.GetShaderLocation(shader, "centre") < 0)
        {
            // Raylib falls back to its default shader without a word if the file does not compile.
            log?.Warning($"Shader '{path}' could not be loaded - Gorm's roar has no rings.");
            return new RoarPass(null);
        }

        return new RoarPass(shader);
    }

    /// <summary>The dust, chips and floor dust, as flat cubes. Call in the world's figure pass, with the camera set.</summary>
    public static void DrawDebris(RoarEffect roar)
    {
        ArgumentNullException.ThrowIfNull(roar);
        foreach (var piece in roar.Debris)
        {
            var colour = PaletteColour.Opaque(RoarColours.Of(piece.StoneStep));
            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(piece.Position), new Vector3(piece.Size), colour);
        }
    }

    /// <summary>
    /// The rings, as a pass over the finished picture (after <see cref="LowResolutionTarget.EndDrawing"/>); does nothing without a ring
    /// or without the shader.
    /// </summary>
    public void DrawRings(RoarEffect roar, LowResolutionTarget picture, RoarProjection projection)
    {
        ArgumentNullException.ThrowIfNull(roar);
        ArgumentNullException.ThrowIfNull(picture);
        if (_shader is not { } shader || roar.Rings.Count == 0)
        {
            return;
        }

        // All rings of one roar share the mouth; a second roar's rings would need their own centre - the pass takes the first mouth.
        var count = 0;
        var centre = Vector2.Zero;
        foreach (var ring in roar.Rings)
        {
            if (count == MostRings || projection.Pixels(ring) is not var (at, radius, thickness))
            {
                continue;
            }

            if (count == 0)
            {
                centre = at;
            }

            var displacement = ring.Displacement;
            var haze = (int)MathF.Round(thickness * 0.45f);
            _shapes[count] = new Vector4(radius, thickness, displacement, 4f);
            _trims[count] = new Vector4(haze, 3f, 0f, 0f);
            count++;
        }

        if (count == 0)
        {
            return;
        }

        // The shader works in the texture's own rows, bottom first.
        Raylib.SetShaderValue(shader, _centre, new Vector2(centre.X, picture.Height - centre.Y), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(shader, _ringCount, count, ShaderUniformDataType.Int);
        Raylib.SetShaderValueV(shader, _ringShape, _shapes, ShaderUniformDataType.Vec4, MostRings);
        Raylib.SetShaderValueV(shader, _ringTrim, _trims, ShaderUniformDataType.Vec4, MostRings);
        picture.PassThrough(shader);
    }

    public void Dispose()
    {
        if (_shader is { } shader)
        {
            Raylib.UnloadShader(shader);
        }
    }

    private static void SetColour(Shader shader, string name, int step)
    {
        var (r, g, b) = RoarColours.Of(step);
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), new Vector3(r, g, b) / 255f, ShaderUniformDataType.Vec3);
    }
}
