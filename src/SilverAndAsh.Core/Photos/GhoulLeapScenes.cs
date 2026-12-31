using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The leap of the stronger ghoul (issue #1581), each case twice from the same ticks: as the player sees it and from the side, with the hunter
/// where the player stands. The ghoul comes on and leaps by the rules; only its health and the player's are changed, and it leaps whenever it may.
/// </summary>
internal static class GhoulLeapScenes
{
    private const int Tough = 100_000;
    private const int Wide = 9;

    // The row of the player and that of the ghoul in the open hall; with the wall behind the player the hall begins just behind them.
    private const int Row = 7;
    private const int GhoulRow = 14;
    private const int Long = 18;

    public static IEnumerable<MotionScene> Clips() =>
    [
        .. Case("hit", "The strong ghoul leaps at a player who stands still and hits in passing", 330, Stands),
        .. Case("sidestep", "The player walks to the side from the take-off on, at the normal pace: it flies past and hits nothing", 330, Sidesteps),
        .. Case("run", "The player runs to the side while it announces the leap and stops at the take-off: it has turned after them and leaps", 330, Runs),
        .. Case("away", "The player backs away while it announces the leap: it leaps as far as it can, lands before them and hits nothing", 330, BacksAway),
        .. Case("counter", "A charged blow of the blade on the star in its eyes hurls it out of the air", 300, Counters),
        .. Case("stagger", "A charged blow of the whip staggers it while it gathers itself: the leap is off", 300, Staggers),
        .. Case("late-stagger", "A charged blow of the whip just after its claw has struck: it staggers when it has landed", 300, StaggersInTheAir),
        .. Case("wall", "A wall is close behind the player: it does not leap, it comes on and strikes as ever", 330, Stands, behind: 1),
    ];

    private static IEnumerable<MotionScene> Case(
        string name, string what, int ticks, Func<GameWorld, Ghoul, Func<int, PlayerInput>> plays, int behind = Row - 1)
    {
        yield return new($"ghoul-leap-{name}", $"{what} (issue #1581).", studio => Scene(studio, ticks, plays, behind, fromTheSide: false), FrameEvery: 1);
        yield return new($"ghoul-leap-{name}-side", $"{what}, seen from the side (issue #1581).", studio => Scene(studio, ticks, plays, behind, fromTheSide: true), FrameEvery: 1);
    }

    private static PhotoSetup Scene(PhotoStudio studio, int ticks, Func<GameWorld, Ghoul, Func<int, PlayerInput>> plays, int behind, bool fromTheSide)
    {
        var world = Hall(studio.Balance, behind);
        var input = plays(world, world.Ghouls.Single());
        var row = (behind + 1.5f) * World.Level.CellSize;
        return new PhotoSetup(world)
        {
            Ticks = ticks,
            Input = input,
            Onlooker = fromTheSide ? (new Vector3(3.2f, 1.5f, row + 1.5f), new Vector3(10f, 0.75f, row + 1.5f)) : null,
        };
    }

    // A hall lit from both sides, the player so many cells before the wall behind them.
    private static GameWorld Hall(Balance balance, int behind)
    {
        var own = balance with
        {
            Player = balance.Player with { MaxHealth = Tough },
            Ghoul = balance.Ghoul with { MaxHealth = Tough },
            GhoulLeap = balance.GhoulLeap with { Chance = 1f },
            Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, ChancePerStep = 0f, MaxChance = 1f } },
        };
        var (player, length) = (behind + 1, Long - Row + 1 + behind);
        var map = string.Join('\n', Enumerable.Range(0, length).Select(z => string.Concat(Enumerable.Range(0, Wide).Select(
            x => x is 0 or Wide - 1 || z == 0 || z == length - 1 ? '#' : (x, z) == (Wide / 2, player) ? 'P' : '.'))));
        var level = LevelParser.Parse(map).WithEnemies([(Wide / 2, player + GhoulRow - Row)], [], null, [], []).WithLights(
        [
            .. from z in Enumerable.Range(1, length - 2).Where(z => z % 3 == 1)
               from x in new[] { 2.6f, 15.4f }
               select new RoomLight(new Vector3(x, 1.05f, (z * World.Level.CellSize) + 1f), RoomLightKind.Candelabrum),
        ]);
        return new GameWorld(level, PhotoStudio.Seed, own);
    }

    private static Func<int, PlayerInput> Stands(GameWorld world, Ghoul ghoul) => _ =>
    {
        CounterScenes.Aim(world, ghoul);
        return PlayerInput.None;
    };

    private static Func<int, PlayerInput> Sidesteps(GameWorld world, Ghoul ghoul)
    {
        var steps = 0;
        return _ =>
        {
            CounterScenes.Aim(world, ghoul);
            steps += steps > 0 || ghoul.Leap!.Phase == GhoulLeapPhase.Flying ? 1 : 0;
            return PlayerInput.None with { Move = steps is > 0 and <= 40 ? Vector2.UnitX : Vector2.Zero };
        };
    }

    private static Func<int, PlayerInput> Runs(GameWorld world, Ghoul ghoul) => WhileAnnounced(world, ghoul, Vector2.UnitX);

    private static Func<int, PlayerInput> BacksAway(GameWorld world, Ghoul ghoul) => WhileAnnounced(world, ghoul, -Vector2.UnitY);

    // The player runs that way, seen from where they look at it, as long as it announces its first leap.
    private static Func<int, PlayerInput> WhileAnnounced(GameWorld world, Ghoul ghoul, Vector2 move)
    {
        var leapt = false;
        return _ =>
        {
            CounterScenes.Aim(world, ghoul);
            leapt |= ghoul.Leap!.Phase == GhoulLeapPhase.Flying;
            return PlayerInput.None with { Move = !leapt && ghoul.Leap.Phase == GhoulLeapPhase.Announcing ? move : Vector2.Zero, PlainPace = true };
        };
    }

    private static Func<int, PlayerInput> Counters(GameWorld world, Ghoul ghoul) =>
        Blow(world, ghoul, WeaponKind.SilverBlade, () => ghoul.State == GhoulState.Leaping && ghoul.CounterWindow.IsOpen);

    private static Func<int, PlayerInput> Staggers(GameWorld world, Ghoul ghoul) =>
        Blow(world, ghoul, WeaponKind.Whip, () => ghoul.Leap!.Phase == GhoulLeapPhase.Announcing && ghoul.Leap.Ticks >= 22);

    private static Func<int, PlayerInput> StaggersInTheAir(GameWorld world, Ghoul ghoul) =>
        Blow(world, ghoul, WeaponKind.Whip, () => ghoul.Leap is { Phase: GhoulLeapPhase.Flying, TicksToStrike: <= 0 });

    // The player charges while it comes on and lets go once `now` says so and it is within reach.
    private static Func<int, PlayerInput> Blow(GameWorld world, Ghoul ghoul, WeaponKind weapon, Func<bool> now)
    {
        world.Player.EquipMelee(weapon);
        var struck = false;
        return _ =>
        {
            CounterScenes.Aim(world, ghoul);
            struck |= now() && Vector3.Distance(ghoul.Position, world.Player.Position) <= world.Balance.Melee(weapon).Range;
            return PlayerInput.None with { Melee = !struck };
        };
    }
}
