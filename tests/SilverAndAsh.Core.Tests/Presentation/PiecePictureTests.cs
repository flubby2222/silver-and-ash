using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The turning pictures of the items, the coin and the key (issue #1632).</summary>
public class PiecePictureTests
{
    private const string Map = "...\n.P.\n...";

    private static readonly HudLayout Hud = new(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))),
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json"))));

    [Fact]
    public void Every_item_has_its_own_model_that_lies_in_the_repository()
    {
        var pieces = Enum.GetValues<ItemKind>().Select(PiecePictures.PieceOf).ToList();

        Assert.Equal(pieces.Count, pieces.Distinct().Count());
        Assert.All(Enum.GetValues<PicturePiece>(), piece =>
            Assert.True(File.Exists(RepositoryFiles.Find("assets/models/" + PiecePictures.Of(piece).Model.File))));
        Assert.All(Enum.GetValues<ItemKind>(), kind =>
            Assert.Equal(ItemLoot.LieOf(kind)!.Value.File, PiecePictures.Of(PiecePictures.PieceOf(kind)).Model.File));
    }

    [Fact]
    public void A_flat_piece_never_turns_so_far_that_it_is_seen_edge_on()
    {
        var limit = PiecePictures.SwingDegrees * MathF.PI / 180f;

        foreach (var piece in Enum.GetValues<PicturePiece>().Where(piece => PiecePictures.Of(piece).Swings))
        {
            var turns = Enumerable.Range(0, 600).Select(tick => PiecePictures.TurnOf(piece, tick / 60.0)).ToList();

            Assert.InRange(turns.Max(), limit * 0.9f, limit + 1e-4f);
            Assert.InRange(turns.Min(), -limit - 1e-4f, -limit * 0.9f);
        }

        var round = Enumerable.Range(0, 600).Select(tick => PiecePictures.TurnOf(PicturePiece.IronFlask, tick / 60.0));
        Assert.True(round.Max() > MathF.PI);
    }

    [Fact]
    public void The_hud_shows_a_loaded_piece_as_its_model_and_keeps_the_flat_sign_of_the_others()
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        var readout = HudReadout.Of(world, world.Player) with { Items = [ItemKind.IronFlask, ItemKind.Leech] };
        var loaded = new HashSet<PicturePiece> { PicturePiece.IronFlask, PicturePiece.Coin };

        var picture = Hud.Arrange(readout, null, new HudCanvas(854, 480), pieces: loaded);

        Assert.Equal([PicturePiece.IronFlask, PicturePiece.Coin], picture.Pieces.Select(piece => piece.Piece));
        Assert.DoesNotContain(picture.Parts, part => part.Name is "icon_flask" or "icon_coin");
        Assert.Contains(picture.Parts, part => part.Name == "icon_leech");
        Assert.Contains(picture.Parts, part => part.Name == "icon_key");
        Assert.All(picture.Pieces, piece => Assert.Equal(piece.Area.Width * 3, piece.Area.Height * 4));
    }
}
