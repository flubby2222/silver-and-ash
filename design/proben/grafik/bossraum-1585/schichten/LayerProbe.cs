using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE #1585, not for main: where moss and earth grow and where soot and water stain the walls. The room trial
/// (tools/raumprobe) fills the lists; the shader part is schichten.glsl.
/// </summary>
internal static class LayerProbe
{
    private const int Most = 32;                 // SPOTS in schichten.glsl
    private static readonly List<Vector4> SpotAt = [], SpotWhat = [], StainAt = [], StainWhat = [];
    private static Shader _shader;
    private static Texture2D _map;

    /// <summary>Lines "spot x y z reach moss earth lift" and "stain x y z length nx nz width kind", in world metres.</summary>
    public static void Set(IEnumerable<string> lines)
    {
        foreach (var list in (List<Vector4>[])[SpotAt, SpotWhat, StainAt, StainWhat])
        {
            list.Clear();
        }

        foreach (var line in lines)
        {
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var n = words[1..].Select(word => float.Parse(word, CultureInfo.InvariantCulture)).ToArray();
            var (at, what) = words[0] == "spot" ? (SpotAt, SpotWhat) : (StainAt, StainWhat);
            at.Add(new Vector4(n[0], n[1], n[2], n[3]));
            what.Add(words[0] == "spot" ? new Vector4(n[4], n[5], n[6], 0f) : new Vector4(n[4], n[5], n[6], n[7]));
        }

        if (SpotAt.Count > Most || StainAt.Count > Most)
        {
            throw new InvalidOperationException($"{SpotAt.Count} spots and {StainAt.Count} stains, at most {Most} each.");
        }
    }

    /// <summary>Switches the layers for what is drawn next: on for stone, off for everything else.</summary>
    public static void Blocks(bool on)
    {
        Rlgl.DrawRenderBatchActive();
        Number("layerOn", on && SpotAt.Count + StainAt.Count > 0 ? 1 : 0);
    }

    /// <summary>The small map of the level the shader reads (floor height, solid, column on a corner) and the lists.</summary>
    public static void SetLevel(Shader shader, Level level)
    {
        _shader = shader;
        if (_map.Id != 0)
        {
            Raylib.UnloadTexture(_map);
        }

        var image = Raylib.GenImageColor(level.Width, level.Depth, Color.Black);
        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                var height = (byte)Math.Clamp(MathF.Round((level[x, z].FloorHeight + 8f) * 16f), 0f, 255f);
                var column = level.Columns.Any(each => (int)MathF.Round(each.X / Level.CellSize) == x && (int)MathF.Round(each.Z / Level.CellSize) == z);
                Raylib.ImageDrawPixel(ref image, x, z, new Color(height, level[x, z].IsSolid ? (byte)255 : (byte)0, column ? (byte)255 : (byte)0, (byte)255));
            }
        }

        _map = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(_map, TextureFilter.Point);
        Rlgl.ActiveTextureSlot(11);                 // above the material maps raylib binds and unbinds itself
        Rlgl.EnableTexture(_map.Id);
        Rlgl.ActiveTextureSlot(0);
        Number("levelMap", 11);
        Number("mossStyle", 0);
        Number("spotCount", SpotAt.Count);
        Number("stainCount", StainAt.Count);
        foreach (var (name, list) in ((string, List<Vector4>)[])[("spotAt", SpotAt), ("spotWhat", SpotWhat), ("stainAt", StainAt), ("stainWhat", StainWhat)])
        {
            if (list.Count > 0)
            {
                Raylib.SetShaderValueV(shader, Raylib.GetShaderLocation(shader, name), list.ToArray(), ShaderUniformDataType.Vec4, list.Count);
            }
        }
    }

    private static void Number(string name, int value) =>
        Raylib.SetShaderValue(_shader, Raylib.GetShaderLocation(_shader, name), value, ShaderUniformDataType.Int);
}
