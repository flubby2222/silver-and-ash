using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1814: every breakable prop may hold silver, each kind with a chance of its own - containers more often than
/// furniture.
/// </summary>
public class PropSilverTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // A hall wide enough for one prop of every kind side by side, the player in front of them.
    // 17 cells wide since issue #1531: one of every kind that breaks stands side by side in it.
    private static readonly string Hall = string.Join("\n",
        Enumerable.Range(0, 9).Select(z => z is 0 or 8 ? new string('#', 17) : z == 2 ? "#......P........#" : "#...............#"));

    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    private static readonly PropKind[] Containers =
    [
        PropLibrary.Barrel, PropLibrary.Pumpkin, PropLibrary.LargeCrate, PropLibrary.MediumCrate, PropLibrary.SmallCrate,
        PropLibrary.Bucket, PropLibrary.Urn, PropLibrary.Jug,
    ];

    private static readonly PropKind[] Furniture = [PropLibrary.Table, PropLibrary.Chair, PropLibrary.Pew];

    public static TheoryData<string> BreakableKinds => new(PropLibrary.Kinds.Where(kind => kind.Breaks).Select(kind => kind.Name));

    [Fact]
    public void Every_kind_that_breaks_has_a_chance_of_silver_of_its_own()
    {
        var chances = Balance.Default.Props.SilverChances;

        foreach (var kind in PropLibrary.Kinds.Where(kind => kind.Breaks))
        {
            Assert.True(chances.Has(kind), $"No chance of silver for the {kind.Name}.");
            Assert.True(chances.Of(kind) > 0f, $"A {kind.Name} never holds silver.");
        }
    }

    [Fact]
    public void Every_kind_that_breaks_is_a_container_or_furniture_and_containers_hold_silver_more_often()
    {
        var chances = Balance.Default.Props.SilverChances;

        Assert.Equal(
            PropLibrary.Kinds.Where(kind => kind.Breaks).Select(kind => kind.Name).Order(),
            Containers.Concat(Furniture).Select(kind => kind.Name).Order());
        Assert.All(Containers, container => Assert.All(Furniture, piece =>
            Assert.True(chances.Of(container) > chances.Of(piece), $"The {container.Name} holds no more often than the {piece.Name}.")));
    }

    [Theory]
    [MemberData(nameof(BreakableKinds))]
    public void Each_kind_reads_its_own_chance_from_the_file_and_leaves_the_others(string name)
    {
        var key = SilverKey(PropLibrary.Kinds.Single(kind => kind.Name == name));
        var file = BalanceFile.Parse($$"""{ "props": { "silverChances": { "{{key}}": 0.75 } } }""");

        Assert.Empty(file.Warnings);
        foreach (var kind in PropLibrary.Kinds.Where(kind => kind.Breaks))
        {
            var expected = kind.Name == name ? 0.75f : Balance.Default.Props.SilverChances.Of(kind);
            Assert.Equal(expected, file.Balance.Props.SilverChances.Of(kind));
        }
    }

    [Theory]
    [MemberData(nameof(BreakableKinds))]
    public void A_prop_holds_silver_by_the_chance_of_its_own_kind(string name)
    {
        // Only this kind may hold silver: of one of every kind only it gives some, whatever the seed says.
        var only = Balance.Default with { Props = Balance.Default.Props with { SilverChances = OnlyFor(name) } };
        var props = OneOfEveryKind();

        for (var seed = 1; seed <= 5; seed++)
        {
            var world = new GameWorld(LevelParser.Parse(Hall).WithProps(props), seed, only);

            var gave = world.Props.ToList().Select(piece => (piece.Prop.Kind.Name, Silver: Break(world, piece))).ToList();

            Assert.Equal([name], gave.Where(prop => prop.Silver > 0).Select(prop => prop.Name));
        }
    }

    [Fact]
    public void In_the_generated_levels_each_kind_holds_silver_as_often_as_its_chance_says()
    {
        var chances = Balance.Default.Props.SilverChances;
        var seen = new Dictionary<string, (int All, int WithSilver, double Expected)>();
        for (var seed = 1; seed <= 200; seed++)
        {
            var built = Catacombs.Build(seed, Balance.Default);
            var world = new GameWorld(built.Level, built.Seed, Balance.Default, built.Doors, built.Rooms, built.Chests, built.Well, built.Teleporters);
            foreach (var piece in world.Props.Where(piece => piece.Prop.Kind.Breaks))
            {
                var group = Furniture.Contains(piece.Prop.Kind) ? "furniture" : "containers";
                var (all, with, expected) = seen.GetValueOrDefault(group);
                seen[group] = (all + 1, with + (piece.Silver > 0 ? 1 : 0), expected + chances.Of(piece.Prop.Kind));
            }
        }

        // Each prop counts with the chance of its own kind: a kind set apart from the others moves what is expected with it.
        foreach (var group in new[] { "containers", "furniture" })
        {
            var (all, with, expected) = seen[group];
            Assert.True(all > 500, $"Only {all} {group}: too few to tell.");
            Assert.InRange((double)with / all, (expected / all) - 0.04, (expected / all) + 0.04);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_changed_chance_of_one_kind_moves_the_silver_of_no_other_prop(int seed)
    {
        // Every prop takes the same draws, whether it holds silver or not: else the next one would get other silver.
        var always = Luck(SilverChanceOfEveryKind(1f));
        var never = Luck(SilverChanceOfEveryKind(1f) with { Barrel = 0f });
        Prop[] props = [.. new[] { PropLibrary.Barrel, PropLibrary.CandleStand, PropLibrary.Table, PropLibrary.Barrel, PropLibrary.Urn, PropLibrary.Chair }
            .Select((kind, i) => new Prop(kind, 4f + (i * 3f), 10f))];

        var with = new GameWorld(LevelParser.Parse(Hall).WithProps(props), seed, always).Props.Select(piece => piece.Silver).ToList();
        var without = new GameWorld(LevelParser.Parse(Hall).WithProps(props), seed, never).Props.Select(piece => piece.Silver).ToList();

        Assert.Equal([0, without[1], without[2], 0, without[4], without[5]], without);
        Assert.Equal([with[1], with[2], with[4], with[5]], [without[1], without[2], without[4], without[5]]);
        Assert.All(new[] { with[0], with[2], with[3], with[4], with[5] }, silver => Assert.True(silver > 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Each_crate_of_the_stack_counts_for_itself(bool smallHolds)
    {
        // The stack of the level format: the small crate on the large one falls when that breaks, and keeps what is in it.
        var balance = Luck(SilverChanceOfEveryKind(1f) with { SmallCrate = smallHolds ? 1f : 0f });
        var world = new GameWorld(LevelParser.Parse("#####\n#...#\n#.c.#\n#...#\n#.P.#\n#####"), balance: balance);
        var crates = world.Props.ToList();
        Assert.Equal(["large crate", "medium crate", "small crate"], crates.Select(piece => piece.Prop.Kind.Name));

        var large = Break(world, crates[0]);
        Assert.NotNull(crates[2].Fall);
        var medium = Break(world, crates[1]);
        Run(world, PlayerInput.None, Second);
        var small = Break(world, crates[2]);

        Assert.Equal([crates[0].Silver, crates[1].Silver, crates[2].Silver], [large, medium, small]);
        Assert.True(large > 0);
        Assert.True(medium > 0);
        Assert.Equal(smallHolds, small > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_blow_a_shot_and_a_knife_get_the_same_silver_out_of_a_barrel(int seed)
    {
        var barrel = new Prop(PropLibrary.Barrel, 14f, 9f);
        var (blow, shot, knife) = (World(), World(), World());
        knife.Player.Equip(0, WeaponKind.ThrowingKnives);

        var amounts = new[]
        {
            Attack(blow, PlayerInput.None with { Melee = true }),
            Attack(shot, PlayerInput.None with { Shoot = true }),
            Attack(knife, PlayerInput.None with { Shoot = true }),
        };

        Assert.True(amounts[0] > 0, "Nothing inside - the test would prove nothing.");
        Assert.Equal([amounts[0], amounts[0], amounts[0]], amounts);

        GameWorld World() => new(LevelParser.Parse(Hall).WithProps([barrel]), seed, Luck(SilverChanceOfEveryKind(1f)));

        int Attack(GameWorld world, PlayerInput press)
        {
            world.Player.PlaceAt(new Vector3(barrel.Centre.X, 0f, barrel.Centre.Y - 1.5f));
            PhotoStudio.Face(world.Player, new Vector3(barrel.Centre.X, barrel.Top / 2f, barrel.Centre.Y));
            var events = Run(world, press, 1);
            events.AddRange(Run(world, PlayerInput.None, Second));
            Assert.Single(events.OfType<PropBroken>());
            return Assert.Single(events.OfType<SilverDropped>()).Amount;
        }
    }

    // Amounts far apart, so a shifted draw shows.
    private static Balance Luck(PropSilverBalance chances) =>
        Balance.Default with { Props = Balance.Default.Props with { SilverChances = chances, SilverMin = 1, SilverMax = 1000 } };

    private static PropSilverBalance OnlyFor(string name)
    {
        var none = SilverChanceOfEveryKind(0f);
        return name switch
        {
            "barrel" => none with { Barrel = 1f },
            "pumpkin" => none with { Pumpkin = 1f },
            "large crate" => none with { LargeCrate = 1f },
            "medium crate" => none with { MediumCrate = 1f },
            "small crate" => none with { SmallCrate = 1f },
            "table" => none with { Table = 1f },
            "chair" => none with { Chair = 1f },
            "bucket" => none with { Bucket = 1f },
            "urn" => none with { Urn = 1f },
            "jug" => none with { Jug = 1f },
            "pew" => none with { Pew = 1f },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A new kind that breaks needs a line here."),
        };
    }

    private static Prop[] OneOfEveryKind() =>
        [.. PropLibrary.Kinds.Where(kind => kind.Breaks).Select((kind, i) => new Prop(kind, 3f + (i * 2.8f), 10f))];

    // Breaks this prop as blows of the blade would, and returns the silver that fell out of it.
    private static int Break(GameWorld world, PropPiece piece)
    {
        var before = world.Events.OfType<SilverDropped>().Sum(dropped => dropped.Amount);
        world.HitAtOnce(piece, piece.HitsToBreak, Vector3.UnitZ);
        Assert.Equal(PropCondition.Broken, piece.Condition);
        return world.Events.OfType<SilverDropped>().Sum(dropped => dropped.Amount) - before;
    }
}
