// Auszug aus tests/SilverAndAsh.Core.Tests/Audio/SoundPackTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

    [Fact]
    public void After_the_last_pack_comes_the_first_again()
    {
        Assert.Same(SoundPack.Old, SoundPack.After(SoundPack.Pack1));
        Assert.Same(SoundPack.Pack1, SoundPack.After(SoundPack.Old));
    }

    [Fact]
    public void The_key_switches_the_pack_and_shows_its_name_for_a_while()
    {
        var packs = new SoundPackSwitch();
        Assert.Equal(0f, packs.NoticeSecondsLeft);

        packs.Toggle();
        Assert.Same(SoundPack.Old, packs.Current);
        Assert.Equal(SoundPackSwitch.NoticeSeconds, packs.NoticeSecondsLeft);
        Assert.Contains(SoundPack.Old.Name, packs.Notice);

        packs.Update(SoundPackSwitch.NoticeSeconds / 2f);
        Assert.Equal(SoundPackSwitch.NoticeSeconds / 2f, packs.NoticeSecondsLeft, 0.001f);
        packs.Update(SoundPackSwitch.NoticeSeconds);
        Assert.Equal(0f, packs.NoticeSecondsLeft);

        packs.Toggle();
        Assert.Same(SoundPack.Pack1, packs.Current);
        Assert.Contains(SoundPack.Pack1.Name, packs.Notice);
    }
