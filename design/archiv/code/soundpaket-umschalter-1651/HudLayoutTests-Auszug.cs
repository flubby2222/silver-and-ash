// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/HudLayoutTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

    [Theory]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, false)]
    [InlineData(2560, 1440, false)]
    [InlineData(1280, 720, true)]
    [InlineData(1920, 1080, true)]
    [InlineData(2560, 1440, true)]
    public void The_name_of_the_sound_pack_covers_neither_the_boss_frame_nor_the_notice_after_F9_issue_1425(
        int windowWidth, int windowHeight, bool clipNoticeShown)
    {
        var pictureWidth = PictureWidth.For(windowWidth, windowHeight, CameraFrame.PictureHeight);
        var canvas = HudCanvas.For(pictureWidth);
        var fight = Arrange(Calm() with { Boss = new HudBoss(Gorm.Name, 0.5f) }, canvas: canvas);
        var screen = Letterbox.Fit(pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);
        var frameEnd = screen.Y + (LowestOfTheBoss(fight) * (screen.Width / canvas.Width));

        var top = ClipNoticeLayout.SoundPackTop(
            Layout, pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight, clipNoticeShown);
        var clipTop = ClipNoticeLayout.Top(Layout, pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);

        Assert.True(top >= frameEnd, $"The name starts on line {top}, the boss frame ends on {frameEnd}.");
        if (clipNoticeShown)
        {
            Assert.True(top >= clipTop + ClipNoticeLayout.Height,
                $"The name starts on line {top}, the notice after F9 ends on {clipTop + ClipNoticeLayout.Height}.");
        }
        else
        {
            Assert.Equal(clipTop, top);
        }
    }
