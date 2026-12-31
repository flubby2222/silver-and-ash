using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws a throw into Sirius' Relief as it plays out (issue #438): the times come from <see cref="WellThrowTiming"/>, the
/// motion from <see cref="WellRise"/>; what was thrown and what comes up from <see cref="WellOfSirius.LastThrow"/>. The water
/// is the medium: rings, one dithered light in the basin, drops. Everything unlit is drawn in hard squares, nothing glows
/// softly. Parts of the ready model: 0 body, 1 column, 2 water_basin, 3 water_bowl1, 4 falls (the jets, the spring's veil
/// and the patches of water with the coins in them).
/// </summary>
internal sealed class WellRiseView
{
    private const float Cell = 0.02f;
    private const float InnerWall = 0.61f;
    private const float Pillar = 0.18f;
    private const float Gravity = 9.81f;

    // Share of the colour of the tier the light in the deep lays onto the water and onto the stone.
    private const float WaterTint = 0.42f;
    private const float StoneTint = 0.13f;

    private static readonly Color Water = new(168, 198, 232, 255);
    private static readonly Color Silver = new(214, 218, 224, 255);
    private static readonly Color SilverDark = new(128, 132, 142, 255);

    private static readonly int[,] Bayer =
    {
        { 0, 8, 2, 10 },
        { 12, 4, 14, 6 },
        { 3, 11, 1, 9 },
        { 15, 7, 13, 5 },
    };

    private readonly Dictionary<LootModel, WellShape> _shapes = [];
    private TexturedModel? _grouped;
    private int[] _groups = [];
    private Vector3[] _bent = [];

    /// <summary>
    /// The well from its last throw on: its stone, water and falls, the coins and the marks on the water; once the spouts of
    /// a used-up well broke off, its stone is that of the <paramref name="spent"/> model. Call between BeginFigures and
    /// EndFigures.
    /// </summary>
    public void DrawWell(TexturedModel ready, TexturedModel? spent, WellOfSirius well, float seconds, float alpha, LevelShader shader)
    {
        var shot = well.LastThrow!;
        var t = well.SinceThrow + alpha;
        var middle = well.Position;
        var tier = shot.Tier;
        var light = shot.Hit ? WellRise.Light(tier, t) : 0f;
        var tint = TierColours.Of((ItemTier)(shot.Hit ? WellRise.LightStage(tier, t) - 1 : 0), seconds);

        // Only the throw that used the well up breaks its spouts off and lets the water run away.
        var breakTick = WellThrowTiming.BreakTick(shot.Hit);
        var broken = well.IsSpent && t >= breakTick;
        var drainTick = WellThrowTiming.DrainTick(shot.Hit, tier);
        var basinDrop = well.IsSpent ? WellRise.BasinDrop(drainTick, t) : 0f;
        var bowlDrop = well.IsSpent ? WellRise.BowlDrop(breakTick, t) : 0f;

        // The water goes still when the spouts break off: its pictures stop. The patches of water with the coins are part
        // of the falls, so the falls stop and are lit with the water - else they would stand out as squares.
        var frame = WellOfSiriusLook.Frame(broken ? seconds - ((t - breakTick) * SimulationClock.SecondsPerTick) : seconds);

        // The dry model's stone lacks the two coins on the rim: it takes over while the spouts break off, not at the still end.
        var place = Matrix4x4.CreateTranslation(middle);
        var stone = broken && spent is not null ? spent : ready;
        shader.SetFlash(tint, StoneTint * light);
        stone.DrawPart(0, place);
        stone.DrawPart(1, place);

        shader.SetFlash(tint, WaterTint * light);
        if (basinDrop < WellRise.BasinDepth - 0.002f)
        {
            ready.DrawPart(2, Matrix4x4.CreateTranslation(middle - new Vector3(0f, basinDrop, 0f)), uvOffset: WellOfSiriusLook.UvOffset(WellOfSiriusLook.WaterBasin, frame));
        }

        if (bowlDrop < WellRise.BowlDepth - 0.002f)
        {
            ready.DrawPart(3, Matrix4x4.CreateTranslation(middle - new Vector3(0f, bowlDrop, 0f)), uvOffset: WellOfSiriusLook.UvOffset(WellOfSiriusLook.WaterBowl1, frame));
        }

        DrawFalls(ready, place, t, broken, breakTick, basinDrop, WellOfSiriusLook.UvOffset(WellOfSiriusLook.Falls, frame));
        shader.SetFlash(Color.White, 0f);

        shader.SetGlow(0.35f);
        DrawCoins(shot, middle, t);
        shader.SetGlow(1f);
        DrawWaterMarks(shot, middle, t, seconds, basinDrop);
        shader.SetGlow(0f);
    }

