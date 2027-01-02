using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1733: what the walkers ask for in every tick comes in lists the world writes anew each time. That only works as
/// long as nobody keeps one of them - whoever did would read the answer given to somebody else.
/// </summary>
public class TickBuffersTests
{
    // Every kind of enemy in one hall, with a chest, a dummy and the well.
    private static GameWorld World(int seed = 1) =>
        new(
            LevelParser.Parse(
                "..............\n..G...G...B...\n..............\n......P.......\n..............\n....T......D..\n..............\n..............")
                .WithEnemies([(2, 1), (6, 1)], [(10, 1)], [(0, 6)], [(11, 2)], [(12, 6)]),
            seed, Balance.Default,
            chests: [new ChestPlan(8, 3, 0, ItemTier.Common, IsLocked: false, RisesWhenCleared: false)],
            well: new WellPlan(3, 7, 0))
        {
            PlayersCannotDie = true,
        };

    /// <summary>
    /// After every tick: none of the lists can be reached from an enemy, a dummy or a player, over whatever object, nor from
    /// the events of the tick.
    /// </summary>
    [Fact]
    public void Nobody_keeps_a_list_the_world_writes_anew()
    {
        var world = World();
        var buffers = Buffers(world);
        Assert.True(buffers.Count >= 6, $"Only {buffers.Count} lists found: {string.Join(", ", buffers.Values)}");
        var starts = world.Enemies.ToDictionary(enemy => enemy.Id, enemy => enemy.Body.Position);

        for (var tick = 1; tick <= 600; tick++)
        {
            // Blows now and then, so that some of them are pushed and stagger.
            world.Tick(PlayerInput.None with { Melee = tick % 40 < 2 });
            if (KeptBy([.. world.Targets, .. world.Players, world.Events], buffers) is { } way)
            {
                Assert.Fail($"Tick {tick}: {way}");
            }
        }

        // They did act: each has moved.
        Assert.All(world.Enemies.Where(enemy => starts.ContainsKey(enemy.Id)), enemy => Assert.NotEqual(starts[enemy.Id], enemy.Body.Position));
    }

    /// <summary>The counterpart: kept as it is, in a question not yet asked or in a captured variable, a list is found; a copy is fine.</summary>
    [Fact]
    public void The_search_finds_a_list_that_is_kept()
    {
        var world = World();
        var buffers = Buffers(world);
        var list = world.ObstaclesFor(world.Ghouls[0]);

        Assert.NotNull(KeptBy([new Keeper(list)], buffers));
        Assert.NotNull(KeptBy([new Keeper(list.Where(body => body.Radius > 0f))], buffers));
        Assert.NotNull(KeptBy([new Keeper(new Func<int>(() => list.Count))], buffers));
        Assert.Null(KeptBy([new Keeper(list.ToList())], buffers));
    }

