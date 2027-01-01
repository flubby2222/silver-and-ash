using System.Collections.Frozen;
using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Which of the HUD colours of <see cref="HudParts"/> a text is drawn in.</summary>
public enum HudTextColor
{
    /// <summary>Numbers and names.</summary>
    Main,

    /// <summary>Quieter texts (rounds while reloading).</summary>
    Second,

    /// <summary>Gold: only the pickup toast.</summary>
    Pickup,

    /// <summary>Yellow: only the hint to level up (issue #387).</summary>
    Hint,

    /// <summary>Light gold: only the level number in its diamond (issue #1630).</summary>
    Level,
}

/// <summary>A rectangle of the HUD canvas in design pixels.</summary>
public readonly record struct HudRect(int X, int Y, int Width, int Height)
{
    /// <summary>The first column right of the rectangle.</summary>
    public int Right => X + Width;

    /// <summary>The first row below the rectangle.</summary>
    public int Bottom => Y + Height;

    /// <summary>Whether this rectangle and <paramref name="other"/> share at least one pixel.</summary>
    public bool Overlaps(HudRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>The smallest rectangle around this one and <paramref name="other"/>.</summary>
    public HudRect Union(HudRect other)
    {
        var (x, y) = (Math.Min(X, other.X), Math.Min(Y, other.Y));
        return new HudRect(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
    }

    /// <summary>This rectangle made smaller by <paramref name="inset"/> on every side.</summary>
    public HudRect Inset(int inset) => new(X + inset, Y + inset, Width - (2 * inset), Height - (2 * inset));
}

/// <summary>
/// A part placed on the HUD canvas: drawn 1:1 with its top left corner at <paramref name="X"/>, <paramref name="Y"/>,
/// only its left <paramref name="Width"/> columns (less than the part's width for a bar filled part of the way).
/// </summary>
public readonly record struct HudPlacedPart(string Name, int X, int Y, int Width);

/// <summary>
/// A text placed on the HUD canvas in the pixel font: its left edge, the top of its capitals, the whole-number
/// enlargement and the colour. The game draws a dark shadow one pixel below and right of it.
/// </summary>
public readonly record struct HudPlacedText(string Text, int X, int Top, int Scale, HudTextColor Color)
{
    /// <summary>
    /// 0, or half a canvas pixel to the right: for a text whose ink cannot stand in the middle on whole pixels (issue
    /// #1662). <see cref="DrawnAt"/> makes a whole window pixel of it.
    /// </summary>
    public float ShiftX { get; init; }

    /// <summary>0, or half a canvas pixel down; see <see cref="ShiftX"/>.</summary>
    public float ShiftY { get; init; }

    /// <summary>
    /// Where the game draws the text's top left corner, in canvas pixels, on a canvas that stands at
    /// (<paramref name="offsetX"/>, <paramref name="offsetY"/>) of the window, <paramref name="zoom"/> times as large.
    /// A shifted text is moved on to a whole window pixel, so the point filter never has to choose between two texels.
    /// </summary>
    public (float X, float Top) DrawnAt(float offsetX, float offsetY, float zoom)
    {
        return (Place(X, ShiftX, offsetX), Place(Top, ShiftY, offsetY));

        float Place(int whole, float shift, float offset) => shift == 0f
            ? whole
            : (MathF.Round(offset + ((whole + shift) * zoom), MidpointRounding.AwayFromZero) - offset) / zoom;
    }
}

/// <summary>The displays of the HUD, each with the room it takes (<see cref="HudPicture.Areas"/>).</summary>
public enum HudGroup
{
    /// <summary>The shield, the life bar, the experience line, the level and the notes beside it.</summary>
    Vitals,

    /// <summary>Gorm's bar and name.</summary>
    Boss,

    /// <summary>Silver and keys.</summary>
    Currency,

    /// <summary>The pickup toast.</summary>
    Toast,

    /// <summary>The weapon fields.</summary>
    Weapons,

    /// <summary>The rounds above the weapons and the consecrated time.</summary>
    Ammo,

    /// <summary>The stamina segments.</summary>
    Stamina,

    /// <summary>The crosshair in the middle of the screen.</summary>
    Crosshair,
}

/// <summary>
/// Everything the HUD draws in one frame, in drawing order: parts first, then the reload veils, then texts. A reload
/// veil (issue #370) lies over the picture of a weapon being reloaded: what it covers, <see cref="HudLayout.ReloadVeil"/>
/// says - only the niche's dark ground, on the part still to go at the right (issues #389, #1712).
/// </summary>
public sealed record HudPicture(IReadOnlyList<HudPlacedPart> Parts, IReadOnlyList<HudPlacedText> Texts)
{
    /// <summary>The reload veils, one per weapon being reloaded.</summary>
    public IReadOnlyList<HudReloadVeil> ReloadVeils { get; init; } = [];

    /// <summary>The weapons shown as their turning model (issue #838), drawn after the parts and under the reload veils.</summary>
    public IReadOnlyList<HudPlacedModel> Models { get; init; } = [];

    /// <summary>The coin and the key shown as their turning models (issue #1632).</summary>
    public IReadOnlyList<HudPlacedPiece> Pieces { get; init; } = [];

    /// <summary>
    /// The effects of the weapons shown (issue #1580), drawn behind their pictures - over the frames, under the models.
    /// </summary>
    public IReadOnlyList<HudPlacedEffect> Effects { get; init; } = [];

    /// <summary>The names of weapon effects marked in their colour (issue #1580), drawn over the texts.</summary>
    public IReadOnlyList<EffectMark> Marks { get; init; } = [];

    /// <summary>What each display of this picture covers (issue #1278); a display that does not show has no entry.</summary>
    public IReadOnlyDictionary<HudGroup, HudRect> Areas { get; init; } = new Dictionary<HudGroup, HudRect>();
}

/// <summary>
/// A weapon shown as its turning model (issue #838, <see cref="WeaponPicture"/>) on the ground of its field:
/// <paramref name="Area"/> on the canvas, <paramref name="Place"/> its field counted from the melee hand (its place in
/// the pulse, <see cref="WeaponPicture.PhaseId"/>).
/// </summary>
public readonly record struct HudPlacedModel(WeaponKind Kind, HudRect Area, int Place);

/// <summary>A weapon being reloaded (issue #370): its placed niche and how far the reload has come (0 to 1).</summary>
public readonly record struct HudReloadVeil(HudPlacedPart Niche, float Progress);

/// <summary>What a run of the reload veil is: the dark veil itself, or a column of the silver rail along its front.</summary>
public enum HudVeilLayer
{
    /// <summary>The dark veil over what is still to go.</summary>
    Veil,

    /// <summary>The dark line left of the rail.</summary>
    RailShadow,

    /// <summary>The bright silver of the rail: the front itself.</summary>
    RailLight,

    /// <summary>The dimmer silver behind it.</summary>
    RailMid,
}

/// <summary>A layer of the reload veil in whole window pixels: the columns from <see cref="From"/> up to, not including, <see cref="To"/>.</summary>
public readonly record struct HudVeilColumns(HudVeilLayer Layer, int From, int To);

/// <summary>
/// The effect of a weapon on the ground of its field (issue #1580, <see cref="WeaponEffectPicture"/>). A weapon without a
/// turning model has a flat <paramref name="Sign"/> among the parts, which lies under the effect and is drawn once more
/// over it, so the effect never covers it.
/// </summary>
public readonly record struct HudPlacedEffect(StatusKind Kind, HudRect Area, HudPlacedPart? Sign);

/// <summary>
/// The canvas the HUD is laid out on, in design pixels: as wide as the picture of the 3D world (issue #350) and
/// 480 lines high - but never narrower than <see cref="MinimumWidth"/>. A narrower picture (4:3, 5:4) gets a canvas of
/// that width and its own shape instead, so it is taller than 480 and the HUD is drawn a little smaller: the bottom
/// groups would otherwise run into each other.
/// </summary>
public readonly record struct HudCanvas(int Width, int Height)
{
    /// <summary>The narrowest canvas: 16:10. All groups keep a gap there (tested).</summary>
    public const int MinimumWidth = 768;

    /// <summary>The design height (480 lines, like the picture).</summary>
    public const int DesignHeight = 480;

    /// <summary>The canvas over a picture <paramref name="pictureWidth"/> x <see cref="DesignHeight"/>.</summary>
    public static HudCanvas For(int pictureWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pictureWidth);
        return pictureWidth >= MinimumWidth
            ? new HudCanvas(pictureWidth, DesignHeight)
            : new HudCanvas(MinimumWidth, (int)Math.Round(DesignHeight * (double)MinimumWidth / pictureWidth, MidpointRounding.AwayFromZero));
    }
}

/// <summary>
/// Where the HUD draws what (issues #369, #387): the frames of the approved design A3 with ornament V3 (art bible,
/// section "HUD"), placed by one rule of spacing. Every frame body (its silver rim, without rivets and gable) keeps
/// <see cref="Spacing"/> to the frame next to it and to the edge of the canvas; what stands above or below a row of
/// frames keeps <see cref="Spacing"/> to their ornament. Inside a frame its contents share the dark ground with equal
/// gaps to its edge and to each other; a sign and its number stand <see cref="SignGap"/> apart. Pure arithmetic - the
/// Game project draws the result.
/// </summary>
public sealed class HudLayout
{
    /// <summary>The one gap of the HUD: between neighbouring frame bodies and between a frame body and the canvas edge.</summary>
    public const int Spacing = 6;

    /// <summary>Width of the silver rim of a frame body; the dark ground lies inside it.</summary>
    public const int Rim = 3;

    /// <summary>Between a sign and the number or text it stands for (coin and silver, key and keys, eye and toast).</summary>
    public const int SignGap = 3;

    /// <summary>Every bottom frame body ends on this line of a canvas 480 lines high, <see cref="Spacing"/> above its edge.</summary>
    public const int BottomBaseline = HudCanvas.DesignHeight - Spacing;

    /// <summary>Height of a bottom frame body (above <see cref="BottomBaseline"/>), its dark ground inside.</summary>
    public const int BottomBodyHeight = 30;

    /// <summary>Starts the small magazine size beside the large rounds number above the weapons ("/ 7", issue #388).</summary>
    public const string MagazineMark = "/ ";

    /// <summary>The frame behind the rounds above the weapons (issue #1550, tools/hud/hud_munition.py).</summary>
    private const string RoundsFrame = "frame_rounds";

    /// <summary>The hint under the level while a boon waits to be chosen.</summary>
    public const string LevelUpHint = "[X] to level up";

    /// <summary>
    /// Columns two neighbouring weapon fields share (issue #1632, design A of #1577): the pointed niches stand as an
    /// arcade, post against post. The gold niche of the chosen weapon is drawn last, so it keeps both its posts.
    /// </summary>
    public const int ArcadeOverlap = 2;

    // In window pixels. A column counts as past or before an edge of the parts picture only with its middle clearly there:
    // with its middle right on the edge the graphics card may take either side.
    private const float OnEdge = 0.01f;

    private static readonly FrozenDictionary<WeaponKind, string> WeaponIcons = new Dictionary<WeaponKind, string>
    {
        [WeaponKind.SilverBlade] = "icon_blade",
        [WeaponKind.Pistol] = "icon_pistol",
        [WeaponKind.Club] = "icon_club",
        [WeaponKind.Rifle] = "icon_rifle",
        [WeaponKind.Blunderbuss] = "icon_blunder",

        // A small rendering of its 3D model (issue #776, tools/hud/hud_axt.py), the size and middle of the club's sign.
        [WeaponKind.HuntersAxe] = "icon_axe",

        // A small rendering of its rest model with the loop (issue #786, tools/hud/hud_peitsche.py), placed like the axe's.
        [WeaponKind.Whip] = "icon_whip",

        // A small rendering of its loaded model (issue #793, tools/hud/hud_armbrust.py), placed like the axe's.
        [WeaponKind.StakeCrossbow] = "icon_crossbow",

        // A small rendering of the whole knife (issue #821, tools/hud/hud_wurfmesser.py), placed like the axe's.
        [WeaponKind.ThrowingKnives] = "icon_knives",
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<ItemKind, string> ItemIcons = new Dictionary<ItemKind, string>
    {
        [ItemKind.HuntersBoots] = "icon_boots",
        [ItemKind.IronFlask] = "icon_flask",
        [ItemKind.SilverRosary] = "icon_rosary",
        [ItemKind.QuickdrawHolster] = "icon_holster",
        [ItemKind.BladeParry] = "icon_parry",
        [ItemKind.HuntersEye] = "icon_eye",
        [ItemKind.Leech] = "icon_leech",
        [ItemKind.AshenHeart] = "icon_ashheart",
    }.ToFrozenDictionary();

    private readonly HudParts _parts;
    private readonly PixelFont _font;

    /// <summary>A layout drawing <paramref name="parts"/> and measuring its texts with <paramref name="font"/>.</summary>
    public HudLayout(HudParts parts, PixelFont font)
    {
        _parts = parts ?? throw new ArgumentNullException(nameof(parts));
        _font = font ?? throw new ArgumentNullException(nameof(font));
    }

    /// <summary>The weapons that have a picture of their own (all, tested); any other would show its initial.</summary>
    public static IReadOnlyCollection<WeaponKind> WeaponsWithIcon => WeaponIcons.Keys;

    /// <summary>The items that have a flat sign of their own (all, tested).</summary>
    public static IReadOnlyCollection<ItemKind> ItemsWithIcon => ItemIcons.Keys;

    /// <summary>The name of the part for weapon <paramref name="kind"/>, or null if it has none yet.</summary>
    public static string? IconOf(WeaponKind kind) => WeaponIcons.GetValueOrDefault(kind);

    /// <summary>The name of the part for item <paramref name="kind"/>, or null if it has none yet.</summary>
    public static string? IconOf(ItemKind kind) => ItemIcons.GetValueOrDefault(kind);

    /// <summary>
    /// The line under the top left group (issues #387, #435, #1630): the shield with its ornament, the lowest thing of the
    /// group - lance, experience line, level diamond and the notes right of it end above it. The same on every canvas - the
    /// group keeps to the top left corner. The menus start their frame of values <see cref="Spacing"/> below it
    /// (<see cref="MenuLayout.SheetTopUnder"/>).
    /// </summary>
    public int TopLeftBottom => Spacing - _parts["frame_shield"].Body.Y + _parts["frame_shield"].Height;

    /// <summary>
    /// The line of the canvas the letters of the boss's name end on, under his bar: the same on every canvas, in a boss fight
    /// or not. The notice after F9 starts under it (<see cref="ClipNoticeLayout"/>).
    /// </summary>
    public int BossBottom => _parts["frame_boss"].LayoutY + _parts["frame_boss"].Body.Y + _parts["frame_boss"].Body.Height
        + BossNameUnder + _font.CapHeight;

    /// <summary>The rectangle a placed part covers.</summary>
    public HudRect Bounds(HudPlacedPart part) => new(part.X, part.Y, part.Width, _parts[part.Name].Height);

    /// <summary>
    /// The body of a placed frame on the canvas: its silver rim, without the ornament around. A frame cut from the right
    /// (the life frame, issue #435) has a body shorter by as many columns.
    /// </summary>
    public HudRect BodyOf(HudPlacedPart part)
    {
        var whole = _parts[part.Name];
        var body = whole.Body;
        return new HudRect(part.X + body.X, part.Y + body.Y, body.Width - (whole.Width - part.Width), body.Height);
    }

    /// <summary>The rectangle a placed text covers, with its shadow one pixel below and right.</summary>
    public HudRect Bounds(HudPlacedText text) =>
        new(text.X, text.Top, _font.Width(text.Text, text.Scale) + 1, (_font.CapHeight * text.Scale) + 1);

    /// <summary>
    /// The HUD for <paramref name="readout"/> on <paramref name="canvas"/>, with the pickup toast
    /// <paramref name="toast"/> above the bottom left - at the right while a menu page is open (none while null).
    /// </summary>
    /// <param name="turning">
    /// The weapons the game can draw as their turning model (issue #838): they get a <see cref="HudPlacedModel"/>
    /// instead of their flat sign. None while null.
    /// </param>
    /// <param name="toastEffect">The status effect of the weapon the toast names (issue #1580), or null.</param>
    /// <param name="free">The corner the HUD keeps free for a camera (issue #1278); by default none.</param>
    public HudPicture Arrange(
        HudReadout readout, string? toast, HudCanvas canvas, IReadOnlySet<WeaponKind>? turning = null, StatusKind? toastEffect = null,
        IReadOnlySet<PicturePiece>? pieces = null, FreeCorner free = default)
    {
        ArgumentNullException.ThrowIfNull(readout);
        pieces ??= System.Collections.Frozen.FrozenSet<PicturePiece>.Empty;
        var picture = new Builder(this);

        if (!readout.IsInventoryOpen)
        {
            ArrangeBottom(picture, readout, canvas, turning, pieces, free);
        }

        var vitals = VitalsCorner(canvas, free);
        var topLeftRight = ArrangeLevel(picture, readout, vitals.X, vitals.Y);
        if (readout.Boss is { } boss)
        {
            // Vitals moved out of the boss's lines are no neighbour of his bar any more.
            ArrangeBoss(picture, boss, canvas, vitals.Y == Spacing ? topLeftRight + Spacing : 0);
        }

        ArrangeCurrency(picture, readout, canvas, pieces, free);
        if (toast is not null)
        {
            ArrangeToast(picture, toast, toastEffect,
                readout.IsInventoryOpen ? ToastUnderShrine(canvas) : ToastCorner(readout.IsMenuPageOpen, canvas, free));
        }

        return new HudPicture(picture.Parts, picture.Texts)
        {
            ReloadVeils = picture.Veils,
            Models = picture.Models,
            Effects = picture.Effects,
            Marks = picture.Marks,
            Pieces = picture.Pieces,
            Areas = picture.Areas,
        };
    }

    /// <summary>
    /// Where the body of the shield starts. With the top left corner free the vitals move down under the camera, or (second
    /// arrangement) down to the bottom left, above the minimap.
    /// </summary>
    private (int X, int Y) VitalsCorner(HudCanvas canvas, FreeCorner free)
    {
        if (free.Corner != HudCorner.TopLeft || free.Area(canvas) is not { } area)
        {
            return (Spacing, Spacing);
        }

        var height = TopLeftBottom - Spacing;
        return free.Second
            ? (Spacing, MinimapLayout.Top(canvas, free) - Spacing - height)
            : (Spacing, area.Bottom + Spacing);
    }

    /// <summary>
    /// The flat sign of <paramref name="kind"/> in the middle of <paramref name="area"/> (the inventory's tile of a
    /// weapon without a model, issue #838), or null if it has no sign.
    /// </summary>
    public HudPlacedPart? IconIn(WeaponKind kind, HudRect area)
    {
        if (IconOf(kind) is not { } name)
        {
            return null;
        }

        var part = _parts[name];
        return new HudPlacedPart(
            name, Spread(area.X, area.Width, [part.Width])[0], Spread(area.Y, area.Height, [part.Height])[0], part.Width);
    }

    /// <summary>
    /// The reload veil over the niche ground <paramref name="niche"/> (issue #1712), <paramref name="progress"/> (0..1) of
    /// the way through, in the niche as it lies in the window (<paramref name="place"/>): the columns of whole window
    /// pixels each layer covers, in the order they are drawn. The dark veil shrinks from left to right as the reload comes
    /// on; along its front runs a silver rail with its shadow, each step of it equally wide wherever the front stands, at
    /// least one window pixel, and the bright one always on the ground. The pointed shape is not in the columns: the game
    /// draws every layer through the ground (<see cref="HudNiche.InPicture"/>), placed exactly like the niche itself, so
    /// no layer reaches the frame. Empty once nothing is left to cover.
    /// </summary>
    public static IReadOnlyList<HudVeilColumns> ReloadVeil(HudNiche niche, float progress, HudWindowPart place)
    {
        ArgumentNullException.ThrowIfNull(niche);
        var front = niche.Left + (int)MathF.Round((niche.Right - niche.Left) * Math.Clamp(progress, 0f, 1f));
        if (front >= niche.Right)
        {
            return [];
        }

        // Where the left edge of a column of the parts picture lies in the window.
        float Edge(int column) => place.Area.X + (column * place.Texel);
        var step = Math.Max(1, (int)MathF.Round(place.Texel, MidpointRounding.AwayFromZero));

        // The rail starts with the first window column whose middle lies past the front, but never leaves the ground.
        var pastFront = (int)MathF.Floor(Edge(front) - 0.5f + OnEdge) + 1;
        var lastOnGround = (int)MathF.Ceiling(Edge(niche.Right) - 0.5f - OnEdge) - 1;
        var rail = Math.Min(pastFront, lastOnGround - step + 1);

        // No layer leaves the columns of the window that show the ground; which of their pixels do, the ground itself says.
        var firstColumn = (int)MathF.Ceiling(Edge(niche.Left) - 0.5f - OnEdge);
        var endColumn = (int)MathF.Floor(Edge(niche.Right) - 0.5f + OnEdge) + 1;
        var columns = new List<HudVeilColumns>(4);
        void Add(HudVeilLayer layer, int from, int to)
        {
            (from, to) = (Math.Max(from, firstColumn), Math.Min(to, endColumn));
            if (to > from)
            {
                columns.Add(new HudVeilColumns(layer, from, to));
            }
        }

        // Before the front has moved, all of the ground is veiled, up to its very first column.
        Add(HudVeilLayer.Veil, front == niche.Left ? firstColumn : rail, endColumn);
        if (front > niche.Left)
        {
            Add(HudVeilLayer.RailShadow, rail - step, rail);
        }

        Add(HudVeilLayer.RailLight, rail, rail + step);
        Add(HudVeilLayer.RailMid, rail + step, rail + (2 * step));
        return columns;
    }

    /// <summary>
    /// Where things of the lengths <paramref name="sizes"/> start when they share the stretch from
    /// <paramref name="start"/>, <paramref name="length"/> long, in order and with equal gaps before, between and after
    /// them (the gaps differ by at most one pixel; they turn negative if the things are longer than the stretch). One
    /// thing alone is centred.
    /// </summary>
    public static int[] Spread(int start, int length, IReadOnlyList<int> sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        var free = length - sizes.Sum();
        var places = new int[sizes.Count];
        var at = start;
        for (var i = 0; i < sizes.Count; i++)
        {
            at += FloorDiv((i + 1) * free, sizes.Count + 1) - FloorDiv(i * free, sizes.Count + 1);
            places[i] = at;
            at += sizes[i];
        }

        return places;
    }

    /// <summary>
    /// The row of item frames that stood bottom left until the minimap took its place (issue #1463). It waits for a
    /// decision (wartet auf Entscheidung #993): the game does not call it, only the tests of the row itself.
    /// </summary>
    public HudPicture ItemRow(IReadOnlyList<ItemKind> items, HudCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(items);
        var picture = new Builder(this);
        ArrangeItems(picture, items, canvas, System.Collections.Frozen.FrozenSet<PicturePiece>.Empty);
        return new HudPicture(picture.Parts, picture.Texts) { Pieces = picture.Pieces };
    }

    // What the bottom of the HUD shows; nothing of it while the equipment page is open (issue #1632).
    private void ArrangeBottom(
        Builder picture, HudReadout readout, HudCanvas canvas, IReadOnlySet<WeaponKind>? turning, IReadOnlySet<PicturePiece> pieces,
        FreeCorner free)
    {
        picture.Group = HudGroup.Stamina;
        ArrangeStamina(picture, readout, canvas);
        if (readout.IsDead)
        {
            return;
        }

        picture.Group = HudGroup.Weapons;
        ArrangeWeapons(picture, readout, canvas, turning, free);
        picture.Group = HudGroup.Crosshair;
        var crosshair = _parts["crosshair"];
        picture.Part("crosshair", (canvas.Width / 2) - (crosshair.Width / 2), (canvas.Height / 2) - (crosshair.Height / 2));
    }

    // With the equipment page open the toast stands in the middle of the bottom edge, under the shrine.
    private (int X, int Y) ToastUnderShrine(HudCanvas canvas)
    {
        var body = _parts["frame_toast"].Body;
        return ((canvas.Width - body.Width) / 2, canvas.Height - Spacing - body.Height);
    }

    // Bottom left: one frame per item, as many as fit before the stamina frame; more items end in a "+N" frame.
    private void ArrangeItems(Builder picture, IReadOnlyList<ItemKind> items, HudCanvas canvas, IReadOnlySet<PicturePiece> pieces)
    {
        if (items.Count == 0)
        {
            return;
        }

        var body = _parts["frame_item_0"].Body;
        var step = body.Width + Spacing;
        var fit = Math.Max(1, (StaminaBodyX(canvas) - Spacing) / step);
        var shown = items.Count <= fit ? items.Count : fit - 1;

        for (var i = 0; i < Math.Min(items.Count, fit); i++)
        {
            var ground = picture.Frame($"frame_item_{i % 2}", Spacing + (i * step), BottomBodyTop(canvas)).Inset(Rim);
            if (i >= shown)
            {
                picture.CentredText(string.Create(CultureInfo.InvariantCulture, $"+{items.Count - shown}"), ground, 1, HudTextColor.Main);
            }
            else if (pieces.Contains(PiecePictures.PieceOf(items[i])))
            {
                picture.Pieces.Add(new HudPlacedPiece(PiecePictures.PieceOf(items[i]), FourToThree(ground)));
            }
            else if (IconOf(items[i]) is { } icon)
            {
                picture.CentredPart(icon, ground);
            }
            else
            {
                picture.CentredText(Items.Info(items[i]).Name[..1], ground, PixelFont.NumberScale, HudTextColor.Main);
            }
        }
    }

    // Bottom middle: the five stamina segments without a number (the life bar went to the top left, issue #435).
    private void ArrangeStamina(Builder picture, HudReadout readout, HudCanvas canvas)
    {
        var body = _parts["frame_stamina"].Body;
        var ground = picture.Frame("frame_stamina", StaminaBodyX(canvas), canvas.Height - Spacing - body.Height).Inset(Rim);

        const int Segments = 5;
        var segments = Enumerable.Range(0, Segments).Select(i => _parts[$"stamina_{i}_empty"]).ToList();
        var rowLeft = segments.Min(segment => segment.LayoutX);
        var rowTop = segments.Min(segment => segment.LayoutY);
        var rowWidth = segments.Max(segment => segment.LayoutX + segment.Width) - rowLeft;
        var rowHeight = segments.Max(segment => segment.LayoutY + segment.Height) - rowTop;

        var rowX = Spread(ground.X, ground.Width, [rowWidth])[0];
        var rowY = Spread(ground.Y, ground.Height, [rowHeight])[0];
        for (var i = 0; i < Segments; i++)
        {
            var x = rowX + (segments[i].LayoutX - rowLeft);
            var y = rowY + (segments[i].LayoutY - rowTop);
            picture.Part($"stamina_{i}_empty", x, y);
            var width = _parts[$"stamina_{i}_full"].Width;
            var share = Math.Clamp((readout.Stamina * Segments) - i, 0f, 1f);
            var segmentFilled = (int)MathF.Round(width * share);
            if (segmentFilled > 0)
            {
                picture.Part($"stamina_{i}_full", x, y, segmentFilled);
            }
        }
    }

    // Bottom right: the melee hand and the three ranged places, the chosen one lit, each only with its picture; above
    // the row the rounds of the chosen ranged weapon (issue #388) on their dark ground (issue #1550), above them the
    // consecrated time.
    private void ArrangeWeapons(
        Builder picture, HudReadout readout, HudCanvas canvas, IReadOnlySet<WeaponKind>? turning, FreeCorner free)
    {
        var count = readout.Weapons.Count;
        var rowWidth = ArcadeWidth(count);
        var (rowX, rowTop) = WeaponRow(canvas, free, rowWidth);
        var bodies = ArrangeArcade(picture, rowX, rowTop, count,
            i => NicheName(i, readout.Weapons[i].IsSelected),
            i => readout.Weapons[i].IsSelected);
        for (var i = 0; i < count; i++)
        {
            var weapon = readout.Weapons[i];
            var ground = bodies[i].Inset(Rim);
            if (weapon.IsReloading && weapon.ReloadProgress < 1f)
            {
                var niche = picture.Parts.Single(part => part.Name == NicheName(i, weapon.IsSelected));
                picture.Veils.Add(new HudReloadVeil(niche, weapon.ReloadProgress));
            }

            if (weapon.Kind is not { } kind)
            {
                continue;
            }

            // Only the picture, in the middle of the ground: the rounds stand above the row since issue #388.
            var parts = picture.Parts.Count;
            var texts = picture.Texts.Count;
            ArrangeWeaponPicture(picture, kind, weapon.IsSelected, ground, i, turning);
            if (weapon.Effect is { } effect)
            {
                // A sign is the one part the picture of this field added; a letter (no sign at all) stays a text on top.
                var sign = picture.Parts.Count > parts && picture.Texts.Count == texts ? picture.Parts[^1] : (HudPlacedPart?)null;
                picture.Effects.Add(new HudPlacedEffect(effect, ground, sign));
            }
        }

        // What stands above the row ends this line: Spacing above the ornament of the weapon frames.
        var above = rowTop - _parts["frame_weapon_0"].Body.Y - Spacing;
        picture.Group = HudGroup.Ammo;
        if (ArrangeRounds(picture, readout, rowX, rowWidth, above) is { } fieldTop)
        {
            above = fieldTop - Spacing;
        }

        if (readout.ConsecratedSecondsLeft > 0f)
        {
            var seconds = (int)MathF.Ceiling(readout.ConsecratedSecondsLeft);
            var text = string.Create(CultureInfo.InvariantCulture, $"Consecrated {seconds}s");
            var size = TextSize(text, 1);

            // At the right edge of the row; a row that stands in the middle of the screen has it in the middle too.
            var x = IsRowCentred(free) ? rowX + ((rowWidth - size.Width) / 2) : rowX + rowWidth - size.Width;
            picture.Text(text, x, above - size.Height, 1, HudTextColor.Main);
        }
    }

    // The weapons leave the bottom right corner for the middle above the stamina.
    private static bool IsRowCentred(FreeCorner free) => free is { Corner: HudCorner.BottomRight, Second: false };

    // The left column and the top line of the bodies of the weapon row. With the bottom right corner free it stands in the
    // middle above the stamina, or (second arrangement) stays at the right and climbs above the camera.
    private (int X, int Top) WeaponRow(HudCanvas canvas, FreeCorner free, int rowWidth)
    {
        var right = canvas.Width - Spacing - rowWidth;
        if (free.Corner != HudCorner.BottomRight || free.Area(canvas) is not { } area)
        {
            return (right, BottomBodyTop(canvas));
        }

        if (free.Second)
        {
            return (right, area.Y - Spacing - BottomBodyHeight);
        }

        var stamina = _parts["frame_stamina"].Body;
        var staminaTop = canvas.Height - Spacing - stamina.Height - stamina.Y;
        return ((canvas.Width - rowWidth) / 2, staminaTop - Spacing - BottomBodyHeight);
    }

    // The part of the niche of the weapon place `place`, lit when it holds the chosen weapon.
    private static string NicheName(int place, bool selected) =>
        selected ? $"frame_weapon_{place}_active" : $"frame_weapon_{place}";

    // The width of `count` weapon fields standing as an arcade.
    private int ArcadeWidth(int count) => (count * _parts["frame_weapon_0"].Body.Width) - ((count - 1) * ArcadeOverlap);

    // A row of pointed niches sharing their posts (issue #1632), from `x` on, their bodies' tops at `y`: the plain ones
    // first, the lit ones over them. Returns the bodies in the order of the places.
    private HudRect[] ArrangeArcade(Builder picture, int x, int y, int count, Func<int, string> part, Func<int, bool> lit)
    {
        var step = _parts["frame_weapon_0"].Body.Width - ArcadeOverlap;
        var bodies = new HudRect[count];
        foreach (var i in Enumerable.Range(0, count).OrderBy(lit))
        {
            bodies[i] = picture.Frame(part(i), x + (i * step), y);
        }

        return bodies;
    }

    // The picture of a weapon on the ground of field `place`: its turning model where the game can draw one (issue
    // #838), else its flat sign, else its first letter.
    private static void ArrangeWeaponPicture(
        Builder picture, WeaponKind kind, bool selected, HudRect ground, int place, IReadOnlySet<WeaponKind>? turning)
    {
        if (turning is not null && turning.Contains(kind))
        {
            picture.Models.Add(new HudPlacedModel(kind, ground, place));
        }
        else if (IconOf(kind) is { } plain)
        {
            picture.CentredPart(selected ? plain + "_active" : plain, ground);
        }
        else
        {
            picture.CentredText(Weapons.Info(kind).Name[..1], ground, PixelFont.NumberScale, HudTextColor.Main);
        }
    }

    // In the middle above the weapon row (issue #388): the rounds of the chosen ranged weapon large, the size of its
    // magazine small beside them ("7 / 7" - the supply itself is unlimited), both on the dark ground of a short lance
    // (issue #1550: bare they were lost in front of a bright weapon), whose body ends on line `bottom`. The lance is as
    // wide whatever it shows, so its rim never moves while the number changes. Nothing while the melee weapon is in use or
    // no weapon with rounds is chosen. Returns the top of the lance with its ornament, else null.
    private int? ArrangeRounds(Builder picture, HudReadout readout, int rowX, int rowWidth, int bottom)
    {
        if (readout.IsMeleeInUse || readout.Weapons.FirstOrDefault(weapon => weapon.IsSelected) is not { Rounds: { } rounds } chosen)
        {
            return null;
        }

        var body = _parts[RoundsFrame].Body;
        var x0 = Spread(rowX, rowWidth, [body.Width])[0];
        var ground = picture.Frame(RoundsFrame, x0, bottom - body.Height).Inset(Rim);

        var large = rounds.ToString(CultureInfo.InvariantCulture);
        var largeSize = TextSize(large, PixelFont.NumberScale);
        var small = chosen.MagazineSize is { } magazine ? string.Create(CultureInfo.InvariantCulture, $"{MagazineMark}{magazine}") : null;
        var smallSize = small is null ? (Width: 0, Height: 0) : TextSize(small, 1);
        var x = Spread(ground.X, ground.Width, [largeSize.Width + (small is null ? 0 : SignGap + smallSize.Width)])[0];
        var top = Spread(ground.Y, ground.Height, [largeSize.Height])[0];

        picture.Text(large, x, top, PixelFont.NumberScale, chosen.IsReloading ? HudTextColor.Second : HudTextColor.Main);
        if (small is not null)
        {
            picture.Text(small, x + largeSize.Width + SignGap, top + largeSize.Height - smallSize.Height, 1, HudTextColor.Second);
        }

        return bottom - body.Height - body.Y;
    }

    // Top left (issue #1630, design A of #1577): the shield with the health left over the highest health, the glass lance
    // of the life bar running out of it to the right, the thin experience line under the lance ending in the diamond with
    // the level number, and right of the diamond the sign of a waiting boon with the hint and under the hint the skill
    // points. Returns the rightmost column of the lance and the skill points, which the boss frame keeps clear of.
    private int ArrangeLevel(Builder picture, HudReadout readout, int left, int top)
    {
        picture.Group = HudGroup.Vitals;
        var shield = _parts["frame_shield"].Body with { X = left, Y = top };
        var lanceX = shield.Right - LanceUnderShield;
        var lanceY = shield.Y + LanceDrop;

        // Back to front: the lance and the experience line run under the shield and the diamond.
        var life = ArrangeLife(picture, readout, lanceX, lanceY);
        var experience = ArrangeExperience(picture, readout.Experience, lanceX + ExperienceIndent, life.Bottom + ExperienceUnderLance);
        ArrangeShield(picture, readout, left, top);

        var badge = _parts["frame_badge"].Body;
        var level = picture.Frame("frame_badge", experience.Right - BadgeOverExperience,
            Spread(experience.Y, experience.Height, [badge.Height])[0]);
        picture.InkCentredText(readout.Level.ToString(CultureInfo.InvariantCulture), level.Inset(Rim), HudTextColor.Level);

        var notes = ArrangeNotes(picture, readout, level);
        return Math.Max(life.Right, notes?.Right ?? 0);
    }

    /// <summary>Columns the lance of the life bar starts left of the shield's right edge (design A: it runs out of the shield).</summary>
    private const int LanceUnderShield = 11;

    /// <summary>Lines from the shield's top to the lance's top.</summary>
    private const int LanceDrop = 5;

    /// <summary>Lines between the lance and the experience line: the level diamond then stays off the lance's glass.</summary>
    private const int ExperienceUnderLance = 4;

    /// <summary>Columns the experience line's body starts right of the lance's body (its left end lies under the shield).</summary>
    private const int ExperienceIndent = 8;

    /// <summary>Columns the level diamond starts left of the experience line's right end (the line runs into it).</summary>
    private const int BadgeOverExperience = 7;

    // The experience line with its gold glass, cut from the right at the share of the next level. Returns its body.
    private HudRect ArrangeExperience(Builder picture, float share, int bodyX, int bodyY)
    {
        var frame = picture.Frame("frame_xp", bodyX, bodyY);
        var bar = picture.CentredPart("xp_empty", frame.Inset(Rim));
        var filled = (int)MathF.Round(_parts["xp_full"].Width * share);
        if (filled > 0)
        {
            picture.Part("xp_full", bar.X, bar.Y, filled);
        }

        return frame;
    }

    // The heraldic shield at the corner: the health left large, the highest health small under the rule line, on a red
    // ground while the health is low (the same share that shows the red edge).
    private void ArrangeShield(Builder picture, HudReadout readout, int left, int top)
    {
        var name = readout.Life < ScreenEffects.LowLifeShare ? "frame_shield_low" : "frame_shield";
        var ground = picture.Frame(name, left, top).Inset(Rim);
        var numbers = LifeText(readout.Life, readout.MaxLife).Split('/');
        var (health, highest) = (numbers[0], numbers[1]);
        var scale = TextSize(health, PixelFont.NumberScale).Width <= ground.Width ? PixelFont.NumberScale : 1;
        var rows = Spread(ground.Y, ground.Height, [TextSize(health, scale).Height, TextSize(highest, 1).Height]);

        picture.Text(health, Spread(ground.X, ground.Width, [TextSize(health, scale).Width])[0], rows[0], scale, HudTextColor.Main);
        picture.Text(highest, Spread(ground.X, ground.Width, [TextSize(highest, 1).Width])[0], rows[1], 1, HudTextColor.Second);
    }

    // Right of the level diamond: while a boon waits its sign with the yellow hint, and under the hint's line the skill
    // points (there also without a waiting boon, so the text never jumps). The sign is small enough to stand in the diamond's
    // middle height without lying over the lance. Returns what the skill points cover.
    private HudRect? ArrangeNotes(Builder picture, HudReadout readout, HudRect level)
    {
        var sign = _parts["frame_skill_0"].Body;
        var signX = level.Right + Spacing;
        var textX = signX + sign.Width + SignGap;
        var textHeight = TextSize(LevelUpHint, 1).Height;
        var hintY = Spread(level.Y, level.Height, [textHeight])[0];
        if (readout.PendingBoons > 0)
        {
            var skill = picture.Frame("frame_skill_0", signX, Spread(level.Y, level.Height, [sign.Height])[0]);
            picture.CentredPart("icon_skillpoint", skill.Inset(Rim));
            picture.Text(LevelUpHint, textX, hintY, 1, HudTextColor.Hint);
        }

        return ArrangeSkillPoints(picture, readout.SkillPoints, textX, hintY + textHeight + 1);
    }

    /// <summary>The placeholder text of the skill points (issue #502): "1 skill point", "2 skill points" ...</summary>
    public static string SkillPointsText(int points) =>
        string.Create(CultureInfo.InvariantCulture, $"{points} skill point{(points == 1 ? string.Empty : "s")}");

    // A placeholder text of the skill points while there are any (issue #502; the skill screen will get its own
    // picture). Returns what it covers.
    private HudRect? ArrangeSkillPoints(Builder picture, int points, int x, int top)
    {
        if (points <= 0)
        {
            return null;
        }

        return Bounds(picture.Text(SkillPointsText(points), x, top, 1, HudTextColor.Main));
    }

    // The life bar (issue #435, lance of issue #1630): as long as the highest health says (LifeBar.Length, growing less with every
    // upgrade and never past LifeBar.LongestLength, issue #973), a frame cut to its length and closed by its pointed end, glass
    // filled from the left with the pane under the point full only at full health, a tick mark per 25 points of health
    // (LifeBar.HealthPerTick) and a pair of rivets half way between two long ones. Returns the frame's body.
    private HudRect ArrangeLife(Builder picture, HudReadout readout, int bodyX, int bodyY)
    {
        var bar = _parts["life_bar_empty"];
        var cap = _parts["life_cap_empty"];
        var shape = LifeBar.Shape(readout.MaxLife, readout.Life, LifeBar.HealthPerTick, cap.Width, Math.Min(bar.Width + cap.Width, LifeBar.LongestLength));

        var (frame, body) = picture.CutFrame("frame_life", bodyX, bodyY, shape.Length + (2 * Rim));

        var x = body.X + Rim;
        var y = Spread(body.Y, body.Height, [bar.Height])[0];
        var capX = x + shape.Length - cap.Width;
        picture.Part("life_bar_empty", x, y, shape.Length - cap.Width);
        picture.Part("life_cap_empty", capX, y);
        if (shape.Filled > 0)
        {
            picture.Part("life_bar_full", x, y, shape.Filled);
        }

        if (shape.IsFull)
        {
            picture.Part("life_cap_full", capX, y);
        }

        // The end of the lance lies over the glass: the rivets where its point begins reach into it.
        picture.Part("life_frame_end", frame.X + frame.Width, frame.Y);

        foreach (var tick in shape.Ticks)
        {
            var name = (tick.IsLong ? "life_tick_long_" : "life_tick_") + (tick.IsOverFill ? "full" : "empty");
            picture.Part(name, x + tick.X, y + (_parts[name].LayoutY - bar.LayoutY));
        }

        // The rivets (issue #1058) stand on the frame's lower and upper rim under and over the tick mark half way between
        // two long ones; the middle column of the part is the column of the tick mark.
        foreach (var column in shape.Rivets)
        {
            foreach (var name in new[] { "life_rivet", "life_rivet_top" })
            {
                var rivet = _parts[name];
                picture.Part(name, x + column - (rivet.Width / 2), frame.Y + (rivet.LayoutY - _parts["frame_life"].LayoutY));
            }
        }

        return body;
    }

    /// <summary>
    /// The numbers of the health (issue #991; in the shield since issue #1630): health left and highest health as whole numbers, "75/100". While there is any
    /// life left (<paramref name="life"/> above 0) the first number is at least 1, never a rounded 0.
    /// </summary>
    public static string LifeText(float life, int maxLife)
    {
        var highest = Math.Max(maxLife, 1);
        var share = float.IsNaN(life) ? 0f : Math.Clamp(life, 0f, 1f);
        var left = (int)MathF.Round(share * highest, MidpointRounding.AwayFromZero);
        if (share > 0f)
        {
            left = Math.Max(left, 1);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{left}/{highest}");
    }

    /// <summary>
    /// The boss's lance (issue #1711) takes the room between its neighbours: the canvas less this much on either side, which the
    /// longest life bar stays short of, but never less than <see cref="BossNarrowest"/> and never more than <see cref="BossWidest"/>.
    /// </summary>
    public const int BossClear = 258;

    /// <summary>The least columns of the boss's lance.</summary>
    public const int BossNarrowest = 252;

    /// <summary>The most columns of the boss's lance.</summary>
    public const int BossWidest = 360;

    /// <summary>
    /// The least columns of glass lit while the boss lives: the frame's left tip lies over the first nine, so what is left of
    /// his last health would be hidden behind it (the player's life bar keeps its left end lit for the same reason).
    /// </summary>
    public const int BossLeastLit = 12;

    /// <summary>Lines between the boss's lance and his name.</summary>
    public const int BossNameUnder = 3;

    // Top middle, only in a boss fight (issue #1711): a lance pointed at both ends, put together from pieces that are only
    // ever cut from the right (tools/hud/hud_boss.py), with his name under it. Its width depends on the canvas alone, so it
    // never moves mid-fight. A longer life bar than any the game has would push it right instead of overlapping (issue #435).
    private void ArrangeBoss(Builder picture, HudBoss boss, HudCanvas canvas, int leftmost)
    {
        picture.Group = HudGroup.Boss;
        var frame = _parts["frame_boss"];
        var end = _parts["boss_end"];
        var width = Math.Clamp(canvas.Width - (2 * BossClear), BossNarrowest, BossWidest);
        var x = Math.Max((canvas.Width - width) / 2, leftmost);
        var y = frame.LayoutY + frame.Body.Y;
        var filled = boss.Health > 0f ? Math.Max((int)MathF.Round(width * boss.Health), BossLeastLit) : 0;
        var trail = (int)MathF.Round(width * boss.Trail);

        ArrangeBossGlass(picture, "empty", x, width, width);
        if (trail > filled)
        {
            ArrangeBossGlass(picture, "flash", x, width, trail);
        }

        ArrangeBossGlass(picture, "full", x, width, filled);

        // The frame lies over the glass, so the rivets at both tips stay whole.
        picture.Part(frame.Name, x - frame.Body.X, frame.LayoutY, width - end.Width + frame.Body.X);
        picture.Part(end.Name, x + width - end.Width, end.LayoutY);

        // Quarters as tick marks with rivets above and below.
        for (var quarter = 1; quarter <= 3; quarter++)
        {
            var at = width * quarter / 4;
            var tick = _parts[at < filled ? "boss_tick_full" : "boss_tick_empty"];
            picture.Part(tick.Name, x + at, tick.LayoutY);
            foreach (var name in (ReadOnlySpan<string>)["boss_rivet_top", "boss_rivet"])
            {
                var rivet = _parts[name];
                picture.Part(name, x + at - (rivet.Width / 2), rivet.LayoutY);
            }
        }

        var text = TextSize(boss.Name, 1);
        picture.Text(boss.Name, Spread(x, width, [text.Width])[0], y + frame.Body.Height + BossNameUnder, 1, HudTextColor.Main);
    }

    // One state of the boss's glass over `width` columns, lit from the left over `lit` of them: the shaft cut from the right,
    // then the pointed cap.
    private void ArrangeBossGlass(Builder picture, string state, int x, int width, int lit)
    {
        var shaft = _parts["boss_bar_" + state];
        var cap = _parts["boss_cap_" + state];
        var straight = width - cap.Width;
        if (lit > 0)
        {
            picture.Part(shaft.Name, x, shaft.LayoutY, Math.Min(lit, straight));
        }

        if (lit > straight)
        {
            picture.Part(cap.Name, x + straight, shaft.LayoutY, Math.Min(lit - straight, cap.Width));
        }
    }

    // Top right: silver behind its coin, keys behind the key - two signs with their numbers, spread over the ground.
    private void ArrangeCurrency(
        Builder picture, HudReadout readout, HudCanvas canvas, IReadOnlySet<PicturePiece> pieces, FreeCorner free)
    {
        picture.Group = HudGroup.Currency;
        var body = _parts["frame_currency"].Body;

        // With the top right corner free they move down under the camera.
        var top = free.Corner == HudCorner.TopRight && free.Area(canvas) is { } area ? area.Bottom + Spacing : Spacing;
        var ground = picture.Frame("frame_currency", canvas.Width - Spacing - body.Width, top).Inset(Rim);
        var coin = _parts["icon_coin"];
        var key = _parts["icon_key"];
        var silver = readout.Silver.ToString(CultureInfo.InvariantCulture);
        var keys = readout.Keys.ToString(CultureInfo.InvariantCulture);

        // Large numbers while both fit with gaps of at least one sign gap; else the silver small first, then both.
        var (silverScale, keysScale) = new[] { (PixelFont.NumberScale, PixelFont.NumberScale), (1, PixelFont.NumberScale), (1, 1) }
            .FirstOrDefault(scales => coin.Width + key.Width + (2 * SignGap) + TextSize(silver, scales.Item1).Width
                + TextSize(keys, scales.Item2).Width + (3 * SignGap) <= ground.Width, (1, 1));

        var silverWidth = coin.Width + SignGap + TextSize(silver, silverScale).Width;
        var keysWidth = key.Width + SignGap + TextSize(keys, keysScale).Width;
        var xs = Spread(ground.X, ground.Width, [silverWidth, keysWidth]);

        Sign(picture, pieces, PicturePiece.Coin, "icon_coin", xs[0], Spread(ground.Y, ground.Height, [coin.Height])[0]);
        picture.Text(silver, xs[0] + coin.Width + SignGap, Spread(ground.Y, ground.Height, [TextSize(silver, silverScale).Height])[0],
            silverScale, HudTextColor.Main);
        // The turning key is as high as the coin; its flat sign is half that.
        Sign(picture, pieces, PicturePiece.Key, "icon_key", xs[1], Spread(ground.Y, ground.Height, [key.Height])[0]);
        picture.Text(keys, xs[1] + key.Width + SignGap, Spread(ground.Y, ground.Height, [TextSize(keys, keysScale).Height])[0],
            keysScale, HudTextColor.Main);
    }

    // A sign of the currency field: the turning model on a tile round the place of the flat sign, or the flat sign.
    private void Sign(Builder picture, IReadOnlySet<PicturePiece> pieces, PicturePiece piece, string part, int x, int y)
    {
        if (!pieces.Contains(piece))
        {
            picture.Part(part, x, y);
            return;
        }

        var flat = _parts[part];
        var (width, height) = (flat.Width + 4, (flat.Width + 4) * 3 / 4);
        picture.Pieces.Add(new HudPlacedPiece(piece, new HudRect(x - 2, y + ((flat.Height - height) / 2), width, height)));
    }

    // The widest four-to-three tile in the middle of `ground`.
    private static HudRect FourToThree(HudRect ground)
    {
        var width = Math.Min(ground.Width, ground.Height * 4 / 3);
        var height = width * 3 / 4;
        return new HudRect(ground.X + ((ground.Width - width) / 2), ground.Y + ((ground.Height - height) / 2), width, height);
    }

    // Where the toast's frame has its top left corner: above the minimap (issue #1463). An open menu page lies over that
    // corner (issue #1261); the toast then stands at the right, beside the page, above the highest line the weapon column
    // reaches - so it does not move when the rounds or the consecrated time come and go.
    private (int X, int Y) ToastCorner(bool isMenuPageOpen, HudCanvas canvas, FreeCorner free)
    {
        var body = _parts["frame_toast"].Body;
        var area = free.Area(canvas);
        if (!isMenuPageOpen)
        {
            return (Spacing, ToastFloor(canvas, free) - Spacing - body.Height);
        }

        var x = canvas.Width - Spacing - body.Width;

        // The weapons have left the right side, or stand above the camera: the toast goes above whatever is lowest there.
        var floor = area is { } corner && free.Corner == HudCorner.BottomRight && !free.Second
            ? corner.Y
            : WeaponColumnTop(WeaponRow(canvas, free, 0).Top);
        return (x, floor - Spacing - body.Height);
    }

    // The highest line of what stands in the bottom left, which the toast stands above: the minimap, the vitals moved
    // there, or the free area where the minimap has left for the top right.
    private int ToastFloor(HudCanvas canvas, FreeCorner free)
    {
        if (free is { Corner: HudCorner.TopLeft, Second: true })
        {
            return VitalsCorner(canvas, free).Y;
        }

        return free is { Corner: HudCorner.BottomLeft, Second: false } && free.Area(canvas) is { } area
            ? area.Y
            : MinimapLayout.Top(canvas, free);
    }

    // The top of what can stand above the weapon row whose bodies start on line `rowTop`: the field of the rounds above its
    // ornament, the consecrated time above that field's.
    private int WeaponColumnTop(int rowTop)
    {
        var rounds = _parts[RoundsFrame].Body;
        return rowTop - _parts["frame_weapon_0"].Body.Y - Spacing
            - rounds.Height - rounds.Y - Spacing - TextSize("0", 1).Height;
    }

    // The gold toast of what was just picked up.
    private void ArrangeToast(Builder picture, string toast, StatusKind? effect, (int X, int Y) corner)
    {
        picture.Group = HudGroup.Toast;
        var ground = picture.Frame("frame_toast", corner.X, corner.Y).Inset(Rim);
        var eye = _parts["icon_toast_eye"];
        var text = TextSize(toast, 1);
        var x = Spread(ground.X, ground.Width, [eye.Width + SignGap + text.Width])[0];
        picture.Part("icon_toast_eye", x, Spread(ground.Y, ground.Height, [eye.Height])[0]);
        var textX = x + eye.Width + SignGap;
        var textTop = Spread(ground.Y, ground.Height, [text.Height])[0];
        picture.Text(toast, textX, textTop, 1, HudTextColor.Pickup);
        if (EffectMarks.AtEnd(_font, toast, textX, textTop, effect) is { } mark)
        {
            picture.Marks.Add(mark);
        }
    }

    private int StaminaBodyX(HudCanvas canvas) => (canvas.Width - _parts["frame_stamina"].Body.Width) / 2;

    private static int BottomBodyTop(HudCanvas canvas) => canvas.Height - Spacing - BottomBodyHeight;

    // The rectangle a text covers with its shadow.
    private (int Width, int Height) TextSize(string text, int scale) =>
        (_font.Width(text, scale) + 1, (_font.CapHeight * scale) + 1);

    private static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    // Collects the placed parts and texts.
    private sealed class Builder(HudLayout layout)
    {
        public List<HudPlacedPart> Parts { get; } = [];

        public List<HudPlacedText> Texts { get; } = [];

        public List<HudReloadVeil> Veils { get; } = [];

        public List<HudPlacedModel> Models { get; } = [];

        public List<HudPlacedPiece> Pieces { get; } = [];

        public List<HudPlacedEffect> Effects { get; } = [];

        public List<EffectMark> Marks { get; } = [];

        // The display whose parts and texts are placed next.
        public HudGroup Group { get; set; }

        // What each display covers so far: its parts and texts. Weapon pictures lie inside their fields.
        public Dictionary<HudGroup, HudRect> Areas { get; } = [];

        // The part with its top left corner at a place of the canvas.
        public HudPlacedPart Part(string name, int x, int y, int? width = null)
        {
            var placed = new HudPlacedPart(name, x, y, width ?? layout._parts[name].Width);
            Parts.Add(placed);
            Cover(layout.Bounds(placed));
            return placed;
        }

        private void Cover(HudRect rect) =>
            Areas[Group] = Areas.TryGetValue(Group, out var area) ? area.Union(rect) : rect;

        // A frame whose body has its top left corner at a place of the canvas; returns the body.
        public HudRect Frame(string name, int bodyX, int bodyY)
        {
            var body = layout._parts[name].Body;
            Part(name, bodyX - body.X, bodyY - body.Y);
            return body with { X = bodyX, Y = bodyY };
        }

        // A frame whose body has its top left corner at a place of the canvas and is `bodyWidth` wide: the part cut from
        // the right by what the body is shorter than in the table. Returns the placed part and the body.
        public (HudPlacedPart Frame, HudRect Body) CutFrame(string name, int bodyX, int bodyY, int bodyWidth)
        {
            var whole = layout._parts[name];
            var cut = whole.Body.Width - bodyWidth;
            if (cut < 0 || cut >= whole.Width)
            {
                throw new ArgumentOutOfRangeException(nameof(bodyWidth), bodyWidth, $"{name} cannot be cut to this body.");
            }

            var placed = Part(name, bodyX - whole.Body.X, bodyY - whole.Body.Y, whole.Width - cut);
            return (placed, whole.Body with { X = bodyX, Y = bodyY, Width = bodyWidth });
        }

        // A part centred in a rectangle of the canvas.
        public HudPlacedPart CentredPart(string name, HudRect area)
        {
            var part = layout._parts[name];
            return Part(name, Spread(area.X, area.Width, [part.Width])[0], Spread(area.Y, area.Height, [part.Height])[0]);
        }

        public HudPlacedText Text(string text, int x, int top, int scale, HudTextColor color)
        {
            var placed = new HudPlacedText(text, x, top, scale, color);
            Texts.Add(placed);
            Cover(layout.Bounds(placed));
            return placed;
        }

        // A small text whose ink - without the shadow, which is dark on a dark ground - stands exactly in the middle of a
        // rectangle of the canvas, on half pixels where it does not fit whole ones (issue #1662: the level number).
        public void InkCentredText(string text, HudRect area, HudTextColor color)
        {
            var freeX = area.Width - layout._font.Width(text);
            var freeY = area.Height - layout._font.CapHeight;
            var placed = new HudPlacedText(text, area.X + FloorDiv(freeX, 2), area.Y + FloorDiv(freeY, 2), 1, color)
            {
                ShiftX = (freeX & 1) * 0.5f,
                ShiftY = (freeY & 1) * 0.5f,
            };
            Texts.Add(placed);
            Cover(layout.Bounds(placed));
        }

        // A text (with its shadow) centred in a rectangle of the canvas.
        public HudPlacedText CentredText(string text, HudRect area, int scale, HudTextColor color)
        {
            var size = layout.TextSize(text, scale);
            return Text(text, Spread(area.X, area.Width, [size.Width])[0], Spread(area.Y, area.Height, [size.Height])[0], scale, color);
        }
    }
}
