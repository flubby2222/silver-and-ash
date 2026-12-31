using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Consumables lying in the level, floating a hand's width above the floor and turning slowly - easy to spot in the
/// dark: a blood vial pulsing red, or three cartridges of consecrated ammunition with glowing silver tips. Drawn
/// between two ticks so a falling one moves smoothly. Silver lies flat on the floor as a small stack of coins.
/// Equipment floats and shimmers in the colour of its tier (issue #825). Pure presentation.
/// </summary>
internal sealed class PickupView
{
    private static readonly Color Glass = new(120, 14, 26, 255);
    private static readonly Color Blood = new(230, 40, 50, 255);
    private static readonly Color Neck = new(180, 170, 175, 255);
    private static readonly Color Cork = new(110, 74, 46, 255);
    private static readonly Color Brass = new(176, 140, 72, 255);
    private static readonly Color SilverTip = new(200, 206, 220, 255);
    private static readonly Color HolyGlow = new(245, 250, 255, 255);
    private static readonly Color Coin = new(150, 156, 170, 255);
    private static readonly Color CoinGlint = new(240, 244, 255, 255);
    private static readonly Color KeyGold = new(196, 150, 60, 255);
    private static readonly Color KeyGlow = new(255, 214, 120, 255);

    private float _time;

    public void Update(float frameSeconds) => _time += frameSeconds;

    /// <summary>
    /// Draws all pickups. <paramref name="alpha"/> blends between the last two ticks; one that falls from a dead crypt
    /// warden's belt is drawn on its way down (<paramref name="wardens"/>, issue #1546).
    /// </summary>
    public void Draw(IReadOnlyList<Pickup> pickups, float alpha, LevelShader shader, PickupModels models, CryptWardenReactions wardens)
    {
        ArgumentNullException.ThrowIfNull(models);
        foreach (var pickup in pickups)
        {
            var bottom = wardens.PickupAt(pickup.Id, Vector3.Lerp(pickup.PreviousPosition, pickup.Position, alpha));
            var phase = _time * 2.5f + pickup.Id;
            var hover = 0.12f + MathF.Sin(phase) * 0.04f;
            var place =
                Matrix4x4.CreateRotationY(_time * 1.8f + pickup.Id) *
                Matrix4x4.CreateTranslation(bottom + new Vector3(0f, hover, 0f));

            var pulse = 0.5f + 0.5f * MathF.Sin(phase * 2f);
            var piece = PickupLook.PieceOf(pickup.Kind);
            if (models.TryGet(piece, out var model))
            {
                DrawPiece(model, piece, bottom, pickup.Id, PickupLook.Of(piece).Scale, pulse, shader);
                continue;
            }

            switch (pickup.Kind)
            {
                case ConsumableKind.BloodVial:
                    DrawVial(place, pulse);
                    break;
                case ConsumableKind.ConsecratedAmmo:
                    DrawCartridges(place, pulse);
                    break;
            }
        }
    }

    /// <summary>
    /// Loot lying in the level. Silver: a small stack of coins on the floor (one coin per silver, at most five),
    /// turning slowly, its top coin glinting now and then so it catches the eye in the dark. A key: golden, floating
    /// and turning like a consumable.
    /// </summary>
    public void DrawLoot(IReadOnlyList<Loot> loot, float alpha, LevelShader shader, PickupModels models, CryptWardenReactions wardens)
    {
        ArgumentNullException.ThrowIfNull(models);
        foreach (var piece in loot)
        {
            var bottom = wardens.LootAt(piece.Id, Vector3.Lerp(piece.PreviousPosition, piece.Position, alpha));
            var look = PickupLook.PieceOf(piece.Kind);
            var glint = MathF.Max(0f, MathF.Sin(_time * 3f + piece.Id * 1.7f));
            if (models.TryGet(look, out var model))
            {
                // Silver: the stack is the larger the more silver there is; its top glints now and then.
                var scale = look == PickupPiece.Silver ? PickupLook.SilverScale(piece.Amount) : PickupLook.Of(look).Scale;
                DrawPiece(model, look, bottom, piece.Id, scale, look == PickupPiece.Silver ? glint * glint : 0.5f + 0.5f * MathF.Sin(_time * 5f + piece.Id), shader);
                continue;
            }

            if (piece.Kind == LootKind.Key)
            {
                DrawKey(bottom, piece.Id);
                continue;
            }

            var place = Matrix4x4.CreateRotationY(_time * 0.8f + piece.Id) * Matrix4x4.CreateTranslation(bottom);
            var coins = Math.Min(piece.Amount, 5);
            for (var coin = 0; coin < coins; coin++)
            {
                // Each coin a little off the one below, like a careless stack.
                var shift = new Vector3(MathF.Sin(coin * 2.3f) * 0.02f, 0.015f + coin * 0.025f, MathF.Cos(coin * 2.3f) * 0.02f);
                var colour = coin == coins - 1 ? Blend(Coin, CoinGlint, glint * glint) : Coin;
                ShadedBox.Draw(Matrix4x4.CreateTranslation(shift) * place, new Vector3(0.11f, 0.02f, 0.11f), colour);
            }
        }
    }

