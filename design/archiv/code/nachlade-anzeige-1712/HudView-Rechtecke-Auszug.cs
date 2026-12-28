    // What the veil covers is Core's to say (HudLayout.ReloadVeil); here it only gets its colours.
    private void DrawReloadVeil(HudReloadVeil veil)
    {
        var veilColor = ColorOf(_parts.ReloadVeil, _parts.ReloadVeilAlpha);
        foreach (var run in HudLayout.ReloadVeil(_niches[veil.Niche.Name], veil.Progress))
        {
            var color = run.Layer switch
            {
                HudVeilLayer.RailShadow => RailShadow,
                HudVeilLayer.RailLight => RailLight,
                HudVeilLayer.RailMid => RailMid,
                _ => veilColor,
            };
            Raylib.DrawRectangleRec(ToRectangle(_atlas.Within(veil.Niche, run.Area)), color);
        }
    }
