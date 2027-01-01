using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The HUD (issue #369): the approved design A3 with ornament V3, drawn from the parts picture
/// <c>assets/hud/hud_parts.png</c> where <see cref="HudLayout"/> puts them. The HUD is laid out on a canvas of 480
/// lines over the picture of the 3D world and scaled with it, so both keep their proportions in every window. Only the
/// hints under the crosshair and the messages over it stay in full window resolution (<see cref="HudTextLines"/>). Pure presentation - what it
/// shows comes from <see cref="HudReadout"/>.
/// </summary>
internal sealed class HudView : IDisposable
{
    /// <summary>How long the pickup toast stays, in seconds.</summary>
    public const float ToastSeconds = 3f;

    /// <summary>The consecrated time blinks in its last seconds.</summary>
    private const float BlinkFrom = 3f;

    private static readonly Color HintColor = new(200, 200, 210, 255);
    private static readonly Color HintOutline = new(12, 10, 16, 180);
    private static readonly Color KillColor = new(227, 202, 111, 255);
    private static readonly Color PaleGold = new(238, 228, 160, 255);

    private readonly HudParts _parts;
    private readonly HudLayout _layout;
    private readonly HudAtlas _atlas;
    private readonly Texture2D _texture;
    private readonly CardPictures _cardPictures;
    private readonly IReadOnlyDictionary<string, HudNiche> _niches;   // the ground of each weapon niche (issue #1712)
    private readonly Texture2D _ground;                              // white on those grounds, as large as _texture
    private string? _toast;
    private StatusKind? _toastEffect;
    private float _toastLeft;
    private bool _disposed;
    private readonly MinimapView _minimap = new();
    private readonly BossTrail _bossTrail = new();   // the freshly lost part of the boss's health (issue #1711)

    // The silver rail along the front of the reload veil (issue #1712).
    private static readonly Color RailShadow = new(10, 8, 12, 230);
    private static readonly Color RailLight = new(228, 228, 228, 255);
    private static readonly Color RailMid = new(141, 145, 149, 255);

    private HudView(
        HudParts parts, HudAtlas atlas, PixelFont font, Texture2D texture,
        IReadOnlyDictionary<string, HudNiche> niches, Texture2D ground, string hudDirectory)
    {
        _niches = niches;
        _ground = ground;
        _cardPictures = new CardPictures(hudDirectory);
        _parts = parts;
        _atlas = atlas;
        _layout = new HudLayout(parts, font);
        Font = font;
        _texture = texture;
    }

    /// <summary>The card pictures of the pieces of equipment (issue #1345), owned by the HUD.</summary>
    internal CardPictures CardPictures => _cardPictures;

    /// <summary>The font the HUD is laid out with - the card of a piece of equipment (issue #1311) is placed with it too.</summary>
    public PixelFont Font { get; }

    /// <summary>Where the HUD puts its parts - the menus read the top left group from it (issue #387).</summary>
    public HudLayout Layout => _layout;

    /// <summary>
    /// The turning pictures of the weapons (issue #838), for the HUD's fields and the inventory's boxes. Null: every
    /// weapon keeps its flat sign. Owned by the caller.
    /// </summary>
    public WeaponPictureView? WeaponPictures { get; set; }

    /// <summary>The time the weapon pictures turn by: the ticks of <paramref name="world"/>, so fields and boxes stay in step.</summary>
    public static double PictureSeconds(GameWorld world) => world.Ticks * (double)SimulationClock.SecondsPerTick;

    /// <summary>
    /// Renders the turning pictures of <paramref name="shown"/> for the tiles drawn next with
    /// <see cref="DrawWeaponTile"/>. Call outside of 2D mode.
    /// </summary>
    public void RenderWeaponTiles(
        IReadOnlyList<HudPlacedModel> shown, double seconds, IReadOnlyList<HudPlacedPiece>? pieces = null,
        WeaponKind? inWindow = null, PicturePiece? pieceInWindow = null)
    {
        if (shown.Count > 0 || pieces is { Count: > 0 } || inWindow is not null || pieceInWindow is not null)
        {
            WeaponPictures?.Render(shown, seconds, pieces, inWindow, pieceInWindow);
        }
    }

    /// <summary>Draws the turning picture rendered for <paramref name="piece"/> on <paramref name="tile"/>, or nothing without its model.</summary>
    public bool DrawPieceTile(PicturePiece piece, HudRect tile)
    {
        if (WeaponPictures is not { } pictures || !pictures.LoadedPieces.Contains(piece))
        {
            return false;
        }

        pictures.Draw(piece, new Rectangle(tile.X, tile.Y, tile.Width, tile.Height));
        return true;
    }

    /// <summary>Draws the large turning picture of the inventory's window on <paramref name="tile"/>.</summary>
    public void DrawWindowPicture(HudRect tile) =>
        WeaponPictures?.DrawWindow(new Rectangle(tile.X, tile.Y, tile.Width, tile.Height));

    /// <summary>
    /// Draws the picture of <paramref name="kind"/> on <paramref name="tile"/> (in the pixels of the 2D mode that is
    /// on): its turning model as rendered for <paramref name="place"/>, or its flat sign without a model.
    /// </summary>
    public void DrawWeaponTile(WeaponKind kind, int place, HudRect tile)
    {
        if (WeaponPictures is { } pictures && pictures.Loaded.Contains(kind))
        {
            pictures.Draw(place, new Rectangle(tile.X, tile.Y, tile.Width, tile.Height));
        }
        else if (_layout.IconIn(kind, tile) is { } sign)
        {
            DrawPart(sign);
        }
    }

    /// <summary>
    /// The flat sign of the item <paramref name="kind"/>, <paramref name="scale"/> times as large, in the middle of
    /// <paramref name="area"/> (the inventory's niches, issue #1632).
    /// </summary>
    public void DrawItemSign(ItemKind kind, MenuRect area, int scale)
    {
        if (HudLayout.IconOf(kind) is not { } name)
        {
            return;
        }

        var piece = _atlas.Piece(new HudPlacedPart(name, 0, 0, _parts[name].Width));
        var (width, height) = (piece.Target.Width * scale, piece.Target.Height * scale);
        var target = new Rectangle(
            MathF.Round(area.CentreX - (width / 2f)), MathF.Round(area.CentreY - (height / 2f)), width, height);
        Raylib.DrawTexturePro(_texture, ToRectangle(piece.Source), target, System.Numerics.Vector2.Zero, 0f, Color.White);
    }

    /// <summary>
    /// Loads the parts after the window is open (the picture becomes a texture on the graphics card). Null - with a
    /// warning in the log - if a file is missing or broken: the game then runs without a HUD.
    /// </summary>
    public static HudView? Load(string hudDirectory, string fontsDirectory, FileLog? log)
    {
        try
        {
            var parts = HudParts.Parse(File.ReadAllText(Path.Combine(hudDirectory, "hud_parts.json")));
            var font = PixelFont.Parse(File.ReadAllText(Path.Combine(fontsDirectory, "kapitell.json")));

            // The layout keeps the table of today; the picture is the double atlas when it is there (issue #409).
            var file = AtlasChoice.Pick(hudDirectory, "hud_parts", File.Exists);
            var picture = file.Scale == 1 ? parts : HudParts.Parse(File.ReadAllText(file.Table));
            var imagePath = Path.Combine(hudDirectory, picture.Image);
            if (!File.Exists(imagePath))
            {
                throw new FileNotFoundException("HUD parts picture missing.", imagePath);
            }

            var texture = Raylib.LoadTexture(imagePath);
            if (texture.Width == 0)
            {
                throw new InvalidOperationException($"HUD parts picture '{picture.Image}' could not be read.");
            }

            Raylib.SetTextureFilter(texture, TextureFilter.Point);
            var (niches, ground) = LoadNiches(imagePath, picture);
            return new HudView(parts, new HudAtlas(parts, picture, file.Scale), font, texture, niches, ground, hudDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or System.Text.Json.JsonException or FormatException
                                              or KeyNotFoundException or InvalidOperationException)
        {
            log?.Warning("HUD parts not loaded, the game runs without a HUD.", exception);
            return null;
        }
    }

    // The shape of the weapon niches, read from the pixels of the parts picture itself (issue #1712), and a picture as
    // large as that one which is white on their grounds only.
    private static (IReadOnlyDictionary<string, HudNiche> Niches, Texture2D Ground) LoadNiches(string imagePath, HudParts picture)
    {
        var image = Raylib.LoadImage(imagePath);
        try
        {
            var niches = HudNiche.ReadAll(ImagePixels.Rgba(image), image.Width, picture);
            var mask = Raylib.GenImageColor(image.Width, image.Height, Color.Blank);
            foreach (var (name, niche) in niches)
            {
                foreach (var run in niche.InPicture(picture[name]))
                {
                    Raylib.ImageDrawRectangle(ref mask, run.X, run.Y, run.Width, run.Height, Color.White);
                }
            }

            var ground = Raylib.LoadTextureFromImage(mask);
            Raylib.UnloadImage(mask);
            Raylib.SetTextureFilter(ground, TextureFilter.Point);
            return (niches, ground);
        }
        finally
        {
            Raylib.UnloadImage(image);
        }
    }

    /// <summary>Starts the toast when <paramref name="playerId"/> took something - a new find replaces the one shown.</summary>
    public void OnEvent(GameEvent gameEvent, int playerId)
    {
        if (PickupToast.TextFor(gameEvent, playerId) is { } text)
        {
            _toast = text;
            _toastEffect = PickupToast.EffectFor(gameEvent, playerId);
            _toastLeft = ToastSeconds;
        }
    }

    public void Update(float frameSeconds)
    {
        _toastLeft = MathF.Max(0f, _toastLeft - frameSeconds);
        if (_toastLeft == 0f)
        {
            _toast = null;
        }
    }

    /// <summary>The blows of the run still on their way in the picture (issue #1541): the boss's bar waits for them.</summary>
    public HeldBlows? HeldBlows { get; set; }

    /// <summary>After every tick in which the world went on, with <paramref name="player"/>'s HUD: the boss's bar counts in them.</summary>
    public void Tick(GameWorld world, Player player) => _bossTrail.Tick(Shown(world, player));

    // What the HUD shows of the world: a blow still on its way is not taken off the boss's bar yet.
    private HudReadout Shown(GameWorld world, Player player)
    {
        var readout = HudReadout.Of(world, player);
        return HeldBlows?.Bars(readout, world.Gorm?.Id) ?? readout;
    }

    /// <summary>A new run: no toast and no boss fight left from the last one.</summary>
    public void Reset()
    {
        _toast = null;
        _toastLeft = 0f;
        _bossTrail.Reset();
    }

    // What the last frame of the HUD covers while a corner is free (issue #1278): the card of a piece of equipment and
    // the stat panel go around it.
    private readonly List<HudRect> _taken = [];

    /// <summary>The corner the HUD leaves free for a camera (issue #1278); by default none.</summary>
    public FreeCorner FreeCorner { get; set; }

    /// <summary>What <see cref="Draw"/> and <see cref="DrawMinimap"/> covered last; empty while no corner is free.</summary>
    public IReadOnlyList<HudRect> Taken => _taken;

    /// <summary>
    /// Draws the HUD of <paramref name="player"/> over a picture of the 3D world <paramref name="pictureWidth"/> x
    /// <paramref name="pictureHeight"/> pixels, placed in the window as <see cref="LowResolutionTarget"/> places it.
    /// </summary>
    public void Draw(GameWorld world, Player player, int pictureWidth, int pictureHeight)
    {
        var readout = _bossTrail.Light(Shown(world, player));

        // The consecrated time blinks in its last seconds: off every other quarter second.
        var secondsLeft = readout.ConsecratedSecondsLeft;
        if (secondsLeft > 0f && secondsLeft < BlinkFrom && (int)(secondsLeft * 4f) % 2 == 1)
        {
            readout = readout with { ConsecratedSecondsLeft = 0f };
        }

        var canvas = HudCanvas.For(pictureWidth);
        var picture = _layout.Arrange(
            readout, _toast, canvas, WeaponPictures?.Loaded, _toastEffect, WeaponPictures?.LoadedPieces, FreeCorner);
        _taken.Clear();
        _taken.AddRange(FreeCorner.Taken(picture, canvas));
        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        var camera = new Camera2D(new Vector2(screen.X, screen.Y), Vector2.Zero, 0f, screen.Width / canvas.Width);
        RenderWeaponTiles(picture.Models, PictureSeconds(world), picture.Pieces);

        Raylib.BeginMode2D(camera);
        foreach (var part in picture.Parts)
        {
            DrawPart(part);
        }

        // Behind the pictures (issue #1580): over the ground of the fields, under the weapons.
        foreach (var effect in picture.Effects)
        {
            WeaponEffectPainter.Draw(effect.Kind, effect.Area, world.Ticks);
            if (effect.Sign is { } sign)
            {
                DrawPart(sign);
            }
        }

        foreach (var model in picture.Models)
        {
            DrawWeaponTile(model.Kind, model.Place, model.Area);
        }

        foreach (var piece in picture.Pieces)
        {
            DrawPieceTile(piece.Piece, piece.Area);
        }

        // The reload veil over the weapon picture (issue #370), in the shape of the niche's ground (issue #1712).
        foreach (var veil in picture.ReloadVeils)
        {
            DrawReloadVeil(veil, screen, canvas.Width);
        }

        var shadow = ColorOf(_parts.TextShadow);
        foreach (var text in picture.Texts)
        {
            var (x, top) = text.DrawnAt(screen.X, screen.Y, camera.Zoom);
            PixelText.DrawScaled(text.Text, x + 1, top + 1, text.Scale, shadow);
            PixelText.DrawScaled(text.Text, x, top, text.Scale, ColorOf(text.Color));
        }

        foreach (var mark in picture.Marks)
        {
            EffectMarkPainter.Draw(mark);
        }

        Raylib.EndMode2D();

        if (!player.IsDead && player.AmmoHint == AmmoHint.Reload)
        {
            DrawHint(HudTextLines.Of(HudText.ReloadHint, Raylib.GetScreenHeight()), "Reload [R]");
        }
    }

    /// <summary>
    /// The messages over the crosshair (issues #1015, #1017), in full window resolution like the hints under it. The game
    /// calls it only while no window lies over the picture.
    /// </summary>
    public static void DrawNotices(EventNotices notices)
    {
        var height = Raylib.GetScreenHeight();
        if (notices.Kill is { } kill)
        {
            // Pale while it settles, then the gold of the experience bar.
            var step = notices.KillPopStep;
            DrawCentred(HudTextLines.KillNoticeAt(step, height), kill, step > 0 ? PaleGold : KillColor, 2);
        }

        if (notices.LevelUp is { } levelUp)
        {
            DrawCentred(HudTextLines.Of(HudText.LevelUpNotice, height), levelUp, PaleGold, 2);
        }

        if (notices.Combo is { } combo)
        {
            // Beside the crosshair, where no life bar of the enemy in front lies (issue #1797).
            var left = HudTextLines.ComboNoticeLeft(Raylib.GetScreenWidth(), height);
            DrawFrom(left, HudTextLines.Of(HudText.ComboNotice, height), combo, PaleGold, 2);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Raylib.UnloadTexture(_texture);
        Raylib.UnloadTexture(_ground);
        _cardPictures.Dispose();
        _minimap.Dispose();
        _disposed = true;
    }

    /// <summary>
    /// A short hint centred under the crosshair (issue #259), in full window resolution with a dark outline, large
    /// enough to catch the eye in a fight, on light walls and in the dark alike.
    /// </summary>
    private static void DrawHint(HudTextLine line, string text) => DrawCentred(line, text, HintColor, 1);

    // Centred on the screen.
    private static void DrawCentred(HudTextLine line, string text, Color color, int outlinePx) =>
        DrawFrom((Raylib.GetScreenWidth() / 2) - (PixelText.Measure(text, line.FontSize) / 2), line, text, color, outlinePx);

    // From `left` on, with a dark outline of outlinePx pixels, so it reads against any wall.
    private static void DrawFrom(int left, HudTextLine line, string text, Color color, int outlinePx)
    {
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (1, 1) })
        {
            PixelText.Draw(text, left + (dx * outlinePx), line.Top + (dy * outlinePx), line.FontSize, HintOutline);
        }

        PixelText.Draw(text, left, line.Top, line.FontSize, color);
    }

    /// <summary>
    /// Draws the part <paramref name="name"/> (a sign of the HUD's atlas) whole, its middle at (<paramref name="centreX"/>,
    /// <paramref name="centreY"/>) of the 2D mode that is on - the level up window shows the blade and the eye so.
    /// Nothing for a name the atlas does not have.
    /// </summary>
    public void DrawIcon(string name, int centreX, int centreY)
    {
        if (!_parts.Contains(name))
        {
            return;
        }

        var fine = _parts[name];
        var width = fine.Width / _atlas.Scale;
        var height = fine.Height / _atlas.Scale;
        DrawPart(new HudPlacedPart(name, centreX - (width / 2), centreY - (height / 2), int.MaxValue));
    }

    /// <summary>The size of the part <paramref name="name"/> on the canvas at scale 1, or null if there is no such part.</summary>
    public (float Width, float Height)? IconSize(string name)
    {
        if (!_parts.Contains(name))
        {
            return null;
        }

        var target = _atlas.Piece(new HudPlacedPart(name, 0, 0, int.MaxValue)).Target;
        return (target.Width, target.Height);
    }

    /// <summary>
    /// Draws the sign <paramref name="name"/> enlarged <paramref name="scale"/> times (whole numbers keep it crisp), its
    /// middle at (<paramref name="centreX"/>, <paramref name="centreY"/>) of the 2D mode that is on, in
    /// <paramref name="tint"/> (white: as it is). The picture window of the card of a piece of equipment uses it.
    /// </summary>
    public void DrawIconScaled(string name, int centreX, int centreY, int scale, Color tint)
    {
        if (!_parts.Contains(name))
        {
            return;
        }

        var piece = _atlas.Piece(new HudPlacedPart(name, 0, 0, int.MaxValue));
        var width = piece.Target.Width * scale;
        var height = piece.Target.Height * scale;
        var target = new Rectangle(MathF.Round(centreX - (width / 2f)), MathF.Round(centreY - (height / 2f)), width, height);
        Raylib.DrawTexturePro(_texture, ToRectangle(piece.Source), target, Vector2.Zero, 0f, tint);
    }

    /// <summary>
    /// The minimap of <paramref name="player"/> (issue #1463), bottom left of the HUD (elsewhere while that corner is free,
    /// issue #1278) over the same picture as
    /// <see cref="Draw"/>; nothing while <see cref="MinimapData.Of"/> has nothing to show.
    /// </summary>
    public void DrawMinimap(GameWorld world, Player player, bool rotating, int pictureWidth, int pictureHeight)
    {
        if (MinimapData.Of(world, player) is not { } data)
        {
            return;
        }

        var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        var canvas = HudCanvas.For(pictureWidth);
        if (FreeCorner.Corner != HudCorner.None)
        {
            _taken.Add(MinimapLayout.Bounds(canvas, FreeCorner));
        }

        _minimap.Draw(this, data, MinimapLayout.Place(screen, canvas, FreeCorner), rotating);
    }

    /// <summary>
    /// Draws the part <paramref name="name"/> in window pixels, <paramref name="scale"/> of them to a canvas pixel: the
    /// top left of its body at (<paramref name="x"/>, <paramref name="y"/>), on whole pixels.
    /// </summary>
    public void DrawPartInWindow(string name, int x, int y, float scale)
    {
        var body = _parts[name].Body;
        DrawWholePart(
            name, x - (int)MathF.Round(body.X * scale, MidpointRounding.AwayFromZero),
            y - (int)MathF.Round(body.Y * scale, MidpointRounding.AwayFromZero), scale);
    }

    /// <summary>As <see cref="DrawPartInWindow"/>, with the middle of the whole part at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void DrawPartAround(string name, int x, int y, float scale)
    {
        var part = _parts[name];
        DrawWholePart(
            name, x - (int)MathF.Round(part.Width * scale / 2f, MidpointRounding.AwayFromZero),
            y - (int)MathF.Round(part.Height * scale / 2f, MidpointRounding.AwayFromZero), scale);
    }

    // The whole part with its top left corner at (left, top) of the window.
    private void DrawWholePart(string name, int left, int top, float scale)
    {
        var piece = _atlas.Piece(new HudPlacedPart(name, 0, 0, _parts[name].Width));
        var target = new Rectangle(
            left, top, MathF.Round(piece.Target.Width * scale), MathF.Round(piece.Target.Height * scale));
        Raylib.DrawTexturePro(_texture, ToRectangle(piece.Source), target, Vector2.Zero, 0f, Color.White);
    }

    private void DrawPart(HudPlacedPart part)
    {
        var piece = _atlas.Piece(part);
        Raylib.DrawTexturePro(_texture, ToRectangle(piece.Source), ToRectangle(piece.Target), Vector2.Zero, 0f, Color.White);
    }

    // Which columns of the window the veil covers is Core's to say (HudLayout.ReloadVeil). Each layer is the ground of the
    // niche, drawn over the very quad of the niche itself and cut to those columns: the graphics card takes the same pixels
    // of the picture for both, so nothing can reach the frame or leave a gap.
    private void DrawReloadVeil(HudReloadVeil veil, ScreenRect screen, int canvasWidth)
    {
        var place = _atlas.InWindow(veil.Niche, screen, canvasWidth);
        var piece = _atlas.Piece(veil.Niche);
        var veilColor = ColorOf(_parts.ReloadVeil, _parts.ReloadVeilAlpha);
        var top = (int)MathF.Floor(place.Area.Y);
        var height = (int)MathF.Ceiling(place.Area.Y + place.Area.Height) - top;
        foreach (var layer in HudLayout.ReloadVeil(_niches[veil.Niche.Name], veil.Progress, place))
        {
            var color = layer.Layer switch
            {
                HudVeilLayer.RailShadow => RailShadow,
                HudVeilLayer.RailLight => RailLight,
                HudVeilLayer.RailMid => RailMid,
                _ => veilColor,
            };
            Raylib.BeginScissorMode(layer.From, top, layer.To - layer.From, height);
            Raylib.DrawTexturePro(_ground, ToRectangle(piece.Source), ToRectangle(piece.Target), Vector2.Zero, 0f, color);
            Raylib.EndScissorMode();
        }
    }

    private static Rectangle ToRectangle(MenuRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private Color ColorOf(HudTextColor color) => ColorOf(color switch
    {
        HudTextColor.Second => _parts.TextSecond,
        HudTextColor.Pickup => _parts.TextPickup,
        HudTextColor.Hint => _parts.TextHint,
        HudTextColor.Level => _parts.TextLevel,
        _ => _parts.TextMain,
    });

    private static Color ColorOf(HudColor color, float alpha = 1f) =>
        new(color.R, color.G, color.B, (byte)MathF.Round(255f * Math.Clamp(alpha, 0f, 1f)));
}
