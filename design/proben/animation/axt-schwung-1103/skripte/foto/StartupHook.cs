// Picture tool only (issue #1103): adds film scenes of the hunter's axe to the running hidden photo process without
// touching a source file (after design/proben/grafik/jagdaxt-1448/foto of #1448). Loaded with
// DOTNET_STARTUP_HOOKS=<absolute path of AxtSzenen.dll>. One picture per tick (60 a second):
//   --clip axe-quick    rest, one quick strike into the air, rest
//   --clip axe-charged  rest, the axe drawn back until full and held a moment, let go, rest
//   --clip axe-hit      one quick strike into a ghoul 1.6 m away (the hands' clock holds on the hit)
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
    }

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
