// Picture tool only (issue #1448): adds photo and film scenes of the hunter's axe to the running hidden photo process,
// without touching a source file. Loaded with DOTNET_STARTUP_HOOKS=<absolute path of AxtSzenen.dll>.
//   --photo axe-windup  the axe fully wound up          --photo axe-ground  the axe lying as loot, 1.2 m away
//   --clip  axe-strike  rest, one quick strike, one charged strike, rest (60 pictures per second)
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
        var photos = Backing(PhotoScenes.All);
        photos.Add(new PhotoScene("axe-windup", "the axe fully wound up", studio =>
        {
            var setup = PhotoScenes.Find("axe-swing-04")!.Build(studio);
            return setup with
            {
                Ticks = 600,
                Input = _ => PlayerInput.None with { Melee = true },
                StopWhen = world => world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f },
            };
        }));
        photos.Add(new PhotoScene("axe-ground", "the axe lying as loot", studio =>
        {
            var hall = typeof(PhotoScenes).Assembly.GetType("SilverAndAsh.Core.Photos.LootShimmerScenes")!.GetMethod("Hall", Hidden)!;
            Func<int, int, char?> plain = (_, _) => null;
            var world = (GameWorld)hall.Invoke(null, [studio, 1.2f, 0.35f, new[] { new ExhibitWeapon(WeaponKind.HuntersAxe, default) }, Array.Empty<ExhibitItem>(), plain])!;
            return new PhotoSetup(world) { Ticks = int.Parse(Environment.GetEnvironmentVariable("AXT_TICKS") ?? "60", System.Globalization.CultureInfo.InvariantCulture), ShowsOnlyTheWorld = true };
        }));
        Backing(MotionScenes.All).Add(new MotionScene("axe-strike", "a quick and a charged strike", studio =>
        {
            var setup = PhotoScenes.Find("axe-swing-04")!.Build(studio);
            var world = setup.World;
            var full = -1;
            return setup with
            {
                Ticks = 240,
                StopWhen = null,
                Input = tick =>
                {
                    if (full < 0 && tick > 90 && world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f })
                    {
                        full = tick;
                    }

                    return PlayerInput.None with { Melee = tick == 24 || (tick >= 90 && (full < 0 || tick < full + 12)) };
                },
            };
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
