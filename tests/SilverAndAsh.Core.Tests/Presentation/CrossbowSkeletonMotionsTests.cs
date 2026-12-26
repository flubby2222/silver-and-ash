using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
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

    // The hunter's axe kills in the tick of the swing, but its edge arrives 8.4 ticks later (issue #1541): read as RunEvents does it.
    [Fact]
    public void Killed_by_the_axe_it_stands_as_it_was_until_the_edge_arrives_and_then_falls_apart()
    {
        var rows = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 0 ? "..P.." : ".....")));
        // As an elite (verdict of 2026-12-25 on issue #334) it takes three blows and runs in between; here the first one kills.
        var weak = Balance.Default with { CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = Balance.Default.HuntersAxe.Damage } };
        var world = new GameWorld(rows.WithEnemies([], [], null, [], [(2, 1)]), 1, weak);
        var skeleton = world.CrossbowSkeletons[0];
        world.Player.EquipMelee(WeaponKind.HuntersAxe);
        var blows = new HeldBlows(world.Player.Id);
        Read(PlayerInput.None);

        for (var tick = 0; tick < 120 && !skeleton.IsDead; tick++)
        {
            PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, 1.2f, 0f));
            Read(PlayerInput.None with { Melee = tick % 10 == 0 });     // a tap: held it would draw back
        }

        Assert.True(skeleton.IsDead);
        Assert.Contains(skeleton.Id, blows.Doomed);
        var stands = _motions.BonesOf(skeleton).ToArray();
        var ticks = 0;
        for (; ticks < 30 && !blows.Shown.Any(e => e is CrossbowSkeletonDied); ticks++)
        {
            Assert.Equal(stands, _motions.BonesOf(skeleton));
            Assert.Equal(0f, _motions.ReactionOf(skeleton.Id).Flash);
            Read(PlayerInput.None);
        }

        Assert.InRange(ticks, 8, 9);
        Assert.True(_motions.ReactionOf(skeleton.Id).Flash > 0f);
        for (var tick = 0; tick < 100; tick++)
        {
            Read(PlayerInput.None);
        }

        var skull = CrossbowSkeletonLook.Parts.Select(part => part.Name).ToList().IndexOf(CrossbowSkeletonLook.Skull);
        Assert.InRange(_motions.BonesOf(skeleton)[skull].Place.Y, -0.01f, 0.4f);

        void Read(PlayerInput input)
        {
            world.Tick(input);
            var toImpact = HitStop.SecondsToImpact(world.Player.Melee, world.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            blows.Read(world, toImpact);
            foreach (var id in blows.Doomed)
            {
                _motions.Doom(id);
            }

            foreach (var gameEvent in blows.Shown)
            {
                _motions.OnEvent(gameEvent);
            }

            _motions.Tick(world.CrossbowSkeletons);
        }
    }

    [Fact]
    public void The_star_of_one_killed_in_its_window_stands_until_the_blow_is_seen_to_land()
    {
        for (var tick = 0; tick < 600 && !_skeleton.CounterWindow.IsOpen; tick++)
        {
            Assert.Equal(0f, _motions.StarOf(_skeleton));
            Act();
        }

        var star = _motions.StarOf(_skeleton);
        Assert.True(star > 0f);
        _skeleton.TakeDamage(_skeleton.Health, []);
        Assert.True(_skeleton.IsDead);
        Assert.Equal(0f, _motions.StarOf(_skeleton));
        _motions.Doom(_skeleton.Id);
        Assert.Equal(star, _motions.StarOf(_skeleton));
        _motions.OnEvent(new CrossbowSkeletonDied(_skeleton.Id));
        Assert.Equal(0f, _motions.StarOf(_skeleton));

        void Act()
        {
            _player ??= At(new Vector3(20f, 0f, 12f));
            _skeleton.Act(_level, [_player], [_player.Body], []);
            _motions.Tick([_skeleton]);
        }
    }

    private Player? _player;

    private Player At(Vector3 place)
    {
        var player = new Player(_level, new Random(1));
        player.PlaceAt(place);
        return player;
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
