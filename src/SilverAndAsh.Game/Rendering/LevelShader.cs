using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The shader for the whole 3D world (level, figures, loot, effects): lantern light and fog - and in the picture variants
/// of issue #234 the dot pattern -, computed by the graphics card for every pixel.
/// The shader programs live in assets/shaders/level.vs and level.fs.
/// </summary>
internal sealed class LevelShader : IDisposable
{
    private readonly int _viewPositionLocation;
    private readonly int _flashLocation;
    private readonly int _glowLocation;
    private readonly int _seeThroughLocation;
    private readonly int _patternLocation;
    private readonly int _patternOnlyLocation;
    private readonly int _dissolveLocation;
    private readonly int _patternAltLocation;
    private readonly int _patternPhaseLocation;
    private readonly int _muzzleLightLocation;
    private Vector4 _muzzleLight = Vector4.Zero;
    private readonly int _strikeLightLocation;
    private Vector4 _strikeLight = Vector4.Zero;
    private readonly int _roomLightsLocation;
    private readonly int _roomShareLocation;
    private readonly int _roomWrapLocation;
    private readonly RoomLightTextures _roomLightTextures = new();
    private float _roomShare = 1f;
    private readonly int _surfaceLayersLocation;
    private readonly SurfaceLayerTextures _surfaceLayerTextures = new();
    private bool _surfaceLayers;

