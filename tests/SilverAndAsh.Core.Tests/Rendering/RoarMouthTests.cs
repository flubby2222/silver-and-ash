using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering.Roar;
using SilverAndAsh.Core.Tests.Presentation;

namespace SilverAndAsh.Core.Tests.Rendering;

// Issue #1245: the rings of the roar leave the mouth of the roar pose (GormRoar, PR 1243), not the place of the old pose.
// The mouth is measured on the figure the game shows: the front of the jaw tip in the pose of the roar at that moment
// (jaw vertices of assets/models/gorm.glb, the pose and the sinking of the figure from GormRoar).
public class RoarMouthTests
{
    private const float Tick = 1f / 60f;
    private const float Allowed = 0.15f;
    private static readonly RoarSpawn Spawn = new(new Vector3(10f, 0f, 10f), Vector3.UnitX, new Vector3(22f, 0f, 10f), 6f, 7);

    [Theory]
    [InlineData(1.5f)]
    [InlineData(2.0f)]
    public void Every_ring_starts_within_15_cm_of_the_mouth_of_the_roar_pose(float roarSeconds)
    {
        var profile = RoarProfile.Phase2.ForRoarSeconds(roarSeconds);
        var roar = new RoarEffect();
        roar.Start(profile, Spawn);
        var ticks = (int)MathF.Round(roarSeconds / Tick);
        var checkedRings = 0;
        for (var tick = 1; tick <= ticks; tick++)
        {
            roar.Update(Tick, Spawn.Foot);
            var born = profile.RingStarts.Count(start => start <= tick * Tick) - profile.RingStarts.Count(start => start <= (tick - 1) * Tick);
            if (born == 0)
            {
                continue;
            }

            // The ring is born in this tick: its origin is the mouth of the effect, the mouth of the figure is that of the same moment.
            var (height, forward) = MouthOfThePose(tick / (float)ticks);
            var origin = roar.Mouth!.Value - Spawn.Foot;
            Assert.True(MathF.Abs(origin.Y - height) <= Allowed, $"Ring at tick {tick}: height {origin.Y} against the mouth at {height}.");
            Assert.True(MathF.Abs(Vector3.Dot(origin, Spawn.Facing) - forward) <= Allowed, $"Ring at tick {tick}: forward {Vector3.Dot(origin, Spawn.Facing)} against the mouth at {forward}.");
            checkedRings += born;
        }

        Assert.Equal(profile.RingStarts.Count, checkedRings);
    }

    [Fact]
    public void The_mouth_of_the_pose_stays_near_one_place_while_the_rings_start()
    {
        // The reason the origin may be nearly fixed: from the first ring on the mouth wanders by well under a third of a metre.
        var from = RoarProfile.Phase2.RingStarts.Min() / 1.5f;
        var to = RoarProfile.Phase2.RingStarts.Max() / 1.5f;
        var mouths = Enumerable.Range(0, 41).Select(i => MouthOfThePose(from + ((to - from) * i / 40f))).ToList();
        Assert.True(mouths.Max(m => m.Height) - mouths.Min(m => m.Height) < 0.15f);
        Assert.True(mouths.Max(m => m.Forward) - mouths.Min(m => m.Forward) < 0.3f);
    }

    // Height above his feet and how far in front of them: the middle of the front 5 cm of the jaw, in the roar pose at
    // <progress> of the state, with the figure sunk as the game draws it.
    private static (float Height, float Forward) MouthOfThePose(float progress)
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb"));
        var file = GlbScene.Read(bytes);
        var rig = new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
        var motion = new GormMotion(GormState.Roaring, null, progress, true, 0f, 0f, null);
        var joints = new GormJoint[rig.Count];
        var turns = new Matrix4x4[rig.Count];
        var frames = new Matrix4x4[rig.Count];
        GormPose.Joints(motion, joints);
        GormPose.Turns(joints, turns);
        rig.Pose(turns, Matrix4x4.Identity, frames);
        var lift = GormRoar.FigureLift(rig, motion);
        var jaw = GlbVertices.Read(bytes)[GormPose.Jaw]
            .Select(corner => Vector3.Transform(corner, frames[GormPose.IndexOf(GormPose.Jaw)]) + new Vector3(0f, lift, 0f))
            .ToList();
        var front = jaw.Max(point => point.Z);
        var tip = jaw.Where(point => point.Z > front - 0.05f).ToList();
        return (tip.Average(point => point.Y), tip.Average(point => point.Z));
    }
}
