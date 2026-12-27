// Auszug aus src/SilverAndAsh.Core/Presentation/HudLayout.cs, Stand 9a773b97 (vor #1712). Wird nicht kompiliert.

    /// <summary>
    /// The reload veil over the dark ground <paramref name="ground"/> of a weapon frame (issue #389): only inside the
    /// silver rim, covering the share still to go (1 - <paramref name="progress"/>) at the right, so its front edge
    /// travels from left to right as the reload comes on. Null once nothing is left to cover.
    /// </summary>
    public static HudRect? ReloadVeil(HudRect ground, float progress)
    {
        var width = (int)MathF.Round(ground.Width * (1f - Math.Clamp(progress, 0f, 1f)));
        return width > 0 ? ground with { X = ground.Right - width, Width = width } : null;
    }

// Aus ArrangeWeapons:

            var ground = bodies[i].Inset(Rim);
            if (weapon.IsReloading && ReloadVeil(ground, weapon.ReloadProgress) is { } veil)
            {
                picture.Veils.Add(veil);
            }
