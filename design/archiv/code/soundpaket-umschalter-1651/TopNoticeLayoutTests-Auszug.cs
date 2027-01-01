// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/TopNoticeLayoutTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_two_notices_never_cover_each_other(int width, int height)
    {
        foreach (var screen in new[] { "hud", "pause", "settings", "end" })
        {
            foreach (var notices in Play())
            {
                var placed = Placed(notices, width, height, SituationOf(screen));
                foreach (var (name, rect) in placed.Where(line => line.Name == "name"))
                {
                    foreach (var (other, under) in placed.Where(line => line.Name != "name"))
                    {
                        Assert.False(rect.Overlaps(under), $"{name} {rect} lies on {other} {under} on the screen '{screen}'");
                    }
                }
            }
        }
    }
