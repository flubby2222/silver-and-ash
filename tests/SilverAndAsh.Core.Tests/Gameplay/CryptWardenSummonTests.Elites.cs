using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

// Issue #1812: what a warden calls never adds an elite to its room - the limit of a room holds through the whole fight.
public partial class CryptWardenSummonTests
{
    [Fact]
    public void Called_ghouls_are_ordinary_ones_even_where_every_ghoul_of_the_level_is_the_stronger_variant()
    {
        var every = OnlyCalls with
        {
            Variants = OnlyCalls.Variants with { Ghoul = OnlyCalls.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
        };
        var world = Hall(every);

        var called = UntilCalled(world);

        Assert.Equal(3, called.Count);
        Assert.All(called, ghoul => Assert.False(ghoul.IsVariant));
        Assert.Single(world.Rooms[0].Enemies, enemy => enemy.Class is EnemyClass.Elite or EnemyClass.ElitePlus);
    }
}
