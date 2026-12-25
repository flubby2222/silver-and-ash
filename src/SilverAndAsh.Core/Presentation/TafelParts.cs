using System.Numerics;
using System.Text.Json;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The parts of the gothic panel every window is built from (issue #1631, the design "Pause B" of #1577):
/// <c>assets/menu/menu_tafel.json</c>, written by <c>tools/menu/menue_tafel.py</c>. A panel is a head with its arch, a
/// foot and one line between them stretched to the height, so one set serves any height; the widths are those of the
/// table. Sources are pixels of the picture, targets canvas units.
/// </summary>
public sealed class TafelParts
{
    /// <summary>
    /// About how far apart the rivets of a straight side sit: the side is divided into the rounded number of stretches of
    /// this length, so one under 195 units has none (as <c>TEILUNG</c> in <c>tools/design/metall.py</c>).
    /// </summary>
    public const int RivetSpacing = 130;

    private readonly Dictionary<string, (MenuRect Source, Vector2 Offset)> _parts;
    private readonly MenuRect[] _windows;
    private readonly float _rim;
    private readonly int _ruleEnd;

    private TafelParts(JsonElement root)
    {
        Image = root.GetProperty("image").GetString() ?? string.Empty;
        Scale = root.GetProperty("scale").GetInt32();
        _rim = root.GetProperty("rim").GetSingle();
        _ruleEnd = root.GetProperty("ruleEnd").GetInt32();
        _windows = root.GetProperty("windows").EnumerateArray()
            .Select(box => new MenuRect(box[0].GetSingle(), box[1].GetSingle(), box[2].GetSingle(), box[3].GetSingle()))
            .ToArray();
        _parts = root.GetProperty("parts").EnumerateArray().ToDictionary(
            part => part.GetProperty("name").GetString() ?? string.Empty,
            part => (
                new MenuRect(
                    part.GetProperty("x").GetSingle(), part.GetProperty("y").GetSingle(),
                    part.GetProperty("w").GetSingle(), part.GetProperty("h").GetSingle()),
                new Vector2(part.GetProperty("dx").GetSingle(), part.GetProperty("dy").GetSingle())));
    }

    /// <summary>File name of the parts picture, next to the table.</summary>
    public string Image { get; }

    /// <summary>How much finer the picture is than the canvas (1 or 2).</summary>
    public int Scale { get; }

    /// <summary>The number of windows showing a player's life.</summary>
    public int Windows => _windows.Length;

    /// <summary>Reads the table written by the panel script.</summary>
    public static TafelParts Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new TafelParts(document.RootElement);
    }

    /// <summary>
    /// The pieces of a panel whose straight part is <paramref name="body"/>: the arch rises above it. The head, the line
    /// between stretched, the foot, then the rivets of the sides.
    /// </summary>
    /// <exception cref="KeyNotFoundException">If there is no head of this width.</exception>
    /// <exception cref="ArgumentOutOfRangeException">If the body is lower than head and foot need.</exception>
    public IReadOnlyList<MenuPiece> Panel(MenuRect body)
    {
        var width = (int)MathF.Round(body.Width);
        var head = At("crown_" + width, body.X, body.Y);
        var foot = At("foot_" + width, body.X, body.Bottom);
        var waist = At("waist_" + width, body.X, body.Y);
        var height = foot.Target.Y - head.Target.Bottom;
        if (height < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(body), body, "Too low for the head and the foot of the panel.");
        }

        var pieces = new List<MenuPiece> { head, waist with { Target = waist.Target with { Y = head.Target.Bottom, Height = height } }, foot };
        foreach (var y in RivetPlaces(body.Y, body.Height))
        {
            pieces.Add(At("rivet_left", body.X, y));
            pieces.Add(At("rivet_right", body.Right, y));
        }

        return pieces;
    }

    /// <summary>
    /// The pieces of the wide board (issue #1632) covering <paramref name="body"/>: the middle and the four edges
    /// stretched, the four corners 1:1, then a rivet on every side at most every <see cref="RivetSpacing"/>.
    /// </summary>
    public IReadOnlyList<MenuPiece> Board(MenuRect body)
    {
        var topLeft = At("board_tl", body.X, body.Y);
        var bottomRight = At("board_br", body.Right, body.Bottom);
        var left = topLeft.Target.Right;
        var top = topLeft.Target.Bottom;
        var width = bottomRight.Target.X - left;
        var height = bottomRight.Target.Y - top;
        if (width < 0f || height < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(body), body, "Too small for the corners of the board.");
        }

        static MenuPiece Wide(MenuPiece piece, float x, float width) => piece with { Target = piece.Target with { X = x, Width = width } };
        static MenuPiece Tall(MenuPiece piece, float y, float height) => piece with { Target = piece.Target with { Y = y, Height = height } };

        var pieces = new List<MenuPiece>
        {
            Tall(Wide(At("board_centre", body.X, body.Y), left, width), top, height),
            Wide(At("board_top", body.X, body.Y), left, width),
            Wide(At("board_bottom", body.X, body.Bottom), left, width),
            Tall(At("board_left", body.X, body.Y), top, height),
            Tall(At("board_right", body.Right, body.Y), top, height),
            topLeft,
            At("board_tr", body.Right, body.Y),
            At("board_bl", body.X, body.Bottom),
            bottomRight,
        };
        foreach (var x in RivetPlaces(body.X, body.Width))
        {
            pieces.Add(At("rivet_top", x, body.Y));
            pieces.Add(At("rivet_bottom", x, body.Bottom));
        }

        foreach (var y in RivetPlaces(body.Y, body.Height))
        {
            pieces.Add(At("rivet_left", body.X, y));
            pieces.Add(At("rivet_right", body.Right, y));
        }

        return pieces;
    }

    /// <summary>The part <paramref name="name"/> 1:1 with its anchor at <paramref name="x"/>, <paramref name="y"/>.</summary>
    /// <exception cref="KeyNotFoundException">If there is no such part.</exception>
    public MenuPiece Sprite(string name, float x, float y) => At(name, x, y);

    /// <summary>The silver rule <paramref name="rule"/> (its ends and the middle line): the ends stay 1:1.</summary>
    public IReadOnlyList<MenuPiece> Rule(MenuRect rule)
    {
        var (source, offset) = _parts["rule"];
        var end = (float)_ruleEnd / Scale;
        var left = rule.X + (offset.X / Scale);
        var top = rule.CentreY + (offset.Y / Scale);
        var width = rule.Width - (2f * offset.X / Scale);
        var height = source.Height / Scale;
        return
        [
            new MenuPiece(source with { Width = _ruleEnd }, new MenuRect(left, top, end, height)),
            new MenuPiece(source with { X = source.X + _ruleEnd, Width = source.Width - (2 * _ruleEnd) },
                new MenuRect(left + end, top, width - (2 * end), height)),
            new MenuPiece(source with { X = source.Right - _ruleEnd, Width = _ruleEnd }, new MenuRect(left + width - end, top, end, height)),
        ];
    }

    /// <summary>
    /// The windows showing <paramref name="share"/> (0 to 1) of a player's life in the arch of the panel
    /// <paramref name="body"/>: all of them empty, then each filled from below up to its part of the share - with four
    /// windows each stands for a quarter of the full life.
    /// </summary>
    public IReadOnlyList<MenuPiece> Life(MenuRect body, float share)
    {
        var empty = At("life_empty", body.CentreX, body.Y);
        var full = At("life_full", body.CentreX, body.Y);
        var pieces = new List<MenuPiece> { empty };
        for (var i = 0; i < _windows.Length; i++)
        {
            var fill = Fill(share, i);
            if (fill <= 0f)
            {
                continue;
            }

            // The frames are the same in both pictures: only the glass decides where the cut lies.
            var window = _windows[i];
            var cut = MathF.Round(window.Bottom - _rim - ((window.Height - (2 * _rim)) * fill));
            var source = new MenuRect(full.Source.X + window.X, full.Source.Y + cut, window.Width, window.Bottom - cut);
            var target = new MenuRect(
                full.Target.X + (window.X / Scale), full.Target.Y + (cut / Scale), source.Width / Scale, source.Height / Scale);
            pieces.Add(new MenuPiece(source, target));
        }

        return pieces;
    }

    /// <summary>How full window <paramref name="index"/> is (0 to 1) when a player has <paramref name="share"/> of the life.</summary>
    public float Fill(float share, int index) => Math.Clamp((share * _windows.Length) - index, 0f, 1f);

    // Where the rivets of a straight side from `start`, `length` long, sit between its ends.
    private static IEnumerable<float> RivetPlaces(float start, float length)
    {
        var stretches = Math.Max(1, (int)((length / RivetSpacing) + 0.5f));
        return Enumerable.Range(1, stretches - 1).Select(i => MathF.Round(start + (length * i / stretches)));
    }

    private MenuPiece At(string name, float x, float y)
    {
        if (!_parts.TryGetValue(name, out var part))
        {
            throw new KeyNotFoundException($"The panel has no part '{name}'.");
        }

        return new MenuPiece(part.Source, new MenuRect(
            x + (part.Offset.X / Scale), y + (part.Offset.Y / Scale), part.Source.Width / Scale, part.Source.Height / Scale));
    }
}
