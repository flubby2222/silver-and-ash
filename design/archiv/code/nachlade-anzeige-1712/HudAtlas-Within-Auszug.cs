    /// <summary>
    /// The rectangle on the canvas of <paramref name="area"/>, given in pixels of the picture from the top left corner of
    /// <paramref name="placed"/>'s part (the reload veil, issue #1712).
    /// </summary>
    public MenuRect Within(HudPlacedPart placed, HudRect area)
    {
        var part = Piece(placed).Target;
        return new MenuRect(
            part.X + ((float)area.X / Scale), part.Y + ((float)area.Y / Scale), (float)area.Width / Scale, (float)area.Height / Scale);
    }
