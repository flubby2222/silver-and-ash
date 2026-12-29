using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Strikes of a melee weapon in the real flow of play (issue #1379): a real world is ticked, the button is held for a while and
/// let go, and the hands follow as in the game - the events of each tick, then a step per frame. Gives the hands after every
/// frame, from rest through the wind-up and the swing until they are back at rest.
/// </summary>
internal static class PlayedStrikes
{
    private const int PressedAt = 5;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    /// <summary>One frame: the hands after it and what it is called when a check fails.</summary>
    public readonly record struct Frame(HandsMotion Hands, string Name);

    /// <summary>For how many ticks the button is held: a quick press, a quarter, half and three quarters of the charge, fully charged and held on.</summary>
    public static IReadOnlyList<int> Holds(WeaponKind kind)
    {
        var full = WorldWith(kind).Player.MeleeCharge.FullTicks;
        return [1, full / 4, full / 2, full * 3 / 4, full + 20];
    }

    /// <summary>Every strike of <see cref="Holds"/>, one after the other.</summary>
    public static IEnumerable<Frame> All(WeaponKind kind, int framesPerTick = 1) => Holds(kind).SelectMany(held => Play(kind, held, framesPerTick));

    /// <summary>
    /// One strike, the button held for <paramref name="heldTicks"/>. The hands are the same object in every frame: look at them
    /// before asking for the next.
    /// </summary>
    public static IEnumerable<Frame> Play(WeaponKind kind, int heldTicks, int framesPerTick = 1)
    {
        var world = WorldWith(kind);
        var hands = new HandsMotion(world.Player.Id);
        var swingTicks = (int)MathF.Ceiling(WeaponPose.SwingSeconds(kind, Balance.Default.Melee(kind).Cooldown) * SimulationClock.TicksPerSecond);
        var swings = 0;
        for (var tick = 0; tick < PressedAt + heldTicks + swingTicks + 90; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick >= PressedAt && tick < PressedAt + heldTicks });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
                swings += gameEvent is MeleeSwung ? 1 : 0;
            }

            for (var frame = 0; frame < framesPerTick; frame++)
            {
                hands.Step(SimulationClock.SecondsPerTick / framesPerTick, world.Player);
                yield return new(hands, FormattableString.Invariant($"{kind} held {heldTicks} ticks, tick {tick}.{frame}, swing {hands.Swing:0.000}, wind-up {hands.WindUp:0.00}"));
            }
        }

        Assert.Equal(1, swings);
        Assert.Equal(1f, hands.Swing);
    }

    /// <summary>Fails when the near plane cuts one of the triangles (three corners each, camera space) open within the picture, where one would look into it.</summary>
    public static void AssertNotCutOpenWithinThePicture(IReadOnlyList<Vector3> corners, string name)
    {
        for (var first = 0; first < corners.Count; first += 3)
        {
            for (var edge = 0; edge < 3; edge++)
            {
                var (from, to) = (corners[first + edge], corners[first + ((edge + 1) % 3)]);
                if ((from.Z - WeaponPose.NearPlane) * (to.Z - WeaponPose.NearPlane) >= 0f)
                {
                    continue;
                }

                var cut = Vector3.Lerp(from, to, (WeaponPose.NearPlane - from.Z) / (to.Z - from.Z));
                var inside = MathF.Abs(cut.X) <= cut.Z * WeaponPoseTests.HalfWidth && MathF.Abs(cut.Y) <= cut.Z * WeaponPoseTests.HalfHeight;
                Assert.False(inside, $"{name}: the near plane cuts it open within the picture at {cut}.");
            }
        }
    }

    private static GameWorld WorldWith(WeaponKind kind)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        world.Player.EquipMelee(kind);
        return world;
    }
}
