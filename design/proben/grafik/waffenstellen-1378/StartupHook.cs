// Nur Bildwerkzeug, NICHT fuer main: ersetzt im laufenden (verborgenen) Clip-Prozess einen Clip durch "crossbow-cycle"
// (Armbrust: Gehen mit Vierteldrehung, Schuss, Nachladen), ohne eine Quelldatei anzufassen. Core hat dafuer keinen Clip.
// Aufruf: DOTNET_STARTUP_HOOKS=<Film.dll> SilverAndAsh.Game.exe --clip blade-quick --hidden --window 854x480 --out <neuer Ordner>
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    public static void Initialize() => Film.Add();
}

internal static class Film
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    public static void Add()
    {
        var all = MotionScenes.All;
        var items = all as IList<MotionScene> is { IsReadOnly: false } direct ? direct
            : all.GetType().GetFields(Hidden).Select(f => f.GetValue(all)).OfType<IList<MotionScene>>().First();
        var index = Enumerable.Range(0, items.Count).First(i => items[i].Name == "blade-quick");
        items[index] = new MotionScene("blade-quick", "crossbow: walk, shot, reload", Build);
    }

    private static PhotoSetup Build(PhotoStudio studio)
    {
        var world = studio.Arena('D', 8);
        var equip = typeof(Player).GetMethod("Equip", Hidden, [typeof(int), typeof(WeaponKind)])!;
        equip.Invoke(world.Player, [0, WeaponKind.StakeCrossbow]);
        var look = typeof(Player).GetMethod("Look", Hidden)!;
        const int rest = 12, walk = 60, shot = rest + walk + 24, reload = shot + 30;
        var turn = MathF.PI / 2f / ControlSettings.MouseSensitivity / walk;
        return new PhotoSetup(world)
        {
            Ticks = reload + 180 + 30,
            Input = tick =>
            {
                // Die erste Haelfte dreht zur Seitenwand hin, die zweite zurueck zur Puppe.
                var walking = tick > rest && tick <= rest + walk;
                if (walking)
                {
                    var sign = tick <= rest + (walk / 2) ? 1f : -1f;
                    look.Invoke(world.Player, [PlayerInput.None with { Look = new Vector2(sign * turn, 0f) }, 1f]);
                }

                return PlayerInput.None with
                {
                    Move = walking ? Vector2.UnitY : Vector2.Zero,
                    Shoot = tick == shot,
                    Reload = tick == reload,
                };
            },
        };
    }
}
