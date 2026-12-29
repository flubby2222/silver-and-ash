using System.Globalization;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The norm of the arms (issue #1661, the human: "Dafür müssen wir auch irgendwie eine Norm festlegen"): at rest the sleeve of every
/// weapon stands in the picture as docs/design/armnorm.json says - how the forearm runs, how the sleeve is turned about it, where the
/// cuff is and where the sleeve leaves the picture. Whoever changes a hand or a weapon turns the hand, not the arm. The numbers are the
/// accepted ones; tools/waffenhaltung_pruefen.py measures the photos against the same file. A new arm needs the human's word first,
/// then a new entry there - never a wider tolerance.
/// </summary>
public class ArmNormTests(ITestOutputHelper output)
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly JsonElement Norm =
        JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("docs/design/armnorm.json"))).RootElement;

    // Every weapon of the game: a new one without an entry in the norm is red here.
    public static TheoryData<WeaponKind> Weapons => new(Enum.GetValues<WeaponKind>());

    private static float Tolerance(string name) => Norm.GetProperty("toleranz").GetProperty(name).GetSingle();

    // The hands at rest as the photo rest-* shows them, drawn like the game does.
    private static (DrawnArm Arm, DrawnHands Drawn, HandsMotion Hands) AtRest(WeaponKind kind)
    {
        var scene = WeaponRestScenes.All().Single(scene => scene.Name == Entry(kind).GetProperty("szene").GetString());
        var setup = scene.Build(new PhotoStudio(Templates, Balance.Default));
        var hands = new HandsMotion(setup.World.Player.Id);
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            setup.World.Tick(setup.Input?.Invoke(tick) ?? PlayerInput.None);
            foreach (var gameEvent in setup.World.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(SimulationClock.SecondsPerTick, setup.World.Player);
        }

        var drawn = new DrawnHands();
        if (hands.Melee == kind)
        {
            drawn.Melee(hands);
        }
        else
        {
            Assert.Equal(kind, hands.Ranged);
            drawn.Ranged(hands);
        }

        return (drawn.Arm, drawn, hands);
    }

    private static JsonElement Entry(WeaponKind kind)
    {
        Assert.True(
            Norm.GetProperty("waffen").TryGetProperty(kind.ToString(), out var entry),
            $"{kind} has no arm in docs/design/armnorm.json: a new arm needs the human's word, then an entry.");
        return entry;
    }

    // What of the arm is off its norm; empty: it stands as accepted.
    private static List<string> Off(DrawnArm arm, JsonElement norm)
    {
        var off = new List<string>();
        var (yaw, pitch) = (Radians(norm.GetProperty("gier").GetSingle()), Radians(norm.GetProperty("nick").GetSingle()));
        var along = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var axis = DrawnArm.Degrees(MathF.Acos(Math.Clamp(Vector3.Dot(along, arm.Along), -1f, 1f)));
        if (axis > Tolerance("achse_grad"))
        {
            off.Add($"the forearm runs {axis:0.0} degrees off");
        }

        var roll = MathF.Abs(MathF.IEEERemainder(arm.Roll - norm.GetProperty("rolle").GetSingle(), 360f));
        if (roll > Tolerance("rolle_grad"))
        {
            off.Add($"the sleeve is turned {roll:0.0} degrees about it");
        }

        Compare("manschette", arm.CuffBox());
        Compare("rand_links", arm.SideExit(left: true));
        Compare("rand_rechts", arm.SideExit(left: false));
        Compare("rand_unten", arm.BottomExit());
        return off;

        void Compare(string name, float[]? measured)
        {
            var wanted = norm.GetProperty(name);
            if (wanted.ValueKind == JsonValueKind.Null || measured is null)
            {
                if (wanted.ValueKind != JsonValueKind.Null || measured is not null)
                {
                    off.Add($"{name}: {(measured is null ? "gone" : "there")}");
                }

                return;
            }

            var pixels = wanted.EnumerateArray().Select((value, index) => MathF.Abs(value.GetSingle() - measured[index])).Max();
            if (pixels > Tolerance("bild_px"))
            {
                off.Add($"{name}: {pixels:0.0} px off");
            }
        }
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    // As it stands in the norm's file, to be copied there once the human has accepted an arm.
    private static string Describe(DrawnArm arm)
    {
        return string.Create(CultureInfo.InvariantCulture, $"\"gier\": {arm.Yaw:0.0}, \"nick\": {arm.Pitch:0.0}, \"rolle\": {arm.Roll:0.0}, \"manschette\": {List(arm.CuffBox())}, \"rand_links\": {List(arm.SideExit(true))}, \"rand_rechts\": {List(arm.SideExit(false))}, \"rand_unten\": {List(arm.BottomExit())}");

        static string List(float[]? values) =>
            values is null ? "null" : "[" + string.Join(", ", values.Select(value => value.ToString("0", CultureInfo.InvariantCulture))) + "]";
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void At_rest_every_arm_stands_as_the_human_accepted_it(WeaponKind kind)
    {
        var (arm, _, _) = AtRest(kind);
        output.WriteLine($"{kind}: {Describe(arm)}");

        var off = Off(arm, Entry(kind));

        Assert.True(off.Count == 0, $"{kind}: {string.Join("; ", off)}. Turn the hand, not the arm (docs/design/armnorm.json).");
    }

    [Fact]
    public void The_blades_arm_that_followed_the_turn_of_the_hand_is_off_the_norm()
    {
        // As it was from PR 1653 on: the sleeve rigid on the hand (the human: "der arm wieder verdreht").
        var (_, drawn, hands) = AtRest(WeaponKind.SilverBlade);
        var rigid = drawn.MeleeArmOn(WeaponKind.SilverBlade, BladeThrust.Placed(hands.Thrust, HandsMotion.ModelMotion(hands.Soft)));

        var off = Off(rigid, Entry(WeaponKind.SilverBlade));
        output.WriteLine($"{Describe(rigid)}: {string.Join("; ", off)}");

        Assert.Contains(off, line => line.StartsWith("the forearm runs", StringComparison.Ordinal));
        Assert.Contains(off, line => line.StartsWith("the sleeve is turned", StringComparison.Ordinal));
        Assert.Contains(off, line => line.StartsWith("manschette", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void An_arm_turned_by_four_degrees_or_moved_by_a_fingers_breadth_is_off_the_norm(WeaponKind kind)
    {
        var (arm, _, _) = AtRest(kind);
        var entry = Entry(kind);

        Assert.NotEmpty(Off(Moved(arm, Matrix4x4.CreateRotationY(Radians(4f))), entry));
        Assert.NotEmpty(Off(Moved(arm, Matrix4x4.CreateRotationX(Radians(4f))), entry));
        Assert.NotEmpty(Off(Moved(arm, Matrix4x4.CreateFromAxisAngle(arm.Along, Radians(4f))), entry));

        // 1.5 cm before the shrinking towards the eye.
        Assert.NotEmpty(Off(Moved(arm, Matrix4x4.CreateTranslation(0.015f * WeaponPose.ShrinkTowardsEye, 0f, 0f)), entry));
    }

    private static DrawnArm Moved(DrawnArm arm, Matrix4x4 by) => new(
        Vector3.TransformNormal(arm.Along, by),
        Vector3.TransformNormal(arm.Side, by),
        [.. arm.Cuff.Select(point => Vector3.Transform(point, by))],
        [.. arm.Forearm.Select(point => Vector3.Transform(point, by))]);
}
