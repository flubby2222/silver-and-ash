using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The throwing knives out of the hand (issue #821): those in flight, drawn between two ticks so they move smoothly and
/// tumbling as they fly, and those that stick in a wall or a target. Pure presentation: which knives there are, where
/// and how many is the world's state (<see cref="GameWorld.FlyingKnives"/>, <see cref="GameWorld.StuckKnives"/>); how a
/// knife lies is <see cref="ThrowingKnivesPose"/>. Without the model a small pale box stands in for the blade.
/// <para>
/// A knife in flight is drawn on its way (<see cref="FlightTrails"/>, issue #831): out of the hand, over every point it
/// glanced off in a tick - never across the corner - and with a pale trail behind it.
/// </para>
/// </summary>
internal sealed class ThrownKnifeView(TexturedModel? knife)
{
    private static readonly Color Blade = new(206, 210, 222, 255);
    private static readonly Vector3 BoxSize = new(0.004f, 0.02f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale);

    private readonly Matrix4x4[] _turn = [Matrix4x4.Identity];
    private readonly Matrix4x4[] _frame = new Matrix4x4[1];
    private readonly FlightTrails _trails = new(FlightTrail.Knife, FlightTrail.OfKnife);

    /// <summary>Call for every event of a tick.</summary>
    public void OnEvent(GameEvent gameEvent) => _trails.OnEvent(gameEvent);

    /// <summary>Once per tick in which <paramref name="world"/> went on, after its events: its knives in flight now.</summary>
    public void Tick(GameWorld world) => _trails.Step(world.FlyingKnives, world.Level, world.Targets);

    /// <summary>Draws the trails of the knives. Call between BeginFigures and EndFigures, after everything solid.</summary>
    public void DrawTrails(LevelShader shader, float alpha) => FlightTrailView.Draw(shader, _trails, alpha);

    /// <summary>Draws every knife. <paramref name="alpha"/> blends between the last two ticks. Call between BeginFigures and EndFigures.</summary>
    public void Draw(IReadOnlyList<ThrownKnife> flying, IReadOnlyList<StuckKnife> stuck, float alpha)
    {
        foreach (var thrown in flying)
        {
            // Between two ticks: the point on its way where it is drawn, and the range it had left there (it turns with
            // the way). A knife that has not moved yet is where it is.
            var head = _trails.Head(thrown.Id, alpha) ?? new TrailHead(thrown.Position, thrown.Direction, 0f);
            var left = thrown.RangeLeft + head.StillToFly;
            DrawKnife(OutOfTheHand(thrown.Id, left, ThrowingKnivesPose.Flying(head.Point, head.Direction, left)));
        }

        foreach (var held in stuck)
        {
            DrawKnife(ThrowingKnivesPose.Stuck(held.Point, held.Direction, held.Id));
        }
    }

    // PROBE, not for main (issue #1452): a knife begins exactly where and as the hand held it - the same place, size and turn
    // in the picture of who threw - and runs into the flight of the game within the first metres. Held by the blade it goes
    // handle over blade first: half a turn that the tumbling of the game already brings.
    private const float EarlyMetres = 2.5f;
    private readonly Dictionary<int, (float Left, Vector3 Aside, Quaternion Turned)> _started = [];

    private Matrix4x4 OutOfTheHand(int id, float left, Matrix4x4 flying)
    {
        if (KnifeThrowProbe.Variant is null || KnifeThrowProbe.Held is not { } held)
        {
            return flying;
        }

        if (!Matrix4x4.Decompose(flying, out var size, out var turn, out var place))
        {
            return flying;
        }

        if (!_started.TryGetValue(id, out var start))
        {
            var big = held.Knife * Matrix4x4.CreateTranslation(-held.Eye) *
                Matrix4x4.CreateScale(size.X / new Vector3(held.Knife.M11, held.Knife.M12, held.Knife.M13).Length()) *
                Matrix4x4.CreateTranslation(held.Eye);
            if (!Matrix4x4.Decompose(big, out _, out var turnInHand, out var placeInHand))
            {
                return flying;
            }

            _started[id] = start = (left, placeInHand - place, turnInHand * Quaternion.Inverse(turn));
        }

        var flown = Math.Clamp((start.Left - left) / EarlyMetres, 0f, 1f);
        var hand = 1f - (flown * flown * (3f - (2f * flown)));
        return Matrix4x4.CreateScale(size) *
            Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.Identity, start.Turned, hand) * turn) *
            Matrix4x4.CreateTranslation(place + (start.Aside * hand));
    }

    private void DrawKnife(Matrix4x4 pose)
    {
        if (knife is null)
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, BoxSize.Z / 2f) * pose, BoxSize, Blade);
            return;
        }

        knife.Rig.Pose(_turn, pose, _frame);
        knife.DrawPart(0, _frame[0]);
    }
}
