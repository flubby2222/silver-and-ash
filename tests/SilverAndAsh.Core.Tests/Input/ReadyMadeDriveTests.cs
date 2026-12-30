using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Input;

/// <summary>
/// Issue #1194, review of PR #1200: the ready-made drives in tools/fahrten/ must end where their comment says (by
/// "Quit" in a menu, not by the closing step that is only the net below them). The menu code itself (MenuView,
/// MenuController) lives in the Game project and needs Raylib, so it cannot be run here; this test plays each drive
/// against a small model of it - the entry tables of <see cref="MenuLayout"/> are the real ones, the selection rules
/// are copied from the code and pinned by the source checks below. A drive that miscounts (like one "Down" too many
/// after "Back", which wraps round to "Start") ends in the wrong place here.
/// </summary>
public class ReadyMadeDriveTests
{
    private enum Where { Title, Settings, QuitPrompt, Game, EscMenu, Quit }

    private sealed class MenuModel
    {
        private Where where = Where.Title;
        private int selected;
        private Where backFrom;

        public bool Quit => where == Where.Quit;
        public int RunsStarted { get; private set; }
        public int SliderNudges { get; private set; }

        public void Press(string key)
        {
            switch (where)
            {
                case Where.Title: OnList(key, MenuLayout.TitleItems.Count, Choose(MenuLayout.TitleItems)); break;
                case Where.EscMenu: OnList(key, MenuLayout.PauseItems.Count, Choose(MenuLayout.PauseItems)); break;
                case Where.Settings: OnSettings(key); break;
                case Where.QuitPrompt: OnQuitPrompt(key); break;
                case Where.Game: OnGame(key); break;
                default: throw new InvalidOperationException($"'{key}' after the game has quit.");
            }
        }

        private void OnGame(string key)
        {
            // Walking and the quick save/load keys change nothing in the menus.
            if (key == "Escape")
            {
                where = Where.EscMenu;
                selected = 0; // EscMenuView.Open() when the menu opens
            }
        }

        // UpdateTitle / UpdateEscMenu: Esc on the title does nothing; Esc in the Esc menu is not used by any drive.
        private void OnList(string key, int count, Action<int> choose)
        {
            switch (key)
            {
                case "Down": selected = (selected + 1) % count; break;
                case "Up": selected = (selected + count - 1) % count; break;
                case "Enter" or "Space": choose(selected); break;
            }
        }

        private Action<int> Choose(IReadOnlyList<string> items) => index =>
        {
            switch (items[index])
            {
                case "Start": RunsStarted++; where = Where.Game; break;
                case "Resume": where = Where.Game; break;
                case "Settings": Open(Where.Settings); break;
                case "Quit": Open(Where.QuitPrompt); break;
                case "Back to title": where = Where.Title; selected = 0; break; // LeaveRun, TitleMenu.Open()
            }
        };

        // OpenMenuPage: the page's own view opens at the top; the title or Esc menu keeps its selection underneath.
        private void Open(Where page)
        {
            backFrom = where;
            where = page;
            pageSelected = 0;
            settingsPage = 0;
            savedSelection = selected;
        }

        private int settingsPage;
        private int pageSelected;
        private int savedSelection;

        private void Close()
        {
            where = backFrom;
            selected = savedSelection; // Page = MenuPage.Main only; the menu below is not opened again
        }

        // The settings step through the rows of the open page and "Back"; Q and E change the page (issue #1805).
        private void OnSettings(string key)
        {
            var entries = SettingsRows.EntriesOf(settingsPage);
            var count = entries.Count;
            switch (key)
            {
                case "Down": pageSelected = (pageSelected + 1) % count; break;
                case "Up": pageSelected = (pageSelected + count - 1) % count; break;
                case "Q" or "E":
                    settingsPage = SettingsRows.PageAfter(settingsPage, previous: key == "Q", next: key == "E", clicked: null);
                    pageSelected = 0;
                    break;
                case "Left" or "Right" when SettingsRows.All[entries[pageSelected]] is SliderRow: SliderNudges++; break;
                case "Enter" or "Space" when entries[pageSelected] == SettingsRows.All.Count - 1: Close(); break;
            }
        }