    /// <summary>
    /// The piece the last throw gave, from breaking the surface until it is taken: rising out of the water, out over the
    /// rim, then resting and turning as lying loot; a piece not found yet is a black silhouette until it bursts (issue
    /// #1312). Call between BeginFigures and EndFigures.
    /// </summary>
    public void DrawPiece(
        GameWorld world, PickupView pickups, PieceDiscovery discovery, ChestShardView shards, LevelShader shader, LootModels models,
        float alpha, double seconds)
    {
        if (world.Well is not { LastThrow: { Hit: true, DropId: { } dropId } shot } well
            || world.EquipmentDrops.FirstOrDefault(candidate => candidate.Id == dropId) is not { } drop)
        {
            return;
        }

        var tier = drop.Piece.Tier;
        var t = well.SinceThrow + alpha;
        var surface = WellThrowTiming.SurfaceTick(tier);
        if (t < surface - 3 || !models.TryGet(drop.Piece, out var model))
        {
            return;
        }

        var shape = ShapeOf(model);
        var (place, under) = WellRise.PiecePlace(shape, tier, t, well.Position, shot.Angle, LootShimmer.BobOf(seconds, drop.Id));
        var colour = TierColours.Of(tier, (float)seconds);

        // Bright out of the water, then it settles into the shimmer of lying loot.
        var flash = 0.9f + ((LootShimmer.FlashLevel(seconds, drop.Id) - 0.9f) * WellRise.Smooth((t - surface - 6f) / 40f));
        var black = !discovery.IsDiscovered(drop.Piece);
        pickups.DrawPlacedPiece(model, place, flash, colour, tier, shader, black);

        shader.SetGlow(1f);
        if (black)
        {
            shards.Remember(drop.ChestId, place);
            var chestTick = drop.RevealElapsed - drop.RevealTotal + ChestRevealTiming.TotalTicks(tier);
            ChestRevealView.DrawCracks(shards.ShellOf(drop.Piece, models), place, tier, chestTick, chestTick + alpha, drop.Id);
            shader.SetGlow(1f);
        }

        var mouth = WellRise.Around(well.Position, shot.Angle, WellRise.EmergeRadius, WellRise.Surface + 0.004f);
        DrawSplash(mouth, t - surface - 1f, 10 + (4 * (int)tier), Mix(colour, 0.45f), 1.25f, 31);
        var radius = WellRise.Glide(tier, t) > 0.5f ? shape.Radius : 0.12f;
        DrawDrips(well.Position, shot, under, radius, t, colour);

        if (!drop.IsRevealing)
        {
            foreach (var spark in LootShimmer.Sparks(seconds, drop.Id))
            {
                ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(under + spark.Offset - new Vector3(0f, 0.16f, 0f)), new Vector3(spark.Edge), colour);
            }
        }

