// Picture tool only (issue #1017): adds two motion scenes to the running, hidden clip process without touching a source
// file, loaded with DOTNET_STARTUP_HOOKS=<Kampf.dll>. Both are real fights under the normal rules: the game itself
// decides when the combo of both hands strikes (critical knife hit after a pistol shot) and when three ghouls die from
// one blunderbuss shot. The ticks of those moments are printed ("COMBO <tick>", "REAP <tick> <kills>").
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    public static void Initialize() => Kampf.Add();
}

internal static class Kampf
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add()
    {
        var clips = Backing(MotionScenes.All);
        clips.Add(new MotionScene("kampf-twin", "pistol, then knife: the combo of both hands", Twin, 1));
        clips.Add(new MotionScene("kampf-reap", "one blunderbuss shot, three ghouls down", Reap, 1));
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType));
        return (List<T>)field.GetValue(wrapper)!;
    }

    private static void Put(object target, string property, object value) => target.GetType().GetProperty(property, Hidden)!.SetValue(target, value);

    private static void Face(Player player, Vector3 at) => PhotoStudio.Face(player, at);

    private static Vector3 Middle(Ghoul ghoul) => ghoul.Position + new Vector3(0f, 1.05f, 0f);

    // A point of the world in pixels of a 1920x1080 picture (vertical field of view 70 degrees), camera aimed at aim.
    private static string Screen(Player player, Vector3 aim, Vector3 point)
    {
        var forward = Vector3.Normalize(aim - player.EyePosition);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var up = Vector3.Cross(right, forward);
        var v = point - player.EyePosition;
        var f = 540f / MathF.Tan(35f * MathF.PI / 180f);
        var depth = Vector3.Dot(v, forward);
        return FormattableString.Invariant($"{960 + (f * Vector3.Dot(v, right) / depth):F0} {540 - (f * Vector3.Dot(v, up) / depth):F0}");
    }

    // A pistol shot on the ghoul as it runs in, then the knife as soon as it is in reach - both inside the combo window.
    private static PhotoSetup Twin(PhotoStudio studio)
    {
        var world = studio.ArenaStrongGhoul(6);
        var ghoul = world.Ghouls[0];
        var tick = 0;
        var shot = -1;
        var swung = -1;
        var health = ghoul.Health;
        return new PhotoSetup(world)
        {
            Ticks = 200,
            Input = t =>
            {
                tick = t;
                Face(world.Player, Middle(ghoul));
                var near = Vector3.Distance(ghoul.Position, world.Player.Position);
                var shoot = shot < 0 && near < 4.4f && !ghoul.IsDead;
                if (shoot) shot = t;
                var melee = shot >= 0 && swung < 0 && t > shot + 12 && near < 2.2f && !ghoul.IsDead;
                if (melee) swung = t;
                return PlayerInput.None with { Shoot = shoot, Melee = melee };
            },
            StopWhen = w =>
            {
                Console.WriteLine(FormattableString.Invariant($"D {tick + 1} {Vector3.Distance(ghoul.Position, world.Player.Position):F3}"));
                if (ghoul.Health < health)
                {
                    Console.WriteLine($"HIT {tick + 1} {health}->{ghoul.Health}");
                    health = ghoul.Health;
                }

                return false;
            },
        };
    }

    // Three ghouls close together, the blunderbuss chosen, one shot: all three die of it.
    private const float Spacing = 0.55f;

    private static PhotoSetup Reap(PhotoStudio studio)
    {
        var world = studio.ArenaTriple('G', 6);
        var equip = typeof(Player).GetMethod("Equip", Hidden, [typeof(int), typeof(WeaponKind)])!;
        equip.Invoke(world.Player, [1, WeaponKind.Rifle]);
        equip.Invoke(world.Player, [2, WeaponKind.Blunderbuss]);
        var ghouls = world.Ghouls.ToList();
        var middle = ghouls[1].Position;
        var side = Vector3.Normalize(ghouls[0].Position - middle);
        var fired = -1;
        var dead = 0;
        var tick = 0;
        return new PhotoSetup(world)
        {
            Ticks = 200,
            Input = t =>
            {
                tick = t;
                // Held close together in front of the player until the shot: the spread of one blast reaches all three.
                if (fired < 0)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        Put(ghouls[i], "Position", middle + (side * Spacing * (1 - i)) + new Vector3(0f, 0f, -2.2f));
                        Put(ghouls[i], "Velocity", Vector3.Zero);
                    }
                }

                Face(world.Player, ghouls[1].Position + new Vector3(0f, 0.8f, 0f));
                if (t == 40)
                {
                    foreach (var ghoul in ghouls) Put(ghoul, "Health", 1);
                    fired = t;
                }

                return PlayerInput.None with { SelectSlot = t == 0 ? 2 : null, Shoot = t == 40 };
            },
            StopWhen = w =>
            {
                if (tick + 1 == 41)
                {
                    for (var i = 0; i < 3; i++) Console.WriteLine($"SCREEN {i} {Screen(world.Player, ghouls[1].Position + new Vector3(0f, 0.8f, 0f), ghouls[i].Position + new Vector3(0f, 0.5f, 0f))}");
                }

                var now = ghouls.Count(g => g.IsDead);
                if (now != dead)
                {
                    Console.WriteLine($"DEAD {tick + 1} {now}");
                    dead = now;
                }

                return false;
            },
        };
    }
}
