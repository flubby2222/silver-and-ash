using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The even randomness of the layers on the stone (issue #1545): a number from a place, never from a dice. The same
/// place gives the same number in every picture, so nothing swims or flickers by itself. assets/shaders/level.fs has the
/// same formulas (layerHash, layerNoise); a test compares the numbers.
/// </summary>
public static class SurfaceNoise
{
    public const uint FactorX = 73856093u;
    public const uint FactorY = 19349663u;
    public const uint FactorZ = 83492791u;
    public const uint FactorSeed = 2654435761u;
    public const uint FactorMix = 2246822519u;

    /// <summary>A number from 0 up to (not including) 1 for the whole-numbered place (x, y, z).</summary>
    public static float Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            var h = ((uint)x * FactorX) ^ ((uint)y * FactorY) ^ ((uint)z * FactorZ) ^ ((uint)seed * FactorSeed);
            h ^= h >> 16;
            h *= FactorMix;
            h ^= h >> 13;
            return (h >> 8) / 16777216f;
        }
    }

    /// <summary>Soft noise, 0..1: the hashes of the eight whole-numbered places around <paramref name="p"/>, blended.</summary>
    public static float Value(Vector3 p, int seed)
    {
        var (x, y, z) = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
        var (fx, fy, fz) = (Soft(p.X - x), Soft(p.Y - y), Soft(p.Z - z));
        float Row(int dy, int dz) => float.Lerp(Hash(x, y + dy, z + dz, seed), Hash(x + 1, y + dy, z + dz, seed), fx);
        return float.Lerp(float.Lerp(Row(0, 0), Row(1, 0), fy), float.Lerp(Row(0, 1), Row(1, 1), fy), fz);
    }

    private static float Soft(float t) => t * t * (3f - (2f * t));
}
