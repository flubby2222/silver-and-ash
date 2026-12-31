using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The reveal of a chest's contents (issue #1339, round 6 of the trial piece of #1309): above the open chest the models of
/// all possible pieces flash one after another, a glowing plane in the chest breathes, and strike by strike - one for Common,
/// five for Vampiric, each tier running through all the lower ones first - rays of dithered light and rising particles
/// grow in the colour of the stage (set B). Before every strike the chest takes a breath (<see cref="ChestBreathView"/>).
/// With the last strike the piece itself rises out of the plane. Everything is unlit; the time course is the table of
/// <see cref="ChestReveal"/>, here it is only drawn. No glow behind the piece.
/// Call between BeginFigures and EndFigures, after the equipment.
/// </summary>
internal static class ChestRevealView
{
    internal const float PlaneTop = 0.286f;
    internal const float RayDepth = -0.11f;
    private const float Cell = ChestBreath.Cell;
    private const float FlashHeight = 1.28f;
    private const float FlashFront = 0.18f;
    internal static readonly int[,] Bayer =
    {
        { 0, 8, 2, 10 },
        { 12, 4, 14, 6 },
        { 3, 11, 1, 9 },
        { 15, 7, 13, 5 },
    };

    public static void Draw(
        PickupView pickups, IReadOnlyList<EquipmentDrop> drops, IReadOnlyList<Chest> chests, float alpha, double seconds,
        LevelShader shader, LootModels models, PieceDiscovery discovery, ChestShardView shards)
    {
        foreach (var drop in drops)
        {
            if (!drop.IsRevealing)
            {
                continue;
            }

            var chest = chests.FirstOrDefault(candidate => candidate.Id == drop.ChestId);
            if (chest is null)
            {
                continue;
            }

            DrawOne(pickups, drop, chest, alpha, seconds, shader, models, discovery, shards);
        }
    }

    private static void DrawOne(
        PickupView pickups, EquipmentDrop drop, Chest chest, float alpha, double seconds, LevelShader shader, LootModels models,
        PieceDiscovery discovery, ChestShardView shards)
    {
        var tier = drop.Piece.Tier;
        var tick = drop.RevealElapsed;
        var time = tick + alpha;
        var stage = ChestReveal.Stage(tier, tick);
        var yaw = Matrix4x4.CreateRotationY(ChestPose.Yaw(chest.Plan.Front)) * Matrix4x4.CreateTranslation(chest.Position);
        var colour = Colour(ChestReveal.StageColour(stage));

        // The breath before the next strike (issue #1801): the rays of the last one are pulled back first.
        var breath = ChestBreath.Progress(tier, stage, time);
        var release = ChestBreath.RayRelease(tier, stage, time);

        shader.SetGlow(1f);
        DrawPlane(yaw, Mix(colour, ChestBreath.PlaneLift(breath)), tier, time);
        if (stage >= 1 && release > 0f)
        {
            DrawRays(yaw, tier, stage, tick, time, colour, release);
            DrawParticles(yaw, stage, time, colour);
        }

        DrawSparks(yaw, tier, tick, time);
        DrawFlash(pickups, drop, chest, tick, seconds, shader, models, discovery);
        if (breath > 0f)
        {
            ChestBreathView.Draw(yaw, colour, tier, stage, breath, shader.CameraPosition);
        }

        DrawRising(pickups, drop, chest, tick, alpha, seconds, shader, models, discovery, shards);
        shader.SetGlow(0f);
    }

    private static Color Colour(HudColor colour) => new(colour.R, colour.G, colour.B, (byte)255);

    internal static Color Mix(Color colour, float toWhite)
    {
        static byte Lerp(byte from, float amount) => (byte)Math.Clamp(from + ((255 - from) * amount), 0f, 255f);
        return new Color(Lerp(colour.R, toWhite), Lerp(colour.G, toWhite), Lerp(colour.B, toWhite), (byte)255);
    }