        private void OnQuitPrompt(string key)
        {
            var count = MenuLayout.QuitItems.Count;
            switch (key)
            {
                case "Down": pageSelected = (pageSelected + 1) % count; break;
                case "Up": pageSelected = (pageSelected + count - 1) % count; break;
                case "Enter" or "Space" when MenuLayout.QuitItems[pageSelected] == "Quit": where = Where.Quit; break;
                case "Enter" or "Space": Close(); break; // Cancel
            }
        }
    }

    // What each drive promises in its comment: it quits through the menus, after this many runs were started.
    [Theory]
    [InlineData("titel-spiel-pause-ende.txt", 1, 0)]
    [InlineData("einstellungen-speichern.txt", 0, 1)]
    [InlineData("balancing-neu-laden-f5.txt", 1, 0)]
    [InlineData("zurueck-zum-titel-neuer-lauf.txt", 2, 0)]
    public void A_ready_made_drive_quits_through_the_menus(string file, int runs, int sliderChanges)
    {
        var script = InputScript.Load(Path.Combine(RepositoryFiles.Find("tools/fahrten"), file));
        var model = new MenuModel();

        // The last step is the closing net; everything before it must already have quit the game.
        foreach (var step in script.Steps.Take(script.Steps.Count - 1))
        {
            if (step.Action is KeyAction key)
            {
                model.Press(key.Key);
            }
        }

        Assert.True(model.Quit, $"{file} does not end in 'Quit' before its closing step.");
        Assert.Equal(runs, model.RunsStarted);
        Assert.Equal(sliderChanges > 0, model.SliderNudges > 0);
    }

    [Fact]
    public void Every_drive_in_the_folder_is_covered_by_the_table_above()
    {
        var files = Directory.GetFiles(RepositoryFiles.Find("tools/fahrten"), "*.txt").Select(file => Path.GetFileName(file)!).Order().ToArray();

        Assert.Equal(
            ["balancing-neu-laden-f5.txt", "einstellungen-speichern.txt", "titel-spiel-pause-ende.txt", "zurueck-zum-titel-neuer-lauf.txt"],
            files);
    }

    [Fact]
    public void The_model_catches_the_miscount_of_the_review_one_Down_too_many_after_Back_starts_a_run()
    {
        var model = new MenuModel();
        // Nine Downs reach "Back" on the page the settings open with (issue #1805): camera shake, hit-stop, the two
        // enemy rows, the two minimap rows, the fast walk, the clip recorder and the display stand above it.
        foreach (var key in new[] { "Down", "Enter", "Down", "Down", "Down", "Down", "Down", "Down", "Down", "Down", "Down", "Enter", "Down", "Down", "Enter" })
        {
            model.Press(key);
        }

        Assert.False(model.Quit);
        Assert.Equal(1, model.RunsStarted);
    }

    [Fact]
    public void The_model_matches_the_menu_code_in_the_points_it_relies_on()
    {
        var controller = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "MenuController.cs"));
        var view = File.ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "Rendering", "MenuView.cs"));

        // Going back from a page only sets the page; the title or Esc menu below is not opened (its selection stays).
        Assert.Contains("Page = back ? MenuPage.Main : Page;", controller);
        Assert.Contains("Page = answer == QuitPrompt.Cancel ? MenuPage.Main : Page;", controller);
        // A page opens its own view at the top.
        Assert.Contains("(page == MenuPage.Settings ? SettingsMenuView : QuitMenu).Open();", controller);
        // The Esc menu opens fresh, the title opens fresh when the Esc menu sends the player back to it.
        Assert.Contains("EscMenuView.Open();", controller);
        Assert.Contains("TitleMenu.Open();", controller);
        // Up and Down wrap round.
        Assert.Contains("Selected = (Selected + 1) % buttons.Length;", view);
        Assert.Contains("Selected = (Selected + buttons.Length - 1) % buttons.Length;", view);
    }
}
