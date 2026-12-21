using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The card on the left and the stat panel on the right while a player looks at a piece of equipment (issue #1311).</summary>
public class GearFocusTests
{
    // Seven rows so a drop can lie further away than F reaches; the player stands at (1, 1) and looks along +Z.
    private const string Map = "...\n.P.\n...\n...\n...\n...\n...";

    // The same map with the player standing further along - a second player for the same world.
    private const string OtherMap = "...\n...\n...\n...\n.P.\n...\n...";

    // Every level up offers the whole pool, so a test can choose any boon.
    private static readonly Balance OfferAll = Balance.Default with
    {
        Boons = Balance.Default.Boons with { Offered = Enum.GetValues<Boon>().Length },
    };

    private static Vector3 Cell(int column, int row) => LevelParser.Parse(Map).CellCenter(column, row);

    private static GameWorld World(params ExhibitWeapon[] weapons) =>
        new(LevelParser.Parse(Map), 1, OfferAll) { Showroom = new ShowroomExhibits(null, [], [], weapons, []) };

    private static GameWorld WorldWithItem(ItemKind kind, Vector3 at) =>
        new(LevelParser.Parse(Map), 1, OfferAll) { Showroom = new ShowroomExhibits(null, [], [], [], [new ExhibitItem(kind, at)]) };

    /// <summary>Turns <paramref name="player"/> (who looks along +Z) down towards the middle of <paramref name="target"/>.</summary>
    private static void AimAt(Player player, Vector3 target)
    {
        var middle = target + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f);
        var ahead = MathF.Abs(middle.Z - player.EyePosition.Z);
        var down = MathF.Atan2(player.EyePosition.Y - middle.Y, ahead);
        player.Look(PlayerInput.None with { Look = new Vector2(0f, down / ControlSettings.MouseSensitivity) });
    }

    [Fact]
    public void A_player_looking_at_a_weapon_on_the_floor_sees_its_card_and_their_own_stats()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));
        AimAt(world.Player, Cell(1, 2));

        var focus = GearFocus.Of(world, world.Player);

        Assert.NotNull(focus);
        Assert.Equal(Equipment.Of(WeaponKind.Rifle), focus.Card.Piece);
        Assert.Equal("Rifle", focus.Card.Name);
        Assert.Equal("Rare ranged", focus.Card.TierLine);
        Assert.Equal(GearCards.TakeLine, focus.Card.Offer);
    }

    [Fact]
    public void The_panel_shows_exactly_the_lines_of_the_character_sheet()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));
        ChooseBoon(world, Boon.Damage);
        AimAt(world.Player, Cell(1, 2));

        var focus = GearFocus.Of(world, world.Player)!;

        Assert.Equal(CharacterSheet.Stats(world, world.Player), focus.Stats);
        Assert.Equal(CharacterSheet.Boons(world.Player, world.Balance.Boons), focus.Boons);
        Assert.NotEmpty(focus.Boons);
    }

    [Fact]
    public void Nothing_is_shown_while_the_player_looks_at_no_equipment()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));

        // Straight ahead, over the floor: the drop is not in the line of sight.
        Assert.Null(GearFocus.Of(world, world.Player));
    }

    [Fact]
    public void Looking_away_again_takes_both_away()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));
        AimAt(world.Player, Cell(1, 2));
        Assert.NotNull(GearFocus.Of(world, world.Player));

        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, -3f / ControlSettings.MouseSensitivity) });

        Assert.Null(GearFocus.Of(world, world.Player));
    }

    [Fact]
    public void Equipment_out_of_reach_shows_nothing_but_the_same_piece_within_reach_does()
    {
        var farAway = Cell(1, 1) + new Vector3(0f, 0f, ControlSettings.InteractionReach + 1.5f);
        var near = Cell(1, 1) + new Vector3(0f, 0f, ControlSettings.InteractionReach - 0.8f);
        var far = World(new ExhibitWeapon(WeaponKind.Rifle, farAway));
        var close = World(new ExhibitWeapon(WeaponKind.Rifle, near));
        AimAt(far.Player, farAway);
        AimAt(close.Player, near);

        Assert.Null(GearFocus.Of(far, far.Player));
        Assert.NotNull(GearFocus.Of(close, close.Player));
    }

    [Fact]
    public void Something_else_that_can_be_used_shows_no_card()
    {
        // A door is offered with F, but it is no equipment.
        var world = new GameWorld(LevelParser.Parse("#P#\n#.#\n#.#"), 1, Balance.Default, [new LevelDoor(1, 1, 0, 1, RoomSide.South, DoorKind.Normal)]);
        var door = Assert.Single(world.Doors);
        Assert.Same(door, world.InteractionTarget(world.Player));

        Assert.Null(GearFocus.Of(world, world.Player));
    }

    [Fact]
    public void Two_players_each_see_the_card_of_their_own_target()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)), new ExhibitWeapon(WeaponKind.Club, Cell(1, 5)));
        var second = new Player(LevelParser.Parse(OtherMap), new Random(0));
        AimAt(world.Player, Cell(1, 2));
        AimAt(second, Cell(1, 5));

        var first = GearFocus.Of(world, world.Player)!;
        var other = GearFocus.Of(world, second)!;

        Assert.Equal(Equipment.Of(WeaponKind.Rifle), first.Card.Piece);
        Assert.Equal(Equipment.Of(WeaponKind.Club), other.Card.Piece);
        Assert.Equal(CharacterSheet.Stats(world, second), other.Stats);
    }

    // The panel is the stats of the player who looks, not of the world's first one: the two differ in health here.
    [Fact]
    public void Two_players_each_see_their_own_stats_when_the_values_differ()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)), new ExhibitWeapon(WeaponKind.Club, Cell(1, 5)));
        var second = new Player(LevelParser.Parse(OtherMap), new Random(0));
        second.TakeDamage(10, []);
        AimAt(world.Player, Cell(1, 2));
        AimAt(second, Cell(1, 5));

        var first = GearFocus.Of(world, world.Player)!;
        var other = GearFocus.Of(world, second)!;

        Assert.NotEqual(first.Stats, other.Stats);
        Assert.Equal(CharacterSheet.Stats(world, world.Player), first.Stats);
        Assert.Equal(CharacterSheet.Stats(world, second), other.Stats);
    }

    [Fact]
    public void A_dead_player_sees_no_card()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));
        AimAt(world.Player, Cell(1, 2));
        world.Player.TakeDamage(world.Player.MaxHealth + 1, []);

        Assert.Null(GearFocus.Of(world, world.Player));
    }

    [Fact]
    public void An_item_shows_its_effect_and_has_no_value_rows()
    {
        var kind = Enum.GetValues<ItemKind>()[0];
        var world = WorldWithItem(kind, Cell(1, 2));
        AimAt(world.Player, Cell(1, 2));

        var card = GearFocus.Of(world, world.Player)!.Card;

        Assert.Empty(card.Values);
        Assert.Equal(Items.Info(kind, world.Balance.Items).Effect, card.Description);
        Assert.EndsWith("item", card.TierLine);
    }

    [Fact]
    public void Only_an_item_whose_effect_is_not_in_the_game_yet_carries_the_note()
    {
        var world = World();
        foreach (var piece in Equipment.All)
        {
            var note = GearCards.Of(world, world.Player, piece).Note;

            Assert.Equal(piece.Item is { } item && !Items.HasEffect(item) ? EquipmentCardText.NoEffectYet : null, note);
        }
    }

    [Fact]
    public void A_full_bag_shows_why_F_does_nothing_instead_of_the_key()
    {
        var world = World(new ExhibitWeapon(WeaponKind.Rifle, Cell(1, 2)));
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            if (world.Player.RangedSlots[slot] is null)
            {
                world.Player.Equip(slot, WeaponKind.Blunderbuss);
            }
        }

        while (world.Player.HasBagRoom)
        {
            Assert.True(world.Player.Stow(WeaponKind.Club));
        }

        AimAt(world.Player, Cell(1, 2));

        Assert.Equal("Inventory full", GearFocus.Of(world, world.Player)!.Card.Offer);
    }

    [Fact]
    public void A_melee_card_gives_the_damage_the_rules_would_give_with_the_players_boons()
    {
        var world = World();
        var plain = DamageRow(world, WeaponKind.Club);
        ChooseBoon(world, Boon.Damage);

        var boosted = DamageRow(world, WeaponKind.Club);

        var expected = world.DamageRules.Calculate(
            new Hit(Weapon.Club, HitZone.Body, world.Balance.Melee(WeaponKind.Club).Damage, DamageBoons: 1)).Amount;
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), boosted);
        Assert.NotEqual(plain, boosted);
    }

    [Fact]
    public void A_ranged_card_gives_the_damage_the_rules_would_give_with_the_players_boons()
    {
        var world = World();
        var plain = DamageRow(world, WeaponKind.Rifle);
        ChooseBoon(world, Boon.Damage);

        var boosted = DamageRow(world, WeaponKind.Rifle);

        var expected = world.DamageRules.Calculate(
            new Hit(Weapons.ForDamage(WeaponKind.Rifle), HitZone.Body, world.Balance.Ranged(WeaponKind.Rifle).Damage, DamageBoons: 1)).Amount;
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), boosted);
        Assert.NotEqual(plain, boosted);
    }

    [Fact]
    public void A_shotgun_card_shows_the_pellets_per_shot()
    {
        var world = World();
        var pellets = world.Balance.Ranged(WeaponKind.Blunderbuss).Pellets;

        Assert.True(pellets > 1);
        Assert.EndsWith($" x {pellets}", DamageRow(world, WeaponKind.Blunderbuss));
    }

    [Fact]
    public void Every_piece_of_equipment_has_a_card_with_text_the_font_can_draw()
    {
        var world = World();
        var font = Font;
        foreach (var piece in Equipment.All)
        {
            var card = GearCards.Of(world, world.Player, piece, new InteractionOffer("Take", true, piece.Tier));
            var texts = new List<string> { card.Name, card.TierLine, card.Description, card.Offer };
            texts.AddRange(card.Values.SelectMany(row => new[] { row.Label, row.Value }));
            if (card.Note is not null)
            {
                texts.Add(card.Note);
            }

            Assert.All(texts, text => Assert.Empty(font.Missing(text)));
            Assert.NotEmpty(card.Description);
            Assert.Equal(piece.IsWeapon, card.Values.Count > 0);
        }
    }

    private static string DamageRow(GameWorld world, WeaponKind kind) =>
        GearCards.Of(world, world.Player, Equipment.Of(kind)).Values.Single(row => row.Label == "Damage").Value;

    private static void ChooseBoon(GameWorld world, Boon boon)
    {
        world.Player.AddExperience(Balance.Default.Experience.LevelCosts[0].Cost, []);
        world.Tick(PlayerInput.None with { ChooseBoon = boon });
    }

    private static PixelFont Font { get; } = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
}
