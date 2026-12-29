using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Where Gorm's lance stands (issue #1711): in the middle of the picture, as wide as the room between the player's life bar and
/// the display on the right allows, and clear of both - with the longest life bar and the widest numbers a run can reach.
/// </summary>
public class BossBarTests
{
    private static readonly HudParts Parts =
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout Layout = new(Parts, Font);

    /// <summary>16:9 at three sizes, 16:10, 4:3, 5:4 and 21:9 twice.</summary>
    public static TheoryData<int, int> Windows => new()
    {
        { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 1280, 800 }, { 640, 480 }, { 1280, 1024 }, { 2560, 1080 }, { 3440, 1440 },
    };

    private static HudCanvas CanvasOf(int width, int height) =>
        HudCanvas.For(PictureWidth.For(width, height, CameraFrame.PictureHeight));

    // Everything left and right of the boss at its widest.
    private static HudReadout Crowded(float life = 1f, float boss = 0.5f) => new(
        IsDead: false,
        Life: life,
        Stamina: 1f,
        Level: 99,
        Experience: 1f,
        PendingBoons: 2,
        Silver: 99999,
        Keys: 99,
        Weapons:
        [
            new(WeaponKind.Club, null, false, false),
            new(WeaponKind.Rifle, 99, false, true, 0f, 99),
            new(null, null, false, false),
            new(null, null, false, false),
        ],
        Items: Enum.GetValues<ItemKind>(),
        Boss: new HudBoss(Gorm.Name, boss),
        ConsecratedSecondsLeft: 12.5f,
        MaxLife: Balance.Default.Boons.HealthCap,
        SkillPoints: 99);

    private static bool IsBoss(string part) => part == "frame_boss" || part.StartsWith("boss", StringComparison.Ordinal);