    /// <summary>
    /// Equipment lying in the level (issues #317, #825): it floats freely, turning slowly, and shimmers in the colour of
    /// its tier so it can be found - the piece lights up in steps, a glow of dots pulses on the floor below it and small
    /// sparks rise round it. No plate under it. A weapon in the table of <see cref="WeaponLoot"/> lies as its own model
    /// (the silver blade, tip lifted; the throwing knives as three knives, tips together at the bottom, issue #841); any
    /// other weapon is a bar - long and thin for a melee weapon, short and thick for a ranged one. An item lies as its model
    /// too (issue #1349) and is a small box only where its file did not load. How it pulses is <see cref="LootShimmer"/>, driven by the world's
    /// <paramref name="ticks"/> (a photo of the same tick looks the same); here it is only drawn. Call between
    /// BeginFigures and EndFigures.
    /// </summary>
    /// <param name="models">The models of the weapons that lie as themselves; a weapon missing there is a bar like the others.</param>
    public void DrawEquipment(
        IReadOnlyList<EquipmentDrop> drops, float alpha, Level level, long ticks, LevelShader shader, LootModels models)
    {
        ArgumentNullException.ThrowIfNull(models);
        if (drops.Count == 0)
        {
            return;
        }

        var seconds = (ticks + alpha) * (double)SimulationClock.SecondsPerTick;
        DrawFloorGlows(drops, level, seconds, shader);
        foreach (var drop in drops.Where(drop => !drop.IsRevealing))
        {
            var bottom = Vector3.Lerp(drop.PreviousPosition, drop.Position, alpha);
            var flash = LootShimmer.FlashLevel(seconds, drop.Id);
            var bob = new Vector3(0f, LootShimmer.BobOf(seconds, drop.Id), 0f);
            var tier = TierColours.Of(drop.Piece.Tier, (float)seconds);
            DrawLyingPiece(drop.Piece, bottom + bob, LootShimmer.TurnOf(seconds, drop.Id), 1f, flash, tier, shader, models);
        }

        // The sparks shine by themselves, all in one go.
        shader.SetGlow(1f);
        foreach (var drop in drops.Where(drop => !drop.IsRevealing))
        {
            var bottom = Vector3.Lerp(drop.PreviousPosition, drop.Position, alpha);
            var tier = TierColours.Of(drop.Piece.Tier, (float)seconds);
            foreach (var spark in LootShimmer.Sparks(seconds, drop.Id))
            {
                ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(bottom + spark.Offset), new Vector3(spark.Edge), tier);
            }
        }

