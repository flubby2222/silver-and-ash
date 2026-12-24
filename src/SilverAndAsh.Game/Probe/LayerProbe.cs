using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE #1528, not for main: the shots of the moss and earth probe. The environment variable SA_SHOTS names a file with
/// one shot per line: name|eye|target|moss|style|earth (eye and target "x,y,z" or "-" to keep the scene's own camera).
/// SA_MOSS, SA_STYLE and SA_EARTH set the layer for a bench run, SA_INFO prints where things stand.
/// </summary>
internal static class LayerProbe
{
    internal sealed record Shot(string Name, Vector3? Eye, Vector3? Target, float Moss, int Style, float Earth);

    /// <summary>The camera of the shot being taken, instead of the player's (null: the player's).</summary>
    public static (Vector3 Eye, Vector3 Target)? Camera { get; set; }

    /// <summary>The layer as last asked for.</summary>
    public static (float Moss, int Style, float Earth) Layer { get; set; } = (Number("SA_MOSS"), (int)Number("SA_STYLE"), Number("SA_EARTH"));

    /// <summary>Set by the world painter: switches the layer for what is drawn next.</summary>
    public static Action<bool> Blocks { get; set; } = _ => { };

    public static IReadOnlyList<Shot> Shots()
    {
        var path = Environment.GetEnvironmentVariable("SA_SHOTS");
        if (string.IsNullOrEmpty(path))
        {
            return [];
        }

        return [.. File.ReadAllLines(path).Where(line => line.Trim().Length > 0 && !line.StartsWith('#')).Select(Parse)];
    }

    public static void Describe(Core.Gameplay.GameWorld world, Vector3 eye)
    {
        if (Environment.GetEnvironmentVariable("SA_INFO") is null)
        {
            return;
        }

        var level = world.LevelAsBuilt;
        Console.WriteLine($"eye {eye}");
        foreach (var column in level.Columns)
        {
            Console.WriteLine($"level column {column}");
        }

        foreach (var column in world.Showroom?.Columns ?? [])
        {
            Console.WriteLine($"showroom column {column}");
        }

        Console.WriteLine($"stairs {world.Stairs?.Position}");
        var (cx, cz) = ((int)(eye.X / Level.CellSize), (int)(eye.Z / Level.CellSize));
        for (var z = Math.Max(0, cz - 12); z < Math.Min(level.Depth, cz + 13); z++)
        {
            var line = string.Empty;
            for (var x = Math.Max(0, cx - 12); x < Math.Min(level.Width, cx + 13); x++)
            {
                var cell = level[x, z];
                line += cell.IsSolid ? "#" : x == cx && z == cz ? "P" : cell.FloorHeight > 0.01f ? "^" : cell.FloorHeight < -0.01f ? "v" : ".";
            }

            Console.WriteLine($"{z,3} (from x={Math.Max(0, cx - 12)}) {line}");
        }
    }

    private static float Number(string name) =>
        float.TryParse(Environment.GetEnvironmentVariable(name), CultureInfo.InvariantCulture, out var value) ? value : 0f;

    private static Shot Parse(string line)
    {
        var fields = line.Trim().Split('|');
        return new Shot(
            fields[0], Point(fields[1]), Point(fields[2]),
            float.Parse(fields[3], CultureInfo.InvariantCulture), int.Parse(fields[4], CultureInfo.InvariantCulture),
            float.Parse(fields[5], CultureInfo.InvariantCulture));
    }

    private static Vector3? Point(string text)
    {
        if (text == "-")
        {
            return null;
        }

        var n = text.Split(',').Select(part => float.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3(n[0], n[1], n[2]);
    }
}
