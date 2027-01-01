using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.RaisedStandPlay;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1780: on a chair, a stack of crates or a candle stand a player was safe from ghouls for good - they stood below
/// and never struck. Whoever stands is hit, whoever jumps gets away, on a prop as on the floor.
/// </summary>
public class RaisedStandTests
{
    /// <summary>Nobody dies; and the ghoul strikes in its own rhythm, whether the player looks at it or not.</summary>
    private static readonly Balance Steady = Tough with { AttackTurns = Tough.AttackTurns with { BehindDelay = 0f } };

    /// <summary>The rule switched off: only the height above the ghoul counts, as before.</summary>
    private static readonly Balance Before = WithReach(0f);

    /// <summary>Every ghoul is the strong one, as high as a jump; it only strikes and never leaps itself.</summary>
    private static readonly Balance Strong = Steady with
    {
        Variants = Steady.Variants with { Ghoul = Steady.Variants.Ghoul with { MinDistance = 0, Chance = 1f, ChancePerStep = 0f, MaxChance = 1f } },
        GhoulLeap = Steady.GhoulLeap with { Chance = 0f },
    };

    private static Balance WithReach(float metres) => Steady with { RaisedStand = new RaisedStandBalance { Reach = metres } };

    public static TheoryData<string> HighProps => new(PropLibrary.CandleStand.Name, PropLibrary.Chair.Name);

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // ---- Standing ---------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(HighProps))]
    public void A_ghoul_strikes_and_hits_a_player_who_stands_on_a_high_prop(string name)
    {
        var (world, prop) = OnTheProp(Kind(name), Steady);

        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.True(StandsOn(world.Player, prop), "The player must still stand up there - else the test proves nothing.");
        var blows = events.OfType<GhoulStruck>().ToList();
        Assert.True(blows.Count >= 5, $"Only {blows.Count} blows in ten seconds.");
        Assert.All(blows, blow => Assert.True(blow.Hit));
    }

    [Theory]
    [MemberData(nameof(HighProps))]
    public void Without_the_rule_the_same_ghoul_never_strikes(string name)
    {
        // What the rule is there for - and that a reach of 0 really switches it off.
        var (world, _) = OnTheProp(Kind(name), Before);

        var events = Run(world, PlayerInput.None, 10 * Second);

        Assert.DoesNotContain(events, e => e is GhoulWindUp or GhoulStruck);
    }

    [Theory]
    [InlineData(0.01f, true)]
    [InlineData(-0.01f, false)]
    public void The_reach_ends_at_the_surface_it_names(float metresAboveTheTop, bool struck)
    {
        var (world, _) = OnTheProp(PropLibrary.Chair, WithReach(PropLibrary.Chair.Body.Height + metresAboveTheTop));

        var events = Run(world, PlayerInput.None, 5 * Second);

        Assert.Equal(struck, events.Any(e => e is GhoulStruck { Hit: true }));
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(1.5f, true)]
    [InlineData(1.5f, false)]
    public void The_reach_counts_from_the_floor_of_the_ghoul_wherever_that_lies(float floor, bool withinReach)
    {
        // The same chair on a floor that lies higher up: the chair, not the height of the whole hall, decides.
        var hall = Hall();
        var level = hall.WithCells(
            from x in Enumerable.Range(0, hall.Width)
            from z in Enumerable.Range(0, hall.Depth)
            where !hall[x, z].IsSolid
            select (x, z, hall[x, z] with { FloorHeight = floor }));
        var chair = PropLibrary.Chair.Body.Height;
        var balance = WithReach(withinReach ? chair + 0.01f : chair - 0.01f);
        var feet = level.PlayerStartPosition with { Y = floor + chair };
        var seat = new BoxBody(new Vector3(feet.X - 0.3f, floor, feet.Z - 0.3f), new Vector3(feet.X + 0.3f, feet.Y, feet.Z + 0.3f));
        var player = new Player(level, new Random(0), boxes: () => [seat], balance: balance);
        player.TeleportTo(feet);
        var ghoul = new Ghoul(1, new Vector3(feet.X, floor, feet.Z + 1.2f), -Vector3.UnitZ, balance);
        ghoul.TakeDamage(1, []);
        var events = new List<GameEvent>();

        for (var tick = 0; tick < 5 * Second; tick++)
        {
            player.Tick(PlayerInput.None);
            ghoul.Act(level, [player], [], events);
        }

        Assert.Equal(feet.Y, player.Position.Y, 0.02f);
        Assert.Equal(floor, ghoul.Position.Y, 0.02f);
        Assert.Equal(withinReach, events.Any(e => e is GhoulStruck { Hit: true }));
    }

