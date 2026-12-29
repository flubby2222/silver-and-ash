using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// How often ghouls that wait round a player change the way round (issue #1403): each time one that chases within 2.5 m of
/// the player moves across to him the other way than before, whoever made it do so. Measured from the places in the fight,
/// not from the rule. Public for <c>tools/attack-spacing.cs</c>.
/// </summary>
public sealed class WaitingSides
{
    private const float Near = 2.5f;     // m from the player
    private const float Moves = 0.05f;   // m/s across

    private readonly Dictionary<int, int> _sides = [];
    private readonly Dictionary<int, long> _changedAt = [];
    private long _ticks;
    private long _stood;

    /// <summary>Changes of side of all ghouls together.</summary>
    public int Changes { get; private set; }

    /// <summary>Those of them that came within a second after the last one of the same ghoul.</summary>
    public int WithinASecond { get; private set; }

    /// <summary>Ticks in which a ghoul in reach claimed to move and was where it had been: its legs would tread on the spot.</summary>
    public int OnTheSpot { get; private set; }

    /// <summary>Changes of side in a second for each ghoul.</summary>
    public double PerSecond => _ticks == 0 ? 0 : Changes * (double)SimulationClock.TicksPerSecond / _ticks;

    /// <summary>The share of the time in which they stood, 0..1.</summary>
    public double Stood => _ticks == 0 ? 0 : (double)_stood / _ticks;

    /// <summary>The scenes of the acceptance of the issue, each with a player who stands still: map and cells of the ghouls.</summary>
    public static IReadOnlyList<(string Name, string Map, (int X, int Z)[] Ghouls)> Scenes { get; } = MakeScenes();

    /// <summary>One scene for <paramref name="seconds"/> with each seed from 1 to <paramref name="seeds"/>; the player looks another way with each.</summary>
    public static WaitingSides Watch(string scene, Balance balance, int seeds, int seconds)
    {
        var (_, map, ghouls) = Scenes.Single(each => each.Name == scene);
        var all = new WaitingSides();
        for (var seed = 1; seed <= seeds; seed++)
        {
            all._sides.Clear();
            all._changedAt.Clear();
            var world = new GameWorld(LevelParser.Parse(map).WithEnemies(ghouls, []), seed, balance);
            var (sin, cos) = MathF.SinCos((seed - 1) * MathF.Tau / 10f);
            PhotoStudio.Face(world.Player, world.Player.EyePosition + new Vector3(sin * 2.5f, -1.1f, cos * 2.5f));
            for (var tick = 0; tick < seconds * SimulationClock.TicksPerSecond; tick++)
            {
                var before = world.Ghouls.ToDictionary(each => each.Id, each => each.Position);
                world.Tick(PlayerInput.None);
                foreach (var ghoul in world.Ghouls)
                {
                    all.Add(ghoul, before[ghoul.Id], world.Player.Position, balance.Ghoul.AttackReach, world.Ticks);
                }
            }
        }

        return all;
    }

    private void Add(Ghoul ghoul, Vector3 before, Vector3 player, float reach, long now)
    {
        var offset = (ghoul.Position - player) with { Y = 0f };
        if (ghoul.State != GhoulState.Chasing || offset.Length() > Near)
        {
            return;
        }

        _ticks++;
        var velocity = ghoul.Velocity with { Y = 0f };
        if (velocity.Length() < Moves)
        {
            _stood++;
            return;
        }

        var went = ((ghoul.Position - before) with { Y = 0f }).Length() * SimulationClock.TicksPerSecond;
        OnTheSpot += offset.Length() <= reach && went < velocity.Length() / 4f ? 1 : 0;
        var across = (offset.X * velocity.Z) - (offset.Z * velocity.X);
        if (MathF.Abs(across) <= Moves)
        {
            return;
        }

        var side = MathF.Sign(across);
        if (_sides.TryGetValue(ghoul.Id, out var last) && last != side)
        {
            Changes++;
            WithinASecond += _changedAt.TryGetValue(ghoul.Id, out var at) && now - at <= SimulationClock.TicksPerSecond ? 1 : 0;
            _changedAt[ghoul.Id] = now;
        }

        _sides[ghoul.Id] = side;
    }

    private static (string, string, (int, int)[])[] MakeScenes()
    {
        var open = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
        (int, int)[] around = [(8, 10), (10, 10), (6, 10), (10, 8), (6, 8), (8, 6), (10, 6), (6, 6)];
        return
        [
            ("open 3", open, around[..3]),
            ("open 5", open, around[..5]),
            ("open 8", open, around),
            ("wall 4", "#########\n#...P...#\n#.......#\n#.......#\n#.......#\n#.......#\n#########", [(4, 3), (2, 3), (6, 3), (4, 5)]),
            ("corner 4", "########\n#P.....#\n#......#\n#......#\n#......#\n#......#\n########", [(3, 1), (1, 3), (3, 3), (5, 2)]),
        ];
    }
}
