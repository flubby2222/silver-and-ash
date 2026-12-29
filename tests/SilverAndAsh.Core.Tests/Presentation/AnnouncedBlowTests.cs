using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Every kind of enemy that warns of an attack has to be known to <see cref="HeldBlows"/> (review of PR #1776): a hit
/// reaction that asks <see cref="HeldBlows.CameBeforeWarning"/> still throws its figure a little way into a warning for a
/// blow struck before it (issue #1022) - for a kind HeldBlows does not know, every blow counts as struck before it. A new
/// kind has to be entered here: with its warning, or with why it needs none.
/// </summary>
public sealed class AnnouncedBlowTests
{
    private const string Hall = """
        .........
        .........
        .........
        ....P....
        .........
        .........
        .........
        .........
        .........
        """;

    // The kinds whose reaction asks: how one of them warns, and how many cells ahead of the player it is set so that it does.
    private static readonly Dictionary<Type, (int Ahead, Func<IEnemy, bool> Warns)> Asking = new()
    {
        [typeof(Ghoul)] = (1, enemy => ((Ghoul)enemy).IsAnnouncingBlow),
        [typeof(Bat)] = (4, enemy => BatRecoilPose.WarningOf((Bat)enemy) is not null),
        [typeof(CrossbowSkeleton)] = (4, enemy => ((CrossbowSkeleton)enemy).State == CrossbowSkeletonState.Announcing),
    };

    // The kinds that need no line in HeldBlows.
    private static readonly Dictionary<Type, string> NotAsking = new()
    {
        [typeof(CryptWarden)] = "His reaction never asks: while he warns it takes no pose at all (see the test below).",
        [typeof(Gorm)] = "He has no hit reaction: nothing throws him.",
    };

    [Fact]
    public void Every_kind_of_enemy_is_entered()
    {
        var kinds = typeof(IEnemy).Assembly.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IEnemy)));

        Assert.Equal(
            kinds.Select(type => type.Name).Order(StringComparer.Ordinal),
            Asking.Keys.Concat(NotAsking.Keys).Select(type => type.Name).Order(StringComparer.Ordinal));
    }

    // If the warden's reaction starts to ask, or Gorm gets one, they belong with the others.
    [Fact]
    public void The_kinds_left_out_have_no_reaction_that_asks()
    {
        Assert.DoesNotContain(
            typeof(CryptWardenReactions).GetMethod(nameof(CryptWardenReactions.OnHit))!.GetParameters(),
            parameter => parameter.ParameterType == typeof(bool));
        Assert.DoesNotContain(
            typeof(HeldBlows).Assembly.GetTypes(),
            type => type.Name.StartsWith("Gorm", StringComparison.Ordinal) && (type.Name.Contains("Recoil") || type.Name.Contains("Reaction")));
    }

    [Theory]
    [InlineData(typeof(Ghoul))]
    [InlineData(typeof(Bat))]
    [InlineData(typeof(CrossbowSkeleton))]
    public void A_shot_during_its_warning_did_not_come_before_it(Type kind)
    {
        var (ahead, warns) = Asking[kind];
        (int, int)[] At(Type wanted) => kind == wanted ? [(4, 3 + ahead)] : [];
        var balance = Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 100_000 },
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 },
            Bat = Balance.Default.Bat with { MaxHealth = 100_000 },
            CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = 100_000 },
        };
        var level = LevelParser.Parse(Hall).WithEnemies(At(typeof(Ghoul)), At(typeof(Bat)), null, null, At(typeof(CrossbowSkeleton)));
        var world = new GameWorld(level, 1, balance);
        var enemy = world.Enemies.Single();
        var blows = new HeldBlows(world.Player.Id);
        void Tick(PlayerInput input)
        {
            PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
            world.Tick(input);
            blows.Read(world, 0f);
        }

        for (var tick = 0; tick < 1800 && !warns(enemy); tick++)
        {
            Tick(PlayerInput.None);
        }

        Assert.True(warns(enemy), $"{kind.Name} never warned.");
        Tick(PlayerInput.None with { Shoot = true });

        Assert.True(warns(enemy));
        var hit = Assert.Single(blows.Shown.OfType<TargetHitBy>(), hit => hit.TargetId == enemy.Id);
        Assert.False(blows.CameBeforeWarning(hit));
    }
}