        shader.SetGlow(0f);
    }

    // The corners of the lying model, for WellRise.ShapeOf: worked out once per model.
    private WellShape ShapeOf(LootModel model)
    {
        if (_shapes.TryGetValue(model, out var known))
        {
            return known;
        }

        var count = model.Model.Rig.Count;
        var turns = Enumerable.Repeat(Matrix4x4.Identity, count).ToArray();
        var frames = new Matrix4x4[count];
        var corners = new List<Vector3>();
        foreach (var lie in model.Frames)
        {
            model.Model.Rig.Pose(turns, lie, frames);
            foreach (var part in model.Shown)
            {
                corners.AddRange(model.Model.Geometry(part).Positions.Select(corner => Vector3.Transform(corner, frames[part])));
            }
        }

        return _shapes[model] = WellRise.ShapeOf(corners);
    }

    // The falls: the spouts' jets break off and drop, the spring's veil runs down, the coins sink with the basin.
    private void DrawFalls(TexturedModel ready, Matrix4x4 place, float t, bool broken, int breakTick, float basinDrop, Vector2 uv)
    {
        if (!broken)
        {
            ready.DrawPart(4, place, uvOffset: uv);
            return;
        }

        var rest = ready.Geometry(4).Positions;
        if (!ReferenceEquals(_grouped, ready))
        {
            _grouped = ready;
            _groups = Group(rest, ready.Geometry(4).Indices);
            _bent = new Vector3[rest.Count];
        }

        var veil = WellRise.Veil(breakTick, t);
        var gone = new Vector3(0f, -5f, 0f);
        for (var i = 0; i < rest.Count; i++)
        {
            var corner = rest[i];
            _bent[i] = _groups[i] switch
            {
                < 0 => basinDrop < WellRise.BasinDepth - 0.002f ? corner - new Vector3(0f, basinDrop, 0f) : gone,
                4 => veil > 0.02f ? new Vector3(corner.X, 1.315f + ((corner.Y - 1.315f) * veil), corner.Z) : gone,
                var jet => WellRise.JetDrop(breakTick, t, jet) < 0.62f ? corner - new Vector3(0f, WellRise.JetDrop(breakTick, t, jet), 0f) : gone,
            };
        }

        ready.DrawBent(4, place, _bent, uv);
    }

    // Which piece of the falls a corner belongs to: -1 the coins on the water, 0..3 a jet, 4 the veil of the spring.
    private static int[] Group(IReadOnlyList<Vector3> corners, IReadOnlyList<ushort> indices)
    {
        var parent = Enumerable.Range(0, corners.Count).ToArray();
        int Find(int a)
        {
            while (parent[a] != a)
            {
                parent[a] = parent[parent[a]];
                a = parent[a];
            }

            return a;
        }

        void Join(int a, int b) => parent[Find(a)] = Find(b);

        var seen = new Dictionary<(int, int, int), int>();
        for (var i = 0; i < corners.Count; i++)
        {
            var key = ((int)MathF.Round(corners[i].X * 2000f), (int)MathF.Round(corners[i].Y * 2000f), (int)MathF.Round(corners[i].Z * 2000f));
            if (seen.TryGetValue(key, out var other))
            {
                Join(i, other);
            }
            else
            {
                seen[key] = i;
            }
        }

        for (var i = 0; i < indices.Count; i += 3)
        {
            Join(indices[i], indices[i + 1]);
            Join(indices[i], indices[i + 2]);
        }

        var groups = new int[corners.Count];
        foreach (var members in Enumerable.Range(0, corners.Count).GroupBy(Find).Select(group => group.ToList()))
        {
            var top = members.Max(i => corners[i].Y);
            var bottom = members.Min(i => corners[i].Y);
            var sum = members.Aggregate(Vector3.Zero, (all, i) => all + corners[i]) / members.Count;
            var group = top < 0.775f ? -1
                : bottom > 1.29f && members.Max(i => new Vector2(corners[i].X, corners[i].Z).Length()) < 0.26f ? 4
                : MathF.Abs(sum.Z) > MathF.Abs(sum.X) ? (sum.Z > 0f ? 0 : 2) : (sum.X > 0f ? 1 : 3);
            foreach (var i in members)
            {
                groups[i] = group;
            }
        }

        return groups;
    }

    // Three coins in a flat arc from the hand of the thrower to where the piece would come up.
    private static void DrawCoins(WellThrow shot, Vector3 middle, float t)
    {
        var from = WellRise.CoinStart(shot.Eye, shot.Aim);
        var target = WellRise.Around(middle, shot.Angle, WellRise.EmergeRadius, WellRise.Surface);
        for (var coin = 0; coin < 3; coin++)
        {
            var flight = (t - (coin * 2f)) / WellThrowTiming.CoinLand;
            if (flight < 0f || flight >= 1f)
            {
                continue;
            }

            var spread = new Vector3((coin - 1) * 0.035f, 0f, (coin == 1 ? 0.03f : -0.015f));
            var at = Vector3.Lerp(from, target + spread, flight) + new Vector3(0f, (0.42f + (0.05f * coin)) * 4f * flight * (1f - flight), 0f);
            var spin = Matrix4x4.CreateRotationX((t * 0.55f) + coin) * Matrix4x4.CreateRotationY(coin * 1.3f) * Matrix4x4.CreateTranslation(at);
            ShadedBox.DrawGlowing(spin, new Vector3(0.044f, 0.010f, 0.044f), Silver);
            ShadedBox.DrawGlowing(Matrix4x4.CreateRotationY(MathF.PI / 4f) * spin, new Vector3(0.042f, 0.009f, 0.042f), SilverDark);
        }
    }

    private static void DrawWaterMarks(WellThrow shot, Vector3 middle, float t, float seconds, float drop)
    {
        var tier = shot.Tier;
        var water = WellRise.Surface + 0.006f - drop;
        var point = WellRise.Around(middle, shot.Angle, WellRise.EmergeRadius, water);
        var since = t - WellThrowTiming.CoinLand;
        if (since < 0f)
        {
            return;
        }

        // The same for hit and miss: the splash and the first ring outwards.
        DrawSplash(point, since, 16, Water, 1f, 3);
        DrawSplash(point + new Vector3(0.03f, 0f, 0.02f), since - 3f, 6, Silver, 0.7f, 11);
        Ring(middle, point, 0.04f + (0.36f * Math.Clamp(since / 38f, 0f, 1f)), 0.040f, 1f - (since / 38f), Water);
        var second = t - WellRise.MissRingSecond;
        if (!shot.Hit && second >= 0f)
        {
            Ring(middle, point, 0.04f + (0.30f * Math.Clamp(second / 40f, 0f, 1f)), 0.034f, 0.8f * (1f - (second / 40f)), Water);
        }

        // The glint of the silver on the water. A miss: it sinks, shrinks and goes out. A hit: it stays.
        var glint = shot.Hit ? Math.Max(0.45f, 1f - (since / 36f)) : 1f - (since / (WellThrowTiming.GlintGone - WellThrowTiming.CoinLand));
        if (glint > 0f && (!shot.Hit || t < WellThrowTiming.LightStart + 6) && ((int)(t / 4f) % 3 != 0 || glint > 0.7f))
        {
            Square(point, 0.052f * glint, Silver);
            Square(point + new Vector3(0f, 0.002f, 0f), 0.022f * glint, Color.White);
        }

        if (!shot.Hit)
        {
            return;
        }

        var light = WellRise.Light(tier, t);
        if (light <= 0f || drop > 0.30f)
        {
            return;
        }

        var stage = WellRise.LightStage(tier, t);
        var colour = TierColours.Of((ItemTier)(stage - 1), seconds);

        // The light in the water: a disc of dots, denser and wider as it swells, with a pale heart.
        var breath = 1f + (0.07f * MathF.Sin(t * 0.21f));
        Disc(middle, point, (0.07f + (0.12f * light) + (0.008f * stage)) * breath, 0.30f + (0.55f * light), colour);
        Disc(middle, point + new Vector3(0f, 0.002f, 0f), (0.03f + (0.05f * light)) * breath, light, Mix(colour, 0.6f));

        // One ring inwards for every stage: something is coming up to the surface.
        for (var k = 1; k <= WellThrowTiming.Stages(tier); k++)
        {
            var p = (t - WellThrowTiming.StageStart(k)) / WellThrowTiming.RingTicks;
            if (p is < 0f or >= 1f)
            {
                continue;
            }

            var ring = TierColours.Of((ItemTier)(k - 1), seconds);
            var radius = 0.40f - (0.36f * p * p);
            Ring(middle, point + new Vector3(0f, 0.004f, 0f), radius, 0.042f, 0.55f + (0.45f * p), Mix(ring, 0.2f));
            Ring(middle, point + new Vector3(0f, 0.006f, 0f), radius - 0.030f, 0.018f, 0.9f, Mix(ring, 0.55f));
        }

        // A few motes leave the water while the light stands; more for the higher tiers.
        for (var i = 0; i < 4 + (3 * (stage - 1)); i++)
        {
            var phase = ((t / 46f) + ChestReveal.Hash(i, 9)) % 1f;
            var angle = ChestReveal.Hash(i, 4) * MathF.Tau;
            var outwards = 0.04f + (0.13f * ChestReveal.Hash(i, 6));
            var rise = 0.34f * phase * light;
            if (phase > 0.9f)
            {
                continue;
            }

            ShadedBox.DrawGlowing(
                Matrix4x4.CreateTranslation(point + new Vector3(MathF.Cos(angle) * outwards, rise, MathF.Sin(angle) * outwards)),
                new Vector3((0.014f * (1f - phase)) + 0.004f), Mix(colour, 0.35f));
        }
    }

    private static void DrawDrips(Vector3 middle, WellThrow shot, Vector3 under, float radius, float t, Color colour)
    {
        var count = 14 + (3 * (int)shot.Tier);
        var since = t - WellThrowTiming.SurfaceTick(shot.Tier);
        var water = WellRise.Surface - WellRise.BasinDrop(WellThrowTiming.DrainTick(hit: true, shot.Tier), t);
        for (var i = 0; i < count; i++)
        {
            var born = 8f + (i * 56f / count);
            var age = (since - born) / SimulationClock.TicksPerSecond;
            if (age < 0f)
            {
                continue;
            }

            var angle = ChestReveal.Hash(i, 12) * MathF.Tau;
            var outwards = radius * 0.55f * ChestReveal.Hash(i, 13);
            var from = under + new Vector3(MathF.Cos(angle) * outwards, 0.05f, MathF.Sin(angle) * outwards);
            var y = from.Y - (0.5f * Gravity * age * age);
            var inBasin = new Vector2(from.X - middle.X, from.Z - middle.Z).Length() < InnerWall;
            if (y < (inBasin ? middle.Y + water : middle.Y + 0.81f))
            {
                continue;
            }

            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(from.X, y, from.Z), new Vector3(0.010f, 0.024f, 0.010f), Mix(colour, 0.5f));
        }
    }

    private static void DrawSplash(Vector3 at, float since, int count, Color colour, float strength, int salt)
    {
        if (since < 0f || since > 34f)
        {
            return;
        }

        var seconds = since / SimulationClock.TicksPerSecond;
        for (var i = 0; i < count; i++)
        {
            var angle = ChestReveal.Hash(i, salt) * MathF.Tau;
            var side = (0.12f + (0.45f * ChestReveal.Hash(i, salt + 1))) * strength;
            var up = (0.9f + (1.0f * ChestReveal.Hash(i, salt + 2))) * strength;
            var y = (up * seconds) - (0.5f * Gravity * seconds * seconds);
            if (y < 0f)
            {
                continue;
            }

            var edge = i % 4 == 0 ? 0.022f : 0.014f;
            ShadedBox.DrawGlowing(
                Matrix4x4.CreateTranslation(at + new Vector3(MathF.Cos(angle) * side * seconds, y, MathF.Sin(angle) * side * seconds)),
                new Vector3(edge), colour);
        }
    }

    private static void Ring(Vector3 middle, Vector3 centre, float radius, float width, float density, Color colour) =>
        Cells(middle, centre, radius + (width / 2f), distance => MathF.Abs(distance - radius) <= width / 2f ? density : 0f, colour);

    private static void Disc(Vector3 middle, Vector3 centre, float radius, float density, Color colour) =>
        Cells(middle, centre, radius, distance => distance <= radius ? density * (1f - (0.55f * distance / radius)) : 0f, colour);

    // Squares lying on the water, on a grid fixed to the well, thinned by a 4 x 4 pattern; none under the pillar or in the wall.
    private static void Cells(Vector3 middle, Vector3 centre, float reach, Func<float, float> density, Color colour)
    {
        var cx = (int)MathF.Round((centre.X - middle.X) / Cell);
        var cz = (int)MathF.Round((centre.Z - middle.Z) / Cell);
        var span = (int)MathF.Ceiling(reach / Cell);
        for (var ix = cx - span; ix <= cx + span; ix++)
        {
            for (var iz = cz - span; iz <= cz + span; iz++)
            {
                var from = new Vector2(ix * Cell, iz * Cell);
                if (from.Length() < Pillar || OctagonDistance(from) > InnerWall)
                {
                    continue;
                }

                var here = new Vector3(middle.X + from.X, centre.Y, middle.Z + from.Y);
                var share = density(new Vector2(here.X - centre.X, here.Z - centre.Z).Length());
                if (share * 16f <= Bayer[ix & 3, iz & 3] || share <= 0f)
                {
                    continue;
                }

                Square(here, Cell, colour);
            }
        }
    }

    private static float OctagonDistance(Vector2 p)
    {
        var x = MathF.Abs(p.X);
        var y = MathF.Abs(p.Y);
        return MathF.Max(MathF.Max(x, y), (x + y) * 0.7071f);
    }

    private static void Square(Vector3 centre, float edge, Color colour) =>
        ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(centre), new Vector3(edge, 0.003f, edge), colour);

    private static Color Mix(Color colour, float toWhite)
    {
        static byte Lerp(byte from, float amount) => (byte)Math.Clamp(from + ((255 - from) * amount), 0f, 255f);
        return new Color(Lerp(colour.R, toWhite), Lerp(colour.G, toWhite), Lerp(colour.B, toWhite), (byte)255);
    }
}
