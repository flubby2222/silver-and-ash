using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>All crossbow skeletons of a run in the picture (issue #334): flash, hold on a melee hit, and those that are gone.</summary>
public class CrossbowSkeletonMotionsTests
{
    private const float Frame = 1f / 60f;

    private readonly Level _level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 20).Select(z => (z == 0 ? "P" : ".") + new string('.', 19))));
    private readonly CrossbowSkeleton _skeleton = new(3, new Vector3(20f, 0f, 20f), -Vector3.UnitZ);
    private readonly CrossbowSkeletonMotions _motions = new(Balance.Default.CrossbowSkeleton, CrossbowSkeletonFilm.Fall);
    private readonly HitStop _hold = new(0, HitStopSettings.Default);

    [Fact]
    public void A_weapon_hit_flashes_and_burning_does_not()
    {
        Pass(1);
        _motions.OnEvent(new CrossbowSkeletonHit(_skeleton.Id, 1) { Kind = DamageKind.Burn });
        Assert.Equal(default, _motions.ReactionOf(_skeleton.Id));
        _motions.OnEvent(new CrossbowSkeletonHit(99, 1));
        Assert.Equal(default, _motions.ReactionOf(_skeleton.Id));
        _motions.OnEvent(new CrossbowSkeletonHit(_skeleton.Id, 1));
        Assert.True(_motions.ReactionOf(_skeleton.Id).Flash > 0f);
        Pass(60);
        Assert.Equal(0f, _motions.ReactionOf(_skeleton.Id).Flash);
    }

    [Fact]
    public void Held_on_a_melee_hit_it_stands_still_and_then_catches_up()
    {
        Pass(5);
        _hold.OnEvent(new TargetHitBy(_skeleton.Id, 0, Weapon.Club));
        _motions.OnEvent(new CrossbowSkeletonHit(_skeleton.Id, 1));
        Pass(1);
        var held = _motions.BonesOf(_skeleton).ToArray();
        Pass(1);
        Assert.Equal(held, _motions.BonesOf(_skeleton));
        Pass(30);

        // The same ticks without a hold: there it is again exactly.
        var free = new CrossbowSkeletonMotion(Balance.Default.CrossbowSkeleton, CrossbowSkeletonFilm.Fall, _skeleton.Id);
        var other = new CrossbowSkeleton(3, new Vector3(20f, 0f, 20f), -Vector3.UnitZ);
        for (var tick = 0; tick < 37; tick++)
        {
            if (tick == 5)
            {
                free.Struck(critical: false);
            }

            other.Act(_level, [], [], []);
            if (tick == 0)
            {
                free.Tick(other);     // seen for the first time it takes up its posture at once
            }

            free.Tick(other);
        }

        Assert.NotEqual(held, _motions.BonesOf(_skeleton));
        Assert.Equal(free.Bones, _motions.BonesOf(_skeleton));
    }

    [Fact]
    public void Without_the_table_of_its_death_it_is_simply_gone()
    {
        var motions = new CrossbowSkeletonMotions(Balance.Default.CrossbowSkeleton, null);
        motions.Tick([_skeleton]);
        _skeleton.TakeDamage(9999, []);
        motions.Tick([_skeleton]);
        Assert.All(motions.BonesOf(_skeleton), bone => Assert.False(bone.IsThere));
    }

    private void Pass(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            _skeleton.Act(_level, [], [], []);
            _motions.Tick([_skeleton]);
            _hold.Step(Frame);
            _motions.Update(_hold, Frame);
        }
    }
}
