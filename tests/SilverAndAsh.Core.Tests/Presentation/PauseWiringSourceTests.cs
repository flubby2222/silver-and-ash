using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1851: the game has no tests of its own, so this reads that its loop does what <see cref="PauseStandsStillTests"/>
/// plays through - and that music, loops and sounds of the world stop and go on with the same menu in the same frame.
/// </summary>
public class PauseWiringSourceTests
{
    private static string Code(string file) =>
        CSharpStringLiterals.CodeOf(File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/" + file)));

    // The code with every run of white space as one blank, so a line break does not matter.
    private static string Flat(string file) => Regex.Replace(Code(file), @"\s+", " ");

    [Fact]
    public void The_views_move_on_and_the_world_is_drawn_only_when_the_standing_picture_says_so()
    {
        var loop = Flat("GameLoop.cs");

        Assert.Contains(
            "if (standingPicture.Draws(menus.MenuOpen, session.GameWorld, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), menus.Settings)) "
            + "{ events.UpdateViews(pictureSeconds); worldPainter.Draw(accumulator.Alpha, pictureSeconds, look); }",
            loop, StringComparison.Ordinal);
        Assert.Contains("var pictureSeconds = StandingPicture.Seconds(menus.MenuOpen, gameFrameSeconds); session.Seconds += pictureSeconds;", loop, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(loop, @"session\.Seconds\s*\+="));
        Assert.Contains("screenPainter.DrawHud(Screen(), pictureSeconds,", loop, StringComparison.Ordinal);
    }

    [Fact]
    public void The_ticks_keep_the_moment_of_the_picture_while_the_menu_is_open() =>
        Assert.Contains("accumulator.Advance(Raylib.GetFrameTime(), pictureStands: menus.MenuOpen)", Flat("RunTicks.cs"), StringComparison.Ordinal);

    [Fact]
    public void The_edge_effects_count_only_while_the_world_goes_on()
    {
        var events = Flat("RunEvents.cs");

        Assert.Single(Regex.Matches(events, @"ScreenEffects\.Tick\("));
        Assert.Contains("hud?.Tick(session.GameWorld, session.Player); session.ScreenEffects.Tick(session.Player); }", events, StringComparison.Ordinal);
    }

    [Fact]
    public void Music_loops_and_the_sounds_of_the_world_follow_the_same_menu_in_the_same_frame()
    {
        var loop = Flat("GameLoop.cs");
        var sound = loop[loop.IndexOf("private void UpdateSound()", StringComparison.Ordinal)..loop.IndexOf("private void TitleFrame()", StringComparison.Ordinal)];

        Assert.Contains("sounds.Fade(menus.MenuOpen ? 0f : Raylib.GetFrameTime());", sound, StringComparison.Ordinal);
        Assert.Contains("if (menus.OnTitle) { sounds.DropHeld(); }", sound, StringComparison.Ordinal);
        Assert.Contains("sounds.Hold(menus.MenuOpen ? SoundBoard.WorldFiles : session.SoundCues.PlayingChargeFiles, menus.MenuOpen || session.EndSummary is not null);", sound, StringComparison.Ordinal);
        Assert.Contains("new MusicSituation(menus.OnTitle, menus.MenuOpen,", sound, StringComparison.Ordinal);
        Assert.Contains("held: menus.MenuOpen,", sound, StringComparison.Ordinal);
        Assert.DoesNotContain("sounds.Hold", Flat("RunTicks.cs"), StringComparison.Ordinal);
    }
}
