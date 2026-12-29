/// <summary>A run of the reload veil, in pixels of the niche's part from its top left corner.</summary>
public readonly record struct HudVeilRun(HudVeilLayer Layer, HudRect Area);

    public static IReadOnlyList<HudVeilRun> ReloadVeil(HudNiche niche, float progress)
    {
        ArgumentNullException.ThrowIfNull(niche);
        var runs = new List<HudVeilRun>();
        var front = niche.Left + (int)MathF.Round((niche.Right - niche.Left) * Math.Clamp(progress, 0f, 1f));
        if (front >= niche.Right)
        {
            return runs;
        }

        AddColumns(HudVeilLayer.Veil, front, niche.Right);
        AddColumns(HudVeilLayer.RailShadow, front - 1, front);
        AddColumns(HudVeilLayer.RailLight, front, front + 1);
        AddColumns(HudVeilLayer.RailMid, front + 1, front + 2);
        return runs;

        // The ground between the columns `from` and `to`.
        void AddColumns(HudVeilLayer layer, int from, int to)
        {
            foreach (var run in niche.Ground)
            {
                var left = Math.Max(run.X, from);
                var right = Math.Min(run.Right, to);
                if (right > left)
                {
                    runs.Add(new HudVeilRun(layer, run with { X = left, Width = right - left }));
                }
            }
        }
    }
