// Picture tool only (issue #1540): adds three motion scenes to a hidden clip run without touching a source file,
// loaded with DOTNET_STARTUP_HOOKS=<Kombo.dll> (same technique as design/proben/grafik/combo-hud-1017). All fights run
// under the normal rules of the game; every event of every tick is printed ("EV <tick> <name> ..."), so film.py can
// put the sounds on the ticks where the game really produces them.
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

internal class StartupHook
{
    public static void Initialize() => Kombo.Add();
}

internal static class Kombo
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add()
    {
        var clips = Backing(MotionScenes.All);
        clips.Add(new MotionScene("kombo-drei", "one blade swing, three ghouls down", Three, 1));
        clips.Add(new MotionScene("kombo-hand", "pistol, then knife: the combo of both hands", Twin, 1));
        clips.Add(new MotionScene("kombo-zehn", "ten combos of both hands in a row", Ten, 1));
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType));
        return (List<T>)field.GetValue(wrapper)!;
    }

    private static void Put(object target, string property, object value) =>
        target.GetType().GetProperty(property, Hidden)!.SetValue(target, value);

    private static void Face(Player player, Vector3 at) => PhotoStudio.Face(player, at);

    private static void Print(GameWorld world, int tick)
    {
        foreach (var e in world.Events)
        {
            var more = e switch
            {
                GhoulHit hit => $" {hit.GhoulId} {hit.Damage} {(hit.Critical ? "CRIT" : "-")}",
                TargetHitBy by => $" {by.Weapon} {(by.Hard ? "hard" : "-")}",
                _ => "",
            };
            Console.WriteLine($"EV {tick} {e.GetType().Name}{more}");
        }
    }

    // Three ghouls held close together in front of the player, one swing of the blade: all three die of it.
    private const float Spacing = 0.5f;

    private static PhotoSetup Three(PhotoStudio studio)
    {
        var world = studio.ArenaTriple('G', 4);
        var ghouls = world.Ghouls.ToList();
        var middle = ghouls[1].Position;
        var side = Vector3.Normalize(ghouls[0].Position - middle);
        var toPlayer = Vector3.Normalize(world.Player.Position - middle);
        var held = world.Player.Position - (toPlayer * 1.9f);
        var tick = 0;
        return new PhotoSetup(world)
        {
            Ticks = 140,
            Input = t =>
            {
                tick = t;
                if (t <= 40)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        Put(ghouls[i], "Position", held + (side * Spacing * (1 - i)));
                        Put(ghouls[i], "Velocity", Vector3.Zero);
                    }
                }

                Face(world.Player, held + new Vector3(0f, 0.8f, 0f));
                if (t == 40)
                {
                    foreach (var ghoul in ghouls) Put(ghoul, "Health", 1);
                }

                return PlayerInput.None with { Melee = t == 40 };
            },
            StopWhen = w =>
            {
                Print(w, tick);
                return false;
            },
        };
    }

    private static Vector3 Middle(Ghoul ghoul) => ghoul.Position + new Vector3(0f, 0.75f, 0f);

    // A pistol shot on the ghoul as it runs in, then the knife as soon as it is in reach - both inside the combo window.
    private static PhotoSetup Twin(PhotoStudio studio)
    {
        var world = studio.ArenaStrongGhoul(6);
        var ghoul = world.Ghouls[0];
        var tick = 0;
        var shot = -1;
        var swung = -1;
        return new PhotoSetup(world)
        {
            Ticks = 120,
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
                Print(w, tick);
                return false;
            },
        };
    }

    // Ten combos in a row on a ghoul held just outside its own reach: five times pistol then blade, five times blade
    // then pistol. Health and magazine are topped up so that the run is not cut short.
    public const int Start = 20;
    public const int Step = 44;
    public const int Second = 14;

    private static PhotoSetup Ten(PhotoStudio studio)
    {
        var world = studio.ArenaStrongGhoul(4);
        var ghoul = world.Ghouls[0];
        var full = ghoul.Health;
        var toPlayer = Vector3.Normalize(world.Player.Position - ghoul.Position);
        var held = world.Player.Position - (toPlayer * 2.1f);
        var tick = 0;
        return new PhotoSetup(world)
        {
            Ticks = Start + (10 * Step) + 50,
            Input = t =>
            {
                tick = t;
                Put(ghoul, "Position", held);
                Put(ghoul, "Velocity", Vector3.Zero);
                Face(world.Player, held + new Vector3(0f, 0.4f, 0f));
                // Topped up before every pair, so that the bar drops with each hit and the ghoul never dies.
                if (t >= Start && (t - Start) % Step == Step - 4) Put(ghoul, "Health", full);
                Put(world.Player.Ranged.Magazine!, "Rounds", world.Player.Ranged.Magazine!.Size);

                var pair = t >= Start ? (t - Start) / Step : -1;
                var at = t >= Start ? (t - Start) % Step : -1;
                var first = pair is >= 0 and < 10 && at == 0;
                var second = pair is >= 0 and < 10 && at == Second;
                var meleeCompletes = pair < 5;
                var shoot = meleeCompletes ? first : second;
                var melee = meleeCompletes ? second : first;
                return PlayerInput.None with { Shoot = shoot, Melee = melee };
            },
            StopWhen = w =>
            {
                Print(w, tick);
                return false;
            },
        };
    }
}
