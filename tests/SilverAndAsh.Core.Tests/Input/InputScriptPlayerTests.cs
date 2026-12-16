using System.Numerics;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.Core.Tests.Input;

/// <summary>
/// Issue #1194: what a playing input script answers frame by frame - when a key goes down, how long it is held, where the
/// mouse stands. These are the answers the game gets instead of the real keyboard and mouse.
/// </summary>
public class InputScriptPlayerTests
{
    private static InputScriptPlayer Player(string text) => new(InputScript.Parse(text, "x"));

    [Fact]
    public void Before_the_first_frame_nothing_has_begun()
    {
        var player = Player("0 key Enter");

        Assert.Equal(-1, player.Frame);
        Assert.False(player.IsKeyPressed("Enter"));
        Assert.False(player.IsKeyDown("Enter"));
    }

    [Fact]
    public void A_key_goes_down_in_exactly_its_frame_and_is_held_for_one_frame_by_default()
    {
        var player = Player("3 key Enter");

        var pressed = new List<int>();
        var down = new List<int>();
        for (var frame = 0; frame < 8; frame++)
        {
            player.BeginFrame();
            if (player.IsKeyPressed("Enter"))
            {
                pressed.Add(frame);
            }

            if (player.IsKeyDown("Enter"))
            {
                down.Add(frame);
            }
        }

        Assert.Equal([3], pressed);
        Assert.Equal([3], down);
    }

    [Fact]
    public void A_held_key_is_down_for_the_asked_frames_but_pressed_only_in_the_first()
    {
        var player = Player("2 key W hold=4");

        var pressed = new List<int>();
        var down = new List<int>();
        for (var frame = 0; frame < 10; frame++)
        {
            player.BeginFrame();
            if (player.IsKeyPressed("W"))
            {
                pressed.Add(frame);
            }

            if (player.IsKeyDown("W"))
            {
                down.Add(frame);
            }
        }

        Assert.Equal([2], pressed);
        Assert.Equal([2, 3, 4, 5], down);
    }

    [Fact]
    public void Keys_do_not_answer_for_each_other()
    {
        var player = Player("0 key Enter hold=3");

        player.BeginFrame();

        Assert.True(player.IsKeyPressed("Enter"));
        Assert.False(player.IsKeyPressed("Space"));
        Assert.False(player.IsKeyDown("Space"));
    }

    [Fact]
    public void The_same_key_again_after_it_was_let_go_is_pressed_again()
    {
        var player = Player("1 key Down\n2 key Down\n5 key Down");

        var pressed = new List<int>();
        for (var frame = 0; frame < 8; frame++)
        {
            player.BeginFrame();
            if (player.IsKeyPressed("Down"))
            {
                pressed.Add(frame);
            }
        }

        Assert.Equal([1, 2, 5], pressed);
    }

    [Fact]
    public void A_click_moves_the_mouse_there_presses_the_button_and_leaves_the_mouse_standing()
    {
        var player = Player("1 click left 640 360 hold=2");

        player.BeginFrame();
        Assert.Equal(Vector2.Zero, player.MousePosition);
        Assert.False(player.IsButtonPressed(ScriptButton.Left));

        player.BeginFrame();
        Assert.Equal(new Vector2(640, 360), player.MousePosition);
        Assert.True(player.IsButtonPressed(ScriptButton.Left));
        Assert.True(player.IsButtonDown(ScriptButton.Left));
        Assert.False(player.IsButtonPressed(ScriptButton.Right));
        Assert.False(player.IsButtonDown(ScriptButton.Right));

        player.BeginFrame();
        Assert.False(player.IsButtonPressed(ScriptButton.Left));
        Assert.True(player.IsButtonDown(ScriptButton.Left));
        Assert.Equal(new Vector2(640, 360), player.MousePosition);

        player.BeginFrame();
        Assert.False(player.IsButtonDown(ScriptButton.Left));
        Assert.Equal(new Vector2(640, 360), player.MousePosition);
    }

    [Fact]
    public void A_move_changes_only_the_place()
    {
        var player = Player("0 move 10 20\n1 move 30 40");

        player.BeginFrame();
        Assert.Equal(new Vector2(10, 20), player.MousePosition);
        player.BeginFrame();
        Assert.Equal(new Vector2(30, 40), player.MousePosition);
        Assert.False(player.IsButtonDown(ScriptButton.Left));
    }

    [Fact]
    public void A_look_and_a_wheel_step_count_for_their_frame_only_and_add_up_within_it()
    {
        var player = Player("1 look 5 -2\n1 look 1 1\n1 wheel -1\n1 wheel -2\n2 wheel 1");

        player.BeginFrame();
        Assert.Equal(Vector2.Zero, player.MouseDelta);
        Assert.Equal(0, player.Wheel);

        player.BeginFrame();
        Assert.Equal(new Vector2(6, -1), player.MouseDelta);
        Assert.Equal(-3, player.Wheel);

        player.BeginFrame();
        Assert.Equal(Vector2.Zero, player.MouseDelta);
        Assert.Equal(1, player.Wheel);

        player.BeginFrame();
        Assert.Equal(0, player.Wheel);
    }

    [Fact]
    public void A_close_step_asks_to_close_from_its_frame_on_and_stays()
    {
        var player = Player("2 close");

        player.BeginFrame();
        player.BeginFrame();
        Assert.False(player.CloseRequested);
        player.BeginFrame();
        Assert.True(player.CloseRequested);
        player.BeginFrame();
        Assert.True(player.CloseRequested);
    }

    [Fact]
    public void The_script_is_finished_once_its_last_frame_has_begun()
    {
        var player = Player("1 key A\n2 key S");

        player.BeginFrame();
        player.BeginFrame();
        Assert.False(player.Finished);
        player.BeginFrame();
        Assert.True(player.Finished);
    }

    [Fact]
    public void A_script_without_steps_is_finished_from_its_first_frame_on_and_never_answers_yes()
    {
        var player = Player(string.Empty);

        Assert.False(player.Finished);
        player.BeginFrame();
        Assert.True(player.Finished);
        Assert.False(player.IsKeyPressed("Enter"));
        Assert.False(player.CloseRequested);
    }

    [Fact]
    public void Steps_that_stand_far_apart_play_in_their_own_frames_and_none_is_lost()
    {
        var player = Player("0 key Enter\n+90 key Escape\n+30 key Down\n+6 key Enter");

        var seen = new List<(int Frame, string Key)>();
        for (var frame = 0; frame < 200; frame++)
        {
            player.BeginFrame();
            foreach (var key in new[] { "Enter", "Escape", "Down" })
            {
                if (player.IsKeyPressed(key))
                {
                    seen.Add((frame, key));
                }
            }
        }

        Assert.Equal([(0, "Enter"), (90, "Escape"), (120, "Down"), (126, "Enter")], seen);
    }
}
