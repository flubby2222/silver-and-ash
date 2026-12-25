// Film tool for listening tests (issues #1565, #1582, #1587, #1589): adds sound scenes to a hidden clip run without
// touching a source file, loaded with DOTNET_STARTUP_HOOKS=<Hoerfilm.dll> (same technique as issue #1540). The scenes
// run under the normal rules of the game. After every tick the game's own SoundCues say what plays ("CUE ..."), so
// hoerfilm.py puts exactly the game's files, volumes and sides on the ticks where the game would play them; the events
// are printed too ("EV ..."), for sounds the game does not have yet.
using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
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
        clips.Add(new MotionScene("hf-pistole", "pistol, two shots", studio => Shots(studio, null, 0, 8, [20, 80], 140), 1));
        clips.Add(new MotionScene("hf-gewehr", "rifle, three shots", studio => Shots(studio, WeaponKind.Rifle, 1, 10, [30, 126, 222], 300), 1));
        clips.Add(new MotionScene("hf-gewehr-paar", "rifle, one shot, then two at its own cooldown", studio => Shots(studio, WeaponKind.Rifle, 1, 10, [20, 150, 235], 320), 1));
        clips.Add(new MotionScene("hf-donner", "blunderbuss, three shots with reloads", studio => Shots(studio, WeaponKind.Blunderbuss, 2, 6, [30, 90, 220, 280, 410], 480), 1));
        clips.Add(new MotionScene("hf-silber", "walking over single coins, then over many", Silver, 1));
        clips.Add(new MotionScene("hf-level", "a blade swing fills the experience bar", LevelUpScene, 1));
        clips.Add(new MotionScene("hf-truhe", "a chest opens and reveals a legendary piece", ChestScene, 1));
        clips.Add(new MotionScene("hf-gorm", "Gorm comes and strikes, the player shoots back", GormScene, 1));
    }

    private static List<T> Backing<T>(IReadOnlyList<T> wrapper)
    {
        if (wrapper is List<T> direct) return direct;
        var field = wrapper.GetType().GetFields(Hidden).Single(f => typeof(IList<T>).IsAssignableFrom(f.FieldType));
        return (List<T>)field.GetValue(wrapper)!;
    }

    public static void Put(object target, string property, object value) =>
        target.GetType().GetProperty(property, Hidden)!.SetValue(target, value);

    // Runs the scene's input, then reports events and the game's sound cues after every tick.
    public static PhotoSetup Reported(GameWorld world, int ticks, Func<int, PlayerInput> input)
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

                return false;
            },
        };
    }

    private static PhotoSetup Shots(PhotoStudio studio, WeaponKind? kind, int slot, int metres, int[] at, int ticks)
    {
        var world = studio.Arena('D', metres);
        if (kind is { } weapon)
        {
            typeof(Player).GetMethod("Equip", Hidden, [typeof(int), typeof(WeaponKind)])!.Invoke(world.Player, [slot, weapon]);
            world.Tick(PlayerInput.None with { SelectSlot = slot });
        }

        return Reported(world, ticks, t => PlayerInput.None with { Shoot = at.Contains(t) });
    }

    // Coins in a line on the floor: four single ones far apart, then fourteen close together. The player walks over them.
    private static PhotoSetup Silver(PhotoStudio studio)
    {
        var world = studio.Arena('D', 16);
        var player = world.Player;
        var target = world.Targets.Single().Body.Position;
        var forward = Vector3.Normalize(new Vector3(target.X - player.Position.X, 0f, target.Z - player.Position.Z));
        var drop = typeof(GameWorld).GetMethods(Hidden).Single(m => m.Name == "Drop" && m.GetParameters().Length == 3);
        var kind = Enum.Parse(drop.GetParameters()[0].ParameterType, "Silver");
        var dropped = false;
        var from = player.Position;
        var places = new List<float>();
        for (var i = 0; i < 4; i++) places.Add(2.0f + (1.4f * i));
        for (var i = 0; i < 14; i++) places.Add(8.4f + (0.32f * i));
        return Reported(world, 320, t =>
        {
            if (!dropped)
            {
                dropped = true;
                foreach (var metres in places)
                {
                    drop.Invoke(world, [kind, 3, from + (forward * metres)]);
                }
            }

            PhotoStudio.Face(player, player.EyePosition + (forward * 3f) + new Vector3(0f, -1.6f, 0f));
            var walking = t >= 40 && Vector3.Dot(player.Position - from, forward) < 13.4f;
            return PlayerInput.None with { Move = walking ? new Vector2(0f, 1f) : Vector2.Zero };
        });
    }

    // The chest is opened before the first picture; lid, light and reveal run in the clip.
    private static PhotoSetup ChestScene(PhotoStudio studio)
    {
        var world = studio.ChestRevealing(ItemTier.Vampiric, -Chest.TotalOpeningTicks(false));
        var ticks = Chest.TotalOpeningTicks(false) + ChestReveal.TotalTicks(ItemTier.Vampiric) + 60;
        return Reported(world, ticks, _ => PlayerInput.None);
    }

    // Gorm's fight from the player's place, who cannot die and shoots now and then.
    private static PhotoSetup GormScene(PhotoStudio studio)
    {
        var world = studio.BeforeGorm(6f, 100000);
        var player = world.Player;
        return Reported(world, 780, t =>
        {
            if (world.Gorm is { } gorm)
            {
                PhotoStudio.Face(player, gorm.Position + new Vector3(0f, 1.6f, 0f));
            }

            return PlayerInput.None with { Shoot = t > 60 && t % 100 == 0 };
        });
    }

    // One blade swing kills a ghoul whose experience fills the bar: level up, then the skill point, as the game times them.
    private static PhotoSetup LevelUpScene(PhotoStudio studio)
    {
        var world = studio.ArenaStrongGhoul(4);
        var player = world.Player;
        var ghoul = world.Ghouls[0];
        var toPlayer = Vector3.Normalize(player.Position - ghoul.Position);
        var held = player.Position - (toPlayer * 1.7f);
        while ((player.Level + 1) % studio.Balance.Skills.LevelsPerPoint != 0)
        {
            Put(player, "Level", player.Level + 1);
        }

        Put(player, "Experience", player.ExperienceToNextLevel - 1);
        return Reported(world, 390, t =>
        {
            if (t <= 40 && !ghoul.IsDead)
            {
                Put(ghoul, "Position", held);
                Put(ghoul, "Velocity", Vector3.Zero);
            }

            PhotoStudio.Face(player, held + new Vector3(0f, 0.8f, 0f));
            if (t == 39) Put(ghoul, "Health", 1);
            return PlayerInput.None with { Melee = t == 40 };
        });
    }
}
