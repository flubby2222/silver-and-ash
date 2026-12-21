using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using SilverAndAsh.Game.Rendering.Roar;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1329: the setting "camera shake" scales every shake of the camera in one place (<see cref="CameraShake"/>) - a hit,
/// Gorm's roar, a stone that lands, a wall that breaks. Each source is run frame by frame as the game does, until it shakes;
/// then the turn is taken at 0, 50 and 100 %. The game's one call is held by a source test (like WeaponDepthPassSourceTests).
/// </summary>
public class CameraShakeTests
{
    private const float Frame = SimulationClock.SecondsPerTick;

    // The source of the shake: Raw is what it hands in at full strength, Slot puts it where CameraShake.Offset takes it.
    private sealed record Source(string Name, Func<Vector2> Raw, Func<float, Vector2> Scaled);

    private static Vector2 Of(Source source, float strength) => source.Scaled(strength);

    private static Source Hit()
    {
        // The first blow a ghoul lands on the player, found by letting it walk up and strike (as the game's own tick does).
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default);
        var hurt = Run(world, PlayerInput.None, 1200, until: () => false).OfType<PlayerHit>().First(hit => hit.Damage > 0);
        var shake = new HitShake(world.Player.Id, Balance.Default.HitShake);
        shake.OnEvent(hurt);
        return Running("a hit", shake.Step, () => shake.Offset(1f), strength => CameraShake.Offset(strength, shake.Offset(1f), Vector2.Zero, Vector2.Zero));
    }

    private static Source Roar()
    {
        var profile = RoarProfile.Phase2.ForRoarSeconds(Balance.Default.Gorm.RoarTime);
        var roar = new RoarEffect();
        var mouth = new Vector3(10f, 0f, 10f);
        roar.Start(profile, new RoarSpawn(mouth, Vector3.UnitX, new Vector3(22f, 0f, 10f), 6f, 7));
        return Running("Gorm's roar", seconds => roar.Update(seconds, mouth, true), roar.Shake, strength => CameraShake.Offset(strength, Vector2.Zero, roar.Shake(), Vector2.Zero));
    }

    private static Source Quake(string name, GameEvent gameEvent)
    {
        var quake = new GroundQuake();
        quake.OnEvent(gameEvent);
        return Running(name, quake.Step, quake.Offset, strength => CameraShake.Offset(strength, Vector2.Zero, Vector2.Zero, quake.Offset()));
    }

    // Steps frames until the source really shakes (the waves start at zero), and returns it standing in that frame.
    private static Source Running(string name, Action<float> step, Func<Vector2> raw, Func<float, Vector2> scaled)
    {
        for (var frame = 0; frame < 600; frame++)
        {
            step(Frame);
            if (raw().Length() > 1e-4f)
            {
                return new Source(name, raw, scaled);
            }
        }

        throw new InvalidOperationException($"{name} never shook");
    }

    public static TheoryData<string> Names() => new() { "a hit", "Gorm's roar", "a falling stone", "a breaking wall" };

    private static Source Make(string name) => name switch
    {
        "a hit" => Hit(),
        "Gorm's roar" => Roar(),
        "a falling stone" => Quake(name, new StoneLanded(new Vector3(4f, 0f, 4f))),
        _ => Quake(name, new WallBroken(1, 0)),
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void At_0_percent_the_camera_does_not_move_whatever_shakes(string name)
    {
        var source = Make(name);

        Assert.NotEqual(Vector2.Zero, source.Raw());
        Assert.Equal(Vector2.Zero, Of(source, 0f));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void At_50_percent_the_turn_is_half_of_the_full_one(string name)
    {
        var source = Make(name);
        var full = Of(source, 1f);
        var half = Of(source, 0.5f);

        Assert.Equal(source.Raw(), full);
        Assert.NotEqual(Vector2.Zero, half);
        Assert.Equal(full.X * 0.5f, half.X, 6);
        Assert.Equal(full.Y * 0.5f, half.Y, 6);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void At_100_percent_the_turn_is_the_source_at_full_strength(string name)
    {
        var source = Make(name);

        Assert.Equal(source.Raw(), Of(source, 1f));
        Assert.Equal(Of(source, 1f), Of(source, 5f));   // a value past the end is the end
        Assert.Equal(Vector2.Zero, Of(source, -1f));
    }

    [Fact]
    public void All_shakes_at_once_are_scaled_together()
    {
        var turn = CameraShake.Offset(0.5f, new Vector2(0.02f, 0f), new Vector2(0f, 0.04f), new Vector2(0.02f, 0.02f));

        Assert.Equal(0.02f, turn.X, 6);
        Assert.Equal(0.03f, turn.Y, 6);
        Assert.Equal(Vector2.Zero, CameraShake.Offset(0f, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f)));
    }

    // The game's drawing (WorldPainter.Draw) takes all sources through the one call; it needs a window, so this reads the source.
    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));

    [Fact]
    public void The_game_adds_every_shake_only_through_the_one_call_and_gives_no_source_a_scale_of_its_own()
    {
        var painter = Read("src/SilverAndAsh.Game/WorldPainter.cs");
        var session = Read("src/SilverAndAsh.Game/RunSession.cs");

        const string Call = "CameraShake.Offset(session.CameraShakeStrength, session.HitShake.Offset(1f), session.Roar.Shake(), session.GroundQuake.Offset())";
        Assert.Contains(Call, painter, StringComparison.Ordinal);
        // The only turn added to the looking direction is the scaled one; no source is added by itself.
        Assert.DoesNotContain("session.DamageFeedback.Quake", painter, StringComparison.Ordinal);
        Assert.Equal(1, Count(painter, "forward += "));
        Assert.Equal(1, Count(painter, "session.HitShake.Offset("));
        Assert.Equal(1, Count(painter, "session.Roar.Shake("));
        // Nothing hands the setting to a single source (it would be scaled twice): the roar stays at full strength.
        Assert.DoesNotContain("Roar.ShakeStrength", session, StringComparison.Ordinal);
        Assert.DoesNotContain("RoarShakeStrength", session, StringComparison.Ordinal);
    }

    private static int Count(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
