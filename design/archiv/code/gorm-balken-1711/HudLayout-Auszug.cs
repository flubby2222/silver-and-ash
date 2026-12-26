// Auszug aus src/SilverAndAsh.Core/Presentation/HudLayout.cs, Stand 9e016dc6 (vor #1711). Wird nicht kompiliert.

    /// <summary>
    /// The line of the canvas the boss frame ends on, ornament and all: the same on every canvas, in a boss fight or not.
    /// The notice after F9 starts under it (<see cref="ClipNoticeLayout"/>).
    /// </summary>
    public int BossBottom => Spacing - _parts["frame_boss"].Body.Y + _parts["frame_boss"].Height;

    // Top middle, only in a boss fight: the boss's name above a thin bar of his health. Centred, but never left of
    // `leftmost` - a long life bar pushes it right on a narrow canvas (issue #435).
    private void ArrangeBoss(Builder picture, HudBoss boss, HudCanvas canvas, int leftmost)
    {
        var body = _parts["frame_boss"].Body;
        var ground = picture.Frame("frame_boss", Math.Max((canvas.Width - body.Width) / 2, leftmost), Spacing).Inset(Rim);
        var bar = _parts["boss_empty"];
        var name = TextSize(boss.Name, 1);
        var rows = Spread(ground.Y, ground.Height, [name.Height, bar.Height]);

        picture.Text(boss.Name, Spread(ground.X, ground.Width, [name.Width])[0], rows[0], 1, HudTextColor.Main);
        var barX = Spread(ground.X, ground.Width, [bar.Width])[0];
        picture.Part("boss_empty", barX, rows[1]);
        var filled = (int)MathF.Round(_parts["boss_full"].Width * boss.Health);
        if (filled > 0)
        {
            picture.Part("boss_full", barX, rows[1], filled);
        }
    }

