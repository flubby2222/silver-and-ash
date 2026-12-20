using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Audio.Mixer;

/// <summary>
/// A short walk through a small world - start room, antechamber, boss room - stepped the way the game steps it: each tick
/// the world, then <see cref="MusicPlanAdapter"/> with the world's music score. The waits are short; the music is not cut:
/// the plan of the whole walk is what <see cref="Renderer"/> renders.
/// </summary>
internal sealed class Recording(RenderOptions options)
{
    private const string Map = "##.P.##\n###.###\n#.....#\n#.....#\n###.###\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#";
    private const int Tps = SimulationClock.TicksPerSecond;
    private readonly List<(long Tick, string Text)> _events = [];
    private GameWorld? _world;
    private MusicPlanAdapter? _adapter;
    private MixPlan _plan = MixPlan.Empty;

    /// <summary>What happened in the walk (the player's steps and the fight), earliest first.</summary>
    public IReadOnlyList<(long Tick, string Text)> Events => _events;

    /// <summary>The ticks of the boss fight, from its first piece to Gorm's fall (or the end of the walk).</summary>
    public (long From, long To) BossWindow { get; private set; }

    /// <summary>The plan of the walk, as the adapter knows it at its end.</summary>
    public MixPlan FinalPlan => _plan;

    /// <summary>Walks the world and returns the ticks it took.</summary>
    public long Play(MusicClips clips)
    {
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };
        _world = new GameWorld(LevelParser.Parse(Map), 1, balance, Doors, Rooms()) { PlayersCannotDie = true };
        _adapter = new MusicPlanAdapter(Renderer.SampleRate, clips.Of, MusicPieces.InRun) { Music = options.Music };
        _plan = _adapter.Begin(_world.Music.Score, _world.Ticks, planned: true);

        Mark("Die Katakomben-Musik läuft im Startraum.");
        Wait(options.CatacombsSeconds);
        Mark("Die Spielfigur öffnet die Tür und geht in den Vorraum.");
        Press(PlayerInput.None with { Interact = true });
        Walk(new Vector2(0f, 1f), world => world.Players[0].Position.Z >= 6f);
        Wait(options.AntechamberSeconds);
        Mark("Die Spielfigur öffnet die Bosstür und geht in den Bossraum; er versiegelt, der Kampf beginnt.");
        Walk(new Vector2(0f, 1f), world => world.Players[0].Position.Z >= 7f);
        Press(PlayerInput.None with { Interact = true });
        Walk(new Vector2(0f, 1f), world => world.Rooms[2].IsSealed);
        Fight();
        return _world.Ticks;
    }

    private static LevelDoor[] Doors =>
    [
        new(3, 1, 0, 1, RoomSide.South),
        new(3, 4, 1, 2, RoomSide.South, DoorKind.Boss),
    ];

    private static PlacedRoom[] Rooms()
    {
        var antechamber = Enumerable.Range(2, 2).SelectMany(z => Enumerable.Range(1, 5).Select(x => (x, z))).ToList();
        var hall = Enumerable.Range(5, 10).SelectMany(z => Enumerable.Range(1, 5).Select(x => (x, z))).ToList();
        return
        [
            new(0, RoomKind.Start, "start", 0, 0, 7, 1, 0, [(2, 0), (3, 0), (4, 0)], [], []),
            new(1, RoomKind.Antechamber, "antechamber", 0, 2, 7, 2, 1, antechamber, [], []),
            new(2, RoomKind.Boss, "hall", 0, 5, 7, 10, 2, hall, [], []),
        ];
    }

    private void Fight()
    {
        var world = _world!;
        Run(PlayerInput.None, w => w.Music.Score.Track == MusicTrack.BossFight, "the boss piece never began");
        Mark("Das Boss-Stück beginnt (Phase 1).");
        BossWindow = (world.Ticks, world.Ticks);
        var gorm = world.Gorm!;
        WaitForSection(options.RiserIn, options.RiserIn == BossSections.Percussion ? 2 : 1);
        Wait(options.RiserAfterSeconds);
        Mark($"Gorms Gesundheit fällt unter die Spannungsschwelle (im Abschnitt '{options.RiserIn}'); der Riser wird geplant.");
        gorm.TakeDamage(gorm.Health - (int)(gorm.MaxHealth * Balance.Default.Music.TensionHealth), []);
        WaitForSection(BossSections.Phase2, 1);
        Wait(8);
        BossWindow = (BossWindow.From, world.Ticks);
        if (!options.Ending)
        {
            return;
        }

        Mark("Gorm fällt.");
        gorm.TakeDamage(gorm.Health, []);
        Run(PlayerInput.None, w => w.Events.Any(e => e is BossFightEnded), "the fight never ended");
        Run(PlayerInput.None, w => w.Music.Score.Track == MusicTrack.Antechamber, "the older piece never began");
        Wait(8);
        Mark("Die Spielfigur geht aus dem Bossraum und dem Vorraum zurück in den Startraum.");
        Walk(new Vector2(1f, 0f), w => w.Players[0].Position.X <= 5f);
        Walk(new Vector2(0f, -1f), w => w.Players[0].Position.Z <= 12f);
        Walk(new Vector2(-1f, 0f), w => w.Players[0].Position.X >= 7f);
        Walk(new Vector2(0f, -1f), w => w.Players[0].Position.Z <= 6f);
        Press(PlayerInput.None with { Interact = true });
        Walk(new Vector2(0f, -1f), w => w.Players[0].Position.Z <= 2f);
        Run(PlayerInput.None, w => w.Music.Score.Track == MusicTrack.Catacombs, "the level music never came back");
        Wait(10);
    }

    private void WaitForSection(string section, int time)
    {
        var seen = 0;
        string? before = null;
        Run(
            PlayerInput.None,
            w =>
            {
                var now = w.Music.Score.Track == MusicTrack.BossFight ? w.Music.Score.Section : null;
                if (now == section && before != section)
                {
                    seen++;
                }

                before = now;
                return seen >= time;
            },
            $"section '{section}' did not come {time} time(s)");
    }

    private void Wait(double seconds)
    {
        var until = _world!.Ticks + (long)(seconds * Tps);
        Run(PlayerInput.None, w => w.Ticks >= until, "wait");
    }

    private void Walk(Vector2 move, Func<GameWorld, bool> done) => Run(PlayerInput.None with { Move = move }, done, "walk");

    private void Press(PlayerInput input) => Tick(input);

    private void Mark(string text) => _events.Add((_world!.Ticks, text));

    private void Run(PlayerInput input, Func<GameWorld, bool> done, string what)
    {
        var world = _world!;
        for (var i = 0; i < 300 * Tps && !done(world); i++)
        {
            Tick(input);
        }

        if (!done(world))
        {
            throw new InvalidOperationException($"{what} (tick {world.Ticks}, player at {world.Players[0].Position}).");
        }
    }

    private void Tick(PlayerInput input)
    {
        _world!.Tick(input);
        if (_adapter!.Step(_world.Ticks, _world.Music.Score) is { } changed)
        {
            _plan = changed;
        }
    }
}