    /// <summary>
    /// A new kind of enemy has to be in the others' way too: the world knows its kinds in <see cref="GameWorld.Targets"/> and once
    /// more where the bodies are gathered.
    /// </summary>
    [Fact]
    public void Every_target_but_oneself_is_in_the_way_in_the_order_of_the_targets()
    {
        var world = World();
        var kinds = typeof(GameWorld).Assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IEnemy)));
        Assert.Empty(kinds.Except(world.Enemies.Select(enemy => enemy.GetType())));

        AssertInTheWayOfEachOther(world);

        // Whoever can no longer be hit is in nobody's way.
        world.Ghouls[1].TakeDamage(10_000, []);
        Assert.False(world.Ghouls[1].IsHittable);
        AssertInTheWayOfEachOther(world);
    }

    private static void AssertInTheWayOfEachOther(GameWorld world)
    {
        foreach (var self in world.Targets)
        {
            CylinderBody[] expected =
            [
                .. world.Players.Select(player => player.Body),
                .. world.Targets.Where(target => target.IsHittable && target != self).Select(target => target.Body),
                world.Chests[0].RoundBody,
                world.Well!.Body,
            ];
            Assert.Equal(expected, world.ObstaclesFor(self));
        }
    }

    [Fact]
    public void In_a_world_without_a_boss_a_chest_or_a_well_there_are_just_the_others()
    {
        var world = new GameWorld(LevelParser.Parse("P..G..G"), 1, Balance.Default);

        Assert.Equal([world.Player.Body, world.Ghouls[1].Body], world.ObstaclesFor(world.Ghouls[0]));
    }

    [Fact]
    public void Asking_who_is_in_the_way_makes_no_object()
    {
        var world = World();
        ITarget[] walkers = [world.Ghouls[0], world.Gorm!, world.CryptWardens[0], world.CrossbowSkeletons[0]];
        foreach (var walker in walkers)
        {
            world.ObstaclesFor(walker);
        }

        const int Times = 50;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Times; i++)
        {
            foreach (var walker in walkers)
            {
                world.ObstaclesFor(walker);
            }
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // Every list and set the two classes write anew, by object, with its name. The cells of the props and of the stairs are
    // not written anew but replaced.
    private static Dictionary<object, string> Buffers(GameWorld world)
    {
        string[] replaced = ["_propCells", "_stairsCells"];
        var buffers = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        foreach (var owner in FieldsOf(typeof(GameWorld)).Select(field => field.GetValue(world)).Where(value => value is EnemyObstacles or EnemyWays))
        {
            foreach (var field in FieldsOf(owner!.GetType()).Where(field => field.Name.StartsWith('_') && !replaced.Contains(field.Name)))
            {
                if (field.GetValue(owner) is ICollection or HashSet<(int X, int Z)>)
                {
                    buffers.Add(field.GetValue(owner)!, $"{owner.GetType().Name}.{field.Name}");
                }
            }
        }

        return buffers;
    }

    // Everything the roots hold, over fields, elements and captured variables, without going on through the world itself: it
    // owns the lists, nor through a level, which never changes. Returns the way to the first one found, or null.
    private static string? KeptBy(IEnumerable<object> roots, Dictionary<object, string> buffers)
    {
        var from = new Dictionary<object, object?>(ReferenceEqualityComparer.Instance);
        var ahead = new Queue<object>();
        foreach (var root in roots)
        {
            Add(root, null);
        }

        while (ahead.TryDequeue(out var holder))
        {
            if (buffers.TryGetValue(holder, out var name))
            {
                var way = name;
                for (var at = from[holder]; at is not null; at = from[at])
                {
                    way = $"{at.GetType().Name} > {way}";
                }

                return way;
            }

            if (holder is Array array)
            {
                foreach (var element in array)
                {
                    Add(element, holder);
                }

                continue;
            }

            foreach (var field in FieldsOf(holder.GetType()))
            {
                Add(field.GetValue(holder), holder);
            }
        }

        return null;

        void Add(object? value, object? holder)
        {
            if (value is null or string or Pointer or GameWorld or MemberInfo or Module or Assembly or Level
                || !HoldsObjects(value.GetType()) || !from.TryAdd(value, holder))
            {
                return;
            }

            ahead.Enqueue(value);
        }
    }

    private static readonly Dictionary<Type, FieldInfo[]> Fields = [];

    // All fields that can hold an object, those of the base classes too.
    private static FieldInfo[] FieldsOf(Type type)
    {
        lock (Fields)
        {
            if (!Fields.TryGetValue(type, out var fields))
            {
                const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var found = new List<FieldInfo>();
                for (var at = type; at is not null; at = at.BaseType)
                {
                    found.AddRange(at.GetFields(Own).Where(field => !field.FieldType.IsPointer && !field.FieldType.IsByRefLike && HoldsObjects(field.FieldType)));
                }

                Fields[type] = fields = [.. found];
            }

            return fields;
        }
    }

    private static bool HoldsObjects(Type type) =>
        type.IsArray ? HoldsObjects(type.GetElementType()!)
        : !type.IsValueType || (!type.IsPrimitive && !type.IsEnum
            && type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(field => field.FieldType != type && HoldsObjects(field.FieldType)));

    private sealed class Keeper(object kept)
    {
        public object Kept { get; } = kept;
    }
}
