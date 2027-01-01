using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the card of a piece of equipment and the stat panel (issue #1311) in the look C1 of the probe: relief frames
/// with rivets and a silver inner line, the card in the colour of its tier, the panel in silver with dot leaders between
/// label and value. Where everything stands comes from <see cref="GearLayout"/>; this class only draws, on the HUD's
/// canvas (the same <see cref="Camera2D"/> as the HUD).
/// </summary>
internal static class GearView
{
    private static readonly Color Main = new(216, 210, 192, 255);
    private static readonly Color Second = new(195, 192, 164, 255);
    private static readonly Color Description = new(170, 172, 139, 255);
    private static readonly Color Muted = new(140, 138, 126, 255);
    private static readonly Color Dark = new(20, 14, 24, 255);
    private static readonly Color Shadow = new(10, 8, 12, 255);
    private static readonly Color Gold = new(176, 140, 62, 255);
    private static readonly Color GoldLight = new(227, 202, 111, 255);

    private static readonly Color[] Silver =
    [
        new(52, 54, 58, 255), new(78, 80, 86, 255), new(110, 114, 120, 255), new(150, 153, 158, 255), new(226, 228, 230, 255),
    ];

    private static readonly Dictionary<string, Texture2D> Pictures = [];

    /// <summary>
    /// Draws <paramref name="card"/> (and <paramref name="panel"/>, if there is one) on the canvas of the picture
    /// <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/>; <paramref name="fade"/> 1 is whole, 0 gone.
    /// </summary>
    public static void Draw(HudView hud, GearCard card, GearFocus? panel, int pictureWidth, int pictureHeight, float fade, long ticks)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        var camera = new Camera2D(new Vector2(screen.X, screen.Y), Vector2.Zero, 0f, screen.Width / canvas.Width);
        var top = GearLayout.Top(hud.Layout);

        Raylib.BeginMode2D(camera);
        DrawCard(hud, card, FreeCorner.PlaceCard(card, hud.Font, canvas, top, hud.Taken), fade, ticks);
        if (panel is not null)
        {
            DrawPanel(hud, panel, FreeCorner.PlacePanel(panel, hud.Font, canvas, top, hud.Taken), fade);
        }

        Raylib.EndMode2D();
    }

    /// <summary>Draws <paramref name="card"/> alone at <paramref name="place"/>, on a canvas already begun (the inventory, issue #1576).</summary>
    public static void DrawCardAt(HudView hud, GearCard card, GearCardPlace place, long ticks) => DrawCard(hud, card, place, 1f, ticks);

    private static void DrawCard(HudView hud, GearCard card, GearCardPlace place, float fade, long ticks)
    {
        var tier = TierLooks.Of(card.Piece.Tier);
        var ramp = Ramp(new Color(tier.R, tier.G, tier.B, (byte)255));
        var tint = Faded(Color.White, fade);
        var b = place.Bounds;
        RelievoFrame.Draw(b.X, b.Y, b.Width, b.Height, ramp, 4, Dark, 3, true, tint);
        DrawSilverLine(b, fade);

        var picture = place.Picture;
        Raylib.DrawTexture(PictureOf(ramp[1], picture.Width, picture.Height), picture.X, picture.Y, tint);
        Raylib.DrawRectangleLines(picture.X - 1, picture.Y - 1, picture.Width + 2, picture.Height + 2, Faded(Shadow, fade));
        // The effect lies on the window's ground, behind the picture of the piece (issue #1580).
        if (card.Effect is { } carried)
        {
            WeaponEffectPainter.Draw(carried.Kind, picture, ticks, fade);
        }

        DrawPicture(hud, card.Piece, picture, ramp, fade);

        var band = place.NameBand;
        Raylib.DrawRectangle(band.X, band.Y, band.Width, band.Height, Faded(ramp[0], fade));
        Raylib.DrawRectangle(band.X, band.Y, band.Width, 1, Faded(ramp[3], fade));
        Raylib.DrawRectangle(band.X, band.Bottom - 1, band.Width, 1, Faded(Shadow, fade));
        var line = 0;
        foreach (var name in place.NameLines)
        {
            var nameTop = place.NameTop + (line++ * GearLayout.TextPitch);
            Centred(name, band, nameTop, Faded(Main, fade));
            var nameLeft = band.X + ((band.Width - PixelText.MeasureScaled(name, 1)) / 2);
            if (EffectMarks.AtEnd(hud.Font, name, nameLeft, nameTop, card.Effect?.Kind) is { } mark)
            {
                EffectMarkPainter.Draw(mark, fade);
            }
        }

        Centred(card.TierLine, band, place.TierTop, Faded(TierColours.Lettering(card.Piece.Tier, ramp[3]), fade));
        var inner = new HudRect(b.X + GearLayout.Inset, band.Y, b.Width - (2 * GearLayout.Inset), band.Height);
        foreach (var (row, rowTop) in place.Rows)
        {
            DrawRow(row, inner.X, inner.Right, rowTop, Second, ramp[4], fade);
        }

        if (card.Effect is { } effect)
        {
            DrawEffect(hud, effect, place, inner, ramp, fade);
        }

        DrawLines(place.Description, inner.X, place.DescriptionTop, Faded(Description, fade));
        DrawLines(place.NoteLines, inner.X, place.NoteTop, Faded(Muted, fade));
        if (card.Offer.Length > 0)
        {
            Centred(card.Offer, band, place.OfferTop, Faded(Second, fade));
        }
    }

    // The effect of a weapon (issue #1580): its name in its colour, the chance to the right, what it does below, between
    // two fine lines that set it apart from the values and from the description.
    private static void DrawEffect(HudView hud, GearEffect effect, GearCardPlace place, HudRect inner, Color[] ramp, float fade)
    {
        var top = place.EffectTop;
        var left = inner.X;
        Raylib.DrawRectangle(inner.X, top - 4, inner.Width, 1, Faded(ramp[1], fade));
        Shadowed(effect.Name, left, top, Faded(Main, fade));
        EffectMarkPainter.Draw(EffectMarks.At(hud.Font, effect.Name, 0, left, top, effect.Kind), fade);
        Shadowed(effect.Chance, inner.Right - PixelText.MeasureScaled(effect.Chance, 1), top, Faded(Main, fade));
        DrawLines(place.EffectLines, inner.X, place.EffectLinesTop, Faded(Second, fade));
        Raylib.DrawRectangle(
            inner.X, place.EffectLinesTop + (place.EffectLines.Count * GearLayout.TextPitch), inner.Width, 1, Faded(ramp[1], fade));
    }

    private static void DrawPanel(HudView hud, GearFocus focus, GearPanelPlace place, float fade)
    {
        var b = place.Bounds;
        RelievoFrame.Draw(b.X, b.Y, b.Width, b.Height, [Silver[0], Silver[1], Silver[2], Silver[3], Silver[4]], 4, Dark, 3, true, Faded(Color.White, fade));
        DrawSilverLine(b, fade);

        var left = b.X + GearLayout.Inset;
        var right = b.Right - GearLayout.Inset;
        var title = GearLayout.Title;
        var font = PixelText.MeasureScaled(title, 1);
        var middle = b.X + (b.Width / 2);
        Shadowed(title, middle - (font / 2), place.TitleTop, Faded(Main, fade));
        var lineY = place.TitleTop + 3;
        Raylib.DrawRectangle(left, lineY, middle - (font / 2) - 6 - left, 1, Faded(Gold, fade));
        Raylib.DrawRectangle(middle + (font / 2) + 6, lineY, right - (middle + (font / 2) + 6), 1, Faded(Gold, fade));

        foreach (var (line, top) in place.Stats)
        {
            DrawRow(line, left, right, top, Second, Main, fade);
            if (line.Effect is { } effect)
            {
                var x = right - PixelText.MeasureScaled(line.Value, 1);
                EffectMarkPainter.Draw(EffectMarks.At(hud.Font, line.Value, 0, x, top, effect), fade);
            }
        }

        if (place.DividerY >= 0)
        {
            Raylib.DrawRectangle(left, place.DividerY, right - left, 1, Faded(Gold, fade));
        }

        foreach (var (line, top) in place.Boons)
        {
            DrawRow(line, left, right, top, Muted, GoldLight, fade);
        }
    }

    // Label on the left, value on the right, dots between (every third pixel, as in the probe's variant B).
    private static void DrawRow(SheetLine line, int left, int right, int top, Color label, Color value, float fade)
    {
        var labelWidth = PixelText.MeasureScaled(line.Label, 1);
        var valueWidth = PixelText.MeasureScaled(line.Value, 1);
        Shadowed(line.Label, left, top, Faded(label, fade));
        Shadowed(line.Value, right - valueWidth, top, Faded(value, fade));
        var dots = Faded(Silver[1], fade);
        for (var x = left + labelWidth + 4; line.Label.Length > 0 && x < right - valueWidth - 3; x += 3)
        {
            Raylib.DrawRectangle(x, top + 6, 1, 1, dots);
        }
    }

    private static void DrawLines(IReadOnlyList<string> lines, int left, int top, Color colour)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            Shadowed(lines[i], left, top + (i * GearLayout.TextPitch), colour);
        }
    }

    private static void Centred(string text, HudRect within, int top, Color colour) =>
        Shadowed(text, within.X + ((within.Width - PixelText.MeasureScaled(text, 1)) / 2), top, colour);

    private static void Shadowed(string text, int x, int top, Color colour)
    {
        PixelText.DrawScaled(text, x + 1, top + 1, 1, new Color(Shadow.R, Shadow.G, Shadow.B, colour.A));
        PixelText.DrawScaled(text, x, top, 1, colour);
    }

    // A fine line inside the frame, light on top and left, dark below and right: the silver of the look C1.
    private static void DrawSilverLine(HudRect b, float fade)
    {
        var light = Faded(Silver[3], fade);
        var dark = Faded(Silver[0], fade);
        var x = b.X + 5;
        var y = b.Y + 5;
        var w = b.Width - 10;
        var h = b.Height - 10;
        Raylib.DrawRectangle(x, y, w, 1, light);
        Raylib.DrawRectangle(x, y, 1, h, light);
        Raylib.DrawRectangle(x, y + h - 1, w, 1, dark);
        Raylib.DrawRectangle(x + w - 1, y, 1, h, dark);
    }

    // The card picture of the piece in the window (issue #1345), or - without one - its sign; five sparks around it.
    private static void DrawPicture(HudView hud, Equipment piece, HudRect window, Color[] ramp, float fade)
    {
        if (hud.CardPictures.For(piece) is { } picture)
        {
            DrawCardPicture(picture, window, fade);
        }
        else
        {
            DrawSign(hud, piece, window, fade);
        }

        DrawSparks(window, ramp, fade);
    }

    // Whole in the window, in the middle, crisp: whole enlargements, no smoothing.
    private static void DrawCardPicture(Texture2D picture, HudRect window, float fade)
    {
        var scale = CardPictureChoice.Scale(picture.Width, picture.Height, window.Width, window.Height);
        var width = picture.Width * scale;
        var height = picture.Height * scale;
        var target = new Rectangle(
            MathF.Round(window.X + ((window.Width - width) / 2f)),
            MathF.Round(window.Y + ((window.Height - height) / 2f)),
            MathF.Round(width),
            MathF.Round(height));
        Raylib.DrawTexturePro(picture, new Rectangle(0, 0, picture.Width, picture.Height), target, Vector2.Zero, 0f, Faded(Color.White, fade));
    }

    // The sign of the weapon or item in the window, in the tier's light colours.
    private static void DrawSign(HudView hud, Equipment piece, HudRect window, float fade)
    {
        var sign = piece.Weapon is { } weapon ? HudLayout.IconOf(weapon) : HudLayout.IconOf(piece.Item!.Value);
        var middleX = window.X + (window.Width / 2);
        var middleY = window.Y + (window.Height / 2);
        // The HUD's slot signs come dark and lit (the "_active" part): the lit one reads on the window's dark ground.
        if (sign is not null && (hud.IconSize(sign + "_active") is not null ? sign + "_active" : sign) is { } part && hud.IconSize(part) is { } size)
        {
            // As large as the window lets it be (at most 5 times), as in the probe.
            var scale = (int)Math.Clamp(MathF.Min((window.Width - 12) / size.Width, (window.Height - 8) / size.Height), 2f, 5f);
            hud.DrawIconScaled(part, middleX + 1, middleY + 1, scale, Faded(Shadow, fade));
            hud.DrawIconScaled(part, middleX, middleY, scale, Faded(Color.White, fade));
        }
    }

    private static void DrawSparks(HudRect window, Color[] ramp, float fade)
    {
        (int X, int Y, int Tone)[] sparks = [(14, 8, 4), (30, 30, 3), (window.Width - 18, 12, 4), (window.Width - 34, 33, 3), (60, 5, 3)];
        foreach (var (x, y, tone) in sparks)
        {
            Raylib.DrawRectangle(window.X + x, window.Y + y, 1, 1, Faded(ramp[tone], fade));
        }
    }

    // The window's ground: the tier's dark tone fading to near black downwards, dithered with a 4 x 4 Bayer matrix.
    private static Texture2D PictureOf(Color top, int width, int height)
    {
        var key = $"{width}x{height}/{top.R}.{top.G}.{top.B}";
        if (Pictures.TryGetValue(key, out var texture))
        {
            return texture;
        }

        int[,] bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
        var image = Raylib.GenImageColor(width, height, Dark);
        for (var y = 0; y < height; y++)
        {
            var amount = 1f - (y / (float)(height - 1));
            for (var x = 0; x < width; x++)
            {
                var lit = amount * amount * 16f > bayer[y % 4, x % 4] + 0.5f;
                Raylib.ImageDrawPixel(ref image, x, y, lit ? top : Dark);
            }
        }

        texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        Pictures[key] = texture;
        return texture;
    }

    // Five tones from dark to light around the tier's own colour.
    private static Color[] Ramp(Color tier) =>
    [
        Mix(tier, Dark, 0.55f),
        Mix(tier, Dark, 0.25f),
        tier,
        Mix(tier, Color.White, 0.3f),
        Mix(tier, Color.White, 0.6f),
    ];

    private static Color Mix(Color from, Color to, float amount) => new(
        (byte)(from.R + ((to.R - from.R) * amount)),
        (byte)(from.G + ((to.G - from.G) * amount)),
        (byte)(from.B + ((to.B - from.B) * amount)),
        (byte)255);

    private static Color Faded(Color colour, float fade) => new(colour.R, colour.G, colour.B, (byte)(colour.A * Math.Clamp(fade, 0f, 1f)));
}
