using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The splinters of a first find (issue #1312, probe of issue #1309, round 2, variant A): when the black filter of a new piece
/// bursts, nine large dark splinters with a pale rim fly off for 60 ticks and dissolve in a dot pattern at the end; three ticks
/// of flash in the colour of the tier open the burst. Where and when is the table of <see cref="ChestShatter"/>, here it is only
/// drawn. A splinter outlives the reveal (the piece may be taken while they still fall), so they belong to the session, not to the
/// drop. Call between BeginFigures and EndFigures.
/// </summary>
internal sealed class ChestShardView
{
    // Where the middle of the piece is above the bottom the unlock reports.
    private const float PieceMiddle = 0.2f;
    // Large splinters (verdict of the probe: A, big): the table of ChestShatter has the size, the view draws it a little bolder.
    private const float ViewScale = 1.0f;
    private static readonly Color Body = new(10, 10, 16, 255);
    private static readonly Color Rim = new(214, 214, 232, 255);

    private readonly List<Burst> _bursts = [];

    private readonly record struct Burst(PieceUnlock Unlock, long StartTick, Color Tier, Matrix4x4 Turn);

    /// <summary>How many bursts are still in the air (for tests of the game's own wiring and for the photo log).</summary>
    public int Count => _bursts.Count;

    /// <summary>A piece burst out of its filter at world tick <paramref name="worldTick"/>. The splinters fly in the frame of the chest, turned by <paramref name="chestYaw"/>, so that they come towards the player in front of it.</summary>
    public void Start(PieceUnlock unlock, long worldTick, float chestYaw)
    {
        var colour = ChestReveal.StageColour(Math.Max(ChestReveal.StrikeCount(unlock.Piece.Tier), 1));
        _bursts.Add(new Burst(unlock, worldTick, new Color(colour.R, colour.G, colour.B, (byte)255), Matrix4x4.CreateRotationY(chestYaw)));
    }

    /// <summary>Draws every burst at <paramref name="worldTick"/> (+ <paramref name="alpha"/> of the next tick) and forgets the old ones.</summary>
    public void Draw(long worldTick, float alpha, LevelShader shader)
    {
        _bursts.RemoveAll(burst => worldTick - burst.StartTick >= ChestShatter.ShardLife);
        if (_bursts.Count == 0)
        {
            return;
        }

        shader.SetGlow(1f);
        foreach (var burst in _bursts)
        {
            var age = (float)(worldTick - burst.StartTick) + alpha;
            DrawFlash(burst, age);
            DrawShards(burst, age);
        }

        shader.SetGlow(0f);
    }

    private static Vector3 Middle(Burst burst) => burst.Unlock.Position + new Vector3(0f, PieceMiddle, 0f);

    // Three ticks of light at the burst, growing a little each tick, pale with the colour of the tier.
    private static void DrawFlash(Burst burst, float age)
    {
        if (!ChestShatter.IsFlashing((int)age))
        {
            return;
        }

        var edge = 0.22f + (0.05f * age);
        var paint = new Color((byte)((burst.Tier.R + 255) / 2), (byte)((burst.Tier.G + 255) / 2), (byte)((burst.Tier.B + 255) / 2), (byte)255);
        ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(Middle(burst)), new Vector3(edge, edge, edge), paint);
    }

    private static void DrawShards(Burst burst, float age)
    {
        var seed = burst.Unlock.ChestId;
        for (var index = 0; index < ChestShatter.ShardCount; index++)
        {
            var pose = ChestShatter.Pose(seed, index, age);
            if (!IsKept(pose, seed, index, age))
            {
                continue;
            }

            var tumble = Matrix4x4.CreateRotationZ(pose.Spin) * Matrix4x4.CreateRotationY((index * 0.7f) + (pose.Spin * 0.5f));
            var place = tumble * Matrix4x4.CreateTranslation(Middle(burst) + Vector3.Transform(pose.Offset, burst.Turn));
            var size = new Vector3(pose.Edge, pose.Edge * 0.7f, 0.010f) * ViewScale;
            // The pale rim is the larger, thinner plate behind; the black plate before it is thicker, so from either side the black shows with a rim round it.
            ShadedBox.DrawGlowing(place, size + new Vector3(0.016f, 0.016f, 0f), Rim);
            ShadedBox.DrawGlowing(place, size + new Vector3(0f, 0f, 0.012f), Body);
        }
    }

    // The dissolving at the end: the less of a splinter is left, the more ticks it is missing, in a pattern that changes every
    // other tick.
    private static bool IsKept(ShardPose pose, int seed, int index, float age) =>
        pose.Visible >= 1f || (pose.Visible > 0f && ChestReveal.Hash(index + 80, seed + ((int)age / 2)) < pose.Visible);
}
