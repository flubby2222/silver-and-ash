using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The effects on the weapon pictures (issue #1580): each effect of the table has one, it stays in its picture's room, it
/// moves, it has its own colours and a shape of its own.
/// </summary>
public class WeaponEffectPictureTests
{
    private static readonly HudLayout Hud = new(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))),
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json"))));

    // The room of the small fields (HUD and inventory) and of the card's window.
    private static readonly HudRect Tile = new(100, 200, WeaponPicture.Width, WeaponPicture.Height);
    private static readonly HudRect Window = new(10, 20, 126, 44);

    public static TheoryData<StatusKind> Effects => [.. WeaponEffects.Choosable];

    [Theory]
    [MemberData(nameof(Effects))]
    public void Every_effect_is_seen_at_every_tick_and_stays_in_its_room(StatusKind kind)
    {
        foreach (var area in new[] { Tile, Window })
        {
            for (var ticks = 0L; ticks < 2 * WeaponEffectPicture.LoopTicks; ticks++)
            {
                var pixels = WeaponEffectPicture.Of(kind, area, ticks);

                Assert.NotEmpty(pixels);
                Assert.All(pixels, pixel => Assert.True(
                    pixel.Width > 0 && pixel.Height > 0 && pixel.X >= area.X && pixel.Y >= area.Y
                        && pixel.X + pixel.Width <= area.X + area.Width && pixel.Y + pixel.Height <= area.Y + area.Height,
                    $"{kind} at tick {ticks}: {pixel} leaves {area}"));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void An_effect_moves_and_comes_round_again(StatusKind kind)
    {
        foreach (var area in new[] { Tile, Window })
        {
            var pictures = Enumerable.Range(0, WeaponEffectPicture.LoopTicks / 6)
                .Select(step => Shown(kind, area, step * 6))
                .Distinct(StringComparer.Ordinal)
                .Count();

            Assert.True(pictures >= 4, $"{kind} shows only {pictures} pictures in two seconds.");
            Assert.Equal(Shown(kind, area, 31), Shown(kind, area, 31 + WeaponEffectPicture.LoopTicks));
        }
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void An_effect_is_painted_in_the_colours_of_its_name_only(StatusKind kind)
    {
        var look = WeaponEffectLooks.Of(kind);
        var steps = new[] { look.Light, look.Colour, look.Shade, look.Deep };
        foreach (var area in new[] { Tile, Window })
        {
            var used = Enumerable.Range(0, WeaponEffectPicture.LoopTicks)
                .SelectMany(ticks => WeaponEffectPicture.Of(kind, area, ticks))
                .Select(pixel => pixel.Colour)
                .ToHashSet();

            Assert.Contains(look.Colour, used);
            Assert.All(used, colour => Assert.Contains(colour, steps));
        }
    }

    [Fact]
    public void Pixels_are_two_canvas_pixels_in_the_card_window_and_one_in_the_small_fields()
    {
        Assert.Equal(1, WeaponEffectPicture.UnitFor(Tile));
        Assert.Equal(2, WeaponEffectPicture.UnitFor(Window));
        Assert.All(WeaponEffects.Choosable.SelectMany(kind => WeaponEffectPicture.Of(kind, Window, 0)), pixel =>
        {
            Assert.Equal(0, (pixel.X - Window.X) % 2);
            Assert.Equal(0, pixel.Width % 2);
            Assert.Equal(0, pixel.Height % 2);
        });
    }

    [Fact]
    public void The_shapes_tell_the_effects_apart()
    {
        // The middle of the small field, where the weapon is: how much of the picture lies where, over one loop.
        var shares = WeaponEffects.Choosable.ToDictionary(kind => kind, kind => Shares(kind, Tile));

        // Flame stands on the lower edge, Leech hangs from the upper one.
        Assert.True(shares[StatusKind.CleansingFlame].Bottom > 0.75, "The fire belongs at the bottom.");
        Assert.True(shares[StatusKind.Leech].Top > shares[StatusKind.CleansingFlame].Top + 0.3, "The drops hang from above.");

        // Chill sits in the corners, Marked round the whole frame, Stun goes round.
        Assert.True(shares[StatusKind.GraveChill].Corners > 0.6, "The frost grows out of the corners.");
        var corner = new HudRect(Tile.X, Tile.Y, 6, 6);
        var upperEdge = new HudRect(Tile.X + 13, Tile.Y, 6, 8);
        var loop = Enumerable.Range(0, WeaponEffectPicture.LoopTicks).ToList();
        Assert.All(loop, ticks => Assert.True(Paints(StatusKind.GraveChill, corner, ticks), $"The frost left its corner at tick {ticks}."));
        Assert.Contains(loop, ticks => !Paints(StatusKind.Stun, corner, ticks));
        Assert.Contains(loop, ticks => Paints(StatusKind.Stun, upperEdge, ticks));
        Assert.Contains(loop, ticks => !Paints(StatusKind.Stun, upperEdge, ticks));
        Assert.True(shares[StatusKind.Marked].Middle < 0.05, "The sight leaves the weapon free.");
        Assert.True(shares[StatusKind.Stun].Middle < 0.1, "The sparks run round the weapon, not across it.");
    }

    [Fact]
    public void The_sight_closes_in_and_opens_again()
    {
        var left = Enumerable.Range(0, 60).Select(ticks => WeaponEffectPicture.Of(StatusKind.Marked, Tile, ticks).Min(pixel => pixel.X) - Tile.X).ToList();

        Assert.Equal(0, left.Min());
        Assert.Equal(3, left.Max());
    }

    [Fact]
    public void An_effect_without_a_picture_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WeaponEffectPicture.Of((StatusKind)99, Tile, 0));
    }

    [Fact]
    public void The_hud_reads_the_effect_of_every_weapon_it_shows()
    {
        var world = new GameWorld(LevelParser.Parse("P"), 1, Balance.Default);
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.GraveChill);
        world.WeaponEffects.Give(WeaponKind.Rifle, StatusKind.Stun);
        world.Player.EquipMelee(WeaponKind.Club);
        world.Player.Equip(1, WeaponKind.Rifle);

        var weapons = HudReadout.Of(world, world.Player).Weapons;

        Assert.Equal(StatusKind.GraveChill, weapons.Single(weapon => weapon.Kind == WeaponKind.Club).Effect);
        Assert.Equal(StatusKind.Stun, weapons.Single(weapon => weapon.Kind == WeaponKind.Rifle).Effect);
        Assert.Null(weapons.Single(weapon => weapon.Kind == WeaponKind.Pistol).Effect);
    }

    [Fact]
    public void A_field_of_the_hud_gets_the_effect_of_its_weapon_and_none_without()
    {
        var turning = new HashSet<WeaponKind> { WeaponKind.Club, WeaponKind.Pistol, WeaponKind.Rifle };
        var picture = Hud.Arrange(
            Readout(
                new HudWeapon(WeaponKind.Club, null, false, true) { Effect = StatusKind.Marked },
                new HudWeapon(WeaponKind.Pistol, 7, false, false),
                new HudWeapon(WeaponKind.Rifle, 4, false, false) { Effect = StatusKind.Stun },
                new HudWeapon(null, null, false, false)),
            null, HudCanvas.For(854), turning);

        Assert.Equal([StatusKind.Marked, StatusKind.Stun], picture.Effects.Select(effect => effect.Kind));
        Assert.All(picture.Effects, effect =>
        {
            Assert.Single(picture.Models, model => Within(model.Area, effect.Area));
            Assert.Null(effect.Sign);
        });
    }

    [Fact]
    public void A_flat_sign_is_drawn_again_over_its_effect()
    {
        var picture = Hud.Arrange(
            Readout(new HudWeapon(WeaponKind.Club, null, false, true) { Effect = StatusKind.Marked }), null, HudCanvas.For(854));

        var effect = Assert.Single(picture.Effects);
        Assert.NotNull(effect.Sign);
        Assert.Contains(effect.Sign.Value, picture.Parts);
    }

    private static bool Within(HudRect inner, HudRect outer) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.X + inner.Width <= outer.X + outer.Width && inner.Y + inner.Height <= outer.Y + outer.Height;

    // Whether the effect paints inside the part of the small field at that tick.
    private static bool Paints(StatusKind kind, HudRect part, long ticks) => WeaponEffectPicture.Of(kind, Tile, ticks).Any(pixel =>
        pixel.X < part.X + part.Width && pixel.X + pixel.Width > part.X && pixel.Y < part.Y + part.Height && pixel.Y + pixel.Height > part.Y);

    private static string Shown(StatusKind kind, HudRect area, long ticks) => string.Join(";", WeaponEffectPicture.Of(kind, area, ticks));

    // The share of the painted canvas pixels in the upper third, the lower third, the corner squares and the middle.
    private static (double Top, double Bottom, double Corners, double Middle) Shares(StatusKind kind, HudRect area)
    {
        int all = 0, top = 0, bottom = 0, corners = 0, middle = 0;
        for (var ticks = 0; ticks < WeaponEffectPicture.LoopTicks; ticks++)
        {
            foreach (var pixel in WeaponEffectPicture.Of(kind, area, ticks))
            {
                for (var y = pixel.Y - area.Y; y < pixel.Y - area.Y + pixel.Height; y++)
                {
                    for (var x = pixel.X - area.X; x < pixel.X - area.X + pixel.Width; x++)
                    {
                        all++;
                        top += y < area.Height / 3 ? 1 : 0;
                        bottom += y >= area.Height * 2 / 3 ? 1 : 0;
                        corners += (x < 9 || x >= area.Width - 9) && (y < 9 || y >= area.Height - 9) ? 1 : 0;
                        middle += x >= 8 && x < area.Width - 8 && y >= 7 && y < area.Height - 7 ? 1 : 0;
                    }
                }
            }
        }

        return ((double)top / all, (double)bottom / all, (double)corners / all, (double)middle / all);
    }

    private static HudReadout Readout(params HudWeapon[] weapons) => new(
        IsDead: false, Life: 1f, Stamina: 1f, Level: 3, Experience: 0.4f, PendingBoons: 0, Silver: 120, Keys: 1,
        Weapons: weapons, Items: [], Boss: null, ConsecratedSecondsLeft: 0f);
}
