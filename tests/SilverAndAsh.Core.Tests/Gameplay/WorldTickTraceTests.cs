using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Pins down what <see cref="GameWorld.Tick"/> does, tick by tick (issue #486: splitting it into named phases must not
/// change anything). A bot with a fixed seed plays in a hall with dummies, ghouls, bats and Gorm; after every tick the
/// trace gets the state of the player, of every target and of everything lying or flying, together with the kinds of
/// the events of that tick in their order. The test compares a checksum of the trace with the one written down below.
/// <para>
/// The other world tests check single rules; this one catches what they cannot see - two phases in a new order, a phase
/// left out, a value read one phase too early. If a change to the world's behaviour (or to <see cref="Balance.Default"/>)
/// is meant, the checksum changes with it: the pull request says so and puts in the new one (the test prints it). A pure
/// refactoring never touches it.
/// </para>
/// <para>
/// Numbers are written with four decimals and events only by their kind: the last bit of sine and cosine may differ
/// between Windows and Linux (the CI) - a real change shows up far above that. The bot only looks up and down, so its
/// walking directions stay exact.
/// </para>
/// </summary>
public class WorldTickTraceTests
{
    // Checksum of the trace as GameWorld.Tick wrote it before the split into phases (issue #486, main at bf060b80) - new
    // since issue #484: the world draws from a stream of its own (SeedStream.World), no longer from the seed itself, so
    // bats, Gorm and the drops roll other numbers for the same seed.
    // Changed on purpose in #1024: a melee press made while the blade cools down is remembered for
    // player.attackBufferWindow and starts the charge in the first ready tick. With a window of 0 the trace gives the
    // checksum from before, byte for byte.
    // Changed on purpose in #1025: a dodge or dash breaks off the recovery of a swing and a reload (ActionPriority). With
    // the four entries for dodge and dash against MeleeRecovery and Reload set to false the trace gives the checksum from
    // before, byte for byte.
    // Changed on purpose in #1281: a dodge or dash that finds the reload within player.reloadDashBuffer of its end no
    // longer breaks it off. With the buffer at 0 the trace gives the checksum from before, byte for byte.
    // Changed on purpose in #977: the blade's cone is 60 instead of 90 degrees, so the bot hits less; with seed 495 it no longer
    // took up dropped silver in the run, so the seed is 498 (the bot reaches every phase again) and the checksum is new.
    // Changed on purpose in #1015: Core tells about a multi-kill (MultiKill), so the event stands in the trace. With this one
    // event not added the trace gives the checksum from before, byte for byte.
    // Changed on purpose in #1593: the combo of both hands counts and tells about it (ComboCounted, ComboTierReached,
    // ComboEnded, ComboKill). With these four events left out of the trace it gives the checksum from before, byte for byte.
    // Changed on purpose in #1573: ghoul and bat notice a player from 19 m instead of 12 and 15, so nobody in sight stands
    // idle. With the old sight ranges seed 498 gives the checksum from before (3677A92C...), byte for byte. With the new
    // ones the bot kills no ghoul with seed 498; the next seed, 499, reaches every phase again.
    // Changed on purpose in #1086: a charged blow can stagger the enemy it hits, which then stands for a moment
    // (EnemyStaggered). With a chance of 0 for every blow the trace gives the checksum from before (336CBB54...), byte
    // for byte.
    // Changed on purpose in #1087: a charged blow in the last moment before an attack counters it (EnemyCountered). With
    // a CounterBalance.MinCharge of 2, which no blow reaches, the trace gives the checksum from before (2C74EBB5...),
    // byte for byte.
    // Changed on purpose in round 3 of #1087: a countered enemy stands until the weapon arrives in the picture and flies
    // only then (CounterLanded). With no ticks in between and this event not added the trace gives the checksum from
    // before (7CB38C47...), byte for byte.
    // Changed on purpose in #1087 once more: a counter that kills tells of itself too (EnemyCountered, CounterLanded). With
    // these two events left out for the enemies it killed the trace gives the checksum from before (2159D4A1...), byte for byte.
    // Changed on purpose in #1403: attacks on one player land attackTurns.gap apart, an enemy out of sight holds back for
    // attackTurns.behindDelay. With both at 0 seed 499 gives the checksum from before (ED259226...), byte for byte. With the
    // rule the bot survives the second run with seed 499 (no RunLost); 502 is the next seed that reaches every phase again.
    // Before the merge the way they wait changed twice more, both named in the issue: Prowling with attackTurns.waitSideTime,
    // and one that loses its reach for a moment keeps its place for a second (AttackTurns). The proof above still holds, see
    // Without_the_turns_of_attacks_the_trace_is_the_one_from_before_them.
    // Changed on purpose in #1595: a sixth boon (Boon.Stagger) is in the pool, so a level up offers other boons and the bot
    // picks among six. With that boon left out of the offers and of the bot's picks seed 502 gives the checksum from before
    // (6F7D77DD...), byte for byte. With it no bat dies with seed 502; 505 is the next seed that reaches every phase again.
    // Changed on purpose in #1028: a shot that passes an enemy within shotWidths.*.enemies hits it in the body. With every
    // width at 0 the trace gives the checksum from before (9EAB31A7...), byte for byte, see
    // Without_the_width_of_shots_the_trace_is_the_one_from_before_it.
    // Changed on purpose in #1797 (seen once #1028 was merged in): the combo's tiers begin at 3, 6 and 10 hits instead of
    // 5, 10 and 15 and give damage as shipped. With the tiers at 5, 10 and 15 and experience for them the trace gives the
    // checksum from before (4D2B380E...), byte for byte, see With_the_combo_from_before_the_trace_is_the_one_from_before_it.
    // Changed on purpose in #1816: ghouls after one player part and come from different sides (surround in balance.json). With
    // surround.angle and attackTurns.waitSlack at 0 seed 505 gives the checksum from before (03842CB0...), byte for byte, see
    // Without_the_ghouls_spreading_round_a_player_the_trace_is_the_one_from_before_it. With them parting no ghoul dies with
    // seed 505 any more; 509 is the next seed that reaches every phase again. Measured with #1797 merged in: seed 509 gives
    // the same checksum with the combo as without it.
    private const string HallChecksum = "459386B238A51FC8FD0205AC75B0C46B8D96D4A9A38F688C4011B2EC7ECA5F98";

    private const int Seed = 509;

    [Fact]
    public void A_bot_run_in_a_hall_full_of_enemies_gives_the_same_trace_as_before()
    {
        var trace = BothRuns(Seed);

        Assert.True(HallChecksum == Checksum(trace), $"The world trace changed - new checksum {Checksum(trace)}.");
    }

    [Fact]
    public void Without_the_turns_of_attacks_the_trace_is_the_one_from_before_them()
    {
        // The proof named above (#1403): only the rule itself changed the trace, nothing beside it.
        // Since #1816 the ghouls spread round a player as well, which came later: here they do not.
        var noTurns = NoSurround with { AttackTurns = NoSurround.AttackTurns with { Gap = 0f, BehindDelay = 0f } };
        var trace = HallTrace(499, 3000, cannotDie: true, noTurns) + HallTrace(499, 600, cannotDie: false, noTurns);

        Assert.True(Checksum(trace) == "ED25922676BDD1991C0469223D3AD20F5E555568CFCE7946E9685B2033E67286", $"checksum {Checksum(trace)}");
    }

    private static readonly Balance NoSurround = Balance.Default with
    {
        Surround = Balance.Default.Surround with { Angle = 0f },
        AttackTurns = Balance.Default.AttackTurns with { WaitSlack = 0f },
    };

    [Fact]
    public void Without_the_ghouls_spreading_round_a_player_the_trace_is_the_one_from_before_it()
    {
        // The proof named above (#1816): with surround.angle and attackTurns.waitSlack at 0 every ghoul goes its old way, byte for byte.
        var trace = HallTrace(505, 3000, cannotDie: true, NoSurround) + HallTrace(505, 600, cannotDie: false, NoSurround);

        Assert.True(Checksum(trace) == "03842CB0B231E977B495FC2696D50689B18B405FDE3455B22AB2311D01211678", $"checksum {Checksum(trace)}");
    }

    // Every shot a line without width, as before #1028. The ghouls that spread (#1816) came later: here they do not.
    private static Balance Lines => NoSurround with
    {
        ShotWidths = new ShotWidthsBalance { Pistol = new(), Rifle = new(), Blunderbuss = new(), StakeCrossbow = new(), ThrowingKnives = new() },
    };

    [Fact]
    public void Without_the_width_of_shots_the_trace_is_the_one_from_before_it()
    {
        // The proof named above (#1028): only shots that pass someone closely changed the trace, nothing beside them.
        var trace = HallTrace(505, 3000, cannotDie: true, Lines) + HallTrace(505, 600, cannotDie: false, Lines);

        Assert.True(Checksum(trace) == "9EAB31A78439F010AAD4DE19D94AFE79CFCDB55A3E259BC6D70BF4CA98A923BC", $"checksum {Checksum(trace)}");
    }

    [Fact]
    public void With_the_combo_from_before_the_trace_is_the_one_from_before_it()
    {
        // The proof named above (#1797): only the combo's earlier tiers and its damage changed the trace, nothing beside
        // them. The tiers at 5, 10 and 15 hits and experience for them is what the combo was before.
        // The ghouls that spread round a player (#1816) came later: here they do not.
        var former = NoSurround with
        {
            Combo = Balance.Default.Combo with { FirstTierHits = 5, SecondTierHits = 10, ThirdTierHits = 15, BonusIsDamage = false },
        };
        var trace = HallTrace(505, 3000, cannotDie: true, former) + HallTrace(505, 600, cannotDie: false, former);

        Assert.True(Checksum(trace) == "4D2B380E26EC6AAF4AB155CC3B311567548D7841C82134F545346D3BDB687500", $"checksum {Checksum(trace)}");
    }

    [Fact]
    public void The_same_seed_gives_the_same_trace_and_another_seed_another_one()
    {
        // The checksum above only means something if the run itself is repeatable - and if the bot really does
        // different things for different seeds.
        Assert.Equal(HallTrace(7, 600, cannotDie: true), HallTrace(7, 600, cannotDie: true));
        Assert.NotEqual(HallTrace(7, 600, cannotDie: true), HallTrace(8, 600, cannotDie: true));
    }

    [Fact]
    public void The_bot_reaches_the_phases_of_the_tick()
    {
        // A trace is only worth pinning down if the run reaches the phases in question: a chosen boon, the player's own
        // events, blows and shots, every kind of enemy acting, the bats' bolts, deaths, dropped silver taken up and the
        // lost run.
        var trace = BothRuns(Seed);

        foreach (var expected in new[]
                 {
                     nameof(BoonChosen), nameof(PlayerStepped), nameof(MeleeSwung), nameof(ShotFired),
                     nameof(GhoulStruck), nameof(GormWindUp), nameof(BatSpat), nameof(ProjectileHitPlayer),
                     nameof(GhoulDied), nameof(BatDied), nameof(SilverDropped), nameof(SilverTaken), nameof(RunLost),
                 })
        {
            Assert.Contains(expected, trace, StringComparison.Ordinal);
        }
    }

    // A long run in which the player cannot die (so the fights go on), then a short one that ends in their death.
    private static string BothRuns(int seed) => HallTrace(seed, 3000, cannotDie: true) + HallTrace(seed, 600, cannotDie: false);

    /// <summary>
    /// A hall without rooms (every enemy awake from the start): the player in the middle, dummies, ghouls and bats
    /// around, Gorm at the far end. The bot holds a random input for a random number of ticks.
    /// </summary>
    private static string HallTrace(int seed, int ticks, bool cannotDie, Balance? balance = null)
    {
        string[] rows =
        [
            "####################",
            "#..................#",
            "#....G....T....G...#",
            "#..................#",
            "#...B....B....B....#",
            "#..................#",
            "#..D....G...G...D..#",
            "#..................#",
            "#........P.........#",
            "#..................#",
            "#...G..........B...#",
            "#..................#",
            "####################",
        ];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), seed, balance ?? Balance.Default) { PlayersCannotDie = cannotDie };

        // Two level ups wait from the start, so the bot has boons to choose (the kills alone come too late for that).
        for (var levelUp = 0; levelUp < 2; levelUp++)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, new List<GameEvent>());
        }

        var random = new Random(seed);
        var trace = new StringBuilder();
        var input = PlayerInput.None;
        var holdTicks = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            if (holdTicks-- <= 0)
            {
                input = RandomInput(random);
                holdTicks = random.Next(2) == 0 ? random.Next(1, 6) : random.Next(1, 40);

                // Now and then look up or down - only up and down, so the walking directions stay exact.
                if (random.Next(5) == 0)
                {
                    world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, random.Next(-200, 200)) });
                }
            }

            // Buttons that only count for one tick: interaction, number keys and the choice of a boon.
            var thisTick = holdTicks == 0 ? input : input with { Interact = false, SelectSlot = null, ChooseBoon = null };
            world.Tick(thisTick);
            Write(trace, tick, world);
        }

        return trace.ToString();
    }

    private static readonly Boon[] Boons = Enum.GetValues<Boon>();

    private static PlayerInput RandomInput(Random random)
    {
        Vector2[] moves =
        [
            Vector2.Zero, new(0f, 1f), new(0f, -1f), new(1f, 0f), new(-1f, 0f), new(1f, 1f), new(-1f, 1f), new(0.5f, 1f),
        ];
        return PlayerInput.None with
        {
            Move = moves[random.Next(moves.Length)],
            Jump = random.Next(4) == 0,
            Dash = random.Next(8) == 0,
            Melee = random.Next(3) == 0,
            Shoot = random.Next(3) == 0,
            Reload = random.Next(12) == 0,
            Interact = random.Next(10) == 0,
            ChooseBoon = random.Next(4) == 0 ? Boons[random.Next(Boons.Length)] : null,
            SelectSlot = random.Next(15) == 0 ? random.Next(3) : null,
        };
    }

    private static void Write(StringBuilder trace, int tick, GameWorld world)
    {
        var player = world.Player;
        trace.Append(CultureInfo.InvariantCulture, $"{tick} pos={V(player.Position)} health={player.Health}")
            .Append(CultureInfo.InvariantCulture, $" projectiles={world.Projectiles.Count} loot={world.Loot.Count}")
            .Append(CultureInfo.InvariantCulture, $" pickups={world.Pickups.Count} drops={world.EquipmentDrops.Count}")
            .Append(CultureInfo.InvariantCulture, $" won={world.IsWon} restart={world.ShouldRestart}");
        foreach (var target in world.Targets)
        {
            trace.Append(CultureInfo.InvariantCulture, $" #{target.Id}={V(target.Body.Position)}/{target.IsHittable}");
        }

        foreach (var projectile in world.Projectiles)
        {
            trace.Append(' ').Append(V(projectile.Position));
        }

        foreach (var gameEvent in world.Events)
        {
            trace.Append(' ').Append(gameEvent.GetType().Name);
        }

        trace.Append('\n');
    }

    private static string F(float value) => value.ToString("F4", CultureInfo.InvariantCulture);

    private static string V(Vector3 value) => $"({F(value.X)};{F(value.Y)};{F(value.Z)})";

    private static string Checksum(string trace) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(trace)));
}
