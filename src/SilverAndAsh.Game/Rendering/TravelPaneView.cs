using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the mirror pane of a travel (issue #1808, <see cref="TravelPane"/>, assets/shaders/travel_pane.fs): keeps the
/// last picture of the world without the hands, and while the pane passes lays it over the world of the destination.
/// The hands are drawn over it afterwards, so a weapon is never seen twice. Without the shader nothing happens.
/// </summary>
internal sealed class TravelPaneView : IDisposable
{
    private readonly Shader _shader;
    private readonly int _size;
    private readonly int _first;
    private readonly int _second;
    private readonly int _secondRuns;
    private readonly int _glint;
    private RenderTexture2D _kept;
    private int _width;
    private int _height;

    private TravelPaneView(Shader shader)
    {
        _shader = shader;
        _size = Raylib.GetShaderLocation(shader, "size");
        _first = Raylib.GetShaderLocation(shader, "first");
        _second = Raylib.GetShaderLocation(shader, "second");
        _secondRuns = Raylib.GetShaderLocation(shader, "secondRuns");
        _glint = Raylib.GetShaderLocation(shader, "glint");
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, "slant"), TravelPane.Slant, ShaderUniformDataType.Float);
    }

    /// <summary>Loads the shader from <paramref name="shaderDirectory"/>; null (and a warning) without it. Needs the window.</summary>
    public static TravelPaneView? Load(string shaderDirectory, FileLog? log)
    {
        var path = Path.Combine(shaderDirectory, "travel_pane.fs");
        var shader = File.Exists(path) ? Raylib.LoadShader(null, path) : default;

        // Raylib falls back to its default shader without a word if the file does not compile: that one lacks "first".
        if (!File.Exists(path) || !Raylib.IsShaderValid(shader) || Raylib.GetShaderLocation(shader, "first") < 0)
        {
            log?.Warning($"Shader '{path}' could not be loaded - travelling shows no passage.");
            return null;
        }

        return new TravelPaneView(shader);
    }

    /// <summary>
    /// Keeps the picture as it is now. Call every frame the world may be travelled from, after the world and before the
    /// hands are drawn, and not while the pane passes.
    /// </summary>
    public void Keep(LowResolutionTarget picture)
    {
        if (picture.Width != _width || picture.Height != _height)
        {
            // Making it leaves another target bound: what is collected for the picture is drawn into it first.
            Rlgl.DrawRenderBatchActive();
            Release();
            (_width, _height) = (picture.Width, picture.Height);
            _kept = Raylib.LoadRenderTexture(_width, _height);
        }

        picture.CopyTo(_kept);
    }

    /// <summary>
    /// The pane <paramref name="age"/> ticks after the travel, over the small picture being drawn. Call between
    /// BeginTextureMode of the picture and its end, outside BeginMode3D.
    /// </summary>
    public void Draw(int age, LowResolutionTarget picture)
    {
        if (picture.Width != _width || picture.Height != _height)
        {
            return;   // the window changed its shape in this very moment: better no passage than a stretched one
        }

        var first = TravelPane.FirstEdge(age, _width);
        var second = TravelPane.SecondEdge(age, _width);
        Raylib.SetShaderValue(_shader, _size, new Vector2(_width, _height), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(_shader, _first, first, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_shader, _second, second ?? 0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_shader, _secondRuns, second is null ? 0 : 1, ShaderUniformDataType.Int);
        Raylib.SetShaderValue(_shader, _glint, first + (9f * Math.Max(0, age - TravelPane.SweepTicks)), ShaderUniformDataType.Float);
        Raylib.BeginShaderMode(_shader);
        Raylib.DrawTexture(_kept.Texture, 0, 0, Color.White);   // the shader reads by pixel, not by texture coordinate
        Raylib.EndShaderMode();
    }

    public void Dispose()
    {
        Release();
        Raylib.UnloadShader(_shader);
    }

    private void Release()
    {
        if (_width > 0)
        {
            Raylib.UnloadRenderTexture(_kept);
            (_width, _height) = (0, 0);
        }
    }
}