    public LevelShader(string shaderDirectory)
    {
        Shader = Raylib.LoadShader(
            Path.Combine(shaderDirectory, "level.vs"),
            Path.Combine(shaderDirectory, "level.fs"));

        // A shader that does not compile is not a crash in raylib - it silently falls back to the default.
        // We want to know about it.
        if (!Raylib.IsShaderValid(Shader))
        {
            throw new InvalidOperationException($"The level shader in '{shaderDirectory}' could not be loaded.");
        }

        // "Locations" are the slots of the uniform variables in the compiled shader program.
        _viewPositionLocation = Raylib.GetShaderLocation(Shader, "viewPos");
        _flashLocation = Raylib.GetShaderLocation(Shader, "flash");
        _glowLocation = Raylib.GetShaderLocation(Shader, "glow");
        _seeThroughLocation = Raylib.GetShaderLocation(Shader, "seeThrough");
        _patternLocation = Raylib.GetShaderLocation(Shader, "pattern");
        _patternOnlyLocation = Raylib.GetShaderLocation(Shader, "patternOnly");
        _dissolveLocation = Raylib.GetShaderLocation(Shader, "dissolve");
        _patternAltLocation = Raylib.GetShaderLocation(Shader, "patternAlt");
        _patternPhaseLocation = Raylib.GetShaderLocation(Shader, "patternPhase");
        _muzzleLightLocation = Raylib.GetShaderLocation(Shader, "muzzleLight");
        SetFloat("glow", 0f);
        SetInt("seeThrough", 0);
        Raylib.SetShaderValue(Shader, _patternLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        SetInt("patternOnly", 0);
        Raylib.SetShaderValue(Shader, _patternAltLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        SetInt("patternPhase", 0);
        Raylib.SetShaderValue(Shader, _muzzleLightLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        SetFloat("muzzleReach", MuzzleBlast.LightReach);
        _strikeLightLocation = Raylib.GetShaderLocation(Shader, "strikeLight");
        Raylib.SetShaderValue(Shader, _strikeLightLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        SetFloat("strikeReach", BulletStrike.LightReach);
        _roomLightsLocation = Raylib.GetShaderLocation(Shader, "roomLights");
        _roomShareLocation = Raylib.GetShaderLocation(Shader, "roomShare");
        _roomWrapLocation = Raylib.GetShaderLocation(Shader, "roomWrap");
        SetInt("lightCells", RoomLightTextures.CellsUnit);
        SetInt("lightSources", RoomLightTextures.SourcesUnit);
        SetInt("roomLights", 0);
        SetRoomLightShare(1f);
        _surfaceLayersLocation = Raylib.GetShaderLocation(Shader, "surfaceLayers");
        SetInt("layerCells", SurfaceLayerTextures.CellsUnit);
        SetInt("layerSources", SurfaceLayerTextures.SourcesUnit);
        SetInt("surfaceLayers", 0);

        // These values do not change while playing - set them once.
        SetFloat("fogStart", LookSettings.FogStart);
        SetFloat("fogEnd", LookSettings.FogEnd);
        SetFloat("lanternMinimum", LookSettings.LanternMinimum);
        SetFloat("fadeStart", LookVariants.FadeStart);
        SetFloat("fadeEnd", LookVariants.FadeEnd);
        Apply(LookVariants.Default);
    }

    /// <summary>Switches the picture variant (issue #234): 15-bit pattern, fade after the pattern, fog colour.</summary>
    public void Apply(LookVariant look)
    {
        // With the pattern the fog colour lies exactly on a 5-bit step, so fully fogged pixels get no pattern of their
        // own and match the background (Dithering.SnapToStep).
        var fog = ToVector3(LookSettings.FogColor);
        if (look.Quantize)
        {
            fog = new Vector3(Dithering.SnapToStep(fog.X), Dithering.SnapToStep(fog.Y), Dithering.SnapToStep(fog.Z));
        }

        SetVector3("fogColor", fog);
        SetInt("quantize", look.Quantize ? 1 : 0);
        SetInt("patternFade", look.PatternFade ? 1 : 0);
    }

    public Shader Shader { get; }

    /// <summary>Where the camera is, as last told to <see cref="SetCameraPosition"/> (the outlines of effects need the distance).</summary>
    public Vector3 CameraPosition { get; private set; }

    /// <summary>The world's tick of the frame being drawn, as last told to <see cref="SetClock"/> (the stripes of an outline wander with it).</summary>
    public long ClockTicks { get; private set; }

    /// <summary>Tells the shader the world's tick of this frame, so a photo of the same tick looks the same. Call once per frame before drawing.</summary>
    public void SetClock(long ticks) => ClockTicks = ticks;

    /// <summary>Tells the shader where the camera is. Call once per frame before drawing.</summary>
    public void SetCameraPosition(Vector3 position)
    {
        CameraPosition = position;
        Raylib.SetShaderValue(Shader, _viewPositionLocation, position, ShaderUniformDataType.Vec3);
    }

    /// <summary>
    /// The warm light of a shot (issue #853): everything drawn from now on within <see cref="MuzzleBlast.LightReach"/> of
    /// <paramref name="position"/> gets <paramref name="strength"/> (0..1, 0 = no light) of its own colour in warm gold, falling
    /// off in coarse steps. Set it once per frame before the world is drawn, 0 when nothing was fired.
    /// </summary>
    public void SetMuzzleLight(Vector3 position, float strength)
    {
        _muzzleLight = new Vector4(position, Math.Max(0f, strength));
        Raylib.SetShaderValue(Shader, _muzzleLightLocation, _muzzleLight, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// The warm light of a bullet strike in stone (issue #858): like <see cref="SetMuzzleLight"/>, within
    /// <see cref="BulletStrike.LightReach"/> of <paramref name="position"/>. Set it once per frame before the world is drawn,
    /// strength 0 when no strike shines.
    /// </summary>
    public void SetStrikeLight(Vector3 position, float strength)
    {
        _strikeLight = new Vector4(position, Math.Max(0f, strength));
        Raylib.SetShaderValue(Shader, _strikeLightLocation, _strikeLight, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// The fixed lights of the level (issue #1409) as they shine at <paramref name="tick"/>, for everything drawn from now
    /// on. Set it once per frame before the world is drawn and switch it off after (<see cref="ClearRoomLights"/>). Pass the
    /// level as everything in the world sees it (closed doors are walls), so no light goes through a closed door.
    /// </summary>
    public void SetRoomLights(Level level, long tick)
    {
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _roomLightsLocation, _roomLightTextures.Bind(level, tick) ? 1 : 0, ShaderUniformDataType.Int);
    }

    /// <summary>Switches the fixed lights off again, for pictures that are not the world (the HUD's turning weapons).</summary>
    public void ClearRoomLights()
    {
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _roomLightsLocation, 0, ShaderUniformDataType.Int);
    }

    /// <summary>
    /// The moss, earth, soot and water of <paramref name="level"/> (issue #1545) on everything of stone drawn from now on -
    /// what is stone says its texture (<see cref="StoneTexture"/>), so figures, doors and props stay clean. Set it once per
    /// frame before the world is drawn and switch it off after (<see cref="ClearSurfaceLayers"/>). In a level without any
    /// layer it does nothing at all.
    /// </summary>
    public void SetSurfaceLayers(Level level) => SwitchSurfaceLayers(_surfaceLayerTextures.Bind(level));

    /// <summary>Switches the layers off again, for pictures that are not the world.</summary>
    public void ClearSurfaceLayers() => SwitchSurfaceLayers(false);

    private void SwitchSurfaceLayers(bool on)
    {
        if (on != _surfaceLayers)
        {
            Rlgl.DrawRenderBatchActive();
            Raylib.SetShaderValue(Shader, _surfaceLayersLocation, on ? 1 : 0, ShaderUniformDataType.Int);
            _surfaceLayers = on;
        }
    }

    /// <summary>
    /// How much of the fixed lights what is drawn next takes: <paramref name="share"/> of it (1: all), with at least
    /// <paramref name="wrap"/> for surfaces that do not face a light. A candle stand right under its own flames takes less
    /// (trial piece #1419: share 0.4, wrap 0.7). Set it back to 1 and 0 afterwards.
    /// </summary>
    public void SetRoomLightShare(float share, float wrap = 0f)
    {
        Rlgl.DrawRenderBatchActive();
        _roomShare = share;
        Raylib.SetShaderValue(Shader, _roomShareLocation, share, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(Shader, _roomWrapLocation, wrap, ShaderUniformDataType.Float);
    }

    /// <summary>
    /// Switches the light of the shot and the light of a strike off for what is drawn next (the muzzle blast and the strike's
    /// own sparks must show their palette colour, not be lit by their own light); <see cref="ResumeMuzzleLight"/> brings both
    /// back. Flush the draw batch before and after.
    /// </summary>
    public void SuspendMuzzleLight()
    {
        Raylib.SetShaderValue(Shader, _muzzleLightLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(Shader, _strikeLightLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(Shader, _roomShareLocation, 0f, ShaderUniformDataType.Float);
    }

    /// <summary>Brings back the lights set by <see cref="SetMuzzleLight"/> and <see cref="SetStrikeLight"/> after <see cref="SuspendMuzzleLight"/>.</summary>
    public void ResumeMuzzleLight()
    {
        Raylib.SetShaderValue(Shader, _muzzleLightLocation, _muzzleLight, ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(Shader, _strikeLightLocation, _strikeLight, ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(Shader, _roomShareLocation, _roomShare, ShaderUniformDataType.Float);
    }

    /// <summary>
    /// Starts drawing figures (boxes from <see cref="ShadedBox"/>) with lantern light and fog, like the level.
    /// Their corners are already in world positions, so the model matrix is set to "no change" (identity).
    /// </summary>
    public void BeginFigures()
    {
        Raylib.BeginShaderMode(Shader);
        Raylib.SetShaderValueMatrix(Shader, Raylib.GetShaderLocation(Shader, "matModel"), Matrix4x4.Identity);
        Raylib.SetShaderValue(Shader, Raylib.GetShaderLocation(Shader, "colDiffuse"), Vector4.One, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// Lets what is drawn next flash: its surface is blended toward <paramref name="color"/> by
    /// <paramref name="amount"/> (0..1, 0 = no flash) before shading, lantern and fog. Used by models, whose colour comes
    /// from a texture and cannot simply be swapped like the colour of a box.
    /// </summary>
    public void SetFlash(Color color, float amount)
    {
        // Raylib collects triangles and sends them to the graphics card later; a value set now would also apply to
        // triangles collected before. So draw those first.
        Rlgl.DrawRenderBatchActive();
        var value = new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, Math.Clamp(amount, 0f, 1f));
        Raylib.SetShaderValue(Shader, _flashLocation, value, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// Lets what is drawn next shine by itself (issue #480): the lantern never makes it darker than
    /// <paramref name="amount"/> (0..1, 0 = lit as usual); the fog still covers it far away.
    /// </summary>
    public void SetGlow(float amount)
    {
        // As with the flash: triangles collected before must not get the new value.
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _glowLocation, Math.Clamp(amount, 0f, 1f), ShaderUniformDataType.Float);
    }

    /// <summary>
    /// Lets what is drawn next show a dot pattern of two colours (issue #775): where the 4 x 4 pattern of the small picture
    /// lies below <paramref name="share"/> (0..1, 0 = no pattern), the surface takes <paramref name="color"/>, unshaded;
    /// elsewhere its own colour. Pinned to the pixels of the picture, like the pattern of the picture variants.
    /// </summary>
    public void SetPattern(Color color, float share)
    {
        // As with the flash: triangles collected before must not get the new value.
        Rlgl.DrawRenderBatchActive();
        var value = new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, Math.Clamp(share, 0f, 1f));
        Raylib.SetShaderValue(Shader, _patternLocation, value, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// Lets the dots of the pattern (<see cref="SetPattern"/>) alternate between the pattern's colour and
    /// <paramref name="alt"/> (issue #890, the outline of Marked and Leech): after <paramref name="pattern"/> stripes or a
    /// checker pinned to the pixels of the picture (<see cref="OutlineLook.IsAlt"/>), the stripes wandered on by
    /// <paramref name="phase"/>. <see cref="ClearOutlinePattern"/> switches it off again.
    /// </summary>
    public void SetOutlinePattern(Color alt, OutlinePattern pattern, int phase)
    {
        // As with the flash: triangles collected before must not get the new value.
        Rlgl.DrawRenderBatchActive();
        var mode = pattern == OutlinePattern.Stripes ? 1f : 2f;
        Raylib.SetShaderValue(Shader, _patternAltLocation, new Vector4(alt.R / 255f, alt.G / 255f, alt.B / 255f, mode), ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(Shader, _patternPhaseLocation, phase, ShaderUniformDataType.Int);
    }

    /// <summary>Switches the second colour of the pattern off (<see cref="SetOutlinePattern"/>).</summary>
    public void ClearOutlinePattern()
    {
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _patternAltLocation, Vector4.Zero, ShaderUniformDataType.Vec4);
    }

    /// <summary>
    /// Draws of what comes next only the dots of its pattern (<see cref="SetPattern"/>) and leaves out the pixels between
    /// them, so what lies behind shows there (issue #825, the glow of loot on the floor). Switch it off again afterwards.
    /// </summary>
    public void SetPatternOnly(bool on)
    {
        // As with the flash: triangles collected before must not get the new value.
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _patternOnlyLocation, on ? 1 : 0, ShaderUniformDataType.Int);
    }

    /// <summary>
    /// Lets what is drawn next fall apart (issue #1546, a dead body): <paramref name="share"/> of its pixels (0..1) are
    /// left out after the 4 x 4 pattern of the small picture. 0 draws as without it; set it back afterwards.
    /// </summary>
    public void SetDissolve(float share)
    {
        // As with the flash: triangles collected before must not get the new value.
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _dissolveLocation, Math.Clamp(share, 0f, 1f), ShaderUniformDataType.Float);
    }

    /// <summary>
    /// Draws what comes next see-through (issue #609), still lit, fogged and in the picture variant like everything else:
    /// the shader keeps the alpha of the colour, the colour is blended over what lies behind, the picture's alpha stays
    /// (<see cref="KeepPictureAlpha"/>), and nothing writes the depth, so soft things do not cut holes into one another.
    /// Call between BeginFigures and EndFigures, after everything solid, as <c>using var seeThrough = shader.BeginSeeThrough();</c>:
    /// the end of the scope goes back to solid drawing, so the end cannot be forgotten.
    /// </summary>
    public SeeThroughScope BeginSeeThrough()
    {
        // As with the flash: triangles collected before must stay solid.
        Rlgl.DrawRenderBatchActive();
        Raylib.SetShaderValue(Shader, _seeThroughLocation, 1, ShaderUniformDataType.Int);
        KeepPictureAlpha.Begin();
        Rlgl.DisableDepthMask();
        return new SeeThroughScope(this);
    }

    /// <summary>The see-through drawing begun by <see cref="BeginSeeThrough"/>; disposing it goes back to solid drawing.</summary>
    internal readonly struct SeeThroughScope(LevelShader shader) : IDisposable
    {
        public void Dispose() => shader.EndSeeThrough();
    }

    // Back to solid drawing.
    private void EndSeeThrough()
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        KeepPictureAlpha.End();
        Raylib.SetShaderValue(Shader, _seeThroughLocation, 0, ShaderUniformDataType.Int);
    }

    /// <summary>Ends drawing figures.</summary>
    public void EndFigures() => Raylib.EndShaderMode();

    public void Dispose()
    {
        _roomLightTextures.Dispose();
        _surfaceLayerTextures.Dispose();
        Raylib.UnloadShader(Shader);
    }

    private void SetFloat(string name, float value) =>
        Raylib.SetShaderValue(Shader, Raylib.GetShaderLocation(Shader, name), value, ShaderUniformDataType.Float);

    private void SetInt(string name, int value) =>
        Raylib.SetShaderValue(Shader, Raylib.GetShaderLocation(Shader, name), value, ShaderUniformDataType.Int);

    private void SetVector3(string name, Vector3 value) =>
        Raylib.SetShaderValue(Shader, Raylib.GetShaderLocation(Shader, name), value, ShaderUniformDataType.Vec3);

    private static Vector3 ToVector3(Color color) => new(color.R / 255f, color.G / 255f, color.B / 255f);
}
