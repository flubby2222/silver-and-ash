using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1580: the name of a weapon's effect is marked in its colour wherever the weapon is named, and the card says the
/// chance the hit really rolls with.
/// </summary>
public class WeaponEffectTextTests
{
    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudParts Parts = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly HudLayout Hud = new(Parts, Font);

    private static readonly MenuLayout Menu = MenuLayout.For(Font, Hud);

    // The ghoul stands 12 m ahead: far enough to stay where it is, near enough that pellets hit.
    private const string Range = "P\n.\n.\nG";

    /// <summary>The weapons a find can give an effect.</summary>
    private static IEnumerable<WeaponKind> Carriers => Enum.GetValues<WeaponKind>().Where(kind => kind is not (WeaponKind.SilverBlade or WeaponKind.Pistol));

    public static TheoryData<int> PictureWidths => new() { 854, 768, 640 };

    private static GameWorld World(Balance? balance = null) => new(LevelParser.Parse("P"), 1, balance ?? Balance.Default);

    // Another chance in every tier, so a card that reads the wrong one is caught.
    private static Balance Chances(float common, float rare, float epic, float vampiric) => Balance.Default with
    {
        StatusEffects = Balance.Default.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Common = common, Rare = rare, Epic = epic, Vampiric = vampiric },
        },
    };

    [Fact]
    public void The_card_shows_the_very_chance_the_hit_rolls_with_in_every_tier()
    {
        var world = World(Chances(0.11f, 0.22f, 0.33f, 0.44f));
        var expected = new Dictionary<ItemTier, string>
        {
            [ItemTier.Common] = "11%",
            [ItemTier.Rare] = "22%",
            [ItemTier.Epic] = "33%",
            [ItemTier.Vampiric] = "44%",
        };

        foreach (var weapon in Carriers)
        {
            world.WeaponEffects.Give(weapon, StatusKind.Stun);
            var card = GearCards.Of(world, world.Player, Equipment.Of(weapon));
            var unit = weapon == WeaponKind.Blunderbuss ? "per pellet" : "per hit";

            Assert.Equal($"{expected[Weapons.Info(weapon).Tier]} {unit}", card.Effect!.Chance);
            Assert.Equal(WeaponEffectLooks.ChanceText(world.WeaponEffects.HitChance(weapon), unit == "per pellet" ? 9 : 1), card.Effect.Chance);
        }
    }

    [Theory]
    [InlineData(WeaponKind.Rifle)]
    [InlineData(WeaponKind.Blunderbuss)]
    public void The_shots_set_the_effect_off_as_often_as_the_chance_on_the_card_says(WeaponKind weapon)
    {
        // Fired tick by tick at a ghoul that stands and survives. Every hit (every pellet) rolls once, and the effect is put
        // on once per shot: a shot with n hits sets it off with 1 - (1 - chance)^n.
        var balance = Chances(0.15f, 0.15f, 0.15f, 0.15f) with { Ghoul = Balance.Default.Ghoul with { Speed = 0f, MaxHealth = 1_000_000 } };
        var world = new GameWorld(LevelParser.Parse(Range), 1, balance);
        world.WeaponEffects.Give(weapon, StatusKind.Stun);
        world.Give(world.Player, Equipment.Of(weapon));
        world.Tick(PlayerInput.None with { SelectSlot = 1 });
        Assert.Equal(weapon, world.Player.Ranged.Kind);
        var card = GearCards.Of(world, world.Player, Equipment.Of(weapon));
        var shown = float.Parse(card.Effect!.Chance.Split('%')[0], CultureInfo.InvariantCulture) / 100f;

        var shots = 0;
        var set = 0;
        var expected = 0f;
        var values = world.Balance.Ranged(weapon);
        var wait = SimulationClock.SecondsToTicks(values.ReloadTime + values.Cooldown) + 1;
        for (var tries = 0; tries < 1_500 && shots < 400; tries++)
        {
            AimAtTheBody(world);
            world.Tick(PlayerInput.None with { Shoot = true });
            var hits = world.Events.OfType<GhoulHit>().Count();
            if (hits > 0)
            {
                shots++;
                expected += 1f - MathF.Pow(1f - shown, hits);
                set += world.Events.OfType<StatusApplied>().Count();
            }

            TestKit.RunTicks(world, PlayerInput.None, wait);
        }

        Assert.True(shots >= 300, $"Only {shots} shots hit - the run proves nothing.");
        Assert.InRange((float)set / shots, (expected / shots) - 0.07f, (expected / shots) + 0.07f);   // about three standard deviations
    }

    [Fact]
    public void The_card_of_a_weapon_on_the_floor_names_its_effect()
    {
        var world = World();
        world.WeaponEffects.Give(WeaponKind.Rifle, StatusKind.GraveChill);

        var card = GearCards.Of(world, world.Player, Equipment.Of(WeaponKind.Rifle));

        Assert.Equal("Rifle - Chill", card.Name);
        Assert.Equal(StatusKind.GraveChill, card.Effect!.Kind);
        Assert.Equal("Chill", card.Effect.Name);
        Assert.Equal(WeaponEffectLooks.Of(StatusKind.GraveChill).Summary(world.Balance.StatusEffects), card.Effect.Summary);
    }

    [Fact]
    public void A_weapon_without_an_effect_and_an_item_have_no_effect_on_their_card()
    {
        var world = World();

        foreach (var piece in Equipment.All)
        {
            var card = GearCards.Of(world, world.Player, piece);
            var place = GearLayout.Card(card, Font, GearLayout.Top(Hud));

            Assert.Null(card.Effect);
            Assert.Equal(piece.Name, card.Name);
            Assert.Empty(place.EffectLines);
        }
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Every_card_with_an_effect_fits_its_frame_and_stays_clear_of_the_hud_the_crosshair_and_the_prompt(int pictureWidth)
    {
        var world = World();
        var player = world.Player;
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Hud.Arrange(HudReadout.Of(world, player), "Picked up Stake Crossbow - Marked", canvas, toastEffect: StatusKind.Marked);
        var taken = picture.Parts.Select(Hud.Bounds).Concat(picture.Texts.Select(Hud.Bounds)).ToList();
        var crosshair = new HudRect((canvas.Width / 2) - 20, (canvas.Height / 2) - 20, 40, 40);

        foreach (var weapon in Carriers)
        {
            foreach (var effect in WeaponEffects.Choosable)
            {
                world.WeaponEffects.Give(weapon, effect);
                var card = GearCards.Of(world, player, Equipment.Of(weapon));
                var place = GearLayout.Card(card, Font, GearLayout.Top(Hud));
                var bounds = place.Bounds;
                var inner = bounds.Width - (2 * GearLayout.Inset);

                Assert.All(place.NameLines, line => Assert.True(Font.Width(line) <= inner, line));
                Assert.All(place.EffectLines, line => Assert.True(Font.Width(line) <= inner, line));
                Assert.True(
                    Font.Width(card.Effect!.Name) + Font.Width(card.Effect.Chance) + (3 * EffectMarks.Padding) <= inner,
                    $"{card.Effect.Name} and {card.Effect.Chance} do not fit side by side.");
                Assert.True(place.EffectTop > place.Rows[^1].Top + Font.CapHeight, "The stripe lies on the last value.");
                Assert.True(place.DescriptionTop > place.EffectLinesTop + (place.EffectLines.Count * GearLayout.TextPitch));
                Assert.False(bounds.Overlaps(crosshair), $"{card.Name}: crosshair");
                Assert.All(taken, other => Assert.False(bounds.Overlaps(other), $"{card.Name} on {other}"));
                Assert.True(bounds.Bottom <= canvas.Height - HudLayout.Spacing, $"{card.Name}: bottom at {bounds.Bottom}");
            }
        }
    }

    [Fact]
    public void Every_line_of_an_effect_is_written_in_the_font()
    {
        var values = Balance.Default.StatusEffects;

        Assert.All(WeaponEffectLooks.All, look => Assert.All(
            look.Summary(values).Where(character => character != ' '), character => Assert.True(Font.Has(character), $"'{character}' of {look.Kind}")));
    }

    [Fact]
    public void A_mark_stands_on_the_name_of_the_effect()
    {
        var mark = EffectMarks.AtEnd(Font, "Club - Marked", 100, 50, StatusKind.Marked, scale: 2)!.Value;

        var left = 100 + ((Font.Width("Club - ") + Font.Gap) * 2);
        Assert.Equal((left, 50, 2, "Marked"), (mark.X, mark.Top, mark.Scale, mark.Word));
        Assert.Equal(100 + Font.Width("Club - Marked", 2), mark.X + Font.Width("Marked", 2));
        Assert.Equal(new HudRect(left - 4, 46, Font.Width("Marked", 2) + 8, (Font.CapHeight + 4) * 2), mark.Stripe);
        Assert.Equal(WeaponEffectLooks.Of(StatusKind.Marked).Colour, mark.Colour);
    }

    [Fact]
    public void A_line_without_the_name_of_the_effect_has_no_mark()
    {
        Assert.Null(EffectMarks.AtEnd(Font, "Club", 0, 0, StatusKind.Marked));
        Assert.Null(EffectMarks.AtEnd(Font, "Club - Marked", 0, 0, null));
        Assert.Equal(0, EffectMarks.AtEnd(Font, "Marked", 0, 0, StatusKind.Marked)!.Value.X);
        Assert.Throws<ArgumentException>(() => EffectMarks.At(Font, "Club - Marked", 2, 0, 0, StatusKind.Marked));
    }

    [Fact]
    public void The_toast_marks_the_effect_inside_its_frame()
    {
        var world = World();
        var taken = new EquipmentTaken(1, world.Player.Id, Equipment.Of(WeaponKind.Rifle), Vector3.Zero) { Effect = StatusKind.Stun };
        var readout = HudReadout.Of(world, world.Player);
        var canvas = HudCanvas.For(854);

        var effect = PickupToast.EffectFor(taken, world.Player.Id);
        var picture = Hud.Arrange(readout, PickupToast.TextFor(taken, world.Player.Id), canvas, toastEffect: effect);

        Assert.Equal(StatusKind.Stun, effect);
        var mark = Assert.Single(picture.Marks);
        var ground = picture.Parts.Select(Hud.Bounds).Single(bounds => Holds(bounds, mark.Stripe));
        Assert.True(ground.Height < 30, "The stripe must lie in the frame of the toast.");
        var text = picture.Texts.Single(line => line.Text == "Picked up Rifle - Stun");
        Assert.Equal((text.X + Font.Width("Picked up Rifle - ") + Font.Gap, text.Top), (mark.X, mark.Top));
        Assert.Null(PickupToast.EffectFor(taken, world.Player.Id + 1));
        Assert.Empty(Hud.Arrange(readout, "Picked up Rifle", canvas).Marks);
    }

    [Fact]
    public void The_stats_name_the_effect_of_a_weapon_in_hand_under_it()
    {
        var world = World();
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.Leech);
        world.Give(world.Player, Equipment.Of(WeaponKind.Club));
        world.Wield(world.Player, WeaponKind.Club);
        Assert.Equal(WeaponKind.Club, world.Player.Melee);

        var stats = CharacterSheet.Stats(world, world.Player);
        var sheet = Menu.Sheet(MenuCanvas.For(1280, 720), stats, []);

        var melee = stats.Select((line, index) => (line, index)).Single(entry => entry.line.Label == "Melee").index;
        Assert.Equal(new SheetLine(string.Empty, "Leech") { Effect = StatusKind.Leech }, stats[melee + 1]);
        Assert.Single(stats, line => line.Effect is not null);
        var marked = Assert.Single(sheet.Texts, text => text.Effect is not null);
        Assert.Equal(("Leech", (StatusKind?)StatusKind.Leech), (marked.Text, marked.Effect));
    }

    [Fact]
    public void The_prompt_over_a_weapon_names_its_effect_and_says_where()
    {
        var world = World();
        world.WeaponEffects.Give(WeaponKind.Rifle, StatusKind.Stun);
        var drop = new WeaponDrop(1, WeaponKind.Rifle, Vector3.Zero);

        var prompt = EffectPrompt.Of(world, world.Player, drop);

        Assert.Equal("Take Rifle - Stun (Rare)", prompt.Offer.Text);
        Assert.Equal((StatusKind.Stun, "Take Rifle - ".Length), Assert.Single(prompt.Effects));
        Assert.Equal(drop.OfferFor(world.Player) with { Text = prompt.Offer.Text }, prompt.Offer);
    }

    [Fact]
    public void A_swap_names_the_effects_of_both_weapons()
    {
        var world = World();
        var player = world.Player;
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.Stun);
        world.WeaponEffects.Give(WeaponKind.HuntersAxe, StatusKind.Marked);
        world.Give(player, Equipment.Of(WeaponKind.Club));
        world.Wield(player, WeaponKind.Club);
        while (player.HasRoomFor(WeaponKind.HuntersAxe))
        {
            world.Give(player, Equipment.Of(WeaponKind.Rifle));
        }

        var prompt = EffectPrompt.Of(world, player, new WeaponDrop(1, WeaponKind.HuntersAxe, Vector3.Zero));

        Assert.Equal("Swap Club - Stun for Hunting Axe - Marked (Epic)", prompt.Offer.Text);
        Assert.Equal(
            [(StatusKind.Stun, "Swap Club - ".Length), (StatusKind.Marked, "Swap Club - Stun for Hunting Axe - ".Length)],
            prompt.Effects);
    }

    [Fact]
    public void The_widest_prompt_with_effects_fits_the_picture()
    {
        var line = HudTextLines.Of(HudText.InteractionPrompt, 480);
        var widest = Carriers.Max(held => Carriers.Max(found =>
            Font.Width($"[F] Swap {Weapons.Info(held).Name} - Marked for {Weapons.Info(found).Name} - Marked (Vampiric)", PixelFont.ScaleFor(line.FontSize))));

        Assert.True(widest <= HudCanvas.For(854).Width - (2 * HudLayout.Spacing), $"{widest}");
    }

    private static bool Holds(HudRect outer, HudRect inner) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    // Aims beside the head at the ghoul's shoulder, as in the effect tests (WeaponEffectTests), through the mouse as in the game.
    private static void AimAtTheBody(GameWorld world)
    {
        var ghoul = world.Ghouls[0];
        var point = ghoul.Position + ghoul.Facing * BodySizes.Ghoul.TorsoForward
            + new Vector3(0f, BodySizes.Ghoul.TorsoHeight - 0.1f, 0f)
            + new Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X) * (BodySizes.Ghoul.TorsoRadius - 0.1f);
        var direction = Vector3.Normalize(point - world.Player.EyePosition);
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }
}
