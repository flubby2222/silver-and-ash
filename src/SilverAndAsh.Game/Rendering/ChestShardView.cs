using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The fragments of a first find (issue #1312, probe of issue #1309, round 2, variant A): when the black filter of a new piece
/// bursts, its shell breaks into nine fragments - the triangles of the piece's own model, grouped by where they lie
/// (<see cref="ShellSplit"/>, worked out once per piece and kept here) - so that at the first picture they still cover exactly the
/// silhouette. They fly away from the middle of the piece, later fall, and dissolve in a dot pattern at the end; three ticks of flash
/// in the colour of the tier open the burst. Where and when is the table of <see cref="ChestShatter"/>, here it is only drawn. A
/// fragment outlives the reveal (the piece may be taken while they still fall), so they belong to the session, not to the drop.
/// Call between BeginFigures and EndFigures.
/// </summary>
internal sealed class ChestShardView
{
    private const int ShellSeed = 1312;
    private static readonly Color Body = new(10, 10, 16, 255);
    private static readonly Color Rim = new(26, 26, 38, 255);

    private readonly List<Burst> _bursts = [];
    private readonly Dictionary<Equipment, PieceShell> _shells = [];
    private readonly Dictionary<int, Standing> _standing = [];

    private readonly record struct Burst(PieceUnlock Unlock, long StartTick, Color Tier, Standing Stood);

    /// <summary>Where and how a black piece last stood, to start the fragments from.</summary>
    internal readonly record struct Standing(Matrix4x4 Place)
    {
        /// <summary>Upright, at <paramref name="bottom"/>, turned by <paramref name="turn"/> and <paramref name="scale"/> times its size.</summary>
        public static Standing Of(Vector3 bottom, float turn, float scale) =>
            new(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(bottom));
    }

    /// <summary>How many bursts are still in the air (for tests of the game's own wiring and for the photo log).</summary>
    public int Count => _bursts.Count;

    /// <summary>The shell of <paramref name="piece"/>, cut on first use.</summary>
    public PieceShell ShellOf(Equipment piece, LootModels models)
    {
        if (!_shells.TryGetValue(piece, out var shell))
        {
            shell = PieceShell.Of(piece, models, ShellSeed);
            _shells[piece] = shell;
        }

        return shell;
    }

    /// <summary>The black piece of chest <paramref name="chestId"/> was drawn like this - the fragments will start from here.</summary>
    public void Remember(int chestId, Vector3 bottom, float turn, float scale) => _standing[chestId] = Standing.Of(bottom, turn, scale);

    /// <summary>The same for a piece that stands at a free place: the one of Sirius' Relief, chest -1 (issue #438).</summary>
    public void Remember(int chestId, Matrix4x4 place) => _standing[chestId] = new Standing(place);

    /// <summary>A piece burst out of its filter at world tick <paramref name="worldTick"/>.</summary>
    public void Start(PieceUnlock unlock, long worldTick)
    {
        var colour = ChestReveal.StageColour(Math.Max(ChestReveal.StrikeCount(unlock.Piece.Tier), 1));
        var stood = _standing.TryGetValue(unlock.ChestId, out var last) ? last : Standing.Of(unlock.Position, 0f, 1f);
        _standing.Remove(unlock.ChestId);
        _bursts.Add(new Burst(unlock, worldTick, new Color(colour.R, colour.G, colour.B, (byte)255), stood));
    }

    /// <summary>Draws every burst at <paramref name="worldTick"/> (+ <paramref name="alpha"/> of the next tick) and forgets the old ones.</summary>
    public void Draw(long worldTick, float alpha, LevelShader shader, LootModels models)
    {
        _bursts.RemoveAll(burst => worldTick - burst.StartTick >= ChestShatter.ShardLife);
        if (_bursts.Count == 0)
        {
            return;
        }

        shader.SetGlow(1f);
        Rlgl.DisableBackfaceCulling();
        foreach (var burst in _bursts)
        {
            var age = (float)(worldTick - burst.StartTick) + alpha;
            DrawFlash(burst, age, ShellOf(burst.Unlock.Piece, models));
            DrawShards(burst, age, ShellOf(burst.Unlock.Piece, models));
        }

        Rlgl.EnableBackfaceCulling();
        shader.SetGlow(0f);
    }

    // Three ticks of light at the burst: the shell lights up pale in the colour of the tier, growing a little each tick.
    private static void DrawFlash(Burst burst, float age, PieceShell shell)
    {
        if (!ChestShatter.IsFlashing((int)age))
        {
            return;
        }

        var paint = new Color((byte)((burst.Tier.R + 255) / 2), (byte)((burst.Tier.G + 255) / 2), (byte)((burst.Tier.B + 255) / 2), (byte)255);
        // The shell itself lights up, a little larger each tick: the flash comes out of the silhouette of the piece, never as a box.
        var grow = 1f + (0.05f * age);
        var place = burst.Stood.Place;
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(paint.R, paint.G, paint.B, paint.A);
        foreach (var corner in shell.Corners)
        {
            var at = Vector3.Transform(shell.Middle + ((corner - shell.Middle) * grow), place);
            Rlgl.Vertex3f(at.X, at.Y, at.Z);
        }

        Rlgl.End();
    }

    private static void DrawShards(Burst burst, float age, PieceShell shell)
    {
        var seed = burst.Unlock.ChestId;
        var place = burst.Stood.Place;
        var middle = Vector3.Transform(shell.Middle, place);
        for (var group = 0; group < ChestShatter.ShardCount; group++)
        {
            var centre = Vector3.Transform(shell.Centres[group], place);
            var pose = ChestShatter.Pose(seed, group, age, centre - middle);
            if (pose.Visible <= 0f)
            {
                continue;
            }

            var spin = Matrix4x4.CreateFromAxisAngle(ChestShatter.SpinAxis(seed, group), pose.Spin);
            // Each corner: to the world, turned about the middle of its fragment, moved on.
            Vector3 Moved(Vector3 corner) => centre + Vector3.Transform(Vector3.Transform(corner, place) - centre, spin) + pose.Offset;

            Rlgl.Begin(DrawMode.Triangles);
            Rlgl.Color4ub(Body.R, Body.G, Body.B, Body.A);
            for (var triangle = 0; triangle < shell.Groups.Length; triangle++)
            {
                if (shell.Groups[triangle] != group || !IsKept(pose, seed, triangle, age))
                {
                    continue;
                }

                for (var corner = 0; corner < 3; corner++)
                {
                    var at = Moved(shell.Corners[(triangle * 3) + corner]);
                    Rlgl.Vertex3f(at.X, at.Y, at.Z);
                }
            }

            Rlgl.End();

            // The dark rim: the fracture edges of the fragment (where it met the others; the open edges of the model itself stay black).
            Rlgl.Begin(DrawMode.Lines);
            Rlgl.Color4ub(Rim.R, Rim.G, Rim.B, Rim.A);
            foreach (var edge in shell.Edges)
            {
                if (edge.GroupB < 0 || (edge.GroupA != group && edge.GroupB != group))
                {
                    continue;
                }

                var from = Moved(edge.From);
                var to = Moved(edge.To);
                Rlgl.Vertex3f(from.X, from.Y, from.Z);
                Rlgl.Vertex3f(to.X, to.Y, to.Z);
            }

            Rlgl.End();
        }
    }

    // The dissolving at the end: the less is left, the more triangles are missing, in a pattern that changes every other tick.
    private static bool IsKept(ShardPose pose, int seed, int triangle, float age) =>
        pose.Visible >= 1f || (pose.Visible > 0f && ChestReveal.Hash(triangle + 80, seed + ((int)age / 2)) < pose.Visible);
}