    [Fact]
    public void A_ghoul_on_a_ledge_does_not_reach_down_to_a_player_far_below()
    {
        // The surface the player stands on is not too high - it is too low: the rule only goes upwards.
        var level = Hall();
        var player = new Player(level, new Random(0), balance: Steady);
        var ghoul = new Ghoul(1, player.Position + new Vector3(0f, 2f, 1f), -Vector3.UnitZ, Steady);
        ghoul.TakeDamage(1, []);
        var events = new List<GameEvent>();

        for (var tick = 0; tick < 3 * Second; tick++)
        {
            player.Tick(PlayerInput.None);
            ghoul.PlaceAt(player.Position + new Vector3(0f, 2f, 1f));
            ghoul.Act(level, [player], [], events);
        }

        Assert.DoesNotContain(events, e => e is GhoulWindUp or GhoulStruck);
    }

    // ---- Jumping ----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_jump_on_the_floor_dodges_a_ghoul_at_the_same_moments_as_without_the_rule()
    {
        var with = TakeOffs(null, Steady);

        Assert.NotEmpty(with);
        Assert.Equal(TakeOffs(null, Before), with);
    }

    [Theory]
    [MemberData(nameof(HighProps))]
    public void A_jump_off_a_prop_dodges_a_ghoul_at_the_same_moments_as_on_the_floor(string name)
    {
        var onTheProp = TakeOffs(Kind(name), Steady);

        Assert.NotEmpty(onTheProp);
        Assert.Equal(TakeOffs(null, Steady), onTheProp);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bucket")]
    [InlineData("chair")]
    public void No_jump_dodges_the_strong_ghoul_neither_on_the_floor_nor_off_a_prop(string? name)
    {
        // It is as high as a jump (1.3 m). Off a prop a jump did get away before; now it is the same as on the floor.
        var kind = name is null ? null : Kind(name);

        Assert.True(Ready(kind, Strong).Ghouls[0].IsVariant, "The ghoul must be the strong one - else the test proves nothing.");
        Assert.Empty(TakeOffs(kind, Strong));
    }

    // ---- Falling ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Walking_off_the_edge_dodges_nothing()
    {
        // Every start of the step that leaves the player in the air, still out of the ghoul's own height, when it strikes -
        // and not behind the chair, which covers them as it always did.
        var landsAt = TickOf(OnTheProp(PropLibrary.Chair, Steady).World, Struck);
        var falling = 0;
        for (var lead = 0; lead < 30; lead++)
        {
            var (world, prop) = OnTheProp(PropLibrary.Chair, Steady);
            for (var tick = 0; tick <= landsAt; tick++)
            {
                world.Tick(tick >= landsAt - lead ? PlayerInput.None with { Move = new Vector2(1f, 0f) } : PlayerInput.None);
            }

            var above = world.Player.Position.Y - world.Ghouls[0].Position.Y;
            if (world.Player.IsGrounded || above < BodySizes.Ghoul.Height || !CouldBeHit(world))
            {
                continue;
            }

            falling++;
            Assert.Equal(prop.Top, world.Player.LastStoodAt, 3);
            Assert.True(world.Events.OfType<GhoulStruck>().Single().Hit, $"The blow missed a player who walked off {lead} ticks before.");
        }

        Assert.True(falling > 0, "Nobody was falling when the blow landed - the test proves nothing.");
    }

    [Fact]
    public void A_prop_that_breaks_under_the_feet_saves_nobody_and_leaves_the_floor_as_the_last_surface()
    {
        var landsAt = TickOf(OnTheProp(PropLibrary.Chair, Steady).World, Struck);
        var (world, prop) = OnTheProp(PropLibrary.Chair, Steady);
        RunTicks(world, PlayerInput.None, landsAt - 3);

        Assert.True(world.RemoveProp(prop));
        RunTicks(world, PlayerInput.None, 4);

        Assert.False(world.Player.IsGrounded);
        Assert.True(world.Player.Position.Y - world.Ghouls[0].Position.Y > BodySizes.Ghoul.Height, "Too low already: the old rule would have hit, too.");
        Assert.Equal(prop.Top, world.Player.LastStoodAt, 3);
        Assert.True(world.Events.OfType<GhoulStruck>().Single().Hit);

        RunTicks(world, PlayerInput.None, Second);
        Assert.True(world.Player.IsGrounded);
        Assert.Equal(0f, world.Player.LastStoodAt, 3);
    }

    // ---- The surface a player remembers -----------------------------------------------------------------------------

    [Fact]
    public void From_one_surface_to_the_next_the_last_one_counts_until_the_feet_touch_the_new_one()
    {
        // Up a barrel, over to the higher chair beside it, and down to the floor.
        var barrel = InFrontOfTheStart(PropLibrary.Barrel);
        var chair = new Prop(PropLibrary.Chair, barrel.Centre.X, barrel.Centre.Y + 1.1f);
        var world = new GameWorld(Hall().WithProps([barrel, chair]), balance: Steady);
        var surfaces = new List<float> { 0f };
        var before = world.Player.LastStoodAt;

        void Watch()
        {
            Assert.Equal(world.Player.IsGrounded ? world.Player.Position.Y : before, world.Player.LastStoodAt);
            before = world.Player.LastStoodAt;
            if (MathF.Abs(before - surfaces[^1]) > 0.001f)
            {
                surfaces.Add(before);
            }
        }

        Climb(world, barrel, Watch);
        Climb(world, chair, Watch);
        for (var tick = 0; tick < Second; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
            Watch();
        }

        Assert.Equal([0f, 0.96f, 1.18f, 0f], surfaces.Select(height => MathF.Round(height, 2)));
    }

    [Fact]
    public void On_steps_the_step_under_the_feet_counts()
    {
        var level = AsHighAsARoom(LevelParser.Parse("P123."));
        var player = new Player(level, new Random(0), balance: Steady);
        var heights = new List<float>();

        for (var tick = 0; tick < 3 * Second; tick++)
        {
            player.Tick(PlayerInput.None with { Move = new Vector2(-1f, 0f) });   // towards +X
            if (player.IsGrounded)
            {
                Assert.Equal(player.Position.Y, player.LastStoodAt);
                heights.Add(player.LastStoodAt);
            }
        }

        Assert.Equal([0f, 1f, 2f, 3f, 0f], heights.Select(height => height / LevelParser.PlatformStep).Aggregate(new List<float>(), (seen, step) => seen.Count > 0 && seen[^1] == step ? seen : [.. seen, step]));
    }

    [Fact]
    public void A_teleporter_leaves_the_old_surface_behind()
    {
        var (world, prop) = OnTheProp(PropLibrary.Chair, Steady);
        Assert.Equal(prop.Top, world.Player.LastStoodAt, 3);

        world.Player.TeleportTo(new Vector3(3f, -1f, 3f));

        Assert.Equal(-1f, world.Player.LastStoodAt);
    }

    [Fact]
    public void Every_player_has_a_surface_of_their_own()
    {
        // Online co-op (decision record 0003): what one player stands on is nothing to another.
        var (world, prop) = OnTheProp(PropLibrary.Chair, Steady);
        var other = new Player(world.Level, new Random(0), balance: Steady) { Id = 1 };

        other.Tick(PlayerInput.None);
        world.Tick(PlayerInput.None);

        Assert.Equal(prop.Top, world.Player.LastStoodAt, 3);
        Assert.Equal(0f, other.LastStoodAt);
    }

    [Fact]
    public void A_surface_exactly_at_the_reach_still_counts_and_feet_exactly_as_high_as_the_blow_are_out_of_it()
    {
        const float Strike = 0.4f;
        var values = new RaisedStandBalance { Reach = 1.5f };
        var player = new Player(Hall(), new Random(0), balance: Steady);

        player.TeleportTo(player.Position with { Y = values.Reach });
        Assert.True(RaisedStand.IsStruck(player, 0f, Strike, values));
        player.TeleportTo(player.Position with { Y = MathF.BitIncrement(values.Reach) });
        Assert.False(RaisedStand.IsStruck(player, 0f, Strike, values));

        // In the air above the floor: PlaceAt moves the feet and leaves the surface they left where it is.
        player.TeleportTo(player.Position with { Y = 0f });
        player.PlaceAt(player.Position with { Y = Strike });
        Assert.Equal(0f, player.LastStoodAt);
        Assert.False(RaisedStand.IsStruck(player, 0f, Strike, values));
        player.PlaceAt(player.Position with { Y = MathF.BitDecrement(Strike) });
        Assert.True(RaisedStand.IsStruck(player, 0f, Strike, values));
    }

    [Fact]
    public void The_reach_may_be_0_but_not_below()
    {
        Assert.Equal(0f, BalanceFile.Parse("""{ "raisedStand": { "reach": 0 } }""").Balance.RaisedStand.Reach);
        Assert.NotEmpty(BalanceFile.Parse("""{ "raisedStand": { "reach": -1 } }""").Warnings);
    }

    // ---- Setting up -------------------------------------------------------------------------------------------------

    // Distance, angle and a clear line: everything but the height.
    private static bool CouldBeHit(GameWorld world)
    {
        var (ghoul, player) = (world.Ghouls[0], world.Player);
        var toPlayer = (player.Position - ghoul.Position) with { Y = 0f };
        return toPlayer.Length() <= Steady.Ghoul.HitReach
            && Vector3.Dot(Vector3.Normalize(toPlayer), ghoul.Facing) >= MathF.Cos(Steady.Ghoul.AttackHalfAngle * MathF.PI / 180f)
            && EnemySteering.BlowReaches(world.Level, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f), player);
    }

    private static bool Struck(GameWorld world) => world.Events.Any(e => e is GhoulStruck);

    private static List<int> TakeOffs(PropKind? kind, Balance balance) => TakeOffsThatDodge(
        () => Ready(kind, balance),
        Struck,
        world => world.Events.Any(e => e is GhoulStruck { Hit: true }),
        after: 0);

    private static GameWorld Ready(PropKind? kind, Balance balance) =>
        kind is null ? Woken(new GameWorld(WithAGhoul(Hall()), balance: balance)) : OnTheProp(kind, balance).World;

    // The player has jumped onto the prop, and the ghoul at the far end of the hall wakes up now.
    private static (GameWorld World, Prop Prop) OnTheProp(PropKind kind, Balance balance)
    {
        var prop = InFrontOfTheStart(kind);
        var world = new GameWorld(WithAGhoul(Hall().WithProps([prop])), balance: balance with { Ghoul = balance.Ghoul with { SightRange = 19f } });
        Climb(world, prop);
        return (Woken(world), prop);
    }

    private static Level WithAGhoul(Level level) => level.WithEnemies([(4, 11)], []);

    private static GameWorld Woken(GameWorld world)
    {
        world.Ghouls[0].TakeDamage(1, []);
        return world;
    }
}