    private static void DrawPlane(Matrix4x4 yaw, Color colour, ItemTier tier, float time)
    {
        float[] amplitudes = [0.20f, 0.24f, 0.28f, 0.34f];
        var amplitude = amplitudes[Math.Min((int)tier, amplitudes.Length - 1)];
        var breath = 1f - (amplitude * (0.5f + (0.5f * MathF.Sin(time * 0.11f))));
        var lit = Mix(new Color((byte)(colour.R * breath), (byte)(colour.G * breath), (byte)(colour.B * breath), (byte)255), 0.1f * breath);
        ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(0f, PlaneTop - 0.006f, 0f) * yaw, new Vector3(0.82f, 0.012f, 0.44f), lit);
    }

    // Rays: equal numbers left and right, mirrored; a Bayer 4x4 dither, a bright core and the tier colour at the edges.
    private static void DrawRays(Matrix4x4 yaw, ItemTier tier, int stage, int tick, float time, Color colour, float release)
    {
        var amount = ChestReveal.RayAmount(tier, stage, tick) * release;
        if (amount <= 0f)
        {
            return;
        }

        var count = ChestReveal.RayCount(stage);
        var perSide = count / 2;
        var lengthFactor = tier == ItemTier.Common ? 0.62f : 1f;
        var widthFactor = tier == ItemTier.Common ? 0.8f : 1f;
        var sway = stage >= 4 ? 3f * MathF.Sin(time * 0.05f) : 0f;
        Rlgl.Begin(DrawMode.Quads);
        for (var side = -1; side <= 1; side += 2)
        {
            for (var rank = 0; rank < perSide; rank++)
            {
                var degrees = 14f + (20f * rank / Math.Max(perSide - 1, 1)) + (side * sway * 0.5f);
                var angle = MathF.PI / 180f * degrees * side;
                var length = (0.95f + (0.12f * (rank % 3)) + (0.07f * count)) * 0.85f * amount * lengthFactor;
                var width = (0.07f + (0.008f * count)) * amount * widthFactor * 1.1f;
                var origin = new Vector3(side * (0.04f + (0.03f * rank)), PlaneTop + 0.012f, RayDepth - (0.01f * rank));
                DrawRay(yaw, origin, angle, length, width, colour);
                DrawEmber(yaw, origin, width, colour);
            }
        }

        Rlgl.End();
    }

    private static void DrawRay(Matrix4x4 yaw, Vector3 origin, float angle, float length, float width, Color colour)
    {
        var along = new Vector3(MathF.Sin(angle), MathF.Cos(angle), 0f);
        var across = new Vector3(MathF.Cos(angle), -MathF.Sin(angle), 0f);
        var rows = (int)(length / Cell);
        var columns = Math.Max(1, (int)(width / Cell));
        for (var row = 0; row < rows; row++)
        {
            var fraction = row / (float)Math.Max(rows, 1);
            // The foot fades in so the ray does not end in a hard edge on the contents.
            var density = (1f - (0.8f * fraction * fraction)) * ChestReveal.RayFootDensity((row + 0.5f) / Math.Max(rows, 1));
            for (var column = 0; column < columns; column++)
            {
                var u = columns == 1 ? 0f : ((column / (float)(columns - 1)) * 2f) - 1f;
                var thin = density * (1f - (0.35f * MathF.Abs(u)));
                if (thin * 16f <= Bayer[row & 3, column & 3])
                {
                    continue;
                }

                var core = MathF.Abs(u) < 0.35f;
                var paint = core ? Mix(colour, 0.55f) : colour;
                var centre = origin + (along * ((row + 0.5f) * Cell)) + (across * (u * width * 0.5f));
                Cell2(yaw, centre, paint);
            }
        }
    }

    // The glow of a ray's foot on the contents, in the ray colour: two dithered rows lying flat on the plane.
    private static void DrawEmber(Matrix4x4 yaw, Vector3 origin, float width, Color colour)
    {
        var columns = Math.Max(2, (int)(width * 1.6f / Cell));
        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var u = (((column + 0.5f) / columns) * 2f) - 1f;
                var thin = (row == 0 ? 1f : 0.5f) * (1f - (0.6f * MathF.Abs(u)));
                if (thin * 16f <= Bayer[row & 3, column & 3])
                {
                    continue;
                }

                Cell2(yaw, origin + new Vector3(u * width * 0.8f, (row - 0.5f) * Cell, 0f), colour);
            }
        }
    }

    // One dither cell: a small square in the plane of the chest front, both windings.
    internal static void Cell2(Matrix4x4 yaw, Vector3 centre, Color paint)
    {
        var half = Cell * 0.5f;
        Rlgl.Color4ub(paint.R, paint.G, paint.B, paint.A);
        Span<Vector3> corners =
        [
            new(centre.X - half, centre.Y - half, centre.Z),
            new(centre.X + half, centre.Y - half, centre.Z),
            new(centre.X + half, centre.Y + half, centre.Z),
            new(centre.X - half, centre.Y + half, centre.Z),
        ];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var index = 0; index < 4; index++)
            {
                var corner = Vector3.Transform(corners[pass == 0 ? index : 3 - index], yaw);
                Rlgl.Vertex3f(corner.X, corner.Y, corner.Z);
            }
        }
    }

    private static void DrawParticles(Matrix4x4 yaw, int stage, float time, Color colour)
    {
        var count = ChestReveal.ParticleCount(stage);
        var edge = ChestReveal.ParticleEdge(stage);
        var speed = ChestReveal.ParticleSpeed(stage);
        var period = 170f / speed;
        for (var index = 0; index < count; index++)
        {
            var phase = (((time / period) + ChestReveal.Hash(index, 7)) % 1f);
            var x = (ChestReveal.Hash(index, 3) * 2f - 1f) * 0.34f;
            var z = (ChestReveal.Hash(index, 5) * 2f - 1f) * 0.20f;
            var y = 0.31f + (0.17f * phase);
            var fade = MathF.Sin(MathF.PI * phase);
            var paint = Mix(colour, 0.5f);
            paint = new Color((byte)(paint.R * fade), (byte)(paint.G * fade), (byte)(paint.B * fade), (byte)255);
            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(x, y, z) * yaw, new Vector3(edge, edge, edge), paint);
        }
    }

    // The sparks of a strike fly out of the plane and sink back; they last a few ticks after each strike tick.
    private static void DrawSparks(Matrix4x4 yaw, ItemTier tier, int tick, float time)
    {
        for (var strike = 1; strike <= ChestReveal.StrikeCount(tier); strike++)
        {
            var since = time - ChestReveal.StrikeTick(strike);
            if (since < 0f || since > 30f)
            {
                continue;
            }

            var colour = Colour(ChestReveal.StageColour(strike));
            var life = since / 30f;
            var count = ChestReveal.SparkCount(tier, strike);
            for (var index = 0; index < count; index++)
            {
                var angle = ChestReveal.Hash(index, strike) * MathF.Tau;
                var reach = (0.15f + (0.6f * ChestReveal.Hash(index, strike + 20))) * life;
                var rise = (0.9f * ChestReveal.Hash(index, strike + 40) * life) - (0.6f * life * life);
                var position = new Vector3(MathF.Cos(angle) * reach * 0.6f, PlaneTop + 0.04f + rise, MathF.Sin(angle) * reach * 0.3f);
                var fade = 1f - life;
                var paint = Mix(colour, 0.4f * fade);
                paint = new Color((byte)(paint.R * fade), (byte)(paint.G * fade), (byte)(paint.B * fade), (byte)255);
                ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(position) * yaw, new Vector3(0.012f, 0.012f, 0.012f), paint);
            }
        }
    }

    // The models of the possible pieces, one after another at a fixed spot in front of the chest.
    private static void DrawFlash(PickupView pickups, EquipmentDrop drop, Chest chest, int tick, double seconds, LevelShader shader, LootModels models, PieceDiscovery discovery)
    {
        var all = Equipment.All;
        var pieceIndex = IndexOf(all, drop.Piece);
        var shown = ChestReveal.FlashedPiece(drop.Piece.Tier, tick, all.Count, pieceIndex, drop.Id);
        if (shown < 0 || shown >= all.Count)
        {
            return;
        }

        // Ticks since this piece appeared: found by looking back to where the shown piece was different.
        var since = 0;
        while (since < 4 && tick - since - 1 >= 0 && ChestReveal.FlashedPiece(drop.Piece.Tier, tick - since - 1, all.Count, pieceIndex, drop.Id) == shown)
        {
            since++;
        }

        var forward = Vector3.Transform(Vector3.UnitZ, Matrix4x4.CreateRotationY(ChestPose.Yaw(chest.Plan.Front)));
        var bottom = chest.Position + (forward * FlashFront) + new Vector3(0f, FlashHeight - 0.2f, 0f);
        var turn = tick * (7f * MathF.PI / 180f);
        var tierColour = TierColours.Of(all[shown].Tier, (float)seconds);
        pickups.DrawLyingPiece(all[shown], bottom, turn, ChestReveal.FlashScale(since), 1f, tierColour, shader, models,
            silhouette: !discovery.IsDiscovered(all[shown]));
        shader.SetGlow(1f);
    }

    private static int IndexOf(IReadOnlyList<Equipment> all, Equipment piece)
    {
        for (var index = 0; index < all.Count; index++)
        {
            if (all[index] == piece)
            {
                return index;
            }
        }

        return 0;
    }

    // From the last strike on, the piece rises out of the plane up to its hover height and turns into its normal turn.
    private static void DrawRising(PickupView pickups, EquipmentDrop drop, Chest chest, int tick, float alpha, double seconds, LevelShader shader, LootModels models,
        PieceDiscovery discovery, ChestShardView shards)
    {
        var tier = drop.Piece.Tier;
        if (!ChestReveal.PieceShown(tier, tick))
        {
            return;
        }

        var progress = ChestReveal.RiseProgress(tier, tick);
        var height = ChestReveal.RiseHeight(tier, tick);
        var bob = LootShimmer.BobOf(seconds, drop.Id) * progress;
        var turn = LootShimmer.TurnOf(seconds, drop.Id) + (MathF.PI / 180f * ChestReveal.RiseTurnLeft(tier, tick));
        var flash = LootShimmer.FlashLevel(seconds, drop.Id);
        var black = !discovery.IsDiscovered(drop.Piece);
        var tierColour = TierColours.Of(tier, (float)seconds);
        pickups.DrawLyingPiece(drop.Piece, chest.Position + new Vector3(0f, height + bob, 0f), turn, ChestReveal.RiseScale(tier, tick), flash, tierColour, shader, models,
            silhouette: black);
        shader.SetGlow(1f);
        if (black)
        {
            var bottom = chest.Position + new Vector3(0f, height + bob, 0f);
            var scale = ChestReveal.RiseScale(tier, tick);
            shards.Remember(chest.Id, bottom, turn, scale);
            DrawCracks(shards.ShellOf(drop.Piece, models), ChestShardView.Standing.Of(bottom, turn, scale).Place, tier, tick, tick + alpha, drop.Id);
        }
    }

    // The cracks of the black filter (issue #1312, round 3): the borders of the nine fragments lying on the surface of the piece, lit
    // up from the middle outwards over the last ticks before the burst, pale at first and in the colour of the tier at the end,
    // flickering a little. They sit on the model and turn with it, so they end where the piece ends.
    internal static void DrawCracks(PieceShell shell, Matrix4x4 place, ItemTier tier, int tick, float time, int seed)
    {
        var amount = ChestShatter.CrackAmount(tier, tick);
        if (amount <= 0f)
        {
            return;
        }

        var stage = Colour(ChestReveal.StageColour(Math.Max(ChestReveal.StrikeCount(tier), 1)));
        var colour = amount > 0.5f ? stage : Mix(stage, 0.8f);
        var reach = shell.Edges.Where(IsSeam).Select(edge => Vector3.Distance((edge.From + edge.To) / 2f, shell.Middle)).DefaultIfEmpty(0f).Max();
        var flicker = (int)(time / 2f);
        Rlgl.SetLineWidth(2f);
        Rlgl.Begin(DrawMode.Lines);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        var number = 0;
        foreach (var edge in shell.Edges.Where(IsSeam))
        {
            number++;
            var away = Vector3.Distance((edge.From + edge.To) / 2f, shell.Middle) / Math.Max(reach, 0.0001f);
            if (away > amount || ChestReveal.Hash(number + 60, seed + flicker) < 0.15f)
            {
                continue;
            }

            var from = Vector3.Transform(edge.From, place);
            var to = Vector3.Transform(edge.To, place);
            Rlgl.Vertex3f(from.X, from.Y, from.Z);
            Rlgl.Vertex3f(to.X, to.Y, to.Z);
        }

        Rlgl.End();
        Rlgl.SetLineWidth(1f);
    }

    private static bool IsSeam(ShellEdge edge) => edge.GroupA >= 0 && edge.GroupB >= 0;
}
