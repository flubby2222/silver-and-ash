using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Game.Probe;

/// <summary>
/// PROBE ONLY, not for main (issue #1449): the film scenes of the breaking props (barrel, urn, pumpkin). No game rules -
/// a swing or a shot merely starts the picture of the break. Switched on with the environment variable
/// <c>SILVER_BREAK_PROBE</c>; then <c>--clip</c> films these scenes instead of the normal ones.
/// </summary>
internal static class BreakProbe
{
    /// <summary>Ticks before the attack.</summary>
    public const int Rest = 12;

    // Ticks filmed after the attack.
    private const int After = 96;

    private static readonly string[] Props = ["fass", "urne", "kuerbis", "eimer", "tisch", "stuhl", "kistenstapel"];

    private static readonly ConditionalWeakTable<GameWorld, BreakConfig> Configs = [];

    public static bool Active => Environment.GetEnvironmentVariable("SILVER_BREAK_PROBE") is { Length: > 0 };

    public static IReadOnlyList<MotionScene> Scenes()
    {
        var scenes = new List<MotionScene>();

        // The variable may name the props to film ("eimer,tisch"); anything else films all.
        var wanted = (Environment.GetEnvironmentVariable("SILVER_BREAK_PROBE") ?? "").Split(',');
        var props = Props.Where(wanted.Contains).ToArray();
        foreach (var prop in props.Length > 0 ? props : Props)
        {
            scenes.Add(Scene($"{prop}-melee-2m", new BreakConfig(prop, 2f, Melee: true)));
            scenes.Add(Scene($"{prop}-shot-2m", new BreakConfig(prop, 2f, Melee: false)));
            scenes.Add(Scene($"{prop}-shot-10m", new BreakConfig(prop, 10f, Melee: false)));
            scenes.Add(Scene($"{prop}-slow", new BreakConfig(prop, 2f, Melee: true), frameEvery: 1));

            // References for measuring only: already broken from the first picture, same inputs.
            scenes.Add(Scene($"ref-{prop}-melee-2m", new BreakConfig(prop, 2f, Melee: true, Reference: true)));
            scenes.Add(Scene($"ref-{prop}-shot-2m", new BreakConfig(prop, 2f, Melee: false, Reference: true)));
        }

        return scenes;
    }

    /// <summary>The view for <paramref name="world"/> if one of these scenes built it, else null.</summary>
    public static BreakPropView? ViewFor(GameWorld world) =>
        Configs.TryGetValue(world, out var config) ? new BreakPropView(config, PropPosition(world, config)) : null;

    private static MotionScene Scene(string name, BreakConfig config, int frameEvery = 2) =>
        new(name, "probe: " + name, studio =>
        {
            var world = new GameWorld(LevelParser.Parse(Hall((int)config.Metres)), PhotoStudio.Seed, studio.Balance);
            Configs.Add(world, config);
            var at = PropPosition(world, config);
            PhotoStudio.Face(world.Player, at + new Vector3(0f, config.LookHeight, 0f));
            return new PhotoSetup(world)
            {
                Ticks = Rest + After,
                Input = tick => config.Melee
                    ? PlayerInput.None with { Melee = tick == Rest }
                    : PlayerInput.None with { Shoot = tick == Rest },
            };
        }, frameEvery);

    // The prop stands straight ahead of the player (the hall's +z), config.Metres away.
    private static Vector3 PropPosition(GameWorld world, BreakConfig config)
    {
        var player = world.Player.Body.Position;
        return new Vector3(player.X, player.Y, player.Z + config.Metres);
    }

    // A bare hall like the photo studio's arena, without a figure.
    private static string Hall(int metres)
    {
        const int Width = 9;
        const int PlayerRow = 2;
        var depth = PlayerRow + (metres / (int)Level.CellSize) + 4;
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                text.Append(x == 0 || z == 0 || x == Width - 1 || z == depth - 1 ? '#'
                    : x == Width / 2 && z == PlayerRow ? 'P' : '.');
            }

            text.Append('\n');
        }

        return text.ToString();
    }
}

/// <summary>One scene: which prop, how far, hit by the blade or a shot; <paramref name="Reference"/>: broken from the start.</summary>
internal sealed record BreakConfig(string Prop, float Metres, bool Melee, bool Reference = false)
{
    public float LookHeight => Prop switch
    {
        "fass" => 0.5f,
        "urne" => 0.32f,
        "eimer" => 0.2f,
        "tisch" => 0.34f,
        "stuhl" => 0.36f,
        "kistenstapel" => 0.46f,
        _ => 0.24f,
    };
}
