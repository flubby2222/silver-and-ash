using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// All values that shape how the game LOOKS, in one place (the counterpart to Core's Balance,
/// which shapes how it FEELS). Decided with comparison pictures in milestone v0.3.
/// </summary>
internal static class LookSettings
{
    /// <summary>
    /// Height of the picture the 3D world is drawn into (then scaled up with hard pixel edges). Its width follows the
    /// shape of the window (<see cref="SilverAndAsh.Core.Presentation.PictureWidth"/>, issue #350): 854 at 16:9.
    /// </summary>
    public const int RenderHeight = CameraFrame.PictureHeight;

    /// <summary>Dark violet-black that everything fades into with distance.</summary>
    public static readonly Color FogColor = new(16, 11, 20, 255);

    /// <summary>Background colour of the 3D world - the fog colour, so the end of the view has no hard edge.</summary>
    public static readonly Color BackgroundColor = FogColor;

    /// <summary>Distance in metres where the fog begins.</summary>
    public const float FogStart = 3.25f;

    /// <summary>
    /// Distance in metres where only fog is left. Also the range of the player's lantern.
    /// 30 % further than the first 14 m: with dash and dodge the player is fast and needs to see further ahead.
    /// </summary>
    public const float FogEnd = CameraFrame.FogEnd;

    /// <summary>Lantern brightness far away (0..1). Close by it is 1.</summary>
    public const float LanternMinimum = 0.35f;

    /// <summary>Colour of the bars when the window is narrower than 5:4 or wider than 32:9 (PictureWidth, issue #350).</summary>
    public static readonly Color BarColor = Color.Black;

    /// <summary>Vertical field of view of the camera in degrees - Core's, so tests of the photos count with it too.</summary>
    public const float FieldOfViewDegrees = CameraFrame.FieldOfViewDegrees;

    /// <summary>Base colours of the surfaces before shading.</summary>
    public static readonly Color WallColor = new(122, 104, 112, 255);
    public static readonly Color FloorColor = new(84, 72, 78, 255);
    public static readonly Color CeilingColor = new(64, 56, 66, 255);

    /// <summary>
    /// Flat shading: brightness factor per facing direction (1 = full base colour).
    /// Different values for the four wall directions make corners and edges visible without lines.
    /// </summary>
    public const float FloorBrightness = 0.9f;
    public const float CeilingBrightness = 0.55f;
    public const float WallFacingPlusXBrightness = 1.0f;
    public const float WallFacingMinusXBrightness = 0.62f;
    public const float WallFacingPlusZBrightness = 0.82f;
    public const float WallFacingMinusZBrightness = 0.72f;
}
