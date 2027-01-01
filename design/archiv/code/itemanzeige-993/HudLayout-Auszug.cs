// Auszug aus src/SilverAndAsh.Core/Presentation/HudLayout.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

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

    // The widest four-to-three tile in the middle of `ground`.
    private static HudRect FourToThree(HudRect ground)
    {
        var width = Math.Min(ground.Width, ground.Height * 4 / 3);
        var height = width * 3 / 4;
        return new HudRect(ground.X + ((ground.Width - width) / 2), ground.Y + ((ground.Height - height) / 2), width, height);
    }
