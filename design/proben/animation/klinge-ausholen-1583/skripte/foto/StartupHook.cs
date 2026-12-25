// Picture tool only (issue #1583): film scenes of the silver blade for the hidden photo process, after the hook of the
// hunter's axe (design/proben/animation/axt-schwung-1103/runde5/skripte/foto). One picture per tick (60 a second).
// DOTNET_STARTUP_HOOKS=<absolute path of KlingenSzenen.dll>
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    public static void Initialize() => KlingenSzenen.Add();
}

internal static class KlingenSzenen
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add()
    {
        Backing(MotionScenes.All).Clear();   // so that --clip all takes only these: loading the game costs more than a scene
        // Rest, quick stab, rest, charge (1 s) held 24 ticks, charged stab, rest: nothing there.
        Scene("stab-air", 210, s => s.Arena('D', 10), tick => new(Tap(tick, 20) || Held(tick, 72, 156)));
        // Two quick stabs, then a charged one into a strong ghoul 2 m away.
        Scene("stab-hit", 210, Standing, tick => new(Tap(tick, 6) || Tap(tick, 44) || Held(tick, 84, 156)));
        Scene("stab-half", 110, s => s.Arena('D', 10), tick => new(Held(tick, 10, 40)));
        Scene("stab-run", 170, s => s.Arena('G', 10), tick => new(Held(tick, 10, 90), Forward: tick is > 5 and < 100));
        Scene("stab-jump", 140, s => s.Arena('G', 6), tick => new(Held(tick, 4, 84), Jump: tick is > 50 and < 60));
        Scene("stab-up", 130, s => Look(s.Arena('G', 10), 55f), tick => new(Held(tick, 4, 80)));
        Scene("stab-down", 130, s => Look(s.Arena('G', 4), -38f), tick => new(Held(tick, 4, 80)));
        Scene("stab-wall", 190, s => { var w = s.Arena('G', 10); PhotoStudio.Face(w.Player, w.Player.EyePosition - (w.Player.View.Forward * 5f)); return w; },
            tick => new(Held(tick, 60, 144), Forward: true));
        Scene("stab-turn", 170, s => s.Arena('D', 10), tick => new(Held(tick, 10, 90), Turn: tick is > 20 and < 110 ? 1.5f : 0f));
        Scene("stab-switch", 110, s => s.Arena('D', 10), tick => new(Held(tick, 4, 74)), (world, tick) =>
        {
            if (tick == 60) { Equip(world, WeaponKind.HuntersAxe); }
            if (tick == 80) { Equip(world, WeaponKind.SilverBlade); }
        });
    }

    private readonly record struct Do(bool Melee, bool Forward = false, bool Jump = false, float Turn = 0f);

    private static bool Tap(int tick, int at) => tick == at;

    private static bool Held(int tick, int from, int until) => tick >= from && tick < until;

    private static GameWorld Look(GameWorld world, float degrees)
    {
        var ahead = world.Player.View.FlatForward;
        PhotoStudio.Face(world.Player, world.Player.EyePosition + ahead + (System.Numerics.Vector3.UnitY * MathF.Tan(degrees * MathF.PI / 180f)));
        return world;
    }

    // EquipMelee is internal to Core.
    private static void Equip(GameWorld world, WeaponKind weapon) =>
        world.Player.GetType().GetMethod("EquipMelee", Hidden)!.Invoke(world.Player, [weapon, null]);

    // The ghoul stands still and does not strike back, so that the film shows the stabs and nothing else.
    private static GameWorld Standing(PhotoStudio studio)
    {
        var balance = studio.WithStrongGhouls();
        return studio.Arena('G', 2, balance: balance with { Ghoul = balance.Ghoul with { Speed = 0.01f, AttackReach = 0.01f } });
    }

    private static void Scene(string name, int ticks, Func<PhotoStudio, GameWorld> build, Func<int, Do> act, Action<GameWorld, int>? before = null) =>
        Wanted(new MotionScene(name, name, studio =>
        {
            var world = build(studio);
            Equip(world, WeaponKind.SilverBlade);
            return new PhotoSetup(world)
            {
                Ticks = ticks,
                Input = tick =>
                {
                    before?.Invoke(world, tick);
                    var a = act(tick);
                    if (a.Turn != 0f)
                    {
                        var f = world.Player.View.Forward;
                        var r = a.Turn * MathF.PI / 180f;
                        PhotoStudio.Face(world.Player, world.Player.EyePosition + System.Numerics.Vector3.TransformNormal(f, System.Numerics.Matrix4x4.CreateRotationY(r)));
                    }

                    return PlayerInput.None with { Melee = a.Melee, Jump = a.Jump, Move = new(0f, a.Forward ? 1f : 0f) };
                },
            };
        }, 1));

    // KLINGE_SZENEN: names of the scenes to take, separated by commas; not set: all of them.
    private static void Wanted(MotionScene scene)
    {
        if (Environment.GetEnvironmentVariable("KLINGE_SZENEN") is not { Length: > 0 } names || names.Split(',').Contains(scene.Name))
        {
            Backing(MotionScenes.All).Add(scene);
        }
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper) =>
        wrapper as List<T> ?? (List<T>)wrapper.GetType().GetFields(Hidden).Single(f => f.FieldType == typeof(List<T>)).GetValue(wrapper)!;
}
