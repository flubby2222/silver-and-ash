// Auszug aus src/SilverAndAsh.Game/Rendering/HudView.cs, Stand 9a773b97 (vor #1712). Wird nicht kompiliert.

        // The reload veil over the weapon picture (issue #370), inside the frame and shrinking towards the right as the
        // reload comes on (issue #389); its left column is the light front edge.
        var veilColor = ColorOf(_parts.ReloadVeil, _parts.ReloadVeilAlpha);
        var veilEdge = ColorOf(_parts.ReloadVeilEdge, _parts.ReloadVeilEdgeAlpha);
        foreach (var veil in picture.ReloadVeils)
        {
            Raylib.DrawRectangle(veil.X, veil.Y, 1, veil.Height, veilEdge);
            Raylib.DrawRectangle(veil.X + 1, veil.Y, veil.Width - 1, veil.Height, veilColor);
        }