        shader.SetGlow(0f);
    }

    /// <summary>
    /// One piece of equipment as it lies (issue #825): its model if it has one, otherwise the bar or box of its kind,
    /// standing with its bottom at <paramref name="bottom"/>, turned by <paramref name="turn"/> radians round the upright and
    /// <paramref name="scale"/> times its size, lit up by <paramref name="flash"/> (a step of <see cref="LootShimmer"/>) in
    /// <paramref name="tier"/>'s colour. The chest reveal draws its flashing models and the rising piece with it (issue #1339).
    /// Call between BeginFigures and EndFigures; it leaves the glow at <paramref name="flash"/>.
    /// <paramref name="silhouette"/> (issue #1312): a piece not found yet is drawn as a black silhouette, in no colour of its own.
    /// </summary>
    public void DrawLyingPiece(
        Equipment piece, Vector3 bottom, float turn, float scale, float flash, Color tier, LevelShader shader, LootModels models,
        bool silhouette = false)
    {
        shader.SetGlow(silhouette ? 0f : flash);
        var turned = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(turn);
        if (models.TryGet(piece, out var model))
        {
            if (silhouette)
            {
                DrawOutline(model, turned * Matrix4x4.CreateTranslation(bottom), shader);
            }

            DrawModel(model, turned * Matrix4x4.CreateTranslation(bottom), silhouette ? SilhouetteColour : tier, piece.Tier, silhouette ? SilhouetteFlash : flash, shader, silhouette);
            return;
        }

        var place = turned * Matrix4x4.CreateTranslation(bottom + new Vector3(0f, LootShimmer.BoxHeight * scale, 0f));
        ShadedBox.Draw(place, BoxOf(piece), silhouette ? SilhouetteColour : Blend(Black, tier, LootShimmer.BoxBrightness(flash)));
    }

    /// <summary>
    /// A piece as its model at a free place (issue #438: on its way out of Sirius' Relief, tipped as
    /// <see cref="WellRise.PiecePlace"/> says), lit and coloured as a lying one; with <paramref name="silhouette"/> as in
    /// <see cref="DrawLyingPiece"/>. Call between BeginFigures and EndFigures; it leaves the glow at <paramref name="flash"/>.
    /// </summary>
    public void DrawPlacedPiece(LootModel model, Matrix4x4 place, float flash, Color tier, ItemTier tierOf, LevelShader shader, bool silhouette)
    {
        shader.SetGlow(silhouette ? 0f : flash);
        if (silhouette)
        {
            DrawOutline(model, place, shader);
        }

        DrawModel(model, place, silhouette ? SilhouetteColour : tier, tierOf, silhouette ? SilhouetteFlash : flash, shader, silhouette);
    }

    /// <summary>
    /// One piece as its model (issue #1323): turning at its own speed, floating and bobbing as the table of
    /// <see cref="PickupLook"/> says, its surface blended toward its shine colour with <paramref name="pulse"/>. Call
    /// between BeginFigures and EndFigures.
    /// </summary>
    private void DrawPiece(TexturedModel model, PickupPiece piece, Vector3 bottom, int id, float scale, float pulse, LevelShader shader)
    {
        var info = PickupLook.Of(piece);
        var hover = info.Hover + MathF.Sin(_time * 2.5f + id) * info.Bob;
        var place =
            Matrix4x4.CreateScale(scale) *
            Matrix4x4.CreateRotationY(_time * info.Turn + id) *
            Matrix4x4.CreateTranslation(bottom + new Vector3(0f, hover, 0f));
        var (r, g, b) = info.ShineColour;
        shader.SetFlash(new Color(r, g, b, (byte)255), PickupLook.Flash(piece, pulse));
        shader.SetGlow(PickupLook.Glow(piece, pulse));
        _pieceFrame[0] = place;
        model.Draw(_pieceFrame);
        shader.SetGlow(0f);
        shader.SetFlash(Color.White, 0f);
    }

    private static readonly Color Black = new(0, 0, 0, 255);

    // A piece found for the first time shows as a silhouette (issue #1312): the model blended almost wholly into this dark colour.
    private static readonly Color SilhouetteColour = new(12, 12, 18, 255);
    private const float SilhouetteFlash = 0f;
    private const float SilhouetteAmount = 0.94f;
    private static readonly Color OutlineColour = new(205, 205, 222, 255);
    private const float OutlineGrowth = 1.06f;
    private const float OutlinePivot = 0.12f;
    private static readonly Vector3 MeleeBar = new(WeaponLoot.MeleeLength, 0.05f, 0.08f);
    private static readonly Vector3 RangedBar = new(0.55f, 0.09f, 0.12f);
    private static readonly Vector3 ItemBox = new(0.16f, 0.16f, 0.16f);

    // No part of a lying model is turned against the others; the arrays grow to the model with the most parts.
    private Matrix4x4[] _modelTurns = [];
    private Matrix4x4[] _modelFrames = [];
    private readonly Matrix4x4[] _pieceFrame = new Matrix4x4[1];

    // The floor glow of every lying piece, laid onto the floor once and kept while the piece lies where it lay.
    private readonly Dictionary<int, (Vector3 At, IReadOnlyList<GlowDisc> Discs)> _glows = [];
    private Level? _glowLevel;

    internal static Vector3 BoxOf(Equipment piece) => piece.Weapon switch
    {
        { } kind when Weapons.Info(kind).Hand == WeaponHand.Melee => MeleeBar,
        not null => RangedBar,
        _ => ItemBox,
    };

    // The thin pale outline of a black silhouette (issue #1312, the probe of #1309): the model once more, a little larger, pale, with
    // only its inside faces drawn, so that it shows as a rim behind the black one.
    private void DrawOutline(LootModel model, Matrix4x4 place, LevelShader shader)
    {
        // Grown about a point a little above the bottom of the lying model, before it is put to its place.
        var grown = Matrix4x4.CreateTranslation(0f, -OutlinePivot, 0f) * Matrix4x4.CreateScale(OutlineGrowth)
            * Matrix4x4.CreateTranslation(0f, OutlinePivot, 0f) * place;
        Rlgl.SetCullFace(0);
        shader.SetGlow(1f);
        DrawModel(model, grown, OutlineColour, ItemTier.Common, 1f, shader, true, 1f);
        shader.SetGlow(0f);
        Rlgl.SetCullFace(1);
    }

    // A weapon lying as its own model (issue #841; the throwing knives are three copies of one knife, form a2 of the
    // trial piece #819), its surface blended toward the colour of the tier with the flash.
    private void DrawModel(LootModel model, Matrix4x4 place, Color tier, ItemTier tierOf, float flash, LevelShader shader, bool silhouette = false, float silhouetteAmount = SilhouetteAmount)
    {
        var count = model.Model.Rig.Count;
        if (_modelFrames.Length < count)
        {
            _modelTurns = [.. Enumerable.Repeat(Matrix4x4.Identity, count)];
            _modelFrames = new Matrix4x4[count];
        }

        shader.SetFlash(tier, silhouette ? silhouetteAmount : LootShimmer.FlashAmount(flash, tierOf));
        foreach (var frame in model.Frames)
        {
            model.Model.Rig.Pose(_modelTurns.AsSpan(0, count), frame * place, _modelFrames.AsSpan(0, count));
            foreach (var part in model.Shown)
            {
                model.Model.DrawPart(part, _modelFrames[part]);
            }
        }

        shader.SetFlash(Color.White, 0f);
    }

    // The glow on the floor below every piece that lies still: whole discs of dots, the wider ones thinner, unlit like
    // the frost disc. Each piece's glow lies at its own small height, so two glows that overlap do not flicker.
    private void DrawFloorGlows(IReadOnlyList<EquipmentDrop> drops, Level level, double seconds, LevelShader shader)
    {
        if (!ReferenceEquals(level, _glowLevel) || _glows.Count > drops.Count * 2)
        {
            _glows.Clear();
            _glowLevel = level;
        }

        shader.SetGlow(1f);
        shader.SetPatternOnly(true);
        foreach (var drop in drops)
        {
            // Still falling: no floor of its own yet. A piece hovering over its chest has no glow behind it (issue #1339).
            if (drop.Position != drop.PreviousPosition || drop.Hovers)
            {
                continue;
            }

            if (!_glows.TryGetValue(drop.Id, out var glow) || glow.At != drop.Position)
            {
                glow = (drop.Position, LootShimmer.GlowDiscs(level, drop.Position, drop.Position.Y));
                _glows[drop.Id] = glow;
            }

            var colour = TierColours.Of(drop.Piece.Tier, (float)seconds);
            var share = LootShimmer.GlowShare(drop.Piece.Tier, seconds, drop.Id);
            var lift = LootShimmer.GlowLiftOf(drop.Id);
            foreach (var disc in glow.Discs)
            {
                shader.SetPattern(colour, share * disc.Part);
                Triangles(disc.Triangles, colour, lift);
            }
        }

        shader.SetPattern(Black, 0f);
        shader.SetPatternOnly(false);
        shader.SetGlow(0f);
    }

    private static void Triangles(IReadOnlyList<DiscTriangle> triangles, Color colour, float lift)
    {
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        foreach (var triangle in triangles)
        {
            Rlgl.Vertex3f(triangle.A.X, triangle.A.Y + lift, triangle.A.Z);
            Rlgl.Vertex3f(triangle.B.X, triangle.B.Y + lift, triangle.B.Z);
            Rlgl.Vertex3f(triangle.C.X, triangle.C.Y + lift, triangle.C.Z);
        }

        Rlgl.End();
    }

    /// <summary>An old key standing upright: a ring bow on top, a shaft, a bit at the bottom - glowing gold.</summary>
    private void DrawKey(Vector3 bottom, int id)
    {
        var hover = 0.18f + MathF.Sin(_time * 2.5f + id) * 0.04f;
        var place = Matrix4x4.CreateRotationY(_time * 1.8f + id) * Matrix4x4.CreateTranslation(bottom + new Vector3(0f, hover, 0f));
        var gold = Blend(KeyGold, KeyGlow, 0.5f + 0.5f * MathF.Sin(_time * 5f + id));
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.32f, 0f) * place, new Vector3(0.12f, 0.025f, 0.03f), gold);  // bow top
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.22f, 0f) * place, new Vector3(0.12f, 0.025f, 0.03f), gold);  // bow bottom
        ShadedBox.Draw(Matrix4x4.CreateTranslation(-0.05f, 0.27f, 0f) * place, new Vector3(0.025f, 0.1f, 0.03f), gold); // bow left
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.05f, 0.27f, 0f) * place, new Vector3(0.025f, 0.1f, 0.03f), gold);  // bow right
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.12f, 0f) * place, new Vector3(0.03f, 0.18f, 0.03f), gold);    // shaft
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0.04f, 0.05f, 0f) * place, new Vector3(0.06f, 0.04f, 0.03f), gold);  // bit
    }

    /// <summary>A red glass vial: the blood inside pulses, dark glass around a glowing core.</summary>
    private static void DrawVial(Matrix4x4 place, float pulse)
    {
        var core = Blend(Glass, Blood, 0.4f + 0.6f * pulse);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.08f, 0f) * place, new Vector3(0.14f, 0.16f, 0.14f), Glass);   // body
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.07f, 0f) * place, new Vector3(0.1f, 0.12f, 0.15f), core);     // blood
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.19f, 0f) * place, new Vector3(0.06f, 0.06f, 0.06f), Neck);    // neck
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.235f, 0f) * place, new Vector3(0.075f, 0.035f, 0.075f), Cork); // cork
    }

    /// <summary>Three upright cartridges side by side: brass cases, silver tips glowing pale and holy.</summary>
    private static void DrawCartridges(Matrix4x4 place, float pulse)
    {
        var tip = Blend(SilverTip, HolyGlow, 0.3f + 0.7f * pulse);
        foreach (var x in (ReadOnlySpan<float>)[-0.06f, 0f, 0.06f])
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(x, 0.06f, 0f) * place, new Vector3(0.04f, 0.12f, 0.04f), Brass);  // case
            ShadedBox.Draw(Matrix4x4.CreateTranslation(x, 0.145f, 0f) * place, new Vector3(0.032f, 0.05f, 0.032f), tip); // tip
        }
    }

    private static Color Blend(Color from, Color to, float amount) => new(
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount),
        (byte)255);
}
