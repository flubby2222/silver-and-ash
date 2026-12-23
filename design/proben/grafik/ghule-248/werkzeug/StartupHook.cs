// Picture tool only (issue #248): adds photo scenes and clips of the ghouls with a free camera to the running, hidden
// photo process, without touching a source file. Loaded with DOTNET_STARTUP_HOOKS=<Nah.dll>. The camera is the player,
// put where the picture needs him; the ghoul goes for a second, unseen player (the decoy) in front of it.
// NAH_SCENES="name,n|s,rest|windup|strike,azimuthDeg,distance,lookHeight,eyeHeight;..." (azimuth 0 = straight in front of it).
// Clips: ghul-film-<n|s>-<seite|vorn> (crawl, blow, death).
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;

internal class StartupHook
{
    public static void Initialize() => Nah.Add(Environment.GetEnvironmentVariable("NAH_SCENES") ?? "");
}

internal static class Nah
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    public static void Add(string spec)
    {
        var list = Backing(PhotoScenes.All);
        foreach (var entry in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = entry.Split(',');
            var v = p.Skip(3).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            list.Add(new PhotoScene(p[0], "a ghoul with a free camera", studio => Still(studio, p[1] == "s", p[2], v[0], v[1], v[2], v[3], v.Length > 4 ? v[4] : 0f)));
        }

        var clips = Backing(MotionScenes.All);
        foreach (var strong in new[] { false, true })
        {
            foreach (var front in new[] { false, true })
            {
                clips.Add(new MotionScene($"ghul-film-{(strong ? "s" : "n")}-{(front ? "vorn" : "seite")}", "crawl, blow, death", studio => Film(studio, strong, front)));
            }
        }
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType));
        return (List<T>)field.GetValue(wrapper)!;
    }

    private static void Set(object target, string field, object? value) => target.GetType().GetField(field, Hidden)!.SetValue(target, value);

    private static void Put(object target, string property, object value) => target.GetType().GetProperty(property, Hidden)!.SetValue(target, value);

    private static readonly MethodInfo Place = typeof(Player).GetMethod("PlaceAt", Hidden)!;

    private static Player Decoy(GameWorld world, Ghoul ghoul, Vector3 at)
    {
        var decoy = new Player(world.Level, new Random(1));
        Place.Invoke(decoy, [at]);
        Set(ghoul, "_target", decoy);
        Set(ghoul, "_alerted", true);
        Put(ghoul, "State", GhoulState.Chasing);
        return decoy;
    }

    private static void Look(GameWorld world, Vector3 at, float azimuth, float distance, float lookHeight, float eyeHeight, Vector3 facing)
    {
        var right = new Vector3(facing.Z, 0f, -facing.X);
        var a = azimuth * MathF.PI / 180f;
        var direction = (facing * MathF.Cos(a)) + (right * MathF.Sin(a));
        var feet = at + (direction * distance) + new Vector3(0f, eyeHeight - BodySizes.Player.EyeHeight, 0f);
        Place.Invoke(world.Player, [feet]);
        PhotoStudio.Face(world.Player, at + new Vector3(0f, lookHeight, 0f));
    }

    private static PhotoSetup Still(PhotoStudio studio, bool strong, string pose, float azimuth, float distance, float lookHeight, float eyeHeight, float ahead)
    {
        var world = strong ? studio.ArenaStrongGhoul(10) : studio.Arena('G', 10);
        var ghoul = world.Ghouls[0];
        var start = ghoul.Position;
        var facing = Vector3.Normalize((world.Player.Position - start) with { Y = 0f });
        if (pose != "rest") Decoy(world, ghoul, start + (facing * 1.5f));
        return new PhotoSetup(world)
        {
            ShowsOnlyTheWorld = true,
            Ticks = 200,
            StopWhen = w =>
            {
                var there = pose switch
                {
                    "rest" => true,
                    "windup" => ghoul is { State: GhoulState.WindingUp, WindUpProgress: >= 0.7f },
                    _ => ghoul.State == GhoulState.Recovering,
                };
                if (!there) return false;
                if (pose == "rest")
                {
                    Put(ghoul, "Position", start);
                    Put(ghoul, "State", GhoulState.Lurking);
                    Put(ghoul, "Velocity", Vector3.Zero);
                }

                Put(ghoul, "Facing", facing);
                Look(w, ghoul.Position + (facing * ahead), azimuth, distance, lookHeight, eyeHeight, facing);
                return true;
            },
        };
    }

    private static PhotoSetup Film(PhotoStudio studio, bool strong, bool front)
    {
        var world = strong ? studio.ArenaStrongGhoul(10) : studio.Arena('G', 10);
        var ghoul = world.Ghouls[0];
        var start = ghoul.Position;
        var facing = Vector3.Normalize((world.Player.Position - start) with { Y = 0f });
        var size = strong ? 1.25f : 1f;
        Decoy(world, ghoul, start + (facing * 6.4f));
        var blows = 0;
        var last = GhoulState.Chasing;
        var after = 0;
        void Camera()
        {
            var middle = front ? start + (facing * 4.9f) : ghoul.Position;
            Look(world, middle, front ? 18f : 72f, front ? 1.8f * size : 1.8f * size, front ? 0.35f * size : -0.05f * size, front ? 1.2f * size : 0.9f * size, facing);
        }

        Camera();
        return new PhotoSetup(world)
        {
            ShowsOnlyTheWorld = true,
            Ticks = 330,
            Input = _ =>
            {
                Camera();
                if (ghoul.State == GhoulState.Recovering && last != GhoulState.Recovering) blows++;
                last = ghoul.State;
                // After the second blow the camera fires a real pistol shot at it, with one point of health left: only a
                // death inside the tick reaches the view, which then lets the ghoul collapse.
                if (blows < 2 || ghoul.IsDead || ++after < 24) return SilverAndAsh.Core.Input.PlayerInput.None;
                Put(ghoul, "Health", 1);
                return SilverAndAsh.Core.Input.PlayerInput.None with { Shoot = after == 24 };
            },
        };
    }
}
