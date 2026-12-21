using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1345: the window of the card shows the card picture of the piece, and the HUD's sign when it is missing.</summary>
public class CardPictureChoiceTests
{
    private const string Hud = "hud";

    [Fact]
    public void A_weapon_with_a_picture_gets_it_by_its_name()
    {
        var path = CardPictureChoice.Pick(Hud, Equipment.Of(WeaponKind.HuntersAxe), file => file.EndsWith("HuntersAxe.png", StringComparison.Ordinal));

        Assert.Equal(Path.Combine(Hud, "karten", "HuntersAxe.png"), path);
    }

    [Fact]
    public void An_item_gets_its_picture_by_the_same_scheme_without_a_new_case()
    {
        var path = CardPictureChoice.Pick(Hud, Equipment.Of(ItemKind.Leech), _ => true);

        Assert.Equal(Path.Combine(Hud, "karten", "Leech.png"), path);
    }

    [Fact]
    public void A_piece_without_a_picture_falls_back_to_the_sign_of_the_hud()
    {
        Assert.Null(CardPictureChoice.Pick(Hud, Equipment.Of(ItemKind.HuntersBoots), _ => false));
    }

    [Fact]
    public void Only_the_missing_piece_falls_back()
    {
        static bool OnlyRifle(string file) => file.EndsWith("Rifle.png", StringComparison.Ordinal);

        Assert.NotNull(CardPictureChoice.Pick(Hud, Equipment.Of(WeaponKind.Rifle), OnlyRifle));
        Assert.Null(CardPictureChoice.Pick(Hud, Equipment.Of(WeaponKind.Pistol), OnlyRifle));
    }

    [Fact]
    public void Every_piece_has_its_own_file_name()
    {
        var names = Equipment.All.Select(CardPictureChoice.FileName).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void Every_weapon_of_the_game_has_its_card_picture_in_the_repository()
    {
        var hud = RepositoryFiles.Find("assets/hud");

        foreach (var piece in Equipment.All.Where(piece => piece.IsWeapon))
        {
            Assert.NotNull(CardPictureChoice.Pick(hud, piece, File.Exists));
        }
    }

    [Theory]
    [InlineData(126, 44, 126, 44, 1f)]
    [InlineData(126, 44, 252, 88, 2f)]
    [InlineData(126, 44, 300, 100, 2f)]
    [InlineData(126, 44, 63, 44, 0.5f)]
    [InlineData(126, 88, 126, 44, 0.5f)]
    public void The_picture_lies_wholly_in_the_window_with_whole_enlargements(float pw, float ph, float ww, float wh, float expected)
    {
        Assert.Equal(expected, CardPictureChoice.Scale(pw, ph, ww, wh));
    }

    [Fact]
    public void A_picture_without_size_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CardPictureChoice.Scale(0f, 44f, 126f, 44f));
    }
}
