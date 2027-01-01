using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Audio;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1851: in the pause menu picture and sound of the world stand, and go on from exactly there. The frames here run in
/// the order of the game loop (the game itself has no tests of its own: <see cref="PauseWiringSourceTests"/> reads that it
/// does the same), with the real world, accumulator, hit-stop and counter zoom and the frame times of a fast monitor.
/// </summary>
public class PauseStandsStillTests
{
    private const float Frame = 1f / 144f;
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    /// <summary>What a drawn frame showed: the moment of the world, the clock of the pictures, the counter zoom, the hit-stop.</summary>
    private sealed record Shown(long Tick, float Alpha, float Clock, float Zoom, float WeaponSeconds);

    private sealed class Loop
    {
        private readonly TickAccumulator _accumulator = new();
        private readonly StandingPicture _picture = new();
        private float _clock;
        private bool _interact = true;

        public Loop(ItemTier tier = ItemTier.Vampiric)
        {
            World = ChestRevealSoundTests.World(locked: false, tier);
        }

        public GameWorld World { get; }

        public HitStop HitStop { get; } = new(0, HitStopSettings.Default);

        public CounterZoom Zoom { get; } = new(0);

        /// <summary>The frames drawn without the menu, in order.</summary>
        public List<Shown> Live { get; } = [];

        /// <summary>The frames drawn with the menu open.</summary>
        public int DrawnInPause { get; private set; }

        /// <summary>The last picture on the screen.</summary>
        public Shown? Screen { get; private set; }

        public void Run(bool menuOpen, int width = 1280, GameSettings? settings = null, float frame = Frame)
        {
            var pictureSeconds = StandingPicture.Seconds(menuOpen, frame);
            _clock += pictureSeconds;
            for (var ticks = _accumulator.Advance(frame, pictureStands: menuOpen); ticks > 0; ticks--)
            {
                World.Tick((_interact ? PressF : PlayerInput.None) with { Paused = menuOpen });
                _interact &= menuOpen;
            }

            if (_picture.Draws(menuOpen, World, width, 720, settings ?? new GameSettings()))
            {
                HitStop.Step(pictureSeconds);
                Zoom.Step(pictureSeconds);
                Screen = new Shown(World.Ticks, _accumulator.Alpha, _clock, Zoom.Magnification, HitStop.WeaponSeconds);
                if (menuOpen)
                {
                    DrawnInPause++;
                }
                else
                {
                    Live.Add(Screen);
                }
            }
        }

        public void Hit()
        {
            HitStop.OnEvent(new TargetHitBy(7, 0, Weapon.Blade));
            Zoom.OnEvent(new CounterLanded(7, 0, default, default, default));
        }
    }

    // `pauses`: after how many live frames the menu opens, and for how many frames.
    private static Loop Play(int frames, params (int After, int Length)[] pauses)
    {
        var loop = new Loop();
        for (var live = 0; live < frames; live++)
        {
            foreach (var (_, length) in pauses.Where(pause => pause.After == live))
            {
                for (var i = 0; i < length; i++)
                {
                    loop.Run(menuOpen: true);
                }
            }

            if (live == 300)
            {
                loop.Hit();
            }

            loop.Run(menuOpen: false);
        }

        return loop;
    }

    [Fact]
    public void In_the_middle_of_a_chest_reveal_nothing_of_the_world_is_drawn_anew()
    {
        var loop = Play(200);   // the chest is open and its reveal runs
        var before = loop.Screen;
        var ticks = loop.World.Ticks;
        Assert.True(loop.World.Chests[0].IsLidOpen);
        Assert.Contains(loop.World.EquipmentDrops, drop => drop.IsRevealing);

        for (var i = 0; i < 600; i++)
        {
            loop.Run(menuOpen: true);
        }

        Assert.Equal(0, loop.DrawnInPause);
        Assert.Same(before, loop.Screen);
        Assert.Equal(ticks, loop.World.Ticks);
    }

    [Fact]
    public void A_pause_mid_reveal_goes_on_exactly_where_it_stood() =>
        Assert.Equal(Play(600).Live, Play(600, (200, 977)).Live);

    [Fact]
    public void A_pause_in_the_middle_of_hit_stop_and_counter_zoom_goes_on_exactly_where_it_stood()
    {
        var whole = Play(360);
        var paused = Play(360, (302, 500));

        Assert.Equal(0f, whole.Live[301].WeaponSeconds);          // held by the hit
        Assert.True(whole.Live[301].Zoom > 1.01f);                // and the counter's zoom is on its way
        Assert.Equal(whole.Live, paused.Live);
    }

    [Fact]
    public void Opening_and_closing_the_menu_many_times_in_a_row_loses_no_time()
    {
        var pauses = Enumerable.Range(0, 60).Select(i => (After: 280 + i, Length: 1 + (i % 2))).ToArray();

        Assert.Equal(Play(420).Live, Play(420, pauses).Live);
    }

