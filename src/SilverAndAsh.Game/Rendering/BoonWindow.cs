using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The bonus choice (decision record 0008, look of issue #1326 after design A of #1262): a level up only shows the hint
/// "[X] Choose boon" - the game goes on. X opens the window: the boon cards of the offer Core drew on the left, the
/// panel of the player's values on the right with what the pointed card would change. 1 - 4 or a click choose (the
/// cursor shows while it is open). Several level ups wait in line and come one after the other. Walking and hits keep it
/// open; only X or Esc close it (issue #346), and the boon keeps waiting. It only reads and shows - the choice goes to
/// Core as input (<see cref="Core.Input.PlayerInput.ChooseBoon"/>); where everything stands comes from
/// <see cref="LevelUpLayout"/>, the numbers from <see cref="LevelUpSheet"/>.
/// </summary>
internal static class BoonWindow
{
    /// <summary>
    /// Seconds after the window opens before a click counts: the cursor appears in the middle - right over a card - and a
    /// click meant for the blade a moment earlier must not choose a bonus by accident (found while testing v0.7).
    /// </summary>
    public const float ClickDelaySeconds = 0.25f;

    // Barely darker: the game goes on behind it.
    private static readonly Color Veil = new(10, 6, 12, 102);

    // Rows of the palette (assets/palette/hauptpalette.json), counted from 1 as in the design piece.
    private static readonly Color[] Gold =
    [
        new(38, 21, 13, 255), new(74, 44, 23, 255), new(111, 70, 31, 255), new(149, 100, 39, 255),
        new(188, 135, 45, 255), new(214, 170, 64, 255), new(227, 202, 111, 255), new(238, 228, 160, 255),
    ];

    private static readonly Color[] Silver =
    [
        new(63, 64, 69, 255), new(86, 88, 94, 255), new(110, 114, 120, 255), new(141, 145, 149, 255),
        new(173, 175, 177, 255), new(228, 228, 228, 255),
    ];

    private static readonly Color[] GoldRamp = [Gold[1], Gold[2], Gold[3], Gold[4], Gold[6]];
    private static readonly Color[] SilverRamp = [Silver[0], Silver[1], Silver[2], Silver[3], Silver[5]];
    private static readonly Color Dark = new(20, 14, 24, 255);
    private static readonly Color Card = new(28, 21, 33, 255);
    private static readonly Color CardTargeted = new(46, 34, 38, 255);
    private static readonly Color[] Blood = [new(64, 17, 28, 255), new(105, 20, 34, 255), new(175, 25, 35, 255), new(225, 58, 48, 255), new(231, 110, 85, 255)];

    private static readonly string[] HeartRows = [".XX...XX.", "XXXX.XXXX", "XXXXXXXXX", "XXXXXXXXX", ".XXXXXXX.", "..XXXXX..", "...XXX...", "....X...."];
    // The sign of precision (issue #1551): a silver target ring with four marks ('X') round a drop of blood ('o', lit 'O').
    private static readonly string[] TargetRows =
    [
        ".....X.....",
        "...XXXXX...",
        "..X..X..X..",
        ".X.......X.",
        ".X..Ooo..X.",
        "XXX.ooo.XXX",
        ".X..ooo..X.",
        ".X.......X.",
        "..X..X..X..",
        "...XXXXX...",
        ".....X.....",
    ];
    // The sign of impact (issue #1595): the jagged silver burst of a blow that lands, gold where it struck ('o', lit 'O').
    private static readonly string[] BurstRows =
    [
        ".....X.....",
        ".X...X...X.",
        "..XX.X.XX..",
        "..XXXXXXX..",
        "...XoooX...",
        "XXXXoOoXXXX",
        "...XoooX...",
        "..XXXXXXX..",
        "..XX.X.XX..",
        ".X...X...X.",
        ".....X.....",
    ];

    private static readonly string[] ArrowRows = ["....X..", ".....X.", "XXXXXXX", ".....X.", "....X.."];

    private static readonly KeyboardKey[] Keys = [KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.Four];
    private static readonly KeyboardKey[] PadKeys = [KeyboardKey.Kp1, KeyboardKey.Kp2, KeyboardKey.Kp3, KeyboardKey.Kp4];

    /// <summary>
    /// The boon chosen in this frame from the offer waiting for <paramref name="player"/> (key 1, 2, 3, 4, or a click on a
    /// card once the window has been open for <see cref="ClickDelaySeconds"/> - <paramref name="openSeconds"/>), or null.
    /// </summary>
    public static Boon? Pick(GameWorld world, Player player, float openSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var offer = player.CurrentOffer;
        for (var i = 0; i < offer.Count && i < Keys.Length; i++)
        {
            if (Controls.IsKeyPressed(Keys[i]) || Controls.IsKeyPressed(PadKeys[i]))
            {
                return offer[i];
            }
        }

        if (openSeconds < ClickDelaySeconds || !Controls.IsMouseButtonPressed(MouseButton.Left))
        {
            return null;
        }

        return Hovered(world, player) is { } card ? offer[card] : null;
    }

    /// <summary>
    /// Draws the window for <paramref name="player"/>'s waiting offer. <paramref name="pointed"/> fixes the pointed card (a
    /// photo has no mouse); null: the card under the mouse.
    /// </summary>
    public static void Draw(GameWorld world, Player player, int? pointed = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var canvas = MenuArt.Canvas;
        var content = LevelUpContent.Of(world, player);
        var page = Layout().Build(canvas, content, pointed ?? Hovered(world, player, canvas, content));

        MenuArt.Shade(Veil);
        MenuArt.Begin(canvas);
        DrawHeader(page);
        foreach (var card in page.Cards)
        {
            DrawCard(card);
        }

        if (page.Pointer is { } pointer)
        {
            DrawDiamond(pointer.X, pointer.Y, 3, Gold[6], fill: true);
        }

        DrawPanel(page);
        DrawText(page.Hint);
        MenuArt.End();
    }

    private static LevelUpLayout Layout() => new(PixelText.MeasureScaled, PixelText.CapHeight(1));

    private static int? Hovered(GameWorld world, Player player)
    {
        var canvas = MenuArt.Canvas;
        return Hovered(world, player, canvas, LevelUpContent.Of(world, player));
    }

    private static int? Hovered(GameWorld world, Player player, MenuCanvas canvas, LevelUpContent content)
    {
        var page = Layout().Build(canvas, content, null);
        return page.CardAt(canvas.ToCanvas(Controls.GetMousePosition()));
    }

    private static void DrawHeader(LevelUpPage page)
    {
        var header = page.Header;
        RelievoFrame.Draw((int)header.X, (int)header.Y, (int)header.Width, (int)header.Height, GoldRamp, 3, Dark, 2, rivets: false);
        DrawText(page.Title);
        DrawText(page.FromLevel);
        DrawArrow(page.LevelArrow.X, page.LevelArrow.Y, LevelUpLayout.RowScale, Gold[5]);
        DrawText(page.ToLevel);
    }

    private static void DrawCard(LevelUpCardPlace card)
    {
        var rect = card.Rect;
        RelievoFrame.Draw(
            (int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height, card.Targeted ? GoldRamp : SilverRamp, 3, card.Targeted ? CardTargeted : Card, 2, rivets: false);
        DrawText(card.Key);
        DrawIcon(card.Icon, card.IconX, card.IconY);
        DrawText(card.Name);
        DrawText(card.Effect);
        DrawText(card.Count);
    }

    private static void DrawPanel(LevelUpPage page)
    {
        var panel = page.Panel;
        RelievoFrame.Draw((int)panel.X, (int)panel.Y, (int)panel.Width, (int)panel.Height, SilverRamp, 4, Dark, 3, rivets: true);
        DrawText(page.PanelTitle);
        foreach (var (from, to, y) in page.TitleLines)
        {
            Line(from, to, y, Gold[2]);
        }

        var (cx, cy) = page.TitleDiamond;
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            Dot(cx + dx, cy + dy, Gold[5]);
        }

        Dot(cx, cy, Gold[7]);

        foreach (var row in page.Rows)
        {
            DrawRow(row);
        }

        var (lineFrom, lineTo, lineY) = page.FooterLine;
        Line(lineFrom, lineTo, lineY, Gold[2]);
        DrawText(page.Footer);
    }

    private static void DrawRow(LevelUpRowPlace row)
    {
        if (row.Row.Changed)
        {
            Raylib.DrawRectangle((int)row.Band.X, (int)row.Band.Y, (int)row.Band.Width, (int)row.Band.Height, Gold[0]);
        }

        DrawText(row.Label);
        var (from, to, y) = row.Leader;
        var dotColour = row.Row.Changed ? Gold[2] : Silver[1];
        for (var x = from; x < to; x += 3)
        {
            Dot(x, y, dotColour);
        }

        DrawText(row.Before);
        if (row.After is { } after && row.Arrow is { } arrow)
        {
            DrawArrow(arrow.X, arrow.Y, LevelUpLayout.RowScale, Gold[5]);
            DrawText(after);
        }
    }

    private static void DrawIcon(LevelUpIcon icon, int cx, int cy)
    {
        switch (icon)
        {
            case LevelUpIcon.Heart:
                DrawHeart(cx - 4, cy - 4);
                break;
            case LevelUpIcon.StaminaBars:
                for (var i = 0; i < 5; i++)
                {
                    var height = 3 + i;
                    Raylib.DrawRectangle(cx - 7 + (i * 3), cy - 5 + 9 - height, 2, height, Silver[4]);
                    Raylib.DrawRectangle(cx - 7 + (i * 3), cy - 5 + 9 - height, 2, 1, Silver[5]);
                }

                break;
            case LevelUpIcon.Blade:
                MenuArt.Hud?.DrawIcon("icon_blade", cx, cy);
                break;
            case LevelUpIcon.Target:
                DrawTarget(cx - 5, cy - 5);
                break;
            case LevelUpIcon.Burst:
                DrawBurst(cx - 5, cy - 5);
                break;
            default:
                MenuArt.Hud?.DrawIcon("icon_eye", cx, cy);
                break;
        }
    }

    private static void DrawHeart(int x, int y)
    {
        for (var j = 0; j < HeartRows.Length; j++)
        {
            for (var i = 0; i < HeartRows[j].Length; i++)
            {
                if (HeartRows[j][i] != 'X')
                {
                    continue;
                }

                var colour = i + j < 5 ? Blood[3] : i + j > 9 ? Blood[1] : Blood[2];
                Dot(x + i, y + j, (i, j) is (1, 1) or (2, 1) ? Blood[4] : colour);
            }
        }
    }

    private static void DrawTarget(int x, int y)
    {
        for (var j = 0; j < TargetRows.Length; j++)
        {
            for (var i = 0; i < TargetRows[j].Length; i++)
            {
                switch (TargetRows[j][i])
                {
                    case 'X':
                        Dot(x + i, y + j, i + j < 10 ? Silver[5] : Silver[3]);
                        break;
                    case 'o':
                        Dot(x + i, y + j, i + j > 11 ? Blood[1] : Blood[2]);
                        break;
                    case 'O':
                        Dot(x + i, y + j, Blood[4]);
                        break;
                }
            }
        }
    }

    private static void DrawBurst(int x, int y)
    {
        for (var j = 0; j < BurstRows.Length; j++)
        {
            for (var i = 0; i < BurstRows[j].Length; i++)
            {
                switch (BurstRows[j][i])
                {
                    case 'X':
                        Dot(x + i, y + j, i + j < 10 ? Silver[5] : Silver[3]);
                        break;
                    case 'o':
                        Dot(x + i, y + j, i + j > 10 ? Gold[3] : Gold[5]);
                        break;
                    case 'O':
                        Dot(x + i, y + j, Gold[7]);
                        break;
                }
            }
        }
    }

    private static void DrawArrow(int x, int y, int scale, Color colour)
    {
        for (var j = 0; j < ArrowRows.Length; j++)
        {
            for (var i = 0; i < ArrowRows[j].Length; i++)
            {
                if (ArrowRows[j][i] == 'X')
                {
                    Raylib.DrawRectangle(x + (i * scale), y + (j * scale), scale, scale, colour);
                }
            }
        }
    }

    private static void DrawDiamond(int cx, int cy, int radius, Color colour, bool fill)
    {
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                var distance = Math.Abs(dx) + Math.Abs(dy);
                if (distance == radius || (fill && distance < radius))
                {
                    Dot(cx + dx, cy + dy, colour);
                }
            }
        }
    }

    private static void Line(int from, int to, int y, Color colour) => Raylib.DrawRectangle(from, y, Math.Max(0, to - from), 1, colour);

    private static void Dot(int x, int y, Color colour) => Raylib.DrawRectangle(x, y, 1, 1, colour);

    private static void DrawText(LevelUpText text) =>
        MenuArt.DrawText(new MenuText(text.Text, text.X, text.Top, text.Scale, MenuTextColor.Main), ToneColour(text.Tone));

    private static Color ToneColour(LevelUpTone tone) => tone switch
    {
        LevelUpTone.Second => new Color(195, 192, 164, 255),
        LevelUpTone.Muted => new Color(140, 138, 126, 255),
        LevelUpTone.Gold => Gold[6],
        LevelUpTone.Bright => Gold[7],
        LevelUpTone.DeepGold => Gold[5],
        _ => new Color(216, 210, 192, 255),
    };
}
