using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the weapons in the hands with a depth of their own (<see cref="WeaponDepth"/>, issue #624): the projection of
/// the world, only its depth row replaced, so the picture stays the same and the near plane comes to
/// <see cref="WeaponPose.NearPlane"/>. A zoom of the world (issue #1087) leaves the weapons as they are. Between BeginMode3D and EndMode3D.
/// </summary>
internal static class WeaponDepthPass
{
    /// <summary>
    /// Sets the world's near and far planes from <see cref="WeaponDepth.WorldNearPlane"/> and
    /// <see cref="WeaponDepth.WorldFarPlane"/> (raylib's defaults), so the projection the game draws with is the one
    /// the tests reckon with. Once, after InitWindow. Through decimal, so 0.05f comes as raylib's 0.05 and not as
    /// 0.0500000007 - that would shift the depth and change single pixels of the picture.
    /// </summary>
    public static void SetWorldClipPlanes() =>
        Rlgl.SetClipPlanes((double)(decimal)WeaponDepth.WorldNearPlane, (double)(decimal)WeaponDepth.WorldFarPlane);

    /// <summary>Switches to the weapons' depth; returns the world's projection for <see cref="End"/>.</summary>
    public static Matrix4x4 Begin()
    {
        Rlgl.DrawRenderBatchActive();
        var world = Rlgl.GetMatrixProjection();

        // raylib looks along -z: clip z = M33 * z + M34 with w = -z, so the depth row of d = A - B / distance is
        // M33 = -A, M34 = -B.
        var (a, b) = WeaponDepth.Row(-world.M33, -world.M34);
        var weapons = world;
        weapons.M33 = -a;
        weapons.M34 = -b;
        weapons = Unzoomed(weapons);
        Rlgl.SetMatrixProjection(weapons);
        return world;
    }

    /// <summary>
    /// The world's depth without its zoom, for what hangs on a weapon but reaches into the world (the whip's lash): it stays on the
    /// handle. Returns the world's projection for <see cref="End"/>.
    /// </summary>
    public static Matrix4x4 BeginInWorldDepth()
    {
        Rlgl.DrawRenderBatchActive();
        var world = Rlgl.GetMatrixProjection();
        Rlgl.SetMatrixProjection(Unzoomed(world));
        return world;
    }

    // The two scales of the projection as with the game's own field of view; untouched (to the last bit) without a zoom.
    private static Matrix4x4 Unzoomed(Matrix4x4 projection)
    {
        var zoom = projection.M22 * MathF.Tan(CameraFrame.FieldOfViewDegrees * MathF.PI / 360f);
        if (MathF.Abs(zoom - 1f) > 0.0005f)
        {
            projection.M11 /= zoom;
            projection.M22 /= zoom;
        }

        return projection;
    }

    /// <summary>Back to the world's projection.</summary>
    public static void End(Matrix4x4 world)
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.SetMatrixProjection(world);
    }
}
