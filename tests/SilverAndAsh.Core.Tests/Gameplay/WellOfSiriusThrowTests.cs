using System.Numerics;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.WellOfSiriusTests;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// A throw into Sirius' Relief as it plays out (issue #438, <see cref="WellThrowTiming"/>): the piece can be taken only
/// once it rests at the rim, the basin counts as dry only when the water has run out, and the well takes the next throw
/// only when a miss is over. Tick by tick, as the game runs it.
/// </summary>
public class WellOfSiriusThrowTests
{
    private static readonly WellBalance Values = Balance.Default.Well;

    // A room with the well in its middle; the players stand before it, on the side of row 0.
    private const string Room = "#########\n#...P...#\n#.......#\n#.......#\n#.......#\n#.......#\n#########";

    private static Balance Of(float hitChance, ItemTier tier = ItemTier.Common) => Balance.Default with
    {
        Well = Values with
        {
            HitChance = hitChance,
            Shares = new ItemTierValues
            {
                Common = tier == ItemTier.Common ? 1 : 0,
                Rare = tier == ItemTier.Rare ? 1 : 0,
                Epic = tier == ItemTier.Epic ? 1 : 0,
                Vampiric = tier == ItemTier.Vampiric ? 1 : 0,
            },
        },
    };

    private static GameWorld AtTheWell(Balance balance)
    {
        var world = new GameWorld(LevelParser.Parse(Room), 1, balance, well: new WellPlan(4, 3, 0));
        PutBefore(world, world.Player);
        GiveSilverForEveryThrow(world, world.Player);
        return world;
    }

    private static void PutBefore(GameWorld world, Player player)
    {
        var well = world.Well!;
        player.PlaceAt(well.Position - new Vector3(0f, 0f, well.Radius + BodySizes.Player.Radius));
        LookAt(player, well.Position + new Vector3(0f, 1f, 0f));
    }

