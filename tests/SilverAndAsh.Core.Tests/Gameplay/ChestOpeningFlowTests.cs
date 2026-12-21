using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The time between F and the contents (issue #1338): the contents come out when the lid is open, not before.</summary>
public class ChestOpeningFlowTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    // Same corridor as in ChestTests: the player in row 0, a dead ghoul in row 1, the chest in row 3; nothing else drops.
    private static GameWorld World(bool locked)
    {
        var balance = Balance.Default with
        {
            Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
            Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = locked ? 1f : 0f },
        };
        var plan = new ChestPlan(1, 3, 0, ItemTier.Rare, locked, false);
        var world = new GameWorld(LevelParser.Parse("#P#\n#G#\n#.#\n#.#\n#.#"), 1, balance, chests: [plan]);
        world.Ghouls[0].TakeDamage(10_000, []);
        for (var tick = 0; world.Player.Position.Z < 5f; tick++)
        {
            Assert.True(tick < 3 * Second, "The player never got close to the chest.");
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, Second / 2);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_contents_come_out_in_the_very_tick_the_lid_is_open_and_not_before(bool locked)
    {
        var world = World(locked);
        var chest = world.Chests[0];
        var events = new List<GameEvent>(Run(world, PressF, 1));
        var total = ChestOpening.TotalTicks(locked);

        // The F tick is the first tick of the table; the lid is open when the table has run out.
        Assert.True(chest.IsOpen);
        Assert.Equal(locked, chest.HadLock);
        Assert.Equal(1, chest.OpeningTicks);
        for (var tick = 1; tick < total - 1; tick++)
        {
            events.AddRange(Run(world, PlayerInput.None, 1));
            Assert.False(chest.IsLidOpen, $"Tick {tick}: the lid is not open yet.");
            Assert.Empty(world.EquipmentDrops);
            Assert.DoesNotContain(events, e => e is EquipmentDropped);
        }

        events.AddRange(Run(world, PlayerInput.None, 1));

        Assert.True(chest.IsLidOpen);
        Assert.Single(events.OfType<EquipmentDropped>());
        Assert.Single(world.EquipmentDrops);
    }

    [Fact]
    public void The_sound_cue_of_opening_still_comes_with_F()
    {
        var world = World(locked: false);

        var events = Run(world, PressF, 1);

        Assert.Contains(events, e => e is ChestOpened);
        Assert.DoesNotContain(events, e => e is EquipmentDropped);
    }

    [Fact]
    public void An_unlocked_chest_has_no_unlatching_so_its_lid_is_open_after_24_ticks()
    {
        var world = World(locked: false);
        var chest = world.Chests[0];
        Run(world, PressF, 1);

        Run(world, PlayerInput.None, ChestOpening.LidTicks - 1);

        Assert.True(chest.IsLidOpen);
        Assert.False(chest.HadLock);
    }

    [Fact]
    public void A_locked_chest_needs_its_42_ticks_of_unlatching_first()
    {
        var world = World(locked: true);
        var chest = world.Chests[0];
        Run(world, PressF, 1);

        Run(world, PlayerInput.None, ChestOpening.LidTicks - 1);

        Assert.False(chest.IsLidOpen);
        Assert.Equal(ChestOpening.LidTicks, chest.OpeningTicks);
    }

    [Fact]
    public void The_world_keeps_running_while_the_chest_opens()
    {
        var world = World(locked: false);
        Run(world, PressF, 1);
        var before = world.Player.Position;

        Run(world, Forward, 5);

        Assert.NotEqual(before, world.Player.Position);
    }

    [Fact]
    public void The_piece_comes_out_above_the_chest_and_not_in_front_of_it()
    {
        // Issue #1339 changed the rule of #1338 on purpose: the contents are revealed above the chest, no longer thrown to the
        // player and dropped on the floor in front of it.
        var world = World(locked: false);
        var chest = world.Chests[0];
        var events = new List<GameEvent>(Run(world, PressF, 1 + ChestOpening.TotalTicks(false)));

        var piece = Assert.Single(events.OfType<EquipmentDropped>());

        Assert.Equal(chest.Position + new Vector3(0f, ChestReveal.HoverHeight, 0f), piece.Position);
    }

    [Fact]
    public void The_piece_cannot_be_taken_until_the_reveal_of_its_tier_is_over_and_hovers_all_that_time()
    {
        var world = World(locked: false);
        var chest = world.Chests[0];
        Run(world, PressF, 1 + ChestOpening.TotalTicks(false), () => world.EquipmentDrops.Count > 0);
        var drop = Assert.Single(world.EquipmentDrops);
        var hoverAt = drop.Position;
        var total = ChestReveal.TotalTicks(drop.Piece.Tier);

        for (var tick = 0; tick < total; tick++)
        {
            Assert.False(drop.CanInteract, $"Reveal tick {tick}: not takeable yet.");
            Assert.Equal(hoverAt, drop.Position);
            world.Tick(PlayerInput.None);
        }

        Assert.True(drop.CanInteract, "The reveal is over: takeable.");
        Assert.Equal(hoverAt, drop.Position);
        Assert.Equal(chest.Id, drop.ChestId);
    }

    [Fact]
    public void The_card_and_the_stat_panel_of_the_piece_show_only_after_its_reveal()
    {
        // Issue #1311 meets #1339: the focus is the interaction target, so it is empty while the piece is still revealed.
        var world = World(locked: false);
        Run(world, PressF, 1 + ChestOpening.TotalTicks(false), () => world.EquipmentDrops.Count > 0);
        var drop = Assert.Single(world.EquipmentDrops);
        var total = ChestReveal.TotalTicks(drop.Piece.Tier);

        for (var tick = 0; tick < total; tick++)
        {
            LookAt(world.Player, drop.Position);
            Assert.Null(GearFocus.Of(world, world.Player));
            world.Tick(PlayerInput.None);
        }

        LookAt(world.Player, drop.Position);
        Assert.NotNull(GearFocus.Of(world, world.Player));
    }

    private static void LookAt(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }
}
