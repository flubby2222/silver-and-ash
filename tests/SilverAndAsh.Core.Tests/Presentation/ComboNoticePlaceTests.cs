using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1797: "Combo damage +10%" lies on no enemy's life bar. The bars are projected into the window as the game draws
/// them (<c>EnemyLifeBarView</c>: into the 480 line picture, which then grows with the window) for an enemy in front of a
/// player, every tenth of a metre from 1 to 10 m.
/// </summary>
public class ComboNoticePlaceTests
{
    // The outline of the notice reaches this far beyond its line.
    private const int Outline = 2;

    // The enemy stands this far down a corridor, so there is room for the farthest player.
    private const int EnemyCell = 6;

    private static readonly (int Width, int Height)[] Windows =
        [(640, 480), (854, 480), (1280, 720), (1440, 1080), (1920, 1080), (2560, 1440), (3840, 2160)];

    public static TheoryData<string> Enemies => ["ghoul", "strong ghoul", "crossbow skeleton", "crypt warden"];

    [Theory]
    [MemberData(nameof(Enemies))]
    public void No_life_bar_of_the_enemy_in_front_lies_under_the_combo_damage(string kind)
    {
        var onTheBody = 0;
        var level = 0;
        for (var tenths = 10; tenths <= 100; tenths++)
        {
            var (world, enemy) = Facing(kind, tenths / 10f);
            var middle = enemy.ShownPosition;

            // A level look at the enemy, the crosshair over a crawling ghoul or on a tall one.
            PhotoStudio.Face(world.Player, middle with { Y = world.Player.EyePosition.Y });
            foreach (var bar in Bars(world))
            {
                level++;
                AssertClear(world, bar, $"{kind}, {tenths / 10f} m, level look");
            }

            // The crosshair anywhere on what a shot hits: on each of the bodies from its foot to its top, edge to edge.
            foreach (var shot in enemy.ShotBodies)
            {
                foreach (var height in new[] { 0f, 0.5f, 1f })
                {
                    foreach (var side in new[] { -1f, 0f, 1f })
                    {
                        var aim = shot.Position + new Vector3(side * shot.Radius, height * shot.Height, 0f);
                        PhotoStudio.Face(world.Player, aim);
                        foreach (var bar in Bars(world))
                        {
                            onTheBody++;
                            AssertClear(world, bar, $"{kind}, {tenths / 10f} m, aim at height {height} side {side} of {shot}");
                        }
                    }
                }
            }
        }

        // The loops above prove nothing without bars.
        Assert.True(level > 80, $"{level} bars with a level look");
        Assert.True(onTheBody > 700, $"{onTheBody} bars with the crosshair on the body");
    }

    [Fact]
    public void The_boss_bar_stands_far_above_the_combo_damage()
    {
        // Gorm has no bar over his head: his stands at the top of the HUD.
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var layout = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);

        Assert.True(layout.BossBottom < HudCanvas.DesignHeight / 4);
        Assert.False(EnemyLifeBarLayout.ShowsBar(EnemyClass.Boss, barsOn: true));
    }

    private static void AssertClear(GameWorld world, EnemyLifeBar bar, string where)
    {
        foreach (var (width, height) in Windows)
        {
            var line = HudTextLines.Of(HudText.ComboNotice, height);
            var textLeft = HudTextLines.ComboNoticeLeft(width, height) - Outline;
            var drawn = InWindow(world.Player, bar, width, height);
            var apart = drawn.Right <= textLeft || drawn.Bottom <= line.Top - Outline || drawn.Top >= line.Bottom + Outline;
            Assert.True(apart, $"{where}: bar up to column {drawn.Right}, rows {drawn.Top}..{drawn.Bottom} in {width}x{height}");
        }
    }

    // The right end, the first row and the row under the last one of a bar, in pixels of the window.
    private static (float Right, float Top, float Bottom) InWindow(Player player, EnemyLifeBar bar, int width, int height)
    {
        var forward = player.View.Forward;
        var right = player.View.FlatRight;
        var up = Vector3.Cross(right, forward);
        var to = bar.Anchor - player.EyePosition;
        var focal = CameraFrame.PictureHeight / 2f / MathF.Tan(CameraFrame.FieldOfViewDegrees * MathF.PI / 360f);

        // In pixels of the picture, measured from its middle.
        var across = focal * Vector3.Dot(to, right) / Vector3.Dot(to, forward);
        var down = (CameraFrame.PictureHeight / 2f) - (focal * Vector3.Dot(to, up) / Vector3.Dot(to, forward));

        // As EnemyLifeBarView places it.
        var bottom = (int)down - bar.BottomLiftPx;
        var firstRow = bottom - bar.HeightPx + 1 - EnemyLifeBarLayout.FinialPx(bar.Class);
        var rowUnder = bottom + 1 + EnemyLifeBarLayout.GemDropPx(bar.GemRadiusPx);
        var rightEnd = (int)MathF.Round(across) - (bar.WidthPx / 2) + bar.WidthPx;

        var scale = height / (float)CameraFrame.PictureHeight;
        return ((width / 2f) + (rightEnd * scale), firstRow * scale, rowUnder * scale);
    }

    private static IReadOnlyList<EnemyLifeBar> Bars(GameWorld world) =>
        EnemyLifeBarLayout.Of(world, world.Player.EyePosition, world.Player.View.Forward, barsOn: true);

    // A corridor with one enemy of `kind` and a player `metres` before it, both on the floor.
    private static (GameWorld World, IEnemy Enemy) Facing(string kind, float metres)
    {
        var map = string.Join('\n', new[] { "P" }.Concat(Enumerable.Repeat(".", EnemyCell)));
        (int X, int Z)[] at = [(0, EnemyCell)];
        var level = LevelParser.Parse(map).WithEnemies(
            kind.EndsWith("ghoul", StringComparison.Ordinal) ? at : [], [], null,
            kind == "crypt warden" ? at : [], kind == "crossbow skeleton" ? at : []);
        var variant = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 1f, ChancePerStep = 0f, MaxChance = 1f };
        var balance = kind == "strong ghoul"
            ? Balance.Default with { Variants = Balance.Default.Variants with { Ghoul = variant } }
            : Balance.Default;
        var world = new GameWorld(level, 0, balance);
        var enemy = Assert.Single(world.Enemies);
        Assert.Equal(kind == "ghoul" ? EnemyClass.Normal : kind == "crypt warden" ? EnemyClass.ElitePlus : EnemyClass.Elite, enemy.Class);
        world.Player.PlaceAt(enemy.Body.Position - new Vector3(0f, 0f, metres));
        return (world, enemy);
    }
}
