namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #637: the weapons are drawn with a depth of their own (<see cref="SilverAndAsh.Core.Presentation.WeaponDepth"/>,
/// issue #624), and the world's near and far planes are the ones those tests reckon with. Both happen in the game
/// (WeaponDepthPass, WeaponViews.Draw, GameStart.Open), which no test can start without a window, so this reads their
/// source, as <see cref="RestartViewsTests"/> does: taking the pass out of WeaponViews, or the call of
/// SetWorldClipPlanes out of GameStart.Open (or moving it behind Load), turns a test red.
/// </summary>
public class WeaponDepthPassSourceTests
{
    // The window is opened and the planes are set in GameStart.Open (issue #1160, step 8); the drawing is in GameLoop.cs (step 9),
    // which Program.cs makes and runs after Open. The files are read apart: the order inside Open and the order of Open and
    // the drawing are checked one by one.
    private static readonly string Start = Read("src/SilverAndAsh.Game/GameStart.cs");
    private static readonly string Program = Read("src/SilverAndAsh.Game/Program.cs");
    private static readonly string Loop = Read("src/SilverAndAsh.Game/GameLoop.cs");
    private static readonly string Painter = Read("src/SilverAndAsh.Game/WorldPainter.cs");
    private static readonly string Pass = Read("src/SilverAndAsh.Game/Rendering/WeaponDepthPass.cs");
    private static readonly string Views = Read("src/SilverAndAsh.Game/Rendering/WeaponViews.cs");

    [Fact]
    public void The_game_sets_the_worlds_clip_planes_once_after_opening_the_window_and_before_drawing()
    {
        const string Call = "WeaponDepthPass.SetWorldClipPlanes();";
        // GameStart.Open opens the window, sets the planes and only then builds everything else (Load).
        var open = Body(Start, "public static GameStart? Open(");
        var window = open.IndexOf("Raylib.InitWindow(", StringComparison.Ordinal);
        var call = open.IndexOf(Call, StringComparison.Ordinal);
        var load = open.IndexOf("start.Load(", StringComparison.Ordinal);
        var opening = Program.IndexOf("GameStart.Open(", StringComparison.Ordinal);
        // The loop draws in GameLoop (issue #1160, step 9); Program makes and runs it after Open, so that call is the start
        // of the first drawing of the game. Without the drawing in GameLoop the position stays -1.
        var drawingInGame = Loop.Contains("worldPainter.Draw(", StringComparison.Ordinal)
            ? Program.IndexOf("new GameLoop(", StringComparison.Ordinal)
            : -1;
        // The photo, clip, bench and smoke modes draw in PhotoRunner (issue #1160, step 4): the start of that run is the
        // first drawing of the other way.
        var drawingInPhotos = Program.IndexOf("new PhotoRunner(", StringComparison.Ordinal);

        Assert.True(window >= 0 && load >= 0 && opening >= 0 && drawingInGame >= 0 && drawingInPhotos >= 0, "The game no longer opens the window (GameStart.Open) or draws the world in 3D.");
        var drawing = Math.Min(drawingInGame, drawingInPhotos);
        Assert.Contains("Raylib.BeginMode3D(", Painter, StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(Start, Call));
        Assert.Equal(0, Occurrences(Program, Call));
        Assert.Equal(0, Occurrences(Loop, Call));
        Assert.True(window < call && call < load, "SetWorldClipPlanes is not called in GameStart.Open between InitWindow and Load.");
        Assert.True(opening < drawing, "The window is opened (GameStart.Open) only after the first drawing.");
    }

    [Fact]
    public void SetWorldClipPlanes_hands_raylib_the_planes_the_tests_reckon_with()
    {
        var body = Body(Pass, "public static void SetWorldClipPlanes()");

        Assert.Contains("Rlgl.SetClipPlanes(", body, StringComparison.Ordinal);
        Assert.Contains("WeaponDepth.WorldNearPlane", body, StringComparison.Ordinal);
        Assert.Contains("WeaponDepth.WorldFarPlane", body, StringComparison.Ordinal);
    }

    [Fact]
    public void Both_hands_are_drawn_inside_the_weapons_depth_pass_and_nowhere_else()
    {
        var draw = Body(Views, "public void Draw(Vector3 eye, Vector3 forward)");
        var begin = draw.IndexOf("WeaponDepthPass.Begin()", StringComparison.Ordinal);
        var end = draw.IndexOf("WeaponDepthPass.End(", StringComparison.Ordinal);

        Assert.True(begin >= 0, "WeaponViews.Draw no longer switches to the weapons' depth (WeaponDepthPass.Begin).");
        Assert.True(end > begin, "WeaponViews.Draw no longer switches back to the world's depth after the weapons (WeaponDepthPass.End).");
        foreach (var hand in (string[])["DrawBlade(", "DrawPistol("])
        {
            var at = draw.IndexOf(hand, StringComparison.Ordinal);
            Assert.True(begin < at && at < end, $"{hand}...) is not drawn between WeaponDepthPass.Begin and End.");

            // Called once (in Draw) and declared once: no other way to draw a hand past the pass.
            Assert.Equal(2, Occurrences(Views, hand));
        }
    }

    [Fact]
    public void The_pass_replaces_only_the_depth_row_and_gives_the_world_its_projection_back()
    {
        var begin = Body(Pass, "public static Matrix4x4 Begin()");
        var end = Body(Pass, "public static void End(Matrix4x4 world)");

        Assert.Contains("WeaponDepth.Row(", begin, StringComparison.Ordinal);
        Assert.Contains("weapons.M33 = -a;", begin, StringComparison.Ordinal);
        Assert.Contains("weapons.M34 = -b;", begin, StringComparison.Ordinal);
        Assert.Contains("Rlgl.SetMatrixProjection(weapons);", begin, StringComparison.Ordinal);
        Assert.Contains("return world;", begin, StringComparison.Ordinal);
        Assert.Contains("Rlgl.SetMatrixProjection(world);", end, StringComparison.Ordinal);
    }

    [Fact]
    public void The_game_draws_the_weapons_within_the_3d_picture_of_the_world()
    {
        var begin = Painter.IndexOf("Raylib.BeginMode3D(", StringComparison.Ordinal);
        var weapons = Painter.IndexOf("session.WeaponView.Draw(", StringComparison.Ordinal);
        var end = Painter.IndexOf("Raylib.EndMode3D();", StringComparison.Ordinal);

        Assert.True(begin < weapons && weapons < end, "WorldPainter.cs no longer draws the weapons between BeginMode3D and EndMode3D.");
    }

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));

    private static int Occurrences(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    // From the method's opening brace (or its => for an expression body) to its end.
    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Not found: {signature}");
        var after = start + signature.Length;
        var arrow = source.IndexOf("=>", after, StringComparison.Ordinal);
        var open = source.IndexOf('{', after);
        if (arrow >= 0 && (open < 0 || arrow < open))
        {
            return source[arrow..(source.IndexOf(';', arrow) + 1)];
        }

        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            depth += source[i] switch { '{' => 1, '}' => -1, _ => 0 };
            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Not closed: {signature}");
    }
}
