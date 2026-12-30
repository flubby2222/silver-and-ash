using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The ember in the wound of the crypt warden (issue #1802): it breathes slowly and lightly, goes out when he is seen to die, and
/// the stake does not stick in the floor when he lies there.
/// </summary>
public class CryptWardenWoundLookTests
{
    [Fact]
    public void The_ember_breathes_slowly_and_lightly()
    {
        var breath = Enumerable.Range(0, 193).Select(tick => CryptWardenWoundLook.Light(tick / 60f, 0, null)).ToList();

        Assert.Equal(1f, breath.Max(), 0.001f);
        Assert.Equal(1f - CryptWardenWoundLook.PulseDepth, breath.Min(), 0.001f);

        // Slow and light, whatever the numbers become: never like an alarm.
        Assert.InRange(CryptWardenWoundLook.PulseSeconds, 2.5f, 5f);
        Assert.InRange(CryptWardenWoundLook.PulseDepth, 0.1f, 0.35f);

        // Once down and once up in all this time, and never a flicker from one frame to the next.
        var turns = Enumerable.Range(1, breath.Count - 2).Count(i => (breath[i] - breath[i - 1]) * (breath[i + 1] - breath[i]) < 0f);
        Assert.Equal(1, turns);
        Assert.True(breath.Zip(breath.Skip(1)).Max(pair => MathF.Abs(pair.First - pair.Second)) < 0.01f);
    }

    [Fact]
    public void Two_wardens_do_not_breathe_in_step()
    {
        var apart = Enumerable.Range(0, 192).Max(tick =>
            MathF.Abs(CryptWardenWoundLook.Light(tick / 60f, 0, null) - CryptWardenWoundLook.Light(tick / 60f, 1, null)));

        Assert.True(apart > CryptWardenWoundLook.PulseDepth / 2f, $"{apart}");
    }

    [Fact]
    public void In_the_game_the_ember_breathes_and_goes_out_when_he_dies()
    {
        var level = LevelParser.Parse("""
            .......
            ...P...
            .......
            .......
            .......
            """).WithEnemies([], [], null, [(3, 3)]);
        var world = new GameWorld(level, 0, Balance.Default with { CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1 } });
        var warden = world.CryptWardens[0];
        var (hold, reactions) = (new HitStop(world.Player.Id, HitStopSettings.Default), new CryptWardenReactions());

        var alive = Enumerable.Range(0, 200).Select(_ => Tick(PlayerInput.None)).ToList();
        Assert.False(warden.IsDead);
        Assert.InRange(alive.Min(), 1f - CryptWardenWoundLook.PulseDepth - 0.001f, 1f - CryptWardenWoundLook.PulseDepth + 0.01f);
        Assert.InRange(alive.Max(), 0.99f, 1.001f);

        world.Player.Look(PlayerInput.None);
        for (var tick = 0; tick < 120 && !warden.IsDead; tick++)
        {
            Aim();
            Tick(PlayerInput.None with { Shoot = true });
        }

        Assert.True(warden.IsDead);
        var dying = Enumerable.Range(0, (int)CryptWardenWoundLook.FadeTicks + 30).Select(_ => Tick(PlayerInput.None)).ToList();
        Assert.True(dying[0] > 0.5f, "He does not go out at a stroke.");
        Assert.All(dying.Zip(dying.Skip(1)), pair => Assert.True(pair.Second <= pair.First + 0.0001f, $"{pair}"));
        Assert.Equal(CryptWardenWoundLook.Ash, dying[^1], 0.0001f);

        float Tick(PlayerInput input)
        {
            world.Tick(input);
            foreach (var gameEvent in world.Events)
            {
                hold.OnEvent(gameEvent, 0f);
                reactions.OnEvent(gameEvent);
            }

            hold.Step(SimulationClock.SecondsPerTick);
            reactions.Update(hold);
            return reactions.WoundLightOf(warden);
        }

        void Aim()
        {
            var to = warden.Position + new Vector3(0f, 1.2f, 0f) - world.Player.EyePosition;
            var yaw = MathF.IEEERemainder(MathF.Atan2(to.X, to.Z) - world.Player.View.YawRadians, MathF.Tau);
            var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) - world.Player.View.PitchRadians;
            world.Player.Look(PlayerInput.None with { Look = new Vector2(-yaw, -pitch) / ControlSettings.MouseSensitivity });
        }
    }

    [Theory]
    [MemberData(nameof(CryptWardenDeathTests.DiedAt), MemberType = typeof(CryptWardenDeathTests))]
    public void The_stake_does_not_sink_into_the_floor_when_he_falls(float swingTick)
    {
        var table = CryptWardenDeathTable.TryLoad(RepositoryFiles.Find("assets/models/" + CryptWardenDeathTable.FileName), null)!;
        var corners = GlbVertices.TrianglesOfParts(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenWoundLook.FileName))).Values.SelectMany(part => part).ToList();
        var (died, frames) = (new Matrix4x4[CryptWardenLook.Parts.Count], new Matrix4x4[CryptWardenLook.Parts.Count]);
        CryptWardenSwing.Pose(swingTick, WardenRecoilPlay.Pivots, died);
        var lowest = float.MaxValue;
        for (var tick = 0; tick <= table.Samples; tick++)
        {
            CryptWardenDeathLook.Pose(table, tick, died, frames);
            lowest = MathF.Min(lowest, corners.Min(corner => Vector3.Transform(corner, frames[0]).Y));
        }

        Assert.True(lowest > -0.005f, $"{lowest * 100f} cm");
    }
}
