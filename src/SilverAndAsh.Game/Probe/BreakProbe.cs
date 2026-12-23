using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using SilverAndAsh.Core;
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

    // Ticks filmed after the last attack.
    private const int After = 96;

    // Ticks between two blows of one film: more than the blade needs to be ready again (24) and the pistol (42).
    private const int TableGap = 60;
    private const int CrateGap = 72;

    // Where the player aims, in the prop's own space (+x is the player's right, +z faces the player).
    internal static readonly Vector3 Middle = new(0f, 0.72f, 0.3f);
    private static readonly Vector3 LeftLeg = new(-0.55f, 0.36f, 0.3f);
    private static readonly Vector3 RightTrestle = new(0.55f, 0.36f, 0.3f);
    private static readonly Vector3 BigCrate = new(-0.36f, 0.34f, 0.35f);
    private static readonly Vector3 SideCrate = new(0.34f, 0.32f, 0.33f);
    private static readonly Vector3 TopCrate = new(-0.38f, 0.93f, 0.2f);
    private static readonly Vector3 FallenCrate = new(-1.15f, 0.28f, 0.18f);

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
            if (prop is "tisch")
            {
                AddTable(scenes);
                continue;
            }

            if (prop is "kistenstapel")
            {
                AddCrates(scenes);
                continue;
            }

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

    // Three blows until it breaks: the first two each leave their harm where they land.
    private static void AddTable(List<MotionScene> scenes)
    {
        var blade = new BreakConfig("tisch", 2f, Melee: true) { Aims = [Middle, LeftLeg, Middle], Gap = TableGap };
        var gun = new BreakConfig("tisch", 2f, Melee: false) { Aims = [RightTrestle, Middle, Middle], Gap = TableGap };
        scenes.Add(Scene("tisch-melee-2m", blade));
        scenes.Add(Scene("tisch-shot-2m", gun));
        scenes.Add(Scene("tisch-slow", blade, frameEvery: 1));
        scenes.Add(Scene("ref-tisch-melee-2m", blade with { Reference = true }));
        scenes.Add(Scene("ref-tisch-shot-2m", gun with { Reference = true }));
    }

    // a: the top crate first, then the others. b: the carrying one first, the top one falls whole and is broken after.
    private static void AddCrates(List<MotionScene> scenes)
    {
        var a = new BreakConfig("kistenstapel", 2f, Melee: true) { Aims = [TopCrate, SideCrate, BigCrate], Gap = CrateGap };
        var b = a with { Aims = [BigCrate, FallenCrate, SideCrate] };
        scenes.Add(Scene("kisten-a", a));
        scenes.Add(Scene("kisten-b", b));
        scenes.Add(Scene("kisten-b-slow", a with { Aims = [BigCrate] }, frameEvery: 1));
        scenes.Add(Scene("ref-kisten-a", a with { Reference = true }));
    }

    // PROBE (issue #1464): a scene of its own with a given number of ticks, filming every tick.
    internal static MotionScene SmokeScene(string name, BreakConfig config, int ticks)
    {
        var scene = Scene(name, config, 1);
        return new MotionScene(name, "probe: " + name, studio => scene.Build(studio) with { Ticks = ticks }, 1);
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
            var blows = config.Aims?.Count ?? 1;
            PhotoStudio.Face(world.Player, AimAt(config, at, 0));
            return new PhotoSetup(world)
            {
                Ticks = Rest + After + ((blows - 1) * config.Gap),
                Input = tick =>
                {
                    var attack = tick >= Rest && (tick - Rest) % Math.Max(1, config.Gap) == 0 && (tick - Rest) / Math.Max(1, config.Gap) < blows;
                    var input = config.Melee ? PlayerInput.None with { Melee = attack } : PlayerInput.None with { Shoot = attack };
                    return input with { Look = Turn(world.Player, AimAt(config, at, tick)) };
                },
            };
        }, frameEvery);

    // The point looked at in `tick`: the aim of the next blow, reached by an even turn that ends well before it.
    private static Vector3 AimAt(BreakConfig config, Vector3 at, int tick)
    {
        // The prop is turned by pi: its own +x and +z point the other way in the world.
        static Vector3 World(Vector3 at, Vector3 local) => at + new Vector3(-local.X, local.Y, -local.Z);
        if (config.Aims is not { } aims)
        {
            return at + new Vector3(0f, config.LookHeight, 0f);
        }

        var next = Math.Clamp((tick - Rest + config.Gap - 1) / config.Gap, 0, aims.Count - 1);
        if (next == 0)
        {
            return World(at, aims[0]);
        }

        // Between the blows: rest a moment on what was hit, then turn to the next.
        var since = tick - Rest - ((next - 1) * config.Gap);
        var u = Math.Clamp((since - (config.Gap - 30f)) / 20f, 0f, 1f);
        return World(at, Vector3.Lerp(aims[next - 1], aims[next], u * u * (3f - (2f * u))));
    }

    // The mouse movement that turns the player's view onto a point.
    private static Vector2 Turn(Player player, Vector3 point)
    {
        var to = point - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
        return new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity;
    }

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
    /// <summary>One blow after the other, each aimed at its point of the prop; null: a single blow at its middle.</summary>
    public IReadOnlyList<Vector3>? Aims { get; init; }

    /// <summary>Ticks from one blow to the next.</summary>
    public int Gap { get; init; } = 60;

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
