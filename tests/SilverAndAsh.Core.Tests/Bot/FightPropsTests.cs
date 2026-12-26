using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1443: the fight bot knows the props that stand in a room. It goes round them, shoots past them, sees the head of
// an enemy above them and breaks one only where there is no other way. Real worlds, tick by tick, with Balance.Default
// (the ghoul stands still: speed 0, so whatever comes together, the bot has walked).
public class FightPropsTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly Balance Standing = Balance.Default with { Ghoul = Balance.Default.Ghoul with { Speed = 0f } };

    // The player at (5, 9), the ghoul at (15, 9), an open floor from 2 to 18 and 2 to 16.
    private static readonly string[] Hall =
    [
        "##########",
        "#........#",
        "#........#",
        "#........#",
        "#.P....G.#",
        "#........#",
        "#........#",
        "#........#",
        "##########",
    ];

    // The player at (3, 3), the ghoul at (17, 3) in a corridor one cell wide.
    private static readonly string[] Corridor =
    [
        "##########",
        "#P.....G.#",
        "##########",
        "##########",
        "##########",
    ];

    // A closed 3x3 boss room on the right (the route needs one), as in FightSightTests.
    private static GameWorld World(string[] rows, params Prop[] props)
    {
        var left = rows[0].Length;
        var all = rows.Select((row, z) => row + (z is >= 1 and <= 3 ? "#...#" : "#####")).ToArray();
        var level = LevelParser.Parse(string.Join('\n', all));
        var open = Enumerable.Range(0, level.Width).SelectMany(x => Enumerable.Range(0, level.Depth).Select(z => (x, z)))
            .Where(cell => !level[cell.x, cell.z].IsSolid)
            .ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "t", 0, 0, left, level.Depth, 0, open.Where(cell => cell.x < left).ToList(), [], []),
            new(1, RoomKind.Boss, "boss", left, 0, 5, level.Depth, 1, open.Where(cell => cell.x >= left).ToList(), [], []),
        ];
        return new GameWorld(level.WithProps(props), 1, Standing, [], rooms);
    }

    // Lets the bot play until the ghoul is dead or the time is up; the events of all ticks.
    private static List<GameEvent> Fight(GameWorld world, WeaponKind weapon, int seconds)
    {
        var bot = new FightBot(new Play(world, new Report(), "test"), weapon, Standing);
        var events = new List<GameEvent>();
        for (var tick = 0; tick < seconds * Second && !world.Ghouls.Single().IsDead; tick++)
        {
            world.Tick(bot.Next());
            events.AddRange(world.Events);
        }

        return events;
    }

    [Theory]
    [InlineData(9f, 9f, false)]     // in the middle of the way
    [InlineData(9f, 9.6f, false)]   // the body would graze it
    [InlineData(9f, 10.5f, true)]   // beside the way
    [InlineData(4.3f, 9f, true)]    // behind the player, who leans against it
    [InlineData(13f, 9f, true)]     // beyond the end of the way
    public void AStraightWayIsFree_OnlyWithNoCrateInIt(float x, float z, bool free)
    {
        var level = World(Hall, new Prop(PropLibrary.LargeCrate, x, z)).Level;

        Assert.Equal(free, FightProps.LetPass(level, new Vector3(5f, 0f, 9f), new Vector3(11f, 0f, 9f)));
        Assert.True(FightBot.IsFreeWay(level, new Vector3(5f, 0f, 9f), new Vector3(11f, 0f, 9f)), "The walls bar the way.");
    }

    [Fact]
    public void AWall_OfTables_IsWalkedRound_AndNotBroken()
    {
        // Four tables end to end across the straight way: the bot has to go some metres aside.
        var tables = new[] { 6f, 7.6f, 9.2f, 10.8f }.Select(z => new Prop(PropLibrary.Table, 10f, z, turns: 1)).ToArray();
        var world = World(Hall, tables);

        var events = Fight(world, WeaponKind.SilverBlade, 15);

        Assert.True(world.Ghouls.Single().IsDead, $"The bot stands at {world.Player.Position}.");
        Assert.Empty(events.OfType<PropDamaged>());
        Assert.Equal(tables.Length, world.Level.Props.Count);
    }

    [Fact]
    public void AGhoulBehindACrate_IsShot_AndTheCrateStays()
    {
        var world = World(Hall, new Prop(PropLibrary.LargeCrate, 14f, 9f));

        var events = Fight(world, WeaponKind.Pistol, 30);

        Assert.True(world.Ghouls.Single().IsDead, $"The bot stands at {world.Player.Position}.");
        Assert.Empty(events.OfType<PropBroken>());
    }

    [Fact]
    public void TheHead_AboveACrate_IsSeenAndAimedAt()
    {
        var world = World(Hall, new Prop(PropLibrary.LargeCrate, 14f, 9f));
        var (eye, ghoul) = (new Vector3(9f, 1.6f, 9f), world.Ghouls.Single());
        var middle = ghoul.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f);
        Assert.False(LineOfSight.IsClear(world.Level, eye, middle), "The crate does not hide the middle.");

        var seen = FightProps.PointInSight(world.Level, eye, ghoul);

        Assert.NotNull(seen);
        Assert.True(seen.Value.Y > middle.Y);
        Assert.True(LineOfSight.IsClearForShots(world.Level, eye, seen.Value));

        // Without the crate it is the middle, as before.
        Assert.Equal(middle, FightProps.PointInSight(World(Hall).Level, eye, ghoul));
    }

    [Fact]
    public void WhereCratesCloseACorridor_TheBotBreaksThrough()
    {
        // Two crates across a corridor of 2 m: no gap is wide enough for a body.
        var world = World(Corridor, new Prop(PropLibrary.LargeCrate, 9f, 2.5f), new Prop(PropLibrary.LargeCrate, 9f, 3.5f));

        var events = Fight(world, WeaponKind.SilverBlade, 20);

        Assert.True(world.Ghouls.Single().IsDead, $"The bot stands at {world.Player.Position}.");
        Assert.NotEmpty(events.OfType<PropBroken>());
    }
}