    [Fact]
    public void Losing_the_window_pauses_the_picture_in_the_same_way()
    {
        var whole = Play(500);
        var loop = new Loop();
        var menuOpen = false;
        for (var live = 0; live < 500; live++)
        {
            if (live == 200)
            {
                menuOpen = FocusPause.MenuOpen(menuOpen, windowFocused: false);
                Assert.True(menuOpen);
                for (var i = 0; i < 100; i++)
                {
                    loop.Run(menuOpen, frame: 0.1f);   // in the background the frames are long
                }

                menuOpen = FocusPause.MenuOpen(menuOpen, windowFocused: true);
                Assert.True(menuOpen);   // stays open until it is closed
                menuOpen = false;
            }

            if (live == 300)
            {
                loop.Hit();
            }

            loop.Run(menuOpen);
        }

        Assert.Equal(whole.Live, loop.Live);
    }

    [Fact]
    public void Another_window_size_setting_or_world_draws_the_standing_picture_once_more()
    {
        var picture = new StandingPicture();
        var world = new object();
        var settings = new GameSettings();

        Assert.True(picture.Draws(paused: true, world, 1280, 720, settings));    // nothing on the screen yet
        Assert.False(picture.Draws(paused: true, world, 1280, 720, settings));
        Assert.False(picture.Draws(paused: true, world, 1280, 720, settings with { }));
        Assert.True(picture.Draws(paused: true, world, 1920, 1080, settings));   // full screen
        Assert.False(picture.Draws(paused: true, world, 1920, 1080, settings));
        Assert.True(picture.Draws(paused: true, world, 1920, 1080, settings with { CameraShake = 0f }));
        Assert.True(picture.Draws(paused: true, new object(), 1920, 1080, settings with { CameraShake = 0f }));
        Assert.True(picture.Draws(paused: false, world, 1920, 1080, settings));
        Assert.True(picture.Draws(paused: false, world, 1920, 1080, settings));   // without the menu every frame
    }

    [Fact]
    public void Every_short_sound_but_the_menus_is_a_sound_of_the_world()
    {
        var menu = SoundPack.Default.Variants(SoundKind.MenuClick);
        Assert.NotEmpty(menu);
        Assert.Empty(SoundBoard.WorldFiles.Intersect(menu));

        var others = Enum.GetValues<SoundKind>().Where(kind => kind != SoundKind.MenuClick)
            .SelectMany(kind => SoundPack.Default.Variants(kind)).Distinct().ToList();
        Assert.Empty(others.Except(SoundBoard.WorldFiles));
        Assert.Equal(SoundBoard.GameFiles.Length, SoundBoard.WorldFiles.Length + menu.Length);
    }

    /// <summary>A sound as raylib plays it: paused it does not count as playing, and a stop does not reach it.</summary>
    private sealed class FakeSound
    {
        public bool Playing { get; set; }

        public bool Paused { get; set; }

        public bool Heard => Playing && !Paused;
    }

    private static void Frames(HeldSounds held, Dictionary<string, FakeSound> sounds, bool menuOpen, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var step = held.Frame(SoundBoard.WorldFiles.Where(file => sounds.TryGetValue(file, out var sound) && sound.Heard), menuOpen);
            foreach (var file in step.Pause)
            {
                sounds[file].Paused = sounds[file].Playing;
            }

            foreach (var file in step.Resume)
            {
                sounds[file].Paused = false;
            }
        }
    }

    [Fact]
    public void In_the_pause_the_sounds_of_the_world_hold_and_the_menu_click_is_heard()
    {
        var click = SoundPack.Default.Variants(SoundKind.MenuClick)[0];
        var reveal = SoundPack.Default.Variants(SoundKind.ChestRevealVampiric)[0];
        var roar = SoundPack.Default.Variants(SoundKind.GormRoar)[0];
        var sounds = new Dictionary<string, FakeSound>
        {
            [click] = new(), [reveal] = new() { Playing = true }, [roar] = new() { Playing = true },
        };
        var held = new HeldSounds();

        for (var toggle = 0; toggle < 20; toggle++)
        {
            sounds[click].Playing = true;             // the click of the last "Continue" still rings
            Frames(held, sounds, menuOpen: true);
            Assert.True(sounds[click].Heard);
            sounds[click].Playing = true;             // a button of the pause menu clicks
            Frames(held, sounds, menuOpen: true, count: 3);

            Assert.True(sounds[click].Heard);
            Assert.False(sounds[reveal].Heard);
            Assert.False(sounds[roar].Heard);

            Frames(held, sounds, menuOpen: false);
            Assert.True(sounds[reveal].Heard);
            Assert.True(sounds[roar].Heard);
            sounds[click].Playing = false;
        }
    }

    [Fact]
    public void Leaving_for_the_title_from_the_pause_ends_the_held_sounds_instead_of_letting_them_go_on()
    {
        var reveal = SoundPack.Default.Variants(SoundKind.ChestRevealVampiric)[0];
        var sounds = new Dictionary<string, FakeSound> { [reveal] = new() { Playing = true } };
        var held = new HeldSounds();
        Frames(held, sounds, menuOpen: true);

        Assert.Equal([reveal], held.Drop());
        Assert.Empty(held.Held);
        Assert.Empty(held.Frame([], frozen: false).Resume);
    }

    [Fact]
    public void A_fade_stands_while_no_time_passes_for_it()
    {
        var fades = new SoundFades();
        fades.Start("kiste.wav", 0, 0.8f, 0.2f);
        var before = Assert.Single(fades.Step(0.05f)).Volume;

        for (var i = 0; i < 500; i++)
        {
            var step = Assert.Single(fades.Step(0f));
            Assert.Equal((before, false), (step.Volume, step.Done));
        }
    }
}
