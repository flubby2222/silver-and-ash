using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One hard square of an effect's picture, in pixels of the HUD's canvas, one of the four steps of its colour.</summary>
public readonly record struct EffectPixel(int X, int Y, int Width, int Height, HudColor Colour);

/// <summary>
/// The effect a weapon carries, as it moves round its weapon picture (issue #1580): on the card, in the inventory's box and
/// in the HUD's weapon field. The game draws it <b>behind</b> the weapon, so it covers neither the weapon nor a text; all it
/// says stays inside <paramref name="area"/> (the picture's own room).
/// <para>
/// Each effect has a shape and a movement of its own, not only a colour: Flame licks up from the bottom (the sprites of the
/// flames on an enemy), Chill grows crystals out of the corners and lets flakes drift down, Stun sends plus-shaped sparks
/// round the edges, Marked closes a sight in on the weapon (four corners and four ticks), Leech runs down from the upper
/// edge in drops that splash at the bottom. Pure arithmetic of the ticks of the game - a paused game holds still, a photo is always the
/// same - and only the four colours of <see cref="WeaponEffectLooks"/>.
/// </para>
/// <para>
/// The picture is drawn in logical pixels: one canvas pixel each in the small fields (32 x 24), two in the window of the
/// card (126 x 44), so it reads the same size of pixel as the card's own pictures.
/// </para>
/// </summary>
public static class WeaponEffectPicture
{
    /// <summary>The lowest area that is drawn in logical pixels of two canvas pixels (the window of the card).</summary>
    public const int CoarseFrom = 40;

    /// <summary>Every movement repeats after this many ticks (two seconds).</summary>
    public const int LoopTicks = 120;

    // One picture of an effect: the grid it draws on and what stands on it at a tick.
    private delegate void Paint(Grid grid, long ticks);

    // One entry per effect; a new effect is one more entry and its method (and its colours in WeaponEffectLooks).
    private static readonly FrozenDictionary<StatusKind, Paint> Pictures = new Dictionary<StatusKind, Paint>
    {
        [StatusKind.Marked] = Sight,
        [StatusKind.CleansingFlame] = Flames,
        [StatusKind.GraveChill] = Frost,
        [StatusKind.Stun] = Sparks,
        [StatusKind.Leech] = Drops,
    }.ToFrozenDictionary();

    // Frost in the upper left corner, rows from the top: '.' empty, '0' light, '1' colour, '2' shade.
    private static readonly string[] Crystal =
    [
        "01111.1.2",
        "10.1..2..",
        "1.01.2...",
        "11.0.....",
        "1..1011..",
        "..2..1...",
        "1.2..1...",
        ".2....2..",
        "2........",
    ];

    /// <summary>The canvas pixels of one logical pixel in <paramref name="area"/>.</summary>
    public static int UnitFor(HudRect area) => area.Height >= CoarseFrom ? 2 : 1;

