using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1443 with #1420: a dash goes up steps of 0.4 m, and from the air a crate is such a step. Wherever it leads over,
/// onto or against the props of the game, the body never ends a tick inside one, and it can go on afterwards.
/// </summary>
public class PropDashTests
{
    private static readonly PropKind[][] Groups =
    [
        // The hanging chain and the iron ball let a body through, so a dash may well end in them (issue #1475); the flat rug
        // lets everything through and cannot be climbed onto (issue #1531); the candle group is like the ball (issue #1544).
        .. PropLibrary.Kinds.Where(kind => kind.Name is not ("hanging chain" or "ball and chain" or "rug" or "candle group")).Select(kind => new[] { kind }),
        [PropLibrary.Table, PropLibrary.Chair],
        [PropLibrary.Bucket, PropLibrary.Barrel],
    ];

    public static TheoryData<string> Layouts => new(["stack", .. Groups.Select(Name)]);

    [Theory]
    [MemberData(nameof(Layouts))]
    public void No_dash_or_dodge_ends_a_tick_inside_a_prop(string layout)
    {
        var level = LevelParser.Parse("""
            #########
            #.......#
            #.......#
            #.......#
            #...P...#
            #.......#
            #.......#
            #.......#
            #########
            """).WithProps(PropsOf(layout));
        var (climbed, wrong) = (0, new List<string>());
        foreach (var ticksInAir in new[] { 0, 2, 5, 9, 14, 20 })
        {
            foreach (var degreesUp in new[] { 0f, -20f, 10f })
            {
                foreach (var aside in new[] { -0.45f, -0.2f, 0f, 0.3f })
                {
                    for (var distance = 0.4f; distance < 0.9f; distance += 0.03f)
                    {
                        var start = new Vector3(9f + aside, 0f, 9.6f - distance);
                        var result = Run(level, start, degreesUp, ticksInAir, out var onTop);
                        climbed += onTop ? 1 : 0;
                        if (result is not null)
                        {
                            wrong.Add(FormattableString.Invariant($"{ticksInAir} ticks in the air, {degreesUp} degrees up, from {start}: {result}"));
                        }
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} times: {string.Join("; ", wrong.Take(4))}");
        if (TooHighToGetOnto.Contains(layout))
        {
            // Issue #1475: three pieces of the dungeon cell are 2.5 to 3.2 m high. Here every dash has to end before them.
            Assert.Equal(0, climbed);
            return;
        }

        Assert.True(climbed > 0, "No dash came onto a prop - the test would prove nothing.");
    }

    // The grave cross (issue #1531) is 1.73 m high, above what a jump and a dash reach.
    private static readonly string[] TooHighToGetOnto = ["chained wall", "iron cage", "grille door", "grave cross"];

    // Jumps, dashes at the props (on the floor: dodges) and then stands for a second. What went wrong, or null.
    private static string? Run(Level level, Vector3 start, float degreesUp, int ticksInAir, out bool onTop)
    {
        onTop = false;
        var player = new Player(level, new Random(0));
        player.PlaceAt(start);
        player.Look(PlayerInput.None with { Look = new Vector2(0f, -degreesUp) * (MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        player.Tick(PlayerInput.None);
        for (var tick = 0; tick < ticksInAir; tick++)
        {
            player.Tick(PlayerInput.None with { Jump = tick == 0 });
        }

        player.Tick(ForwardDash);
        Assert.True(player.IsDashing || player.IsDodging, "Neither dash nor dodge began.");
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            if (Inside(level, player) is { } prop)
            {
                return $"in the {prop.Kind.Name} at {player.Position} after {tick} ticks";
            }

            onTop |= player.IsGrounded && player.Position.Y > 0.1f;
            player.Tick(player.IsDashing || player.IsDodging ? Forward : PlayerInput.None);
        }

        // Away from them again, to the side it came down on: nothing holds it.
        var stood = player.Position;
        var away = stood.Z < level.Props.Average(prop => prop.Centre.Y) ? -1f : 1f;
        RunTicks(player, PlayerInput.None with { Move = new Vector2(0f, away) }, SimulationClock.TicksPerSecond / 2);
        return away * (player.Position.Z - stood.Z) < 0.5f ? $"held at {stood}" : null;
    }

    // Without a step to spare: feet below the top of a prop it stands over are inside it, too.
    private static Prop? Inside(Level level, Player player) => level.Props.FirstOrDefault(prop =>
        prop.Overlaps(player.Position + new Vector3(0f, 0.002f, 0f), BodySizes.Player.Radius - 0.002f, player.Body.Height - 0.004f, 0f));

    private static string Name(PropKind[] group) => string.Join(" + ", group.Select(kind => kind.Name));

    // The props in front of (9, 9.6): the stack of the level format, or a group side by side.
    private static List<Prop> PropsOf(string layout)
    {
        if (layout == "stack")
        {
            return
            [
                new Prop(PropLibrary.LargeCrate, 8.64f, 10.6f),
                new Prop(PropLibrary.MediumCrate, 9.34f, 10.63f),
                new Prop(PropLibrary.SmallCrate, 8.62f, 10.57f, 0.7f),
            ];
        }

        var props = new List<Prop>();
        var left = 8.7f;
        foreach (var kind in Groups.Single(group => Name(group) == layout))
        {
            var half = kind.Body.HalfSize;
            props.Add(new Prop(kind, props.Count == 0 ? 9f : left + half.X, 10.3f + half.Y));
            left = props[^1].Ground.Max.X + 0.02f;
        }

        return props;
    }
}