    // The columns the lance covers: from the tip of its frame to the tip of its pointed end.
    private static (int Left, int Right) Lance(HudPicture picture) =>
        (Layout.BodyOf(Assert.Single(picture.Parts, part => part.Name == "frame_boss")).X,
            Layout.Bounds(Assert.Single(picture.Parts, part => part.Name == "boss_end")).Right);

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_lance_and_the_name_stand_in_the_middle_of_the_picture(int width, int height)
    {
        var canvas = CanvasOf(width, height);
        var picture = Layout.Arrange(Crowded(), null, canvas);

        var (left, right) = Lance(picture);
        Assert.InRange(left + right - canvas.Width, -1, 1);
        var name = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == Gorm.Name));
        Assert.InRange(name.X + name.Right - canvas.Width, -1, 1);
    }

    [Theory]
    [InlineData(768, 252)]
    [InlineData(792, 276)]
    [InlineData(854, 338)]
    [InlineData(876, 360)]
    [InlineData(1120, 360)]
    [InlineData(1706, 360)]
    public void The_width_of_the_lance_follows_the_room_of_the_canvas(int canvasWidth, int lanceWidth)
    {
        var (left, right) = Lance(Layout.Arrange(Crowded(), null, new HudCanvas(canvasWidth, 480)));

        Assert.Equal(lanceWidth, right - left);
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_boss_keeps_the_spacing_to_everything_else_with_the_longest_life_bar(int width, int height)
    {
        var canvas = CanvasOf(width, height);
        foreach (var life in new[] { 1f, 0.1f })   // the low shield too
        {
            var picture = Layout.Arrange(Crowded(life), "Picked up Hunter's Eye", canvas);
            var name = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == Gorm.Name));
            var boss = picture.Parts.Where(part => IsBoss(part.Name))
                .Select(part => (Whole: Layout.Bounds(part), Solid: Layout.BodyOf(part)))
                .Append((Whole: name, Solid: name))
                .ToList();
            var others = picture.Parts.Where(part => !IsBoss(part.Name))
                .Select(part => (Name: part.Name, Whole: Layout.Bounds(part), Solid: Layout.BodyOf(part)))
                .Concat(picture.Texts.Where(text => text.Text != Gorm.Name)
                    .Select(text => (Name: text.Text, Whole: Layout.Bounds(text), Solid: Layout.Bounds(text))))
                .ToList();

            // The neighbours the issue names are there.
            Assert.Contains(others, other => other.Name == "frame_life");
            Assert.Contains(others, other => other.Name == "life_frame_end");
            Assert.Contains(others, other => other.Name == "frame_currency");

            // Nothing is drawn over the boss; body to body - a frame without its ornament, as the HUD measures - the spacing.
            Assert.All(others, other => Assert.All(boss, piece =>
            {
                Assert.False(piece.Whole.Overlaps(other.Whole), $"{other.Name} at {other.Whole} runs into the boss at {piece.Whole} on {canvas}");
                Assert.True(
                    piece.Solid.X - other.Solid.Right >= HudLayout.Spacing || other.Solid.X - piece.Solid.Right >= HudLayout.Spacing
                        || piece.Solid.Y - other.Solid.Bottom >= HudLayout.Spacing || other.Solid.Y - piece.Solid.Bottom >= HudLayout.Spacing,
                    $"The boss at {piece.Solid} crowds {other.Name} at {other.Solid} on {canvas}");
            }));
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.6f)]
    [InlineData(0.251f)]
    [InlineData(0f)]
    public void The_glass_is_lit_from_the_left_as_far_as_his_health_and_the_frame_stays_put(float health)
    {
        var canvas = new HudCanvas(854, 480);
        var full = Layout.Arrange(Crowded(boss: 1f), null, canvas);
        var picture = Layout.Arrange(Crowded(boss: health), null, canvas);
        var (left, right) = Lance(picture);

        var lit = picture.Parts.Where(part => part.Name is "boss_bar_full" or "boss_cap_full").ToList();
        Assert.Equal((int)MathF.Round((right - left) * health), lit.Sum(part => part.Width));
        Assert.All(lit.Take(1), part => Assert.Equal(left, part.X));
        Assert.Equal(Lance(full), (left, right));
        Assert.DoesNotContain(picture.Parts, part => part.Name.EndsWith("_flash", StringComparison.Ordinal));
    }

    // The columns of the canvas in which red glass shows: pixels of the lit parts that the frame, drawn over them, leaves open.
    private static int ColumnsOfRedShowing(HudPicture picture)
    {
        var (width, _, rgba) = TestPng.Read(RepositoryFiles.Find("assets/hud/" + Parts.Image));
        int Pixel(HudPart part, int x, int y) => 4 * (((part.Y + y) * width) + part.X + x);

        var frame = Assert.Single(picture.Parts, part => part.Name == "frame_boss");
        bool Covered(int x, int y) =>
            x >= frame.X && x < frame.X + frame.Width && y >= frame.Y && y < frame.Y + Parts[frame.Name].Height
                && rgba[Pixel(Parts[frame.Name], x - frame.X, y - frame.Y) + 3] >= 200;

        return picture.Parts.Where(part => part.Name is "boss_bar_full" or "boss_cap_full")
            .SelectMany(part =>
                from x in Enumerable.Range(0, part.Width)
                from y in Enumerable.Range(0, Parts[part.Name].Height)
                let at = Pixel(Parts[part.Name], x, y)
                where rgba[at + 3] >= 200 && rgba[at] > 90 && rgba[at] > 2 * rgba[at + 1] && !Covered(part.X + x, part.Y + y)
                select part.X + x)
            .Distinct()
            .Count();
    }

    [Theory]
    [InlineData(768)]
    [InlineData(854)]
    [InlineData(1120)]
    public void While_he_lives_red_shows_right_of_the_left_tip_and_dead_the_glass_is_empty(int canvasWidth)
    {
        var canvas = new HudCanvas(canvasWidth, 480);
        HudPicture At(float health) => Layout.Arrange(Crowded(boss: health), null, canvas);

        // One point of his health, 1, 2 and 3 %: at least three columns of red past the frame's tip.
        foreach (var health in new[] { 1f / Balance.Default.Gorm.MaxHealth, 0.01f, 0.02f, 0.03f })
        {
            var showing = ColumnsOfRedShowing(At(health));
            Assert.True(showing >= 3, $"{health:0.####} of his health on {canvasWidth}: {showing} columns of red show");
        }

        Assert.Equal(0, ColumnsOfRedShowing(At(0f)));
        Assert.DoesNotContain(At(0f).Parts, part => part.Name is "boss_bar_full" or "boss_cap_full");
    }

    [Fact]
    public void Sinking_to_nothing_the_lit_glass_never_grows_and_above_the_least_it_shows_the_health_as_it_is()
    {
        var canvas = new HudCanvas(854, 480);
        var before = int.MaxValue;
        for (var thousandth = 100; thousandth >= 0; thousandth--)
        {
            var health = thousandth / 1000f;
            var picture = Layout.Arrange(Crowded(boss: health), null, canvas);
            var (left, right) = Lance(picture);
            var lit = picture.Parts.Where(part => part.Name is "boss_bar_full" or "boss_cap_full").Sum(part => part.Width);

            Assert.True(lit <= before, $"at {health} the lit glass grew from {before} to {lit}");
            var plain = (int)MathF.Round((right - left) * health);
            Assert.Equal(health > 0f ? Math.Max(plain, HudLayout.BossLeastLit) : 0, lit);
            before = lit;
        }
    }

    [Fact]
    public void The_freshly_lost_glass_lies_between_the_health_and_the_end_of_the_trail()
    {
        var readout = Crowded(boss: 0.5f);
        var picture = Layout.Arrange(
            readout with { Boss = new HudBoss(Gorm.Name, 0.5f) { Trail = 0.99f } }, null, new HudCanvas(854, 480));
        var (left, right) = Lance(picture);

        var flash = picture.Parts.Where(part => part.Name is "boss_bar_flash" or "boss_cap_flash").ToList();
        Assert.Equal((int)MathF.Round((right - left) * 0.99f), flash.Sum(part => part.Width));

        // Drawn under the lit glass, so it shows only right of the health.
        var names = picture.Parts.Select(part => part.Name).ToList();
        Assert.True(names.LastIndexOf("boss_cap_flash") < names.IndexOf("boss_bar_full"));
        Assert.True(names.IndexOf("boss_bar_empty") < names.IndexOf("boss_bar_flash"));
    }

    [Fact]
    public void Every_piece_of_the_glass_is_cut_within_its_part()
    {
        foreach (var canvas in new[] { 768, 854, 1706 })
        {
            var picture = Layout.Arrange(Crowded(boss: 0.999f), null, new HudCanvas(canvas, 480));

            Assert.All(picture.Parts.Where(part => IsBoss(part.Name)), part => Assert.InRange(part.Width, 1, Parts[part.Name].Width));
        }
    }
}
