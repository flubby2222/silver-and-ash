using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1443: the model files of the props and the moment a hit on one is seen.</summary>
public class PropModelTests
{
    public static TheoryData<string> Models() => [.. PropModels.Models];

    [Fact]
    public void Every_kind_of_prop_has_its_model_and_one_that_breaks_a_broken_one()
    {
        foreach (var kind in PropLibrary.Kinds)
        {
            Assert.Contains(kind.Model, PropModels.Models);
            Assert.True(!kind.Breaks || PropModels.HasBroken(kind.Model), $"{kind.Name} breaks but has no broken model.");
            if (kind.Node is { } node)
            {
                Assert.Contains(node, PropModels.Parts(kind.Model).Select(part => part.Name));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void The_files_have_the_parts_the_game_draws_and_the_broken_one_the_same_nodes(string model)
    {
        var expected = PropModels.Parts(model).Select(part => part.Name).Order().ToList();
        var whole = Read(model, broken: false);

        Assert.Equal(expected, whole.Keys.Order());
        if (PropModels.HasDamaged(model))
        {
            var damaged = ReadFile(PropModels.DamagedFileName(model));
            Assert.Equal(expected, damaged.Keys.Order());
            Assert.All(expected, name => Assert.Equal(whole[name].Pivot, damaged[name].Pivot));
        }

        if (!PropModels.HasBroken(model))
        {
            return;
        }

        var broken = Read(model, broken: true);
        Assert.Equal(expected, broken.Keys.Order());
        foreach (var name in expected)
        {
            Assert.Equal(whole[name].Pivot, broken[name].Pivot);
        }
    }

    [Fact]
    public void A_swing_is_seen_when_the_blade_arrives_a_shot_at_once_a_knife_as_it_is_dealt()
    {
        var balance = Balance.Default;

        var blade = PropImpact.DelayTicks(WeaponKind.SilverBlade, balance);
        Assert.Equal(SimulationClock.SecondsToTicks(HitStop.SecondsToImpact(WeaponKind.SilverBlade, balance.Blade.Cooldown)), blade);
        Assert.InRange(blade, 7, 11); // the accepted motions reckon with 8 (issue #1449)
        Assert.Equal(
            SimulationClock.SecondsToTicks(HitStop.SecondsToImpact(WeaponKind.Club, balance.Club.Cooldown)),
            PropImpact.DelayTicks(WeaponKind.Club, balance));
        Assert.Equal(PropImpact.ShotTicks, PropImpact.DelayTicks(WeaponKind.Pistol, balance));
        Assert.Equal(PropImpact.ShotTicks, PropImpact.DelayTicks(WeaponKind.Blunderbuss, balance));
        Assert.Equal(0, PropImpact.DelayTicks(WeaponKind.ThrowingKnives, balance));
        Assert.All(
            Enum.GetValues<WeaponKind>(),
            weapon => Assert.Equal(PropImpact.Swings(weapon), PropImpact.DelayTicks(weapon, balance) > PropImpact.ShotTicks));
    }

    private static Dictionary<string, GlbPart> Read(string model, bool broken) => ReadFile(PropModels.FileName(model, broken));

    private static Dictionary<string, GlbPart> ReadFile(string file) =>
        GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + file))).ToDictionary(part => part.Name);
}