    private static void LookAt(Player player, Vector3 spot)
    {
        var direction = Vector3.Normalize(spot - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -MathF.IEEERemainder(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians, MathF.Tau) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    private static void LookAtThePiece(Player player, EquipmentDrop drop) =>
        LookAt(player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));

    // Ticks without input until the throw is <offset> ticks old; the next Tick runs offset + 1.
    private static void RunUntil(GameWorld world, long offset)
    {
        for (var tick = 0; tick < 1000 && world.Well!.SinceThrow < offset; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(offset, world.Well!.SinceThrow);
    }

    [Fact]
    public void The_times_are_those_of_the_approved_movement()
    {
        // The probe the human accepted (issue #438): the coins land after 22 ticks, a hit breaks the spouts off at 40,
        // a miss is over at 80, the third miss leaves the well dry at 122; a Common piece rests at 136, a Vampiric one at 192.
        Assert.Equal(22, WellThrowTiming.CoinLand);
        Assert.Equal(40, WellThrowTiming.BreakTick(hit: true));
        Assert.Equal(62, WellThrowTiming.BreakTick(hit: false));
        Assert.Equal(80, WellThrowTiming.MissDone);
        Assert.Equal(122, WellThrowTiming.DryTick(hit: false, ItemTier.Common));
        Assert.Equal(136, WellThrowTiming.SettleTick(ItemTier.Common));
        Assert.Equal(192, WellThrowTiming.SettleTick(ItemTier.Vampiric));
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void The_piece_is_taken_from_the_tick_it_rests_at_the_rim_and_not_one_before(ItemTier tier)
    {
        foreach (var early in new[] { true, false })
        {
            var world = AtTheWell(Of(1f, tier));
            world.Tick(PressF);
            var drop = Assert.Single(world.EquipmentDrops);
            Assert.Equal(tier, drop.Piece.Tier);
            LookAtThePiece(world.Player, drop);
            var settle = WellThrowTiming.SettleTick(tier);
            var pressAt = early ? settle - 1 : settle;

            // What is offered between two ticks is what the next tick takes.
            RunUntil(world, pressAt - 1);
            Assert.Equal(!early, drop.CanInteract);
            world.Tick(PressF);

            Assert.Equal(pressAt, world.Well!.SinceThrow);
            Assert.Equal(!early, world.Events.OfType<EquipmentTaken>().Any(taken => taken.DropId == drop.Id));
        }
    }

    [Theory]
    [InlineData(1f, ItemTier.Common)]
    [InlineData(1f, ItemTier.Vampiric)]
    [InlineData(0f, ItemTier.Common)] // the third miss
    public void The_water_runs_until_the_spouts_break_off_and_the_well_is_dry_when_the_basin_has_run_out(float hitChance, ItemTier tier)
    {
        var world = AtTheWell(Of(hitChance, tier));
        var hit = hitChance > 0f;
        for (var miss = 0; !hit && miss < Values.MaxThrows - 1; miss++)
        {
            world.Tick(PressF);
            RunUntil(world, WellThrowTiming.MissDone - 1);
            Assert.False(world.Well!.IsSpent);
            Assert.True(world.Well.WaterRuns);
            world.Tick(PlayerInput.None);
        }

        world.Tick(PressF);
        var well = world.Well!;
        var breakTick = WellThrowTiming.BreakTick(hit);
        var dryTick = WellThrowTiming.DryTick(hit, tier);

        for (var offset = 0; offset <= dryTick + 30; offset++)
        {
            Assert.Equal(offset, well.SinceThrow);
            Assert.True(well.IsSpent, $"tick {offset}");
            Assert.Equal(offset < breakTick, well.WaterRuns);
            Assert.Equal(offset >= dryTick, well.IsDry);
            world.Tick(PlayerInput.None);
        }
    }

    [Fact]
    public void While_a_miss_plays_the_well_takes_nothing_and_takes_the_next_throw_when_it_is_over()
    {
        var world = AtTheWell(Of(0f));
        world.Tick(PressF);
        var silver = world.Player.Silver;

        // F pressed every second tick all through the miss.
        for (var offset = 1; offset < WellThrowTiming.MissDone; offset++)
        {
            world.Tick(offset % 2 == 1 ? PressF : PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is WellOfSiriusUsed);
            Assert.False(world.Well!.OfferFor(world.Player).IsPossible);
        }

        Assert.Equal(silver, world.Player.Silver);
        world.Tick(PressF);

        Assert.Single(world.Events, e => e is WellOfSiriusUsed);
        Assert.Equal(silver - Values.Price, world.Player.Silver);
        Assert.Equal(Values.MaxThrows - 2, world.Well!.ThrowsLeft);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_throw_plays_on_while_the_player_is_dead_or_gone(bool dies)
    {
        var world = AtTheWell(Of(1f));
        world.Tick(PressF);
        var drop = Assert.Single(world.EquipmentDrops);
        RunUntil(world, 30);

        if (dies)
        {
            world.Player.TakeDamage(world.Player.Health, new List<GameEvent>());
            Assert.True(world.Player.IsDead);
        }
        else
        {
            world.Player.PlaceAt(new Vector3(1.5f * Level.CellSize, 0f, 5.5f * Level.CellSize));
        }

        RunUntil(world, WellThrowTiming.DryTick(hit: true, ItemTier.Common));

        Assert.True(world.Well!.IsDry);
        Assert.Same(drop, Assert.Single(world.EquipmentDrops));
        Assert.False(drop.IsRevealing);
        if (dies)
        {
            LookAtThePiece(world.Player, drop);
            world.Tick(PressF);
            Assert.DoesNotContain(world.Events, e => e is EquipmentTaken);
            return;
        }

        // Back at the rim the piece waits.
        PutBefore(world, world.Player);
        LookAtThePiece(world.Player, drop);
        world.Tick(PressF);
        Assert.Single(world.Events, e => e is EquipmentTaken);
    }

    [Fact]
    public void A_world_restarted_in_the_middle_of_a_throw_has_a_full_well_and_no_piece_coming()
    {
        var world = AtTheWell(Of(1f));
        world.Tick(PressF);
        RunUntil(world, WellThrowTiming.SurfaceTick(ItemTier.Common));

        var restarted = world.Restarted();
        Run(restarted, PlayerInput.None, WellThrowTiming.SettleTick(ItemTier.Vampiric));

        Assert.Null(restarted.Well!.LastThrow);
        Assert.False(restarted.Well.IsSpent);
        Assert.False(restarted.Well.IsBusy);
        Assert.False(restarted.Well.IsDry);
        Assert.True(restarted.Well.WaterRuns);
        Assert.Empty(restarted.EquipmentDrops);
    }

    [Fact]
    public void A_second_player_waits_out_a_miss_and_may_take_the_piece_of_a_hit()
    {
        foreach (var hit in new[] { false, true })
        {
            var world = AtTheWell(Of(hit ? 1f : 0f));
            var other = new Player(world.Level, new Random(2), balance: world.Balance) { Id = 7 };
            PutBefore(world, other);
            other.AddSilver(Values.Price);
            world.Tick(PressF);

            world.Interact(other);

            Assert.DoesNotContain(world.Events, e => e is WellOfSiriusUsed { PlayerId: 7 });
            Assert.Equal(Values.Price, other.Silver);

            if (!hit)
            {
                RunUntil(world, WellThrowTiming.MissDone);
                world.Interact(other);
                Assert.Single(world.Events, e => e is WellOfSiriusUsed { PlayerId: 7 });
                Assert.Equal(0, other.Silver);
                continue;
            }

            var drop = Assert.Single(world.EquipmentDrops);
            LookAtThePiece(other, drop);
            RunUntil(world, WellThrowTiming.SettleTick(ItemTier.Common) - 2);
            world.Interact(other);
            Assert.DoesNotContain(world.Events, e => e is EquipmentTaken);
            world.Tick(PlayerInput.None);
            world.Interact(other);
            Assert.Single(world.Events, e => e is EquipmentTaken { PlayerId: 7 });
        }
    }

    [Fact]
    public void A_piece_never_found_before_bursts_free_of_its_black_shortly_before_it_rests()
    {
        // Issue #1312 at the well: once, ChestRevealTiming.BurstBeforeEnd ticks before the piece can be taken.
        var world = AtTheWell(Of(1f, ItemTier.Epic));
        var discovery = PieceDiscovery.InMemory();
        var unlocks = new List<(long Offset, PieceUnlock Unlock)>();

        for (var tick = 0; tick <= WellThrowTiming.SettleTick(ItemTier.Epic) + 20; tick++)
        {
            world.Tick(tick == 0 ? PressF : PlayerInput.None);
            discovery.Observe(world);
            unlocks.AddRange(discovery.Unlocks.Select(unlock => (world.Well!.SinceThrow, unlock)));
        }

        var drop = Assert.Single(world.EquipmentDrops);
        var (offset, burst) = Assert.Single(unlocks, entry => entry.Unlock.Piece == drop.Piece);
        Assert.Equal(WellThrowTiming.SettleTick(ItemTier.Epic) - ChestRevealTiming.BurstBeforeEnd - 1, offset);
        Assert.Equal((-1, drop.Position), (burst.ChestId, burst.Position));
    }
}
