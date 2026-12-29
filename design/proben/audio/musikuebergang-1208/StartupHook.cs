// Scenes for the transition listening test (issue #1208), loaded with DOTNET_STARTUP_HOOKS into a hidden clip run
// (technique of issues #1540 and #1565, tools/audio/hoerfilm on chore/klaenge-spieltest-0140). No source file of the game
// is changed. After every tick the game's own SoundCues say what plays ("CUE ..."), and the events are printed ("EV ..."),
// so film.py can lay the game's sounds and the music on the ticks where the fight really begins and ends.
using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;

internal class StartupHook
{
    public static void Initialize() => Scenes.Add();
}

internal static class Scenes
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Add()
    {
        var clips = Backing(MotionScenes.All);
        clips.Add(new MotionScene("mu-ruhe", "a corridor, slow steps, nothing happens", Calm, 2));
        clips.Add(new MotionScene("mu-kampf", "a combat room: the fight, then silence in the room", Fight, 2));
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType));
        return (List<T>)field.GetValue(wrapper)!;
    }

    private static object Get(object target, string property) =>
        target.GetType().GetProperty(property, Hidden)!.GetValue(target)!;

    // IEnemy is internal and some enemies implement parts of it explicitly: read through the interface.
    private static bool Is(object enemy, string property) =>
        (bool)typeof(GameWorld).Assembly.GetType("SilverAndAsh.Core.Gameplay.IEnemy", true)!.GetProperty(property)!.GetValue(enemy)!;

    private static PhotoSetup Calm(PhotoStudio studio)
    {
        var world = studio.InRoom(RoomKind.Corridor);
        return Reported(world, 240, t => PlayerInput.None with { Move = t > 30 ? new Vector2(0f, 0.35f) : Vector2.Zero }, _ => false);
    }

    private static PhotoSetup Fight(PhotoStudio studio)
    {
        var world = studio.InRoom(RoomKind.Combat);
        var player = world.Player;
        var health = typeof(Player).GetProperty("Health", Hidden)!;
        var full = (int)health.GetValue(player)!;
        var allDeadAt = -1;
        var tick = 0;

        List<Vector3> Living() => ((IEnumerable)Get(world, "Enemies")).Cast<object>()
            .Where(e => !Is(e, "IsDead") && !Is(e, "IsHidden"))
            .Select(e => ((ITarget)e).Body.Position)
            .Where(p => Vector3.Distance(p, player.Position) < 40f).ToList();   // nur die Gegner dieses Raums

        PlayerInput Input(int t)
        {
            tick = t;
            health.SetValue(player, full);
            var living = Living();
            if (living.Count == 0)
            {
                if (t > 600 && allDeadAt < 0)
                {
                    allDeadAt = t;
                    Console.WriteLine($"ALLDEAD {t}");
                }

                return PlayerInput.None with { Move = allDeadAt >= 0 && t > allDeadAt + 90 ? new Vector2(0f, 0.18f) : Vector2.Zero };
            }

            var nearest = living.OrderBy(p => Vector3.DistanceSquared(p, player.Position)).First();
            var far = Vector3.Distance(nearest, player.Position);
            PhotoStudio.Face(player, nearest + new Vector3(0f, 0.9f, 0f));
            return PlayerInput.None with
            {
                Shoot = t > 150 && t % 55 == 0 && far > 2.2f,
                Melee = t > 110 && far <= 2.2f && t % 38 == 0,
                Move = (far > 6f && t > 200) || (far > 2f && t > 520) ? new Vector2(0f, 0.7f) : Vector2.Zero,
            };
        }

        return Reported(world, 2400, Input, _ => allDeadAt >= 0 && tick >= allDeadAt + (19 * 60));
    }

    // Runs the scene's input, then reports events and the game's sound cues after every tick.
    private static PhotoSetup Reported(GameWorld world, int ticks, Func<int, PlayerInput> input, Func<GameWorld, bool> stop)
    {
        var cues = new SoundCues(1);
        var tick = 0;
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = t =>
            {
                tick = t;
                return input(t);
            },
            StopWhen = w =>
            {
                foreach (var e in w.Events)
                {
                    Console.WriteLine($"EV {tick} {e.GetType().Name}");
                }

                foreach (var cue in cues.For(w, SoundPack.Default, SoundListener.Of(w.Player)))
                {
                    Console.WriteLine(string.Create(Inv, $"CUE {tick} {cue.Kind} {cue.File} {cue.Volume:0.0000} {cue.Pan:0.0000} {(cue.Stop ? 1 : 0)}"));
                }

                return stop(w);
            },
        };
    }
}