    /// <summary>
    /// The picture of <paramref name="kind"/> in <paramref name="area"/> at the tick <paramref name="ticks"/> of the game,
    /// from the back to the front.
    /// </summary>
    public static IReadOnlyList<EffectPixel> Of(StatusKind kind, HudRect area, long ticks)
    {
        if (!Pictures.TryGetValue(kind, out var paint))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "This effect has no picture.");
        }

        var grid = new Grid(area, UnitFor(area), WeaponEffectLooks.Of(kind));
        paint(grid, ticks);
        return grid.Pixels;
    }

    // Fire along the bottom: a ragged bed of embers right across, out of it the flame sprites of an enemy (FlameLook),
    // large ones at the sides where the weapon leaves room, each with its own frame; embers rise past them.
    private static void Flames(Grid grid, long ticks)
    {
        var beat = (int)(ticks % LoopTicks) / 6;
        for (var x = 0; x < grid.Width; x++)
        {
            var height = 2 + (((x * 7) + (beat * 3) + (x / 3 * beat)) % 4);
            grid.Put(x, grid.Height - height, 1, 1, 3);
            grid.Put(x, grid.Height - height + 1, 1, height - 1, 2);
            grid.Put(x, grid.Height - (height / 2), 1, height / 2, 1);
        }

        var count = Math.Max(4, grid.Width / 7);
        var slot = grid.Width / (float)count;
        for (var i = 0; i < count; i++)
        {
            var size = i == 0 || i == count - 1 ? FlameSize.Large : i % 2 == 0 ? FlameSize.Medium : FlameSize.Small;
            var sprite = FlameLook.SpriteOf(size, i * 2, ticks);
            var (width, height) = FlameLook.TexelsOf(size);
            var left = (int)((i + 0.5f) * slot) - (width / 2);
            grid.Sprite(sprite, left, grid.Height - height - 1, i % 2 == 1, false);
        }

        var embers = grid.Width >= 40 ? 7 : 3;
        const int Life = 40;
        for (var k = 0; k < embers; k++)
        {
            var age = (int)((ticks + (k * Life / embers)) % Life);
            var x = (int)((k + 0.7f) * grid.Width / (embers + 0.4f)) + ((age / 10) % 2 == 0 ? 0 : 1);
            var y = grid.Height - 7 - (age * (grid.Height - 7) / Life);
            grid.Put(x, y, age < Life * 3 / 5 ? 1 : 2, 1, age < Life / 2 ? 2 : 1);
        }
    }

    // Crystals out of the four corners, growing and settling over two seconds with a glint running along them, and flakes
    // drifting down in a zigzag, turning between a plus and a cross.
    private static void Frost(Grid grid, long ticks)
    {
        var round = (int)(ticks % LoopTicks);
        var grown = 8 + Math.Min(6, (round < LoopTicks / 2 ? round : LoopTicks - round) / 6);
        var glint = round / 4;
        foreach (var (right, bottom) in new[] { (false, false), (true, true), (true, false), (false, true) })
        {
            var reach = right != bottom ? grown - 3 : grown;
            grid.Sprite(Crystal, right ? grid.Width - Crystal[0].Length : 0, bottom ? grid.Height - Crystal.Length : 0, right, bottom, reach, glint);
        }

        var flakes = grid.Width >= 40 ? 9 : 3;
        for (var k = 0; k < flakes; k++)
        {
            var age = (int)((ticks + (k * LoopTicks / flakes) + (k * 13)) % LoopTicks) / 4 * 4;
            var x = (int)((k + 0.5f) * grid.Width / flakes) + (((age / 16) + k) % 2 == 0 ? -1 : 1);
            var y = -2 + (age * (grid.Height + 3) / LoopTicks);
            var turned = ((ticks / 12) + k) % 2 == 0;
            grid.Put(x, y, 1, 1, 0);
            foreach (var (dx, dy) in turned ? new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) } : new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                grid.Put(x + dx, y + dy, 1, 1, 1);
            }
        }
    }

    // Plus-shaped sparks running round a ring just inside the edges, once a second like the ones over an enemy's head -
    // three in a small field, five round the card; the near (lower) ones are large and bright, the far ones small and dark,
    // each with a trail. The ring goes round the weapon, so a long rifle does not hide it.
    private static void Sparks(Grid grid, long ticks)
    {
        var centreX = (grid.Width - 1) / 2f;
        var centreY = (grid.Height - 1) / 2f;
        var radiusX = centreX - 3;
        var radiusY = centreY - 3;
        var turn = (ticks % StunLook.TicksPerTurn) / (float)StunLook.TicksPerTurn;
        var count = grid.Width >= 40 ? StunLook.SparkCount + 2 : StunLook.SparkCount;

        // A squared-off ring: it keeps to the edges instead of cutting across the corners of the picture.
        (int X, int Y) At(float angle)
        {
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            return (
                (int)MathF.Round(centreX + (MathF.CopySign(MathF.Sqrt(MathF.Abs(cos)), cos) * radiusX)),
                (int)MathF.Round(centreY + (MathF.CopySign(MathF.Sqrt(MathF.Abs(sin)), sin) * radiusY)));
        }

        for (var k = 0; k < count; k++)
        {
            var angle = MathF.Tau * (turn + (k / (float)count));
            var near = MathF.Sin(angle) > -0.2f;
            foreach (var (lag, tone) in new[] { (0.60f, 3), (0.42f, 2), (0.24f, 1) })
            {
                var trail = At(angle - lag);
                grid.Put(trail.X, trail.Y, 1, 1, tone);
            }

            var (x, y) = At(angle);
            var arm = near ? 3 : 2;
            var tone1 = near ? 1 : 2;
            grid.Put(x - arm, y, (2 * arm) + 1, 1, tone1);
            grid.Put(x, y - arm, 1, (2 * arm) + 1, tone1);
            grid.Put(x - (near ? 1 : 0), y - (near ? 1 : 0), near ? 3 : 1, near ? 3 : 1, near ? 0 : 1);
        }
    }

    // A sight closing in on the weapon: four corners and four ticks of a crosshair, snapping inwards once a second and
    // flashing light as they lock.
    private static void Sight(Grid grid, long ticks)
    {
        ReadOnlySpan<int> insets = [0, 0, 0, 0, 1, 2, 3, 3, 2, 1];
        var step = (int)(ticks / 6 % insets.Length);
        var inset = insets[step];
        var tone = inset == 3 ? 0 : 1;
        var arm = Math.Max(6, grid.Height / 4);
        var right = grid.Width - 1 - inset;
        var bottom = grid.Height - 1 - inset;

        foreach (var (x, y, dx, dy) in new[] { (inset, inset, 1, 1), (right, inset, -1, 1), (inset, bottom, 1, -1), (right, bottom, -1, -1) })
        {
            // Two pixels thick: the second line inwards is the shade.
            grid.Line(x, y, dx * arm, 0, tone);
            grid.Line(x, y, 0, dy * arm, tone);
            grid.Line(x + dx, y + dy, dx * (arm - 2), 0, 2);
            grid.Line(x + dx, y + dy, 0, dy * (arm - 2), 2);
        }

        var middleX = grid.Width / 2;
        var middleY = grid.Height / 2;
        var tick = Math.Max(3, grid.Height / 7);
        grid.Put(middleX - 1, inset, 2, tick, tone);
        grid.Put(middleX - 1, grid.Height - tick - inset, 2, tick, tone);
        grid.Put(inset, middleY - 1, tick, 2, tone);
        grid.Put(grid.Width - tick - inset, middleY - 1, tick, 2, tone);
    }

    // Something thick running down from the upper edge: a wet rim right across, tongues that swell out of it, and drops
    // that tear off, fall ever faster past the weapon and splash on the bottom edge, one after the other.
    private static void Drops(Grid grid, long ticks)
    {
        for (var x = 0; x < grid.Width; x++)
        {
            var depth = (x * 5 % 7) switch { 0 => 3, 2 or 5 => 2, _ => 1 };
            grid.Put(x, 0, 1, depth, 2);
            grid.Put(x, depth, 1, 1, 3);
        }

        const int Life = 60;
        ReadOnlySpan<float> small = [0.12f, 0.80f, 0.93f, 0.32f];
        ReadOnlySpan<float> large = [0.06f, 0.20f, 0.36f, 0.64f, 0.80f, 0.94f];
        var places = grid.Width >= 40 ? large : small;
        var floor = grid.Height - 1;
        for (var k = 0; k < places.Length; k++)
        {
            var age = (int)((ticks + (k * 23)) % Life);
            var x = (int)(places[k] * (grid.Width - 1));

            // The tongue it hangs from swells and draws back.
            var tongue = age < 20 ? 3 + (age / 5) : 3;
            grid.Put(x - 1, 0, 3, tongue, 2);
            grid.Put(x, 0, 1, tongue + 1, 1);

            if (age < 20)
            {
                if (age >= 8)
                {
                    Drop(grid, x, tongue + 2);
                }
            }
            else if (age < 46)
            {
                var fallen = (age - 20) / 26f;
                var from = 8;
                Drop(grid, x, from + (int)(fallen * fallen * (floor - 2 - from)));
            }
            else
            {
                // The splash: two drops thrown to the sides over a puddle that dries.
                var spread = 2 + ((age - 46) / 5);
                var height = Math.Max(1, 4 - ((age - 46) / 4));
                grid.Put(x - spread, floor - height, 1, 2, 1);
                grid.Put(x + spread, floor - height, 1, 2, 1);
                grid.Put(x - spread + 1, floor, (2 * spread) - 1, 1, age < 52 ? 1 : 2);
                grid.Put(x - 1, floor - 1, 3, 1, age < 50 ? 0 : 1);
            }
        }
    }

    // A falling drop with its lowest pixel at (x, bottom): a point on top, a round belly with a glint.
    private static void Drop(Grid grid, int x, int bottom)
    {
        grid.Put(x, bottom - 4, 1, 2, 1);
        grid.Put(x - 1, bottom - 2, 3, 2, 1);
        grid.Put(x, bottom, 1, 1, 2);
        grid.Put(x - 1, bottom - 2, 1, 1, 0);
    }

    // The logical grid of one picture: what is put on it becomes squares of the canvas, cut at the edges of the area.
    private sealed class Grid
    {
        private readonly HudRect _area;
        private readonly int _unit;
        private readonly WeaponEffectLook _look;

        public Grid(HudRect area, int unit, WeaponEffectLook look)
        {
            _area = area;
            _unit = unit;
            _look = look;
            Width = area.Width / unit;
            Height = area.Height / unit;
        }

        public int Width { get; }

        public int Height { get; }

        public List<EffectPixel> Pixels { get; } = [];

        public void Put(int x, int y, int width, int height, int step)
        {
            var left = Math.Max(x, 0);
            var top = Math.Max(y, 0);
            var right = Math.Min(x + width, Width);
            var bottom = Math.Min(y + height, Height);
            if (right <= left || bottom <= top)
            {
                return;
            }

            Pixels.Add(new EffectPixel(
                _area.X + (left * _unit), _area.Y + (top * _unit), (right - left) * _unit, (bottom - top) * _unit, _look.Step(step)));
        }

        // A line of pixels from (x, y): dx to the side or dy down (negative: the other way), one of the two 0.
        public void Line(int x, int y, int dx, int dy, int step) =>
            Put(dx < 0 ? x + dx + 1 : x, dy < 0 ? y + dy + 1 : y, Math.Max(1, Math.Abs(dx)), Math.Max(1, Math.Abs(dy)), step);

        // A sprite of digits with its upper left at (left, top), mirrored or not. With a reach only the pixels up to that
        // distance from the corner it grows out of stand; a glint lights the ones at its distance.
        public void Sprite(
            IReadOnlyList<string> rows, int left, int top, bool mirrorX, bool mirrorY, int reach = int.MaxValue, int glint = -1)
        {
            for (var row = 0; row < rows.Count; row++)
            {
                var width = rows[row].Length;
                for (var column = 0; column < width; column++)
                {
                    var mark = rows[row][column];
                    if (mark == '.' || row + column > reach)
                    {
                        continue;
                    }

                    Put(
                        left + (mirrorX ? width - 1 - column : column), top + (mirrorY ? rows.Count - 1 - row : row), 1, 1,
                        row + column == glint ? 0 : mark - '0');
                }
            }
        }
    }
}
