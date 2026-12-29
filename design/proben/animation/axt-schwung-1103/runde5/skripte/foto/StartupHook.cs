// Picture tool only (issue #1103): adds film scenes of the hunter's axe to the running hidden photo process without
// touching a source file (after design/proben/grafik/jagdaxt-1448/foto of #1448). Loaded with
// DOTNET_STARTUP_HOOKS=<absolute path of AxtSzenen.dll>. One picture per tick (60 a second):
//   --clip axe-quick    rest, one quick strike into the air, rest
//   --clip axe-charged  rest, the axe drawn back until full and held a moment, let go, rest
//   --clip axe-hit      one quick strike into a ghoul 1.6 m away (the hands' clock holds on the hit)
// Round 5: axe-kill (charged, the ghoul dies at the start of the swing), axe-run (walking into a ghoul), axe-jump, axe-up,
// axe-down (looking up and down), axe-wall (0.35 m before a wall), axe-switch (the blade taken in the middle of the
// strike), axe-strong (the stronger ghoul), axe-gorm (three strikes), axe-air (nothing there, bare hall).
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    public static void Initialize() => AxtSzenen.Add();
}

internal static class AxtSzenen
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add()
    {
        Backing(MotionScenes.All).Add(new MotionScene("axe-quick", "a quick strike", studio =>
        {
            var setup = PhotoScenes.Find("axe-swing-04")!.Build(studio);
            return setup with { Ticks = 80, StopWhen = null, Input = tick => PlayerInput.None with { Melee = tick == 20 } };
        }, 1));
        Backing(MotionScenes.All).Add(new MotionScene("axe-charged", "a charged strike", studio =>
        {
            var setup = PhotoScenes.Find("axe-swing-04")!.Build(studio);
            return setup with { Ticks = 170, StopWhen = null, Input = tick => PlayerInput.None with { Melee = tick >= 10 && tick < 110 } };
        }, 1));
        Backing(MotionScenes.All).Add(new MotionScene("axe-hit", "a quick strike into a ghoul", studio =>
        {
            var world = studio.Arena('G', 2);
            // EquipMelee is internal to Core.
            world.Player.GetType().GetMethod("EquipMelee", Hidden)!.Invoke(world.Player, [WeaponKind.HuntersAxe, null]);
            return new PhotoSetup(world) { Ticks = 70, Input = tick => PlayerInput.None with { Melee = tick == 6 } };
        }, 1));
        Scene("axe-kill", 170, studio => studio.Arena('G', 2), Hold(10, 110));
        Scene("axe-run", 80, studio => studio.Arena('G', 6), tick => PlayerInput.None with { Move = new(0f, tick < 40 ? 1f : 0f), Melee = tick == 18 });
        Scene("axe-jump", 90, studio => studio.Arena('G', 4), tick => PlayerInput.None with { Move = new(0f, 1f), Jump = tick is > 3 and < 20, Melee = tick == 14 });
        Scene("axe-up", 70, studio => Look(studio.Arena('G', 10), 55f), Tap(6));
        Scene("axe-down", 70, studio => Look(studio.Arena('G', 2), -38f), Tap(6));
        Scene("axe-air", 70, studio => studio.Arena('G', 14), Tap(6));
        Scene("axe-strong", 130, studio => studio.ArenaStrongGhoul(2), Tap(6, 62));
        Scene("axe-gorm", 190, studio => studio.BeforeGorm(2.4f), Tap(6, 62, 118));
        Scene("axe-wall", 70, studio => { var w = studio.Arena('G', 10); PhotoStudio.Face(w.Player, w.Player.EyePosition - (w.Player.View.Forward * 5f)); return w; },
            tick => PlayerInput.None with { Move = new(0f, 1f), Melee = tick == 40 }, 110);
        Scene("axe-switch", 70, studio => studio.Arena('G', 2), Tap(6), 0, (world, tick) =>
        {
            if (tick == 18)
            {
                Equip(world, WeaponKind.SilverBlade);
            }
        });
    }

    private static Func<int, PlayerInput> Tap(params int[] at) => tick => PlayerInput.None with { Melee = at.Contains(tick) };

    private static Func<int, PlayerInput> Hold(int from, int until) => tick => PlayerInput.None with { Melee = tick >= from && tick < until };

    private static GameWorld Look(GameWorld world, float degrees)
    {
        var eye = world.Player.EyePosition;
        var ahead = world.Player.View.FlatForward;
        PhotoStudio.Face(world.Player, eye + ahead + (System.Numerics.Vector3.UnitY * MathF.Tan(degrees * MathF.PI / 180f)));
        return world;
    }

    // EquipMelee is internal to Core.
    private static void Equip(GameWorld world, WeaponKind weapon) =>
        world.Player.GetType().GetMethod("EquipMelee", Hidden)!.Invoke(world.Player, [weapon, null]);

    private static void Scene(
        string name, int ticks, Func<PhotoStudio, GameWorld> build, Func<int, PlayerInput> input, int longer = 0, Action<GameWorld, int>? before = null) =>
        Backing(MotionScenes.All).Add(new MotionScene(name, name, studio =>
        {
            var world = build(studio);
            Equip(world, WeaponKind.HuntersAxe);
            return new PhotoSetup(world)
            {
                Ticks = Math.Max(ticks, longer),
                Input = tick =>
                {
                    before?.Invoke(world, tick);
                    return input(tick);
                },
            };
        }, 1));

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct)
        {
            return direct;
        }

        var field = wrapper.GetType().GetFields(Hidden).Single(f => f.FieldType == typeof(List<T>));
        return (List<T>)field.GetValue(wrapper)!;
    }
}
